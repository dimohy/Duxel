using System.Buffers;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Duxel.Core;

internal static class PlatformParagraphReflow
{
    private static readonly SearchValues<char> ParagraphBreaks = SearchValues.Create(UnicodeParagraphDirection.ParagraphBreaks);
    private const char Joiner = '\u200d';
    private const char WordJoiner = '\u2060';
    private const char LineSeparator = '\u2028';

    private readonly record struct ShapedLine(PlatformTextParagraphLayout Layout, List<int> Styles, int SourceStart,
        int Prefix, int Suffix, bool FoldLast, bool PaintedHyphen, PlatformParagraphJustification? Spacing);
    private readonly record struct PreparedLine(int SourceStart, int SourceLength, int Start, int Prefix,
        int Suffix, bool FoldLast, bool PaintedHyphen, bool AuthoredLineSeparator, int CollapsedSpaceStart);

    internal static bool HasEmergencyWrap(PlatformTextParagraphLayout layout)
    {
        var breaks = layout.BreakPositions.Span;
        var nextBreak = 0;
        foreach (var row in layout.Lines.Span[..^1])
        {
            if (row.NewlineLength != 0 || row.Length == 0)
                continue;
            var end = row.Start + row.Length;
            while (nextBreak < breaks.Length && breaks[nextBreak] < end)
                nextBreak++;
            if (nextBreak == breaks.Length || breaks[nextBreak] != end)
                return true;
        }
        return false;
    }

