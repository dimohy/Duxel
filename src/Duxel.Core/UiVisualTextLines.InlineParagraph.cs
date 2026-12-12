namespace Duxel.Core;

internal sealed partial class UiVisualTextLines
{
    private readonly record struct EllipsisLine(int Line, UiVisualTextLines Layout, UiSourceTextRange Prefix,
        UiSourceTextRange Suffix, int SourceEnd);
    private EllipsisLine? _ellipsisLine;
    internal bool HiddenInlineLines { get; private set; }
    internal bool EllipsizedInlineLine => _ellipsisLine is not null;

    internal UiParagraphLineLayout ParagraphLayoutRow(int line, float x, float fallbackBaseline)
    {
        var row = _lines[line];
        var bounds = new UiRect(x, row.Y, row.Width, row.Height);
        var baseline = ParagraphLayoutBaseline(line, fallbackBaseline);
        var direction = InlineLineRightToLeft(line);
        if (_ellipsisLine is { } ellipsis && ellipsis.Line == line)
            return new(row.Start, ellipsis.SourceEnd, bounds, baseline, direction, true, ellipsis.Prefix.End,
                ellipsis.Suffix.Length == 0 ? null : ellipsis.Suffix.Start);
        if (_inlineParagraphRows.Count > 0 && StyledParagraphRows.TryGetValue(line, out var fragment))
        {
            var local = fragment.Layout.ParagraphLayoutRow(fragment.Line, 0, fallbackBaseline);
            return new(row.Start, fragment.SourceStart + local.End, bounds, baseline, direction, false,
                fragment.SourceStart + local.VisiblePrefixEnd, null);
        }
        if (_nativeParagraph is { } native)
        {
            var nativeRows = native.Lines.Span;
            var nativeRow = nativeRows[line];
            var softWrap = line + 1 < nativeRows.Length && nativeRows[line + 1].Start == nativeRow.Start + nativeRow.Length;
            var fullWidth = nativeRow.Advance * _nativeParagraphScale;
            if (!softWrap && fullWidth > row.Width)
            {
                // Keep the drawing alignment of the visible text and include the terminal whitespace in the reported box.
                bounds = bounds with { X = direction ? x - fullWidth + row.Width : x, Width = fullWidth };
            }
        }
        var end = row.End;
        if (end < Text.Length && (row.Text.Length == 0 || !UnicodeParagraphDirection.LineBreaks.Contains(row.Text[^1])))
        {
            if (Text[end] == '\r')
            {
                end++;
                if (end < Text.Length && Text[end] == '\n')
                    end++;
            }
            else if (UnicodeParagraphDirection.LineBreaks.Contains(Text[end]))
                end++;
        }
        return new(row.Start, end, bounds, baseline, direction, false,
            row.End - (row.Text.Length - row.Text.AsSpan().TrimEnd().Length), null);
    }

    private float ParagraphLayoutBaseline(int line, float fallback)
    {
        if (StyledParagraphRows.TryGetValue(line, out var fragment))
            return StyledParagraphOffsetY(line, fragment) + fragment.Layout.ParagraphLayoutBaseline(fragment.Line, fallback);
        return NativeParagraph is null ? _lines[line].Y + fallback : NativeLineBaseline(line);
    }

    private void ApplyInlineParagraphOptions(UiImmediateContext ui, UiInlineTextSource source,
        UiInlineParagraphOptions options, float width, float height, bool wrap)
    {
        HiddenInlineLines = false;
        if (Count == 0)
        {
            Height = options.MinLines * _lineHeight;
            return;
        }
        // Compose's no-wrap ellipsis paths allocate one line.
        var visible = Math.Min(Count, !wrap && options.Ellipsis ? 1 : options.MaxLines);
        var ellipsize = options.Overflow == UiInlineTextOverflow.Ellipsis || options.Ellipsis && visible == 1;
        if (visible < Count)
            PlaceInlineLineHeights(visible);
        var last = _lines[visible - 1];
        if (ellipsize && last.Y + last.Height > height)
        {
            if (HasInlineLineHeight)
            {
                visible = Math.Min(visible, LineAtY(height) + 1);
                while (visible > 1 && InlineEndHeight(visible) > height)
                    visible--;
                PlaceInlineLineHeights(visible);
            }
            else
                visible = Math.Min(visible, Math.Max(1, LineAtY(height)));
            last = _lines[visible - 1];
        }
        HiddenInlineLines = visible < Count;
        if (HiddenInlineLines)
        {
            _lines.RemoveRange(visible, Count - visible);
            _geometry.RemoveRange(visible, _geometry.Count - visible);
            WholeParagraphMask = null;
        }
        var available = UiResolvedParagraphIndent.Available(width, InlineIndent(visible - 1));
        if (ellipsize && (HiddenInlineLines || last.Width > available))
        {
            var ellipsisWidth = _inlineParagraphRows.Count > 0 && options.Overflow == UiInlineTextOverflow.Ellipsis
                ? width : available;
            FitInlineEllipsis(ui, source, last, ellipsisWidth, visible - 1, options.Overflow);
            last = _lines[visible - 1];
        }
        Width = 0;
        for (var line = 0; line < Count; line++)
            Width = MathF.Max(Width, _lines[line].Width + InlineIndent(line));
        Height = last.Y + last.Height + Math.Max(0, options.MinLines - visible) * _lineHeight;
    }

