namespace Duxel.Core;

internal sealed partial class UiVisualTextLines
{
    internal float EditorLineBaseline(int line, float baseline) =>
        _styledSource is UiDisplayStyledTextSource { Paragraphs.Length: > 0 } or UiDisplayStyledTextSource { Paragraph: not null }
            ? ParagraphLayoutBaseline(line, baseline) : _lines[line].Y + baseline;

    internal bool EditorLineHasDiscretionaryHyphen(int line) =>
        StyledParagraphRows.TryGetValue(line, out var fragment)
            ? fragment.Layout.EditorLineHasDiscretionaryHyphen(fragment.Line)
            : _nativeParagraph?.Lines.Span[line].HasDiscretionaryHyphen == true;

    internal bool? EditorLineRightToLeft(int line) =>
        StyledParagraphRows.TryGetValue(line, out var fragment)
            ? fragment.Layout.EditorLineRightToLeft(fragment.Line)
            : _nativeParagraph is { } paragraph ? EditorLineRightToLeft(paragraph.Lines.Span[line]) : null;

    private bool? EditorLineRightToLeft(PlatformTextParagraphLine line) =>
        (_styledSource as UiDisplayStyledTextSource)?.Paragraph is { } style
            ? line.ResolvedRightToLeft ?? (style.TextDirection == UiTextParagraphDirection.Unspecified
                ? style.RightToLeft : _inlineIndentRightToLeft)
            : null;

    private void BuildEditorParagraphRows(UiImmediateContext ui, UiDisplayStyledTextSource source, float width, bool wrap)
    {
        _lines.Clear();
        ClearStyledTables();
        EffectiveWidth = width;
        Width = 0;
        Height = 0;
        foreach (var region in source.Paragraphs)
        {
            var slice = source.Slice(region.Start, region.End, region.Style);
            var layout = new UiVisualTextLines();
            layout.Prepare(ui, slice.Source, width, float.PositiveInfinity, _lineHeight, 0, wrap, styled: slice);
            _paragraphSlices.Add(layout);
            for (var index = 0; index < layout.Count; index++)
            {
                var row = layout[index];
                var display = region.Start + row.Start;
                var start = DisplayProjection?.Source(display) ?? display;
                var endDisplay = region.Start + row.End;
                var end = DisplayProjection?.Source(endDisplay) ?? endDisplay;
                StyledParagraphRows.Add(_lines.Count, new(start, region.Start, layout, index));
                _lines.Add(row with { Start = start, End = Math.Max(start, end), DisplayStart = display, Y = Height });
                Height += row.Height;
                Width = Math.Max(Width, row.Width + layout.InlineIndent(index));
            }
        }
        HasUnwrappedOverflow = Width > width + .5f;
    }

    private void PlaceEditorParagraph(UiTextParagraphStyle format, string displayedText, float availableWidth, float scale, float fontScale)
    {
        var rows = _nativeParagraph!.Lines.Span;
        var y = 0f;
        var first = rows[0];
        Width = 0;
        for (var index = 0; index < _lines.Count; index++)
        {
            var row = _lines[index];
            var native = rows[index];
            var indent = InlineIndent(index);
            var rtl = native.ResolvedRightToLeft ?? _inlineIndentRightToLeft;
            var left = rtl ? 0 : indent;
            var align = format.PhysicalAlignment(rtl);
            var extent = float.IsFinite(availableWidth) ? UiResolvedParagraphIndent.Available(availableWidth, indent) : row.Width;
            var width = row.Width;
            float? formattedOrigin = null;
            var softWrap = index + 1 < rows.Length && rows[index + 1].Start == native.Start + native.Length;
            if (rtl && native.Advance > native.WidthWithoutTrailingWhitespace && !native.Geometry.UsesProjectedPointer)
            {
                var text = displayedText.AsSpan(native.Start, native.Length);
                var visibleEnd = text.TrimEnd().Length;
                if (visibleEnd < text.Length)
                {
                    // RTL trailing spaces can sit to the left of the formatted range in native coordinates.
                    // A soft wrap aligns the visible range; a terminal row keeps the entire advance.
                    var visibleLeft = float.PositiveInfinity;
                    var sourceLeft = float.PositiveInfinity;
                    var trailingRight = float.NegativeInfinity;
                    foreach (var fragment in native.Geometry.Characters)
                    {
                        if (fragment.Start < visibleEnd && fragment.Width > 0)
                            visibleLeft = MathF.Min(visibleLeft, fragment.Left);
                        if (fragment.Width > 0)
                            sourceLeft = MathF.Min(sourceLeft, fragment.Left);
                        trailingRight = MathF.Max(trailingRight, fragment.Left + fragment.Width);
                    }
                    var origin = softWrap ? visibleLeft : sourceLeft;
                    if (float.IsFinite(origin) || float.IsFinite(trailingRight))
                        formattedOrigin = (float.IsFinite(origin) ? origin : trailingRight) * scale;
                    width = (softWrap ? native.WidthWithoutTrailingWhitespace : native.Advance) * scale;
                }
            }
            var height = format.LineHeight is { } explicitHeight ? explicitHeight * fontScale : row.Height;
            var above = native.Baseline * scale + (height - native.Height * scale) / 2;
            if (format.LineHeight is not null && format.LineHeightStyle is { } style)
            {
                var placement = style.Place(height, first.Height * scale, first.Baseline * scale,
                    index == 0, index == _lines.Count - 1);
                above = placement.Above;
                height = placement.Above + placement.Below;
            }
            if (format.IncludeFontPadding)
            {
                var placement = ApplyParagraphFontPadding(index, _lines.Count, above, height - above);
                above = placement.Above;
                height = placement.Above + placement.Below;
            }
            var alignedX = left + AlignmentOffset(extent, width, align);
            _lines[index] = row with
            {
                HorizontalOffset = alignedX - formattedOrigin.GetValueOrDefault(),
                Width = width,
                FormattedOrigin = formattedOrigin,
                Y = y,
                Height = height,
            };
            _nativeParagraphLineOffsets[index] = y + above - (native.Top + native.Baseline) * scale;
            Width = MathF.Max(Width, width + indent);
            y += height;
        }
        Height = y;
    }

    private void PlaceFallbackEditorParagraph(UiTextParagraphStyle format, UiImmediateContext ui, float width)
    {
        var y = 0f;
        for (var line = 0; line < Count; line++)
        {
            var row = _lines[line];
            var x = float.IsFinite(width) ? AlignmentOffset(width, row.Width, format.PhysicalAlignment(format.RightToLeft == true)) : 0;
            var height = format.LineHeight is { } requested ? ui.ResolveEditorParagraphHeight(requested) : row.Height;
            _lines[line] = row with { HorizontalOffset = x, Y = y, Height = height };
            y += height;
        }
        Height = y;
    }
}

public sealed partial class UiImmediateContext
{
    internal float ResolveEditorParagraphHeight(float height) => height * _textSettings.Scale;
}