    internal static PlatformTextParagraphLayout Create(IPlatformTextParagraphBackend backend,
        PlatformTextParagraphRequest input, UiResolvedParagraphIndent indent, bool vector, UiParagraphBreakStrategy strategy,
        Func<string, UiDiscretionaryBreak[]>? hyphenate = null, Func<string, int[]>? findBreaks = null,
        Func<string, string>? resolveBidiIsolates = null, UiParagraphDirectionResolver? resolveDirection = null,
        PlatformTextParagraphLayout? nativeEmergencyLayout = null, bool fitShapedAdvances = false, bool useAddressWordBreaks = false)
    {
        var firstWidth = UiResolvedParagraphIndent.Available(input.Width, indent.First);
        var restWidth = UiResolvedParagraphIndent.Available(input.Width, indent.Rest);
        var mixedScale = float.IsFinite(input.Width) && input.HasMixedHorizontalScale;
        var optimize = float.IsFinite(input.Width) &&
            (fitShapedAdvances || mixedScale || strategy != UiParagraphBreakStrategy.Simple || hyphenate is not null ||
                findBreaks is not null || useAddressWordBreaks);
        if (resolveDirection is null && !optimize && firstWidth == restWidth && nativeEmergencyLayout is null)
        {
            if (firstWidth == input.Width)
                return PlatformParagraphGeometry.Shape(backend, input, vector);
            return PlatformParagraphGeometry.Shape(backend, new(input.Text, input.Styles.Span, input.Objects.Span,
                firstWidth, input.Direction)
                { Justify = input.Justify, SuppressNativeHyphens = input.SuppressNativeHyphens, UseHintedAdvances = input.UseHintedAdvances }, vector);
        }
        if (!input.Objects.IsEmpty)
            throw new InvalidOperationException("Indented text paragraph layout requires literal text without inline objects.");

        var text = input.Text;
        var lines = new List<PlatformTextParagraphLine>();
        var runs = new List<PlatformTextParagraphRun>();
        var carets = new PlatformTextParagraphCaret[text.Length + 1];
        var height = 0f;
        var width = 0f;
        var direction = input.Direction;
        Dictionary<(int Style, char Marker), (char Glyph, float Width)>? hyphenGlyphs = null;
        using var batch = (backend as IPlatformTextParagraphBatchBackend)?.BeginParagraphBatch();
        if (nativeEmergencyLayout is not null && text.AsSpan().IndexOfAny(ParagraphBreaks) < 0)
            return TryAppendEmergencyWraps(0, text.Length, 0, nativeEmergencyLayout) ? Result() : nativeEmergencyLayout;

        for (var start = 0; start <= text.Length;)
        {
            var offset = text.AsSpan(start).IndexOfAny(ParagraphBreaks);
            var end = offset < 0 ? text.Length : start + offset;
            var newline = offset < 0 ? 0 : text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? 2 : 1;
            if (resolveDirection is not null)
                direction = resolveDirection(text.AsSpan(start, end - start), input.Direction == PlatformTextParagraphDirection.RightToLeft)
                    ? PlatformTextParagraphDirection.RightToLeft : PlatformTextParagraphDirection.LeftToRight;
            if (text.AsSpan(start, end - start).Contains(LineSeparator))
            {
                if ((!optimize && firstWidth == restWidth) || !TryAppendAuthoredBreaks(start, end, newline))
                {
                    // Native layout preserves a mandatory line separator without restarting bidi.
                    var native = Shape(start, end, MathF.Min(firstWidth, restWidth), out var styleMap);
                    Append(native, native.Lines.Length, start, newline, styleMap);
                }
            }
            else if (!optimize || !TryAppendOptimized(start, end, newline))
            {
                var first = Shape(start, end, firstWidth, out var styleMap, analyze: nativeEmergencyLayout is not null || fitShapedAdvances);
                if (firstWidth == restWidth || first.Lines.Length == 1)
                {
                    if (nativeEmergencyLayout is null || !TryAppendEmergencyWraps(start, end, newline, first))
                        Append(first, first.Lines.Length, start, newline, styleMap);
                }
                else
                {
                    // Keep native line breaking and justification for the first row; lay out its
                    // remaining source once at the continuation width.
                    var firstStyleMap = styleMap;
                    var restStart = start + first.Lines.Span[1].Start;
                    var firstParagraph = text[start..end];
                    var trailingPrefix = string.Empty;
                    string? trailingText = null;
                    if (PlatformParagraphBidiContext.HasExplicitControls(firstParagraph))
                    {
                        var context = new PlatformParagraphBidiContext(direction == PlatformTextParagraphDirection.RightToLeft);
                        var normalized = firstParagraph.Contains('\u2068') && resolveBidiIsolates is not null
                            ? resolveBidiIsolates(firstParagraph) : firstParagraph;
                        var split = restStart - start;
                        context.Consume(normalized.AsSpan(0, split));
                        trailingPrefix = context.Prefix();
                        trailingText = context.Consume(normalized.AsSpan(split));
                    }
                    var rest = Shape(restStart, end, restWidth, out styleMap, prefix: trailingPrefix, sourceFragment: trailingText);
                    if (firstParagraph.Contains('\u00ad') || !TryAppendIndentedBreaks(start, end, newline, restStart, rest, trailingPrefix.Length))
                    {
                        Append(first, 1, start, 0, firstStyleMap);
                        Append(rest, rest.Lines.Length, restStart, newline, styleMap, prefix: trailingPrefix.Length);
                    }
                }
            }
            if (newline == 0)
                break;
            start = end + newline;
        }
        return Result();

        PlatformTextParagraphLayout Result() =>
            PlatformTextParagraphLayout.FromOwnedArrays(runs.ToArray(), lines.ToArray(), carets, width, height);

        bool TryAppendEmergencyWraps(int start, int end, int newline, PlatformTextParagraphLayout layout)
        {
            if (!HasEmergencyWrap(layout))
                return false;

            // Force the native cuts while keeping the full paragraph available for bidi resolution.
            var rows = layout.Lines.Span;
            var plan = new PlatformParagraphBreak[rows.Length];
            var boundaries = StringInfo.ParseCombiningCharacters(text[start..end]).Append(end - start).ToArray();
            var boundary = 0;
            var splitsGrapheme = false;
            for (var index = 0; index < rows.Length; index++)
            {
                var cut = rows[index].Start + rows[index].Length;
                plan[index] = new(cut, UiHyphenationEdit.None, default);
                while (boundaries[boundary] < cut)
                    boundary++;
                splitsGrapheme |= boundaries[boundary] != cut;
            }
            if (!splitsGrapheme && TryAppendForcedBreaks(start, end, newline, plan))
                return true;

            var fitted = PlatformParagraphBreakPlan.RefitEmergencyLines(boundaries, layout.BreakPositions.Span, firstWidth,
                (from, to) => Shape(start + from, start + to, float.PositiveInfinity, out _)
                    .Lines.Span[0].WidthWithoutTrailingWhitespace);
            return TryAppendForcedBreaks(start, end, newline, fitted);
        }

        PlatformParagraphBreak[]? OptimizeBreaks(int start, int end, float leadingWidth, UiResolvedParagraphIndent leadingIndent)
        {
            if (start == end)
                return null;
            var paragraph = text[start..end];
            var discretionary = hyphenate?.Invoke(paragraph) ?? [];
            var address = useAddressWordBreaks && PlatformParagraphAddressBreaks.MayContainAddress(paragraph);
            if (!mixedScale && strategy == UiParagraphBreakStrategy.Simple && discretionary.Length == 0 && findBreaks is null &&
                !address && !paragraph.Contains('\u00ad'))
                return null;
            var natural = Shape(start, end, float.PositiveInfinity, out _, analyze: true);
            var configured = findBreaks?.Invoke(paragraph);
            ReadOnlySpan<int> native = configured is null ? natural.BreakPositions.Span : configured;
            var adjusted = address ? PlatformParagraphAddressBreaks.Adjust(paragraph, native) : null;
            return PlatformParagraphBreakPlan.Create(paragraph, natural, leadingWidth, restWidth, leadingIndent, strategy,
                discretionary, (position, marker) => ResolveHyphen(start + position, marker).Width,
                adjusted?.Positions ?? configured ?? (mixedScale ? natural.BreakPositions.ToArray() : null),
                candidate => Shape(start + candidate.WordStart, start + candidate.Position, float.PositiveInfinity, out _,
                    hyphen: ResolveHyphen(start + candidate.Position, candidate.Marker).Glyph, edit: candidate.Edit).Width,
                addressBreaks: adjusted?.InsideAddress, fontSize: input.Styles.Span[input.StyleIndexAt(start)].FontSize);
        }

        bool TryAppendAuthoredBreaks(int start, int end, int newline)
        {
            var plan = BuildPlan(optimize, out var optimized);
            if (TryAppendForcedBreaks(start, end, newline, plan, checkFit: optimized))
                return true;
            return optimized && TryAppendForcedBreaks(start, end, newline, BuildPlan(false, out _), checkFit: false);

            PlatformParagraphBreak[] BuildPlan(bool optimizeSections, out bool usedOptimization)
            {
                usedOptimization = false;
                var cuts = new List<PlatformParagraphBreak>();
                var partStart = start;
                while (true)
                {
                    var separator = text.AsSpan(partStart, end - partStart).IndexOf(LineSeparator);
                    var partEnd = separator < 0 ? end : partStart + separator;
                    var leadingWidth = cuts.Count == 0 ? firstWidth : restWidth;
                    var leadingIndent = cuts.Count == 0 ? indent : new UiResolvedParagraphIndent(indent.Rest, indent.Rest);
                    var local = optimizeSections ? OptimizeBreaks(partStart, partEnd, leadingWidth, leadingIndent) : null;
                    if (local is not null)
                    {
                        foreach (var cut in local)
                            cuts.Add(cut with { End = partStart - start + cut.End });
                        usedOptimization = true;
                    }
                    else
                    {
                        var native = Shape(partStart, partEnd, leadingWidth, out _);
                        if (leadingWidth == restWidth || native.Lines.Length == 1)
                            AddNativeCuts(native, partStart);
                        else
                        {
                            var next = partStart + native.Lines.Span[1].Start;
                            cuts.Add(new(next - start, UiHyphenationEdit.None, default));
                            AddNativeCuts(Shape(next, partEnd, restWidth, out _), next);
                        }
                    }
                    if (separator < 0)
                        return cuts.ToArray();
                    cuts[^1] = cuts[^1] with { AuthoredLineSeparator = true };
                    partStart = partEnd + 1;
                }

                void AddNativeCuts(PlatformTextParagraphLayout layout, int sourceStart)
                {
                    foreach (var line in layout.Lines.Span)
                        cuts.Add(new(sourceStart - start + line.Start + line.Length + line.NewlineLength, UiHyphenationEdit.None, default));
                }
            }
        }

        bool TryAppendOptimized(int start, int end, int newline)
        {
            var addressGreedy = useAddressWordBreaks && strategy == UiParagraphBreakStrategy.Simple && firstWidth == restWidth &&
                !input.Justify && hyphenate is null && PlatformParagraphAddressBreaks.MayContainAddress(text[start..end]);
            if ((fitShapedAdvances || addressGreedy) && start != end)
            {
                var natural = Shape(start, end, float.PositiveInfinity, out var styleMap, analyze: true);
                if (natural.Lines.Span[0].WidthWithoutTrailingWhitespace <= firstWidth + .01f)
                {
                    Append(natural, 1, start, newline, styleMap);
                    return true;
                }
                var source = text[start..end];
                var boundaries = StringInfo.ParseCombiningCharacters(source).Append(end - start).ToArray();
                var configured = addressGreedy ? findBreaks?.Invoke(source) : null;
                ReadOnlySpan<int> native = configured is null ? natural.BreakPositions.Span : configured;
                var adjusted = addressGreedy ? PlatformParagraphAddressBreaks.Adjust(source, native) : null;
                var fitted = PlatformParagraphBreakPlan.RefitEmergencyLines(boundaries,
                    adjusted is { } policy ? policy.Positions : native, firstWidth,
                    (from, to) => Shape(start + from, start + to, float.PositiveInfinity, out _)
                        .Lines.Span[0].WidthWithoutTrailingWhitespace, adjusted?.InsideAddress);
                return TryAppendForcedBreaks(start, end, newline, fitted, collapseWrappedSpaces: addressGreedy);
            }
            var plan = OptimizeBreaks(start, end, firstWidth, indent);
            if (plan is null)
                return false;
            if (plan.Length > 1 && TryAppendForcedBreaks(start, end, newline, plan))
                return true;
            var paragraph = text[start..end];
            var bidi = plan.Length > 1 && PlatformParagraphBidiContext.HasExplicitControls(paragraph)
                ? new PlatformParagraphBidiContext(direction == PlatformTextParagraphDirection.RightToLeft) : null;
            var shapingText = bidi is not null && paragraph.Contains('\u2068') && resolveBidiIsolates is not null
                ? resolveBidiIsolates(paragraph) : paragraph;
            var shaped = new ShapedLine[plan.Length];
            var cursor = start;
            var prefixMarker = '\0';
            for (var row = 0; row < plan.Length; row++)
            {
                var available = row == 0 ? firstWidth : restWidth;
                var next = start + plan[row].End;
                var edit = plan[row].Edit;
                var marker = edit is UiHyphenationEdit.None or UiHyphenationEdit.InsertStart
                    ? '\0' : ResolveHyphen(next, plan[row].Marker).Glyph;
                var prefix = bidi?.Prefix() ?? string.Empty;
                if (prefixMarker != '\0')
                    prefix += prefixMarker;
                var addedPrefix = prefix.Length;
                var fragment = bidi?.Consume(shapingText.AsSpan(cursor - start, next - cursor));
                var foldLast = edit == UiHyphenationEdit.JoinAcross && marker != '\0';
                var addedSuffix = marker != '\0' && (edit == UiHyphenationEdit.InsertEnd || foldLast) ? 1 : 0;
                var line = Shape(cursor, next, available, out var styles, hyphen: marker, edit: edit, prefix: prefix,
                    sourceFragment: fragment);
                // The selected line must still fit when reshaped at its actual boundaries.
                if (line.Lines.Length != 1 || line.Lines.Span[0].Length != next - cursor + addedPrefix + addedSuffix)
                    return false;
                PlatformParagraphJustification? spacing = null;
                if (input.Justify)
                {
                    var payload = prefix + (fragment ?? text[cursor..next]);
                    if (marker != '\0')
                        payload = ApplyLineEndEdit(payload, marker, edit);
                    spacing = PlatformParagraphJustification.Create(payload, line.Lines.Span[0], available,
                        expand: row + 1 < plan.Length, rightToLeft: direction == PlatformTextParagraphDirection.RightToLeft);
                }
                shaped[row] = new(line, styles, cursor, addedPrefix, addedSuffix, foldLast,
                    marker != '\0' || prefixMarker != '\0' && prefixMarker != Joiner, spacing);
                prefixMarker = NextLineMarker(plan[row], next, foldLast);
                cursor = next;
            }
            for (var row = 0; row < shaped.Length; row++)
            {
                var line = shaped[row];
                Append(line.Layout, 1, line.SourceStart, row == shaped.Length - 1 ? newline : 0, line.Styles,
                    line.Prefix, line.Suffix, line.FoldLast, line.PaintedHyphen, line.Spacing);
            }
            return true;
        }

        bool TryAppendIndentedBreaks(int start, int end, int newline, int restStart, PlatformTextParagraphLayout rest, int prefix)
        {
            var plan = new PlatformParagraphBreak[rest.Lines.Length + 1];
            var split = restStart - start;
            plan[0] = new(split, UiHyphenationEdit.None, default);
            for (var index = 0; index < rest.Lines.Length; index++)
            {
                var line = rest.Lines.Span[index];
                plan[index + 1] = new(split + line.Start + line.Length + line.NewlineLength - prefix, UiHyphenationEdit.None, default);
            }
            return TryAppendForcedBreaks(start, end, newline, plan);
        }

        char NextLineMarker(PlatformParagraphBreak cut, int next, bool foldLast) => cut.Edit switch
        {
            UiHyphenationEdit.JoinAcross when foldLast => Joiner,
            UiHyphenationEdit.InsertStart => ResolveHyphen(next + 1, cut.Marker).Glyph,
            _ => '\0'
        };

        bool TryAppendForcedBreaks(int start, int end, int newline, PlatformParagraphBreak[] plan,
            bool checkFit = true, bool[]? collapsedEndingSpaces = null, bool collapseWrappedSpaces = false)
        {
            // A line separator forces the planned wrap while letting the native shaper resolve bidi for the complete paragraph.
            // This preserves weak types, paired brackets and neutral runs whose context crosses a soft wrap.
            var prepared = new StringBuilder(end - start + plan.Length - 1);
            var rowStarts = new int[plan.Length];
            var preparedRows = new PreparedLine[plan.Length];
            var styles = new List<PlatformTextParagraphStyle>();
            var styleMap = new List<int>();
            var sourceStart = 0;
            var leading = '\0';
            for (var index = 0; index < plan.Length; index++)
            {
                var rowStart = prepared.Length;
                rowStarts[index] = rowStart;
                var cut = plan[index];
                var length = cut.End - sourceStart;
                var trailing = cut.Edit is UiHyphenationEdit.None or UiHyphenationEdit.InsertStart
                    ? '\0' : ResolveHyphen(start + cut.End, cut.Marker).Glyph;
                var prefix = leading == '\0' ? 0 : 1;
                if (prefix != 0)
                    prepared.Append(leading);
                var original = text.AsSpan(start + sourceStart, length);
                if (trailing == '\0')
                    prepared.Append(original);
                else
                    prepared.Append(ApplyLineEndEdit(original, trailing, cut.Edit));
                var suffix = prepared.Length - rowStart - length - prefix;
                var foldLast = trailing != '\0' && cut.Edit == UiHyphenationEdit.JoinAcross;
                var separator = index + 1 < plan.Length ? 1 : 0;
                var authored = cut.AuthoredLineSeparator ? 1 : 0;
                var collapsed = length;
                if (separator != 0)
                {
                    var collapse = fitShapedAdvances || collapseWrappedSpaces;
                    if (collapse && !cut.AuthoredLineSeparator || collapsedEndingSpaces?[index] == true)
                    {
                        for (var offset = prepared.Length - 1; offset >= rowStart &&
                            PlatformParagraphJustification.IsLineEndSpace(prepared[offset]); offset--)
                        {
                            prepared[offset] = WordJoiner;
                            if (collapse)
                                collapsed = offset - rowStart;
                        }
                    }
                    prepared.Append(LineSeparator);
                }
                preparedRows[index] = new(sourceStart, length, rowStart, prefix, suffix, foldLast,
                    trailing != '\0' || leading != '\0' && leading != Joiner, cut.AuthoredLineSeparator, collapsed);
                AddPreparedStyles(start + sourceStart, start + cut.End + authored, rowStart, prefix, suffix + separator - authored);
                sourceStart = cut.End + authored;
                leading = NextLineMarker(cut, start + cut.End, foldLast);
            }
            var preparedText = prepared.ToString();
            var layout = PlatformParagraphGeometry.Shape(backend,
                new(preparedText, CollectionsMarshal.AsSpan(styles), direction: direction)
                { SuppressNativeHyphens = input.SuppressNativeHyphens, UseHintedAdvances = input.UseHintedAdvances }, vector);
            var rows = layout.Lines.Span;
            if (rows.Length != plan.Length)
                return false;
            bool[]? retrySpaces = null;
            for (var index = 0; index < rows.Length; index++)
            {
                var fragment = preparedRows[index];
                var length = fragment.SourceLength + fragment.Prefix + fragment.Suffix;
                var separator = index + 1 < rows.Length ? 1 : 0;
                var row = rows[index];
                var available = index == 0 ? firstWidth : restWidth;
                if (row.Start != rowStarts[index] || row.Length < length || row.Length + row.NewlineLength != length + separator)
                    return false;
                if (!checkFit || plan[index].AllowOverflow || row.WidthWithoutTrailingWhitespace <= available + .01f)
                    continue;
                // Some shapers keep ending spaces inside a reordered run before a forced separator.
                // Retry just those rows as zero-width controls, retaining their UTF-16 positions.
                if (collapsedEndingSpaces is not null || separator == 0 || length == 0 ||
                    !PlatformParagraphJustification.IsLineEndSpace(preparedText[fragment.Start + length - 1]))
                    return false;
                (retrySpaces ??= new bool[rows.Length])[index] = true;
            }
            if (retrySpaces is not null)
                return TryAppendForcedBreaks(start, end, newline, plan, checkFit, retrySpaces, collapseWrappedSpaces);

            var firstOutput = lines.Count;
            var spacingByRow = input.Justify ? new PlatformParagraphJustification?[rows.Length] : null;
            for (var index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                var fragment = preparedRows[index];
                var sourceLength = fragment.SourceLength;
                var geometry = row.Geometry;
                PlatformParagraphJustification? spacing = null;
                if (spacingByRow is not null)
                {
                    var visibleText = preparedText.AsSpan(fragment.Start, sourceLength + fragment.Prefix + fragment.Suffix);
                    spacing = PlatformParagraphJustification.Create(visibleText, row, index == 0 ? firstWidth : restWidth,
                        expand: index + 1 < rows.Length && !fragment.AuthoredLineSeparator,
                        rightToLeft: direction == PlatformTextParagraphDirection.RightToLeft);
                    spacingByRow[index] = spacing;
                    if (spacing is not null)
                        geometry = geometry.ProjectWordSpacing(spacing);
                }
                if (row.Length != sourceLength)
                    geometry = geometry.ProjectEditedSource(fragment.Prefix, sourceLength, fragment.FoldLast);
                if (fragment.CollapsedSpaceStart < sourceLength)
                    geometry = geometry.WithCollapsedTrailingSpaces(fragment.CollapsedSpaceStart, direction == PlatformTextParagraphDirection.RightToLeft);
                var outputStart = start + fragment.SourceStart;
                lines.Add(row with
                {
                    Start = outputStart,
                    Length = sourceLength,
                    NewlineLength = fragment.AuthoredLineSeparator ? 1 : index + 1 == rows.Length ? newline : 0,
                    Top = height,
                    Geometry = geometry,
                    WidthWithoutTrailingWhitespace = spacing?.FormattedWidth ?? row.WidthWithoutTrailingWhitespace,
                    HasDiscretionaryHyphen = fragment.PaintedHyphen,
                    ResolvedRightToLeft = resolveDirection is null ? null : direction == PlatformTextParagraphDirection.RightToLeft
                });
                var delta = height - row.Top;
                for (var offset = 0; offset <= sourceLength; offset++)
                {
                    var position = row.Start + fragment.Prefix + offset + (offset == sourceLength && fragment.FoldLast ? 1 : 0);
                    var caret = layout.Carets.Span[position];
                    var x = offset >= fragment.CollapsedSpaceStart && fragment.CollapsedSpaceStart < sourceLength
                        ? geometry.CaretX(offset) : spacing?.ProjectX(caret.X) ?? caret.X;
                    carets[outputStart + offset] = new(x, caret.Y + delta);
                }
                height += row.Height;
                width = MathF.Max(width, geometry.Advance);
            }
            for (var offset = 1; offset <= newline; offset++)
                carets[end + offset] = carets[end];
            foreach (var run in layout.Runs.Span)
            {
                if (run.Glyphs.IsEmpty)
                    continue;
                var index = Array.BinarySearch(rowStarts, run.Glyphs.Span[0].SourcePosition);
                if (index < 0)
                    index = ~index - 1;
                var fragment = preparedRows[index];
                var vertical = lines[firstOutput + index].Top - rows[index].Top;
                runs.Add(run.Reposition(styleMap[run.StyleIndex], start + fragment.SourceStart, vertical,
                    fragment.SourceLength, fragment.Start + fragment.Prefix, spacingByRow?[index]));
            }
            return true;

            void AddPreparedStyles(int from, int to, int preparedStart, int prefix, int suffix)
            {
                var local = SliceStyles(from, to, out var indices);
                for (var index = 0; index < local.Count; index++)
                {
                    var style = local[index];
                    var offset = index == 0 ? 0 : prefix;
                    var length = style.Length + (index == 0 ? prefix : 0) + (index + 1 == local.Count ? suffix : 0);
                    var styleIndex = indices[index];
                    if (styleMap.Count != 0 && styleMap[^1] == styleIndex)
                        styles[^1] = styles[^1] with { Length = styles[^1].Length + length };
                    else
                    {
                        styles.Add(style with { Start = preparedStart + style.Start + offset, Length = length });
                        styleMap.Add(styleIndex);
                    }
                }
            }
        }

        (char Glyph, float Width) ResolveHyphen(int position, char marker)
        {
            var styleIndex = input.StyleIndexAt(position - 1);
            var key = (styleIndex, marker);
            hyphenGlyphs ??= new();
            if (!hyphenGlyphs.TryGetValue(key, out var measured))
            {
                var style = input.Styles.Span[styleIndex] with { Start = 0, Length = 1 };
                var glyph = '-';
                if (backend is IPlatformTextGlyphCoverageBackend coverage)
                {
                    // The language's typographic hyphen and its ASCII fallback share the same source mapping.
                    if (coverage.ContainsGlyph(style.FontPath, style.SecondaryFontPath, style.FontSize, new(marker)))
                        glyph = marker;
                    else if (marker != '\u2010' && coverage.ContainsGlyph(style.FontPath, style.SecondaryFontPath, style.FontSize, new('\u2010')))
                        glyph = '\u2010';
                    else if (!coverage.ContainsGlyph(style.FontPath, style.SecondaryFontPath, style.FontSize, new('-')))
                        glyph = default;
                }
                measured = glyph == default ? default
                    : (glyph, PlatformParagraphGeometry.Shape(backend, new(glyph.ToString(), [style], direction: input.Direction), vector).Width);
                hyphenGlyphs.Add(key, measured);
            }
            return measured;
        }

        List<PlatformTextParagraphStyle> SliceStyles(int start, int end, out List<int> styleMap)
        {
            var styles = input.Styles.Span;
            var local = new List<PlatformTextParagraphStyle>();
            styleMap = new();
            var firstStyle = input.StyleIndexAt(start);
            for (var index = firstStyle; index < styles.Length && styles[index].Start < end; index++)
            {
                var style = styles[index];
                var from = Math.Max(start, style.Start);
                var to = Math.Min(end, style.Start + style.Length);
                if (to <= from)
                    continue;
                local.Add(style with { Start = from - start, Length = to - from });
                styleMap.Add(index);
            }
            if (local.Count == 0)
            {
                local.Add(styles[firstStyle] with { Start = 0, Length = 0 });
                styleMap.Add(firstStyle);
            }
            return local;
        }

        PlatformTextParagraphLayout Shape(int start, int end, float available, out List<int> styleMap,
            bool analyze = false, char hyphen = default,
            UiHyphenationEdit edit = UiHyphenationEdit.None, string prefix = "", string? sourceFragment = null)
        {
            var local = SliceStyles(start, end, out styleMap);
            var content = sourceFragment ?? text[start..end];
            if (prefix.Length != 0)
            {
                local[0] = local[0] with { Length = local[0].Length + prefix.Length };
                for (var index = 1; index < local.Count; index++)
                    local[index] = local[index] with { Start = local[index].Start + prefix.Length };
                content = prefix + content;
            }
            if (hyphen != default)
            {
                if (edit != UiHyphenationEdit.ReplaceEnd)
                {
                    var stop = local[^1];
                    local[^1] = stop with { Length = stop.Length + 1 };
                }
                content = ApplyLineEndEdit(content, hyphen, edit);
            }
            return PlatformParagraphGeometry.Shape(backend, new(content, CollectionsMarshal.AsSpan(local),
                available, direction)
                { Justify = input.Justify, AnalyzeLineBreaks = analyze,
                    SuppressNativeHyphens = input.SuppressNativeHyphens, UseHintedAdvances = input.UseHintedAdvances }, vector);
        }

        void Append(PlatformTextParagraphLayout layout, int count, int sourceStart, int newline, List<int> styleMap,
            int prefix = 0, int suffix = 0, bool foldLast = false, bool paintedHyphen = false,
            PlatformParagraphJustification? spacing = null)
        {
            var rows = layout.Lines.Span[..count];
            var firstOutputRow = lines.Count;
            for (var index = 0; index < rows.Length; index++)
            {
                var row = rows[index];
                var rowPrefix = index == 0 ? prefix : 0;
                var lastRow = index == rows.Length - 1;
                var rowSuffix = lastRow ? suffix : 0;
                var sourceLength = row.Length - rowPrefix - rowSuffix;
                var geometry = spacing is null ? row.Geometry : row.Geometry.ProjectWordSpacing(spacing);
                if (rowPrefix + rowSuffix > 0)
                    geometry = geometry.ProjectEditedSource(rowPrefix, sourceLength, lastRow && foldLast);
                lines.Add(row with
                {
                    Start = sourceStart + Math.Max(0, row.Start - prefix),
                    Top = height,
                    Length = sourceLength,
                    NewlineLength = row.NewlineLength + (lastRow ? newline : 0),
                    Geometry = geometry,
                    WidthWithoutTrailingWhitespace = spacing?.FormattedWidth ?? row.WidthWithoutTrailingWhitespace,
                    HasDiscretionaryHyphen = lastRow && paintedHyphen,
                    ResolvedRightToLeft = resolveDirection is null ? null : direction == PlatformTextParagraphDirection.RightToLeft
                });
                width = MathF.Max(width, geometry.Advance);
                height += row.Height;
            }
            var last = rows[^1];
            var localEnd = last.Start + last.Length + last.NewlineLength;
            var retainedEnd = localEnd - prefix - suffix;
            var rowIndex = 0;
            for (var index = 0; index <= retainedEnd; index++)
            {
                var nativeIndex = index + prefix + (foldLast && index == retainedEnd ? 1 : 0);
                while (rowIndex + 1 < rows.Length && nativeIndex >= rows[rowIndex + 1].Start)
                    rowIndex++;
                var caret = layout.Carets.Span[nativeIndex];
                carets[sourceStart + index] = new(spacing?.ProjectX(caret.X) ?? caret.X,
                    caret.Y + lines[firstOutputRow + rowIndex].Top - rows[rowIndex].Top);
            }
            for (var index = 1; index <= newline; index++)
                carets[sourceStart + retainedEnd + index] = carets[sourceStart + retainedEnd];

            foreach (var run in layout.Runs.Span)
            {
                if (run.Glyphs.IsEmpty || run.Glyphs.Span[0].SourcePosition >= localEnd)
                    continue;
                var position = run.Glyphs.Span[0].SourcePosition;
                var low = 0;
                var high = rows.Length;
                while (low + 1 < high)
                {
                    var middle = low + (high - low) / 2;
                    if (rows[middle].Start <= position)
                        low = middle;
                    else
                        high = middle;
                }
                runs.Add(run.Reposition(styleMap[run.StyleIndex], sourceStart, lines[firstOutputRow + low].Top - rows[low].Top,
                    prefix + suffix > 0 ? retainedEnd : int.MaxValue, prefix, spacing));
            }
        }
    }

    private static string ApplyLineEndEdit(ReadOnlySpan<char> content, char marker, UiHyphenationEdit edit) => edit switch
    {
        UiHyphenationEdit.ReplaceEnd => string.Concat(content[..^1], [marker]),
        UiHyphenationEdit.JoinAcross => string.Concat(content[..^1], [Joiner, marker]),
        _ => string.Concat(content, [marker])
    };
}