    private void FitInlineEllipsis(UiImmediateContext ui, UiInlineTextSource source, UiVisualTextLine row, float width,
        int line, UiInlineTextOverflow overflow)
    {
        var sourceEnd = source.Source.Length;
        float? baseline = null;
        UiTextMotion? textMotion = null;
        if (_inlineParagraphRows.Count > 0 && StyledParagraphRows.TryGetValue(line, out var fragment))
        {
            sourceEnd = fragment.SourceStart + fragment.Layout.Text.Length;
            baseline = ParagraphLayoutBaseline(line, ui.ControlTypographyBaseline);
            textMotion = fragment.Layout.RangedTextMotion;
        }
        if (width <= 0)
        {
            ReplaceWithEmptyRow();
            return;
        }
        var first = Array.BinarySearch(_boundaries, row.Start);
        var end = row.Start + source.Source.AsSpan(row.Start, row.End - row.Start).TrimEnd().Length;
        var last = Array.BinarySearch(_boundaries, end);
        if (last < 0)
            last = ~last - 1;
        var fitted = new UiVisualTextLines();
        var total = last - first;
        var markerWidth = Prepare(0, 0).Width;
        if (markerWidth > width)
        {
            ReplaceWithEmptyRow();
            return;
        }

        if (overflow == UiInlineTextOverflow.Ellipsis && row.End < sourceEnd)
        {
            // The final line can use characters after its ordinary word break, up to the next authored break.
            var remaining = source.Source.AsSpan(row.Start, sourceEnd - row.Start);
            var hardBreak = remaining.IndexOfAny(UnicodeParagraphDirection.LineBreaks);
            var limit = row.Start + (hardBreak >= 0 ? hardBreak : remaining.Length);
            var lastBoundary = Array.BinarySearch(_boundaries, limit);
            var maximum = (lastBoundary >= 0 ? lastBoundary : ~lastBoundary - 1) - first;
            if (maximum > total)
            {
                total = Math.Max(total, 1);
                // Bound the binary search by what can fit in this row, even for very long annotations.
                while (total < maximum && Prepare(total, 0).Width <= width)
                    total += Math.Min(total, maximum - total);
            }
        }

        var suffixCount = overflow switch
        {
            UiInlineTextOverflow.StartEllipsis => Fit(total, width, fitPrefix: false),
            UiInlineTextOverflow.MiddleEllipsis => Fit(total, (width + markerWidth) / 2, fitPrefix: false),
            _ => 0
        };
        var prefixCount = overflow == UiInlineTextOverflow.StartEllipsis ? 0
            : Fit(total - suffixCount, width, fitPrefix: true, fixedSuffix: suffixCount);
        var prefix = Prefix(prefixCount);
        var suffix = Suffix(suffixCount);
        Prepare(prefixCount, suffixCount);
        _paragraphSlices.Add(fitted);
        StyledParagraphRows[line] = new(row.Start, row.Start, fitted, 0, baseline);
        _ellipsisLine = new(line, fitted, prefix, suffix, sourceEnd);
        _lines[line] = row with { End = suffix.Length > 0 ? suffix.End : prefix.End, Text = fitted.Text, Width = fitted.Width };
        _geometry[line] = fitted._geometry[0] is { } geometry ? geometry with { DisplayStart = row.Start } : null;
        WholeParagraphMask = null;

        UiSourceTextRange Prefix(int count) => new(row.Start, _boundaries[first + count] - row.Start);
        UiSourceTextRange Suffix(int count) => new(_boundaries[last - count], _boundaries[last] - _boundaries[last - count]);

        int Fit(int max, float budget, bool fitPrefix, int fixedSuffix = 0)
        {
            var low = 0;
            var high = max;
            while (low < high)
            {
                var count = low + (high - low + 1) / 2;
                var candidate = fitPrefix ? Prepare(count, fixedSuffix) : Prepare(0, count);
                if (candidate.Width <= budget)
                    low = count;
                else
                    high = count - 1;
            }
            return low;
        }

        UiVisualTextLines Prepare(int headCount, int tailCount)
        {
            var head = Prefix(headCount);
            var tail = Suffix(tailCount);
            var markerStyle = head.Length > 0 ? source.Projection.StyleAt(head.End - 1)
                : tail.Length > 0 ? source.Projection.StyleAt(tail.Start) : source.BaseStyle;
            var slice = new UiStyledTextSliceSource(source, head, tail, markerStyle, InlineLineRightToLeft(line), textMotion);
            fitted.Prepare(ui, slice.Source, width, float.PositiveInfinity, _lineHeight, 0, wrap: false, styled: slice);
            return fitted;
        }

        void ReplaceWithEmptyRow()
        {
            var slice = new UiStyledTextSliceSource(source, new(row.Start, 0), textMotion: textMotion);
            var empty = new UiVisualTextLines();
            empty.Prepare(ui, string.Empty, width, float.PositiveInfinity, _lineHeight, 0, wrap: false, styled: slice);
            _paragraphSlices.Add(empty);
            StyledParagraphRows[line] = new(row.Start, row.Start, empty, 0, baseline);
            _ellipsisLine = new(line, empty, new(row.Start, 0), default, sourceEnd);
            _lines[line] = row with { End = row.Start, Text = string.Empty, Width = 0 };
            _geometry[line] = null;
            WholeParagraphMask = null;
        }
    }

    private static PlatformTextSelectionFragment[] EllipsisFragments(EllipsisLine ellipsis, int start, int end)
    {
        var first = Fragments(ellipsis.Prefix, 0);
        var second = Fragments(ellipsis.Suffix, ellipsis.Prefix.Length + 1);
        return first.Length == 0 ? second : second.Length == 0 ? first : [.. first, .. second];

        PlatformTextSelectionFragment[] Fragments(UiSourceTextRange source, int offset)
        {
            var left = Math.Max(start, source.Start);
            var right = Math.Min(end, source.End);
            return right > left ? ellipsis.Layout.SelectionFragments(left - source.Start + offset, right - source.Start + offset, 0) : [];
        }
    }
}
