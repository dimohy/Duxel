using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Duxel.Core;
using Duxel.Interop.Windows;
using Duxel.Interop.Text;

namespace Duxel.Platform.Windows;

internal sealed unsafe partial class WindowsDirectWriteGlyphRasterizer
{
    [ThreadStatic] private static ParagraphBatch? _paragraphBatch;

    // The synchronous caller owns the batch. DirectWrite layouts and renderer callbacks
    // are released for each paragraph before the font collections are released.
    internal sealed class ParagraphBatch : IDisposable
    {
        private readonly ParagraphBatch? _previous = _paragraphBatch;
        internal readonly Dictionary<nint, DirectWriteLongTextShaper.ExplicitFontScope> Fonts = [];
        private FreeTypeParagraphHintFonts? _hints;
        internal FreeTypeParagraphHintFonts Hints => _hints ??= new();

        internal ParagraphBatch() => _paragraphBatch = this;

        public void Dispose()
        {
            if (!ReferenceEquals(_paragraphBatch, this))
                throw new InvalidOperationException("DirectWrite paragraph batches must be disposed on the owning thread in order.");
            _paragraphBatch = _previous;
            lock (Sync)
            {
                foreach (var font in Fonts.Values)
                    font.Dispose();
                _hints?.Dispose();
            }
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ParagraphLineMetrics
    {
        internal uint Length, TrailingWhitespaceLength, NewlineLength;
        internal float Height, Baseline;
        internal int IsTrimmed;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ParagraphClusterMetrics
    {
        internal float Width;
        internal ushort Length, Flags;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ParagraphHitMetrics
    {
        internal uint Position, Length;
        internal float Left, Top, Width, Height;
        internal uint BidiLevel;
        internal int IsText, IsTrimmed;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ParagraphMetrics
    {
        internal float Left, Top, Width, WidthIncludingTrailingWhitespace, Height, LayoutWidth, LayoutHeight;
        internal uint MaxBidiDepth, LineCount;
    }
    private static void* ParagraphMethod(nint instance, int slot) => (*(void***)instance)[slot];

    internal static PlatformTextParagraphLayout CreateStyledParagraph(PlatformTextParagraphRequest request, bool vectorMetrics,
        bool inspectEmergencyBreaks = false)
    {
        ArgumentNullException.ThrowIfNull(request);
        lock (Sync)
        {
            var text = new StringBuilder();
            var original = new List<int>(request.Text.Length + 1);
            var spans = new List<DirectWriteLongTextShaper.FontSpan>();
            List<DirectWriteLongTextShaper.TrackingSpan>? tracking = null;
            List<DirectWriteLongTextShaper.FeatureSpan>? features = null;
            string? previousFeatures = null;
            var hasFeatures = false;
            var resources = new List<string>();
            var styles = request.Styles.ToArray();
            var hasFeatureSettings = styles.Any(static style => style.FontFeatureSettings is not null);
            var objectPositions = request.Objects.IsEmpty ? null : request.Objects.ToArray().Select(item => item.Start).ToHashSet();
            var rtl = request.Direction == PlatformTextParagraphDirection.RightToLeft;
            var bidi = DirectWriteBidiIsolates.Prepare(request.Text, rtl);
            var shapingText = bidi?.Text ?? request.Text;
            for (var styleIndex = 0; styleIndex < styles.Length; styleIndex++)
            {
                var style = styles[styleIndex];
                var shapingStart = bidi?.Offsets[style.Start] ?? style.Start;
                var styleEnd = style.Start + style.Length;
                var shapingEnd = bidi?.Offsets[styleEnd] ?? styleEnd;
                var styleText = shapingText.Substring(shapingStart, shapingEnd - shapingStart);
                List<int>? expandedSource = null;
                if (styleText.Contains('\t'))
                {
                    var expanded = new StringBuilder(style.Length);
                    expandedSource = new(style.Length);
                    for (var index = 0; index < styleText.Length; index++)
                    {
                        var c = styleText[index];
                        var count = c == '\t' ? 4 : 1;
                        expanded.Append(c == '\t' ? ' ' : c, count);
                        for (var repeat = 0; repeat < count; repeat++)
                            expandedSource.Add(shapingStart + index);
                    }
                    styleText = expanded.ToString();
                }
                var prepared = DirectWriteHangulInput.Prepare(styleText);
                for (var index = 0; index < prepared.Text.Length; index++)
                {
                    var expandedPosition = prepared.OriginalPositions is { } positions ? (int)positions[index] : index;
                    var position = expandedSource is null ? shapingStart + expandedPosition : expandedSource[expandedPosition];
                    original.Add(bidi?.SourcePositions[position] ?? position);
                }
                var start = text.Length;
                text.Append(prepared.Text);
                if (prepared.Text.Length != 0 && hasFeatureSettings)
                {
                    var settings = style.FontFeatureSettings;
                    if (settings == previousFeatures && features is { Count: > 0 } && features[^1] is var last
                        && last.Start + last.Length == start)
                        features[^1] = last with { Length = last.Length + prepared.Text.Length };
                    else
                    {
                        var resolved = UiOpenTypeFontFeatures.Parse(settings);
                        hasFeatures |= resolved.Length > 0;
                        (features ??= []).Add(new(start, prepared.Text.Length,
                            Array.ConvertAll(resolved, static item => new DirectWriteLongTextShaper.FontFeature(item.Tag, item.Value))));
                    }
                }
                previousFeatures = style.FontFeatureSettings;
                if (style.LetterSpacing != 0 && prepared.Text.Length != 0)
                {
                    tracking ??= [];
                    if (tracking.Count > 0 && tracking[^1] is var prior && prior.Start + prior.Length == start && prior.Spacing == style.LetterSpacing)
                        tracking[^1] = prior with { Length = prior.Length + prepared.Text.Length };
                    else
                        tracking.Add(new(start, prepared.Text.Length, style.LetterSpacing));
                }
                var size = ParagraphFontSize(style.FontSize, vectorMetrics, request.UseHintedAdvances);
                char[]? fontSelection = null;
                if (objectPositions is not null)
                    for (var index = 0; index < prepared.Text.Length; index++)
                        if (objectPositions.Contains(original[start + index]))
                        {
                            fontSelection ??= prepared.Text.ToCharArray();
                            fontSelection[index] = ' ';
                        }
                // An externally painted object needs a declared face, not font coverage for its marker.
                foreach (var selected in WindowsPlatformTextBackend.BuildFontRuns(style.FontPath, style.SecondaryFontPath,
                    fontSelection is null ? prepared.Text : new string(fontSelection)))
                {
                    if (!TryGetFontFace(selected.FontPath, out var face))
                        throw new InvalidOperationException("Cannot load an explicitly selected paragraph font.");
                    spans.Add(new(start, selected.Text.Length, face, size, styleIndex));
                    resources.Add(selected.FontPath);
                    start += selected.Text.Length;
                }
            }
            if (spans.Count == 0)
            {
                var style = styles[0];
                if (!TryGetFontFace(style.FontPath, out var face))
                    throw new InvalidOperationException("Cannot load the empty paragraph's explicit font.");
                spans.Add(new(0, 0, face, ParagraphFontSize(style.FontSize, vectorMetrics, request.UseHintedAdvances)));
                resources.Add(style.FontPath);
            }
            original.Add(request.Text.Length);
            var sourceMap = original.ToArray();
            int PreparedPosition(int source)
            {
                var low = 0;
                var high = sourceMap.Length - 1;
                while (low < high)
                {
                    var middle = low + (high - low) / 2;
                    if (sourceMap[middle] < source)
                        low = middle + 1;
                    else
                        high = middle;
                }
                return sourceMap[low] == source ? low : Math.Max(0, low - 1);
            }
            int PreparedCaretPosition(int source)
            {
                var position = PreparedPosition(source);
                if (bidi is not null && source < request.Text.Length && request.Text[source] == '\u2069')
                {
                    // The last replacement is the mark in the outer run. Earlier replacements close the inner run.
                    while (position + 1 < sourceMap.Length && sourceMap[position + 1] == source)
                        position++;
                }
                return position;
            }
            List<DirectWriteLongTextShaper.LanguageSpan>? languages = null;
            foreach (var range in DirectWriteParagraphLocales.PreserveEuropeanNumbers(request))
            {
                var start = PreparedPosition(range.Start);
                var length = PreparedPosition(range.End) - start;
                if (length > 0)
                    (languages ??= []).Add(new(start, length, range.LanguageTag));
            }
            var caretPositions = new PlatformTextParagraphCaret[request.Text.Length + 1];
            var caretHits = new ParagraphHitMetrics[caretPositions.Length];
            var lines = new List<PlatformTextParagraphLine>();
            var widest = 0;
            var horizontalBounds = request.UseHintedAdvances ? new List<PlatformParagraphAdvanceProjection.LineBounds>() : null;
            var breakPositions = Array.Empty<int>();
            ParagraphMetrics metrics = default;
            var paragraph = DirectWriteLongTextShaper.ShapeParagraph(_factory, text.ToString(), spans.ToArray(),
                rtl, layout =>
                {
                    for (var index = 0; index < caretPositions.Length; index++)
                    {
                        float x = 0, y = 0;
                        ParagraphHitMetrics hit = default;
                        Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, uint, int, float*, float*, ParagraphHitMetrics*, int>)ParagraphMethod(layout, 65))
                            (layout, (uint)PreparedCaretPosition(index), 0, &x, &y, &hit));
                        caretPositions[index] = new(x, y);
                        caretHits[index] = hit;
                    }
                    uint count = 0;
                    var status = ((delegate* unmanaged[Stdcall]<nint, ParagraphLineMetrics*, uint, uint*, int>)ParagraphMethod(layout, 59))
                        (layout, null, 0, &count);
                    if (status != unchecked((int)0x8007007A))
                        Marshal.ThrowExceptionForHR(status);
                    var nativeLines = new ParagraphLineMetrics[count];
                    fixed (ParagraphLineMetrics* data = nativeLines)
                        Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, ParagraphLineMetrics*, uint, uint*, int>)ParagraphMethod(layout, 59))
                            (layout, data, count, &count));
                    if (request.AnalyzeLineBreaks || inspectEmergencyBreaks && nativeLines.Length > 1)
                        breakPositions = CaptureLineBreaks(layout, sourceMap);
                    ParagraphHitMetrics[] Regions(int start, int length)
                    {
                        if (length == 0)
                            return [];
                        uint regionCount = 0;
                        var result = ((delegate* unmanaged[Stdcall]<nint, uint, uint, float, float, ParagraphHitMetrics*, uint, uint*, int>)ParagraphMethod(layout, 66))
                            (layout, (uint)start, (uint)length, 0, 0, null, 0, &regionCount);
                        if (result != unchecked((int)0x8007007A))
                            Marshal.ThrowExceptionForHR(result);
                        var regions = new ParagraphHitMetrics[regionCount];
                        fixed (ParagraphHitMetrics* data = regions)
                            Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, uint, uint, float, float, ParagraphHitMetrics*, uint, uint*, int>)ParagraphMethod(layout, 66))
                                (layout, (uint)start, (uint)length, 0, 0, data, regionCount, &regionCount));
                        return regions;
                    }
                    var preparedStart = 0;
                    var top = 0f;
                    foreach (var line in nativeLines)
                    {
                        var preparedEnd = checked(preparedStart + (int)line.Length);
                        var preparedStop = checked(preparedEnd - (int)line.NewlineLength);
                        var from = sourceMap[preparedStart];
                        var stop = sourceMap[preparedStop];
                        var end = sourceMap[preparedEnd];
                        var carets = new float[stop - from + 1];
                        for (var index = 0; index < carets.Length; index++)
                            carets[index] = caretPositions[from + index].X;
                        if (preparedStop > preparedStart)
                        {
                            float x = 0, y = 0;
                            ParagraphHitMetrics hit = default;
                            Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, uint, int, float*, float*, ParagraphHitMetrics*, int>)ParagraphMethod(layout, 65))
                                (layout, (uint)(preparedStop - 1), 1, &x, &y, &hit));
                            carets[^1] = x;
                        }
                        var characters = new List<PlatformTextCharacterGeometry>();
                        var boundaries = StringInfo.ParseCombiningCharacters(request.Text.Substring(from, stop - from));
                        for (var index = 0; index < boundaries.Length; index++)
                        {
                            var start = from + boundaries[index];
                            var finish = index + 1 < boundaries.Length ? from + boundaries[index + 1] : stop;
                            var nativeStart = PreparedCaretPosition(start);
                            var nativeLength = PreparedPosition(finish) - nativeStart;
                            var hit = caretHits[start];
                            // A complete native cluster has the exact same rectangle in
                            // HitTestTextPosition and HitTestTextRange. Partial ligatures,
                            // expanded tabs and other split clusters still need range hits.
                            if (hit.IsText != 0 && hit.Position == (uint)nativeStart && hit.Length == (uint)nativeLength)
                                characters.Add(new(start - from, finish - start, hit.Left, hit.Width, hit.BidiLevel));
                            else
                                foreach (var region in Regions(nativeStart, nativeLength))
                                    characters.Add(new(start - from, finish - start, region.Left, region.Width, region.BidiLevel));
                        }
                        var extents = Regions(preparedStart, preparedStop - preparedStart);
                        var left = extents.Length == 0 ? 0 : extents.Min(region => region.Left);
                        var advance = extents.Length == 0 ? 0 : extents.Max(region => region.Left + region.Width) - left;
                        var visibleStop = checked(preparedEnd - (int)line.TrailingWhitespaceLength);
                        var visibleWidth = advance;
                        var visibleLeft = left;
                        if (visibleStop != preparedStop)
                        {
                            var visible = Regions(preparedStart, visibleStop - preparedStart);
                            visibleLeft = visible.Length == 0 ? left : visible.Min(region => region.Left);
                            visibleWidth = visible.Length == 0 ? 0 : visible.Max(region => region.Left + region.Width) - visibleLeft;
                        }
                        horizontalBounds?.Add(new(left, visibleLeft));
                        if (lines.Count > 0 && visibleWidth > lines[widest].WidthWithoutTrailingWhitespace)
                            widest = lines.Count;
                        lines.Add(new(from, stop - from, end - stop, top, line.Height, line.Baseline, new(advance, carets, characters.ToArray()))
                        {
                            WidthWithoutTrailingWhitespace = visibleWidth
                        });
                        top += line.Height;
                        preparedStart = preparedEnd;
                    }
                    ParagraphMetrics measured = default;
                    Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, ParagraphMetrics*, int>)ParagraphMethod(layout, 60))(layout, &measured));
                    metrics = measured;
                }, float.IsFinite(request.Width) ? request.Width : null,
                request.Objects.ToArray().Select(item => new DirectWriteLongTextShaper.InlineSpan(
                    PreparedPosition(item.Start), item.Width, item.Height, item.Baseline)).ToArray(), _paragraphBatch?.Fonts,
                tracking: tracking?.ToArray(), justify: request.Justify, featureSpans: hasFeatures ? features!.ToArray() : null,
                languages: languages?.ToArray());
            var runs = new List<PlatformTextParagraphRun>();
            foreach (var run in paragraph.Runs)
            {
                var raw = run.Raster;
                var glyphs = new PlatformTextParagraphGlyph[raw.Glyphs.Length];
                for (var index = 0; index < glyphs.Length; index++)
                {
                    var native = raw.Glyphs[index];
                    var placed = run.Glyphs[(raw.BidiLevel & 1) != 0 ? glyphs.Length - 1 - index : index];
                    glyphs[index] = new(native.Index, sourceMap[native.Cluster], native.Advance, native.OffsetX, -native.OffsetY, placed.X, placed.Y);
                }
                runs.Add(new(run.PaintStyle, resources[run.FontSpan], spans[run.FontSpan].Size, raw.BidiLevel,
                    new(raw.OriginX, raw.OriginY + paragraph.Baseline), glyphs));
            }
            var objects = paragraph.Objects.Select(item => new PlatformTextParagraphObjectPlacement(sourceMap[item.Start],
                new(item.X, item.Y, item.Width, item.Height), item.RightToLeft)).ToArray();
            // DirectWrite fits lines by summing advances. Hit-test rectangles can be
            // a few ULPs narrower and cause an extra wrap at the measured width.
            // Width excludes trailing whitespace, unlike WidthIncludingTrailingWhitespace.
            if (horizontalBounds is null && lines.Count > 0 && metrics.Width > lines[widest].WidthWithoutTrailingWhitespace)
                lines[widest] = lines[widest] with { WidthWithoutTrailingWhitespace = metrics.Width };
            var width = metrics.WidthIncludingTrailingWhitespace;
            if (horizontalBounds is not null && runs.Count != 0)
            {
                using var localHints = _paragraphBatch is null ? new FreeTypeParagraphHintFonts() : null;
                var hints = localHints ?? _paragraphBatch!.Hints;
                var designSizes = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);
                width = PlatformParagraphAdvanceProjection.Apply(CollectionsMarshal.AsSpan(runs), lines, horizontalBounds,
                    caretPositions, objects, rtlInReadingOrder: true, run =>
                    {
                        if (!designSizes.TryGetValue(run.FontPath, out var unitsPerEm))
                        {
                            if (!TryGetFontFace(run.FontPath, out var face))
                                throw new InvalidOperationException("Cannot load the explicit paragraph font for hinted metrics.");
                            GetMethod<GetFontMetricsDelegate>(face, 8)(face, out var fontMetrics);
                            unitsPerEm = fontMetrics.DesignUnitsPerEm;
                            designSizes.Add(run.FontPath, unitsPerEm);
                        }
                        var path = FontVariants.TryGetValue(run.FontPath, out var variant) ? variant.Source : run.FontPath;
                        var faceHints = hints.GetFace(path);
                        var size = run.FontSize;
                        return glyph => faceHints.AdvanceDelta(glyph, (uint)size, size / unitsPerEm);
                    });
            }
            return new(runs.ToArray(), lines.ToArray(), caretPositions, width, metrics.Height, objects)
            {
                BreakPositions = breakPositions
            };
        }
    }

    private static float ParagraphFontSize(float size, bool vector, bool hinted)
        => hinted ? Math.Clamp(MathF.Floor(size), 1, 512)
            : vector ? size : Math.Clamp(MathF.Round(size), 1, 512);

    private static int[] CaptureLineBreaks(nint layout, IReadOnlyList<int> sourceMap)
    {
        var read = (delegate* unmanaged[Stdcall]<nint, ParagraphClusterMetrics*, uint, uint*, int>)ParagraphMethod(layout, 62);
        uint count = 0;
        var status = read(layout, null, 0, &count);
        if (status != unchecked((int)0x8007007A))
            Marshal.ThrowExceptionForHR(status);
        var clusters = new ParagraphClusterMetrics[count];
        fixed (ParagraphClusterMetrics* data = clusters)
            Marshal.ThrowExceptionForHR(read(layout, data, count, &count));
        var positions = new List<int>();
        var prepared = 0;
        var previous = 0;
        foreach (var cluster in clusters)
        {
            prepared += cluster.Length;
            var end = sourceMap[prepared];
            const int canWrapLineAfter = 1;
            if ((cluster.Flags & canWrapLineAfter) != 0 && end > previous)
            {
                positions.Add(end);
                previous = end;
            }
        }
        return positions.ToArray();
    }
}
