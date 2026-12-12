namespace Duxel.Core;

internal sealed partial class UiVisualTextLines
{
    private readonly record struct InlineParagraphRow(UiItemHorizontalAlign Alignment, float Indent,
        bool RightToLeft, bool Justified, bool ClipToLineHeight);

    private readonly List<InlineParagraphRow> _inlineParagraphRows = [];
    private bool HasRangedInlineIndent { get; set; }
    internal bool HasRangedInlineJustification { get; private set; }

    private UiInlineParagraphOptions? InlineParagraph => _styledSource switch
    {
        UiInlineTextSource inline => inline.Paragraph,
        UiStyledTextSliceSource slice => slice.Paragraph,
        _ => null
    };
    internal UiTextMotion? RangedTextMotion => (_styledSource as UiStyledTextSliceSource)?.TextMotion;

    internal bool ClipsInlineRow(int line) => HasInlineLineHeight ||
        _inlineParagraphRows.Count > 0 && _inlineParagraphRows[line].ClipToLineHeight;

    private void BuildInlineParagraphRows(UiImmediateContext ui, UiInlineTextSource source,
        UiInlineParagraphOptions options, float width, bool wrap)
    {
        _lines.Clear();
        ClearStyledTables();
        EffectiveWidth = width;
        Width = 0;
        Height = 0;
        var textDefaults = source.BaseStyle.Defaults?.Resolve(ui.TextDefaults) ?? ui.TextDefaults;
        var defaults = new UiInlineParagraphStyle(
            options.Alignment == UiParagraphAlignment.Unspecified ? UiParagraphAlignment.Start : options.Alignment,
            options.ResolveDirection is null ? source.RightToLeft : null, options.ResolveDirection, textDefaults.LineHeight,
            options.LineHeightStyle, options.Indent, options.IncludeFontPadding, options.Wrapping,
            textDefaults.TextMotion ?? UiTextMotion.Static);
        foreach (var region in source.ParagraphRanges)
        {
            var style = region.Style.Resolve(defaults);
            var paragraph = style.Apply(options);
            var height = _lineHeight;
            if (style.LineHeight is { } requestedHeight)
            {
                height = ui.ResolveEditorParagraphHeight(requestedHeight);
                paragraph = paragraph with
                {
                    LineHeightStyle = paragraph.LineHeightStyle ?? new(UiLineHeightAlignment.Proportional, UiLineHeightTrim.None)
                };
            }
            var range = new UiSourceTextRange(region.Start, region.End - region.Start);
            var slice = new UiStyledTextSliceSource(source, range, paragraph, paragraph.RightToLeft ?? source.RightToLeft, style.TextMotion);
            var layout = new UiVisualTextLines();
            layout.Prepare(ui, slice.Source, width, float.PositiveInfinity, height, 0, wrap, styled: slice,
                measureInlineFit: _measureInlineFit);
            _paragraphSlices.Add(layout);
            HasRangedInlineJustification |= layout.NativeJustification;
            HasRangedInlineIndent |= layout.HasInlineIndent;
            for (var line = 0; line < layout.Count; line++)
            {
                var row = layout[line];
                var direction = layout.InlineLineRightToLeft(line);
                var indent = layout.InlineIndent(line);
                StyledParagraphRows.Add(_lines.Count, new(region.Start, region.Start, layout, line));
                _inlineParagraphRows.Add(new(paragraph.PhysicalAlignment(direction), indent, direction,
                    layout.NativeJustification, layout.HasInlineLineHeight));
                _lines.Add(row with { Start = region.Start + row.Start, End = region.Start + row.End, Y = Height });
                Height += row.Height;
                Width = MathF.Max(Width, row.Width + indent);
            }
        }
        HasUnwrappedOverflow = Width > width + .5f;
    }
}
