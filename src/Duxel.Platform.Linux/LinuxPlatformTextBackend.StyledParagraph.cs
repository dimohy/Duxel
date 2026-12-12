using System.Globalization;
using System.Text;
using Duxel.Core;
using Duxel.Interop.Text;
using static Duxel.Platform.Linux.LinuxParagraphNative;

namespace Duxel.Platform.Linux;

public sealed unsafe partial class LinuxPlatformTextBackend : IPlatformTextWholeParagraphRasterizer
{
    private readonly record struct NativeParagraphLine(nint Handle, int Start, int Length, Rectangle Bounds, int Baseline);
    private FreeTypeParagraphHintFonts? _paragraphHints;

    public PlatformTextParagraphLayout CreateParagraph(PlatformTextParagraphRequest request, bool vectorMetrics)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.UseHintedAdvances)
            return WithStyledParagraph(request, (layout, source, sourceBytes, text, selections) =>
                CaptureStyledParagraph(layout, source, sourceBytes, Encoding.UTF8.GetBytes(text), selections, hints: null));

        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            using var local = _paragraphHints is null ? new FreeTypeParagraphHintFonts() : null;
            _paragraphHints ??= local;
            try
            {
                if (float.IsFinite(request.Width) && !request.AnalyzeLineBreaks &&
                    request.Objects.IsEmpty && !request.HasGeometricTransform && !request.Text.AsSpan().ContainsAny('\u00ad', '\u2028'))
                    return PlatformParagraphReflow.Create(this, request, default, vectorMetrics,
                        UiParagraphBreakStrategy.Simple, fitShapedAdvances: true);
                return WithStyledParagraph(request, (layout, source, sourceBytes, text, selections) =>
                    CaptureStyledParagraph(layout, source, sourceBytes, Encoding.UTF8.GetBytes(text), selections, _paragraphHints));
            }
            finally
            {
                if (local is not null)
                    _paragraphHints = null;
            }
        }
    }

    PlatformTextParagraphCoverage IPlatformTextWholeParagraphRasterizer.RasterizeWholeParagraphCoverage(PlatformTextParagraphRequest request)
        => RasterizeWholeParagraphCoverage(request);

    internal PlatformTextParagraphRaster RasterizeWholeParagraph(PlatformTextParagraphRequest request)
        => RasterizeWholeParagraphCoverage(request).ToRgba();

    private PlatformTextParagraphCoverage RasterizeWholeParagraphCoverage(PlatformTextParagraphRequest request)
        => WithStyledParagraph<PlatformTextParagraphCoverage>(request, static (layout, _, _, _, _) =>
        {
            pango_layout_get_pixel_extents(layout, out var ink, out _);
            if (ink.Width <= 0 || ink.Height <= 0)
                return default;
            const int padding = 1;
            var left = checked(ink.X - padding);
            var top = checked(ink.Y - padding);
            var width = checked(ink.Width + 2 * padding);
            var height = checked(ink.Height + 2 * padding);
            var alpha = RasterizeSurface(width, height, left, top, context =>
            {
                LinuxFontNative.cairo_move_to(context, 0, 0);
                pango_cairo_show_layout(context, layout);
            });
            return new(width, height, alpha, new(left, top));
        });

    private TResult WithStyledParagraph<TResult>(PlatformTextParagraphRequest request,
        Func<nint, PlatformTextParagraphRequest, int[], string, LinuxParagraphFontSet.Selection[], TResult> read)
    {
        ArgumentNullException.ThrowIfNull(request);
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            // A native layout borrows all selected resources until its managed snapshot is complete.
            // Cache eviction resumes after the entire request, including requests with more than32 faces/sizes.
            _fontLeaseDepth++;
            nint layout = 0;
            LinuxParagraphFontSet? fonts = null;
            try
            {
                var normalized = new StringBuilder();
                var sourceBytes = new int[request.Text.Length + 1];
                var bytePosition = 0;
                for (var source = 0; source < request.Text.Length;)
                {
                    Rune.DecodeFromUtf16(request.Text.AsSpan(source), out var rune, out var count);
                    for (var unit = 0; unit < count; unit++)
                        sourceBytes[source + unit] = bytePosition;
                    normalized.Append(rune.Value == '\t' ? "    " : rune.ToString());
                    bytePosition += rune.Value == '\t' ? 4 : rune.Utf8SequenceLength;
                    source += count;
                }
                sourceBytes[^1] = bytePosition;
                // Pango drops the empty row after a final U+2028. An invisible
                // layout character keeps that row without adding a source offset.
                var needsTrailingRow = request.Text.EndsWith('\u2028');
                if (needsTrailingRow)
                    normalized.Append('\u200b');
                var text = normalized.ToString();
                var objectPositions = request.Objects.ToArray().Select(item => item.Start).ToHashSet();
                var selections = new List<LinuxParagraphFontSet.Selection>();
                var styleFonts = new List<LinuxFontResource>();
                List<LinuxParagraphFontSet.Tracking>? tracking = null;
                List<LinuxParagraphFontSet.FeatureRange>? features = null;
                string? previousFeatures = null;
                void AddSelection(int start, int end, LinuxFontResource font)
                {
                    if (selections.Count > 0 && selections[^1].End == start && ReferenceEquals(selections[^1].Font, font))
                        selections[^1] = selections[^1] with
                        {
                            End = end
                        };
                    else
                        selections.Add(new(start, end, font));
                }
                foreach (var style in request.Styles.Span)
                {
                    var size = request.UseHintedAdvances ? MathF.Max(1, MathF.Floor(style.FontSize)) : style.FontSize;
                    var primary = Font(style.FontPath, size);
                    var secondary = style.SecondaryFontPath is { } path ? Font(path, size) : null;
                    styleFonts.Add(primary);
                    if (secondary is not null)
                        styleFonts.Add(secondary);
                    var start = sourceBytes[style.Start];
                    var end = sourceBytes[style.Start + style.Length];
                    if (start < end && style.FontFeatureSettings is { } settings)
                    {
                        if (settings == previousFeatures && features is { Count: > 0 } && features[^1].End == start)
                            features[^1] = features[^1] with { End = end };
                        else
                        {
                            var resolved = UiOpenTypeFontFeatures.Parse(settings);
                            if (resolved.Length > 0)
                                (features ??= []).Add(new(start, end, UiOpenTypeFontFeatures.PangoSettings(resolved)));
                        }
                    }
                    previousFeatures = style.FontFeatureSettings;
                    var spacing = checked((int)Math.Round(style.LetterSpacing * (double)Scale));
                    if (start < end && spacing != 0)
                    {
                        tracking ??= [];
                        if (tracking.Count > 0 && tracking[^1].End == start && tracking[^1].Spacing == spacing)
                            tracking[^1] = tracking[^1] with { End = end };
                        else
                            tracking.Add(new(start, end, spacing));
                    }
                    var selectedStart = start;
                    LinuxFontResource? selected = null;
                    var characterSource = style.Start;
                    foreach (var rune in request.Text.AsSpan(style.Start, style.Length).EnumerateRunes())
                    {
                        var font = objectPositions.Contains(characterSource) || Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format ||
                            rune.Value is '\r' or '\n' or '\u0085' or '\u2028' or '\u2029'
                            ? selected ?? primary : SelectFont(primary, secondary, rune.Value == '\t' ? new Rune(' ') : rune, selected);
                        if (selected is not null && !ReferenceEquals(selected, font))
                        {
                            AddSelection(selectedStart, start, selected);
                            selectedStart = start;
                        }
                        selected = font;
                        start += rune.Value == '\t' ? 4 : rune.Utf8SequenceLength;
                        characterSource += rune.Utf16SequenceLength;
                    }
                    if (selected is not null)
                        AddSelection(selectedStart, end, selected);
                }
                if (needsTrailingRow)
                    AddSelection(bytePosition, bytePosition + 3, selections[^1].Font);
                fonts = ParagraphFonts(styleFonts.ToArray());
                var faceSpans = selections.ToArray();
                var languages = Array.ConvertAll(request.LocaleRanges,
                    range => new LinuxParagraphFontSet.LanguageRange(sourceBytes[range.Start], sourceBytes[range.End], range.LanguageTag));
                layout = fonts.CreateStyledLayout(text, faceSpans, styleFonts[0], request.Width,
                    request.Direction == PlatformTextParagraphDirection.RightToLeft,
                    request.Objects.ToArray().Select(item => LinuxParagraphFontSet.ObjectShape(sourceBytes[item.Start],
                        sourceBytes[item.Start + 1], item.Width, item.Height, item.Baseline)).ToArray(),
                    System.Runtime.InteropServices.CollectionsMarshal.AsSpan(tracking), request.Justify,
                    System.Runtime.InteropServices.CollectionsMarshal.AsSpan(features), languages, request.SuppressNativeHyphens);
                return read(layout, request, sourceBytes, text, faceSpans);
            }
            finally
            {
                if (layout != 0)
                    g_object_unref(layout);
                fonts?.RestoreBaseDirection();
                _fontLeaseDepth--;
                while (_fontLeaseDepth == 0 && _fonts.Count > FontCapacity)
                {
                    var oldest = _order.Dequeue();
                    _fonts.Remove(oldest, out var retired);
                    retired!.Dispose();
                }
            }
        }
    }

    private static int OriginalPosition(int[] sourceBytes, int nativeByte)
    {
        var low = 0;
        var high = sourceBytes.Length - 1;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (sourceBytes[middle] < nativeByte)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }

    private PlatformTextParagraphLayout CaptureStyledParagraph(nint layout, PlatformTextParagraphRequest request,
        int[] sourceBytes, byte[] utf8, LinuxParagraphFontSet.Selection[] selections, FreeTypeParagraphHintFonts? hints)
    {
        var nativeLines = new List<NativeParagraphLine>();
        var iterator = pango_layout_get_iter(layout);
        if (iterator == 0)
            throw new InvalidOperationException("Cannot enumerate styled paragraph lines.");
        try
        {
            do
            {
                var line = pango_layout_iter_get_line_readonly(iterator);
                pango_layout_iter_get_line_extents(iterator, null, out var bounds);
                nativeLines.Add(new(line, pango_layout_line_get_start_index(line), pango_layout_line_get_length(line),
                    bounds, pango_layout_iter_get_baseline(iterator)));
            }
            while (pango_layout_iter_next_line(iterator) != 0);
        }
        finally { pango_layout_iter_free(iterator); }

        var carets = new PlatformTextParagraphCaret[sourceBytes.Length];
        for (var index = 0; index < carets.Length; index++)
        {
            pango_layout_index_to_pos(layout, sourceBytes[index], out var position);
            carets[index] = new(position.X / (float)Scale, position.Y / (float)Scale);
        }
        var lines = new List<PlatformTextParagraphLine>();
        var horizontalBounds = hints is null ? null : new List<PlatformParagraphAdvanceProjection.LineBounds>();
        var rightToLeft = request.Direction == PlatformTextParagraphDirection.RightToLeft;
        for (var index = 0; index < nativeLines.Count; index++)
        {
            var native = nativeLines[index];
            var start = OriginalPosition(sourceBytes, native.Start);
            var stop = OriginalPosition(sourceBytes, native.Start + native.Length);
            var next = index + 1 < nativeLines.Count ? OriginalPosition(sourceBytes, nativeLines[index + 1].Start) : request.Text.Length;
            // Pango includes U+2028 in the preceding row's byte length. Keep the
            // delimiter in NewlineLength, separate from the row's editable geometry.
            if (index + 1 < nativeLines.Count && next == stop && stop > start && request.Text[stop - 1] == '\u2028')
                stop--;
            var collapsedSpaceStart = stop;
            if (index + 1 < nativeLines.Count && next == stop)
                while (collapsedSpaceStart > start && char.GetUnicodeCategory(request.Text[collapsedSpaceStart - 1]) == UnicodeCategory.SpaceSeparator)
                    collapsedSpaceStart--;
            var geometry = CaptureStyledLineGeometry(layout, native, request.Text, sourceBytes, utf8, start, stop,
                collapsedSpaceStart, rightToLeft, carets);
            var visibleEnd = stop;
            while (visibleEnd > start && char.IsWhiteSpace(request.Text[visibleEnd - 1]))
                visibleEnd--;
            int* ranges = null;
            var formattedWidth = 0f;
            var visibleLeft = native.Bounds.X;
            try
            {
                if (visibleEnd > start)
                {
                    pango_layout_line_get_x_ranges(native.Handle, sourceBytes[start], sourceBytes[visibleEnd], &ranges, out var count);
                    var left = int.MaxValue;
                    var right = int.MinValue;
                    for (var range = 0; range < count; range++)
                    {
                        left = Math.Min(left, ranges[range * 2]);
                        right = Math.Max(right, ranges[range * 2 + 1]);
                    }
                    if (count > 0)
                    {
                        formattedWidth = (right - left) / (float)Scale;
                        visibleLeft = left;
                    }
                }
            }
            finally { if (ranges != null) g_free(ranges); }
            horizontalBounds?.Add(new(native.Bounds.X / (float)Scale, visibleLeft / (float)Scale));
            lines.Add(new(start, stop - start, next - stop, native.Bounds.Y / (float)Scale,
                native.Bounds.Height / (float)Scale, (native.Baseline - native.Bounds.Y) / (float)Scale, geometry)
            {
                WidthWithoutTrailingWhitespace = formattedWidth
            });
        }
        var objects = new List<PlatformTextParagraphObjectPlacement>();
        var runs = CaptureStyledRuns(layout, request, sourceBytes, selections, objects);
        if (objects.Count != request.Objects.Length)
            throw new InvalidOperationException("Pango omitted declared inline object allocations.");
        pango_layout_get_size(layout, out var width, out var height);
        var placements = objects.OrderBy(item => item.Start).ToArray();
        var advance = width / (float)Scale;
        if (hints is not null && horizontalBounds is not null && runs.Length > 0)
            advance = PlatformParagraphAdvanceProjection.Apply(runs, lines, horizontalBounds, carets, placements,
                rtlInReadingOrder: false, run =>
                {
                    var font = Font(run.FontPath, run.FontSize);
                    var face = hints.GetFace(font.Path);
                    var unitsPerEm = LinuxFontNative.hb_face_get_upem(LinuxFontNative.hb_font_get_face(font.Shaper));
                    var size = run.FontSize;
                    return glyph => face.AdvanceDelta(glyph, (uint)size, size / unitsPerEm, Scale);
                });
        return new(runs, lines.ToArray(), carets, advance, height / (float)Scale, placements)
        {
            BreakPositions = request.AnalyzeLineBreaks ? CaptureLineBreaks(layout, sourceBytes, utf8) : ReadOnlyMemory<int>.Empty
        };
    }

    private static int[] CaptureLineBreaks(nint layout, int[] sourceBytes, byte[] utf8)
    {
        var attributes = pango_layout_get_log_attrs_readonly(layout, out var count);
        if (attributes == null || count <= 1)
            return [];
        var positions = new List<int>();
        var bytes = 0;
        var source = 0;
        for (var index = 1; index < count && bytes < utf8.Length; index++)
        {
            Rune.DecodeFromUtf8(utf8.AsSpan(bytes), out _, out var length);
            bytes += length;
            while (sourceBytes[source] < bytes)
                source++;
            const uint isLineBreak = 1;
            if ((attributes[index] & isLineBreak) != 0 && sourceBytes[source] == bytes)
                positions.Add(source);
        }
        return positions.ToArray();
    }

    private static PlatformTextLineGeometry CaptureStyledLineGeometry(nint layout, NativeParagraphLine native,
        string text, int[] sourceBytes, byte[] utf8, int start, int stop, int collapsedSpaceStart,
        bool rightToLeft, PlatformTextParagraphCaret[] paragraphCarets)
    {
        var carets = new float[stop - start + 1];
        for (var index = 0; index < carets.Length; index++)
        {
            pango_layout_line_index_to_x(native.Handle, sourceBytes[start + index], 0, out var x);
            carets[index] = x / (float)Scale + native.Bounds.X / (float)Scale;
        }
        int HitSource(int x)
        {
            pango_layout_xy_to_index(layout, x, native.Bounds.Y + native.Bounds.Height / 2, out var position, out var trailing);
            for (var count = 0; count < trailing; count++)
            {
                if (Rune.DecodeFromUtf8(utf8.AsSpan(position), out _, out var consumed) != System.Buffers.OperationStatus.Done)
                    throw new InvalidOperationException("Pango returned an invalid styled paragraph hit range.");
                position += consumed;
            }
            return OriginalPosition(sourceBytes, position);
        }
        var boundaries = StringInfo.ParseCombiningCharacters(text.Substring(start, stop - start));
        var characters = new List<PlatformTextCharacterGeometry>();
        var runs = CaptureLineLevels(native.Handle);
        var runIndex = 0;
        for (var index = 0; index < boundaries.Length; index++)
        {
            var from = start + boundaries[index];
            var to = index + 1 < boundaries.Length ? start + boundaries[index + 1] : stop;
            var offset = sourceBytes[from];
            while (runIndex + 1 < runs.Count && offset >= runs[runIndex + 1].Start)
                runIndex++;
            pango_layout_index_to_pos(layout, offset, out var position);
            var trailing = position.X + position.Width;
            if (text[from] == '\t')
                trailing = (int)MathF.Round(carets[to - start] * Scale);
            var left = Math.Min(position.X, trailing);
            var right = Math.Max(position.X, trailing);
            var level = runs.Count == 0 ? (position.Width < 0 ? 1u : 0u) : runs[runIndex].Level;
            if (from >= collapsedSpaceStart && left == right)
            {
                // A wrapped line's unpainted trailing space belongs to the paragraph's trailing edge.
                left = right = rightToLeft ? native.Bounds.X : native.Bounds.X + native.Bounds.Width;
                level = rightToLeft ? 1u : 0u;
                var x = left / (float)Scale;
                carets.AsSpan(from - start, to - from).Fill(x);
                for (var source = from; source < to; source++)
                    paragraphCarets[source] = paragraphCarets[source] with { X = x };
            }
            float? transition = null;
            if (right - left > 1 && text[from] != '\t')
            {
                var low = left;
                var high = right;
                var leftSource = position.Width < 0 ? to : from;
                var rightSource = position.Width < 0 ? from : to;
                while (low < high)
                {
                    var middle = low + (high - low) / 2;
                    var hit = HitSource(Math.Clamp(middle, left + 1, right - 1));
                    if (hit == leftSource)
                        low = middle + 1;
                    else if (hit == rightSource)
                        high = middle;
                    else
                        throw new NotSupportedException("Pango styled hits differ from original grapheme boundaries.");
                }
                transition = low / (float)Scale;
            }
            characters.Add(new(from - start, to - from, left / (float)Scale, (right - left) / (float)Scale, level)
            {
                HitBoundaryX = transition
            });
        }
        return new(native.Bounds.Width / (float)Scale, carets, characters.ToArray());
    }

    private static List<(int Start, byte Level)> CaptureLineLevels(nint line)
    {
        var levels = new List<(int Start, byte Level)>();
        for (var node = ((LayoutLine*)line)->Runs; node != null; node = node->Next)
        {
            var item = node->Run->Item;
            levels.Add((item->Offset, item->Analysis.Level));
        }
        // Pango returns visual order; character geometry visits source order.
        levels.Sort(static (left, right) => left.Start.CompareTo(right.Start));
        return levels;
    }

    private static PlatformTextParagraphRun[] CaptureStyledRuns(nint layout, PlatformTextParagraphRequest request,
        int[] sourceBytes, LinuxParagraphFontSet.Selection[] selections, List<PlatformTextParagraphObjectPlacement> objects)
    {
        var objectMetrics = request.Objects.ToArray().ToDictionary(item => item.Start);
        var output = new List<PlatformTextParagraphRun>();
        var previousInk = false;
        var iterator = pango_layout_get_iter(layout);
        if (iterator == 0)
            throw new InvalidOperationException("Cannot enumerate styled paragraph glyphs.");
        try
        {
            do
            {
                var run = pango_layout_iter_get_run_readonly(iterator);
                if (run == null || run->Item->Offset >= sourceBytes[^1])
                    continue;
                var font = LinuxParagraphFontSet.VerifyFont(run->Item, selections);
                pango_layout_iter_get_run_extents(iterator, null, out var bounds);
                var x = bounds.X / (float)Scale;
                var baseline = (pango_layout_iter_get_baseline(iterator) - run->YOffset) / (float)Scale;
                Rectangle ink = default;
                if (!request.UseHintedAdvances)
                    pango_layout_iter_get_line_extents(iterator, &ink, out _);
                var left = (int)Math.Floor(ink.X / (double)Scale) - 1;
                var top = (int)Math.Floor(ink.Y / (double)Scale) - 1;
                var right = (int)Math.Ceiling((ink.X + (double)ink.Width) / Scale) + 1;
                var bottom = (int)Math.Ceiling((ink.Y + (double)ink.Height) / Scale) + 1;
                var nativeOrigin = x;
                var fragmentOrigin = x;
                var glyphs = new List<PlatformTextParagraphGlyph>();
                var currentStyle = -1;
                void Commit()
                {
                    if (glyphs.Count == 0)
                        return;
                    var origin = new UiVector2(request.HasGeometricTransform || request.UseHintedAdvances ? fragmentOrigin : nativeOrigin, baseline);
                    var resource = FontResourceKey(font.Path, font.Simulation);
                    PlatformTextRunRasterContext? rasterContext = request.UseHintedAdvances ? null :
                        new(left - (int)MathF.Floor(origin.X), top - (int)MathF.Floor(origin.Y), right - left, bottom - top, previousInk);
                    output.Add(new(currentStyle, resource, font.Size, run->Item->Analysis.Level, origin,
                        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(glyphs), rasterContext));
                    if (rasterContext is not null && !previousInk)
                    {
                        foreach (var glyph in glyphs)
                        {
                            var nativeGlyph = new LinuxFontNative.Glyph(glyph.Index);
                            LinuxFontNative.cairo_scaled_font_glyph_extents(font.Scaled, &nativeGlyph, 1, out var glyphInk);
                            if (glyphInk.Width <= 0 || glyphInk.Height <= 0)
                                continue;
                            previousInk = true;
                            break;
                        }
                    }
                    glyphs.Clear();
                }
                for (var index = 0; index < run->Glyphs->Count; index++)
                {
                    var glyph = run->Glyphs->Glyphs[index];
                    var source = LinuxParagraphSourceMap.GlyphPosition(sourceBytes, run->Item->Offset + run->Glyphs->Clusters[index]);
                    if (objectMetrics.TryGetValue(source, out var atomic))
                    {
                        Commit();
                        var shape = LinuxParagraphFontSet.ObjectShape(0, 0, atomic.Width, atomic.Height, atomic.Baseline).Logical;
                        objects.Add(new(source, new(x + glyph.XOffset / (float)Scale,
                            baseline + (glyph.YOffset + shape.Y) / (float)Scale,
                            shape.Width / (float)Scale, shape.Height / (float)Scale), (run->Item->Analysis.Level & 1) != 0));
                        x += glyph.Width / (float)Scale;
                        continue;
                    }
                    var style = request.StyleIndexAt(source);
                    if (style != currentStyle
                        && (currentStyle < 0 || !request.Styles.Span[currentStyle].SharesPaintWith(request.Styles.Span[style])))
                    {
                        Commit();
                        currentStyle = style;
                    }
                    if (glyph.Glyph == 0 || (glyph.Glyph & 0x10000000) != 0)
                        throw new NotSupportedException("The explicit styled paragraph font produced a missing glyph.");
                    if (glyph.Glyph != 0x0FFFFFFF)
                    {
                        if (glyphs.Count == 0)
                            fragmentOrigin = x;
                        glyphs.Add(new(glyph.Glyph, source, glyph.Width / (float)Scale, glyph.XOffset / (float)Scale,
                            -glyph.YOffset / (float)Scale, x + glyph.XOffset / (float)Scale, baseline + glyph.YOffset / (float)Scale));
                    }
                    x += glyph.Width / (float)Scale;
                }
                Commit();
            }
            while (pango_layout_iter_next_run(iterator) != 0);
        }
        finally { pango_layout_iter_free(iterator); }
        return output.ToArray();
    }
}
