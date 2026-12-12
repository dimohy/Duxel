namespace Duxel.Core;

public enum UiParagraphAlignment { Start, End, Left, Center, Right, Justify, Unspecified }

public enum UiParagraphBreakStrategy { Simple, HighQuality, Balanced }

internal enum UiHyphenationEdit { None, InsertEnd, ReplaceEnd, JoinAcross, InsertStart, Suppress }

internal readonly record struct UiDiscretionaryBreak(int Position, int WordStart, int WordEnd, char Marker = '\u2010',
    UiHyphenationEdit Edit = UiHyphenationEdit.InsertEnd);

internal enum UiInlineTextOverflow { Clip, Ellipsis, StartEllipsis, MiddleEllipsis, Visible }

internal delegate bool UiParagraphDirectionResolver(ReadOnlySpan<char> paragraph, bool inheritedRightToLeft);

internal readonly record struct UiInlineParagraphStyle(UiParagraphAlignment? Alignment = null,
    bool? RightToLeft = null, UiParagraphDirectionResolver? ResolveDirection = null, float? LineHeight = null,
    UiParagraphLineHeightStyle? LineHeightStyle = null, UiParagraphIndent? Indent = null,
    bool? IncludeFontPadding = null, UiParagraphWrapping? Wrapping = null, UiTextMotion? TextMotion = null)
{
    private bool SetsDirection => RightToLeft.HasValue || ResolveDirection is not null;

    internal UiInlineParagraphStyle Merge(UiInlineParagraphStyle parent) => new(
        Alignment ?? parent.Alignment, SetsDirection ? RightToLeft : parent.RightToLeft,
        SetsDirection ? ResolveDirection : parent.ResolveDirection, LineHeight ?? parent.LineHeight,
        LineHeightStyle ?? parent.LineHeightStyle, Indent ?? parent.Indent,
        IncludeFontPadding ?? parent.IncludeFontPadding, Wrapping?.WithDefaults(parent.Wrapping) ?? parent.Wrapping,
        TextMotion ?? parent.TextMotion);

    internal UiInlineParagraphOptions Apply(UiInlineParagraphOptions parent) => parent with
    {
        Alignment = Alignment ?? parent.Alignment,
        RightToLeft = SetsDirection ? RightToLeft : parent.RightToLeft,
        ResolveDirection = SetsDirection ? ResolveDirection : parent.ResolveDirection,
        LineHeightStyle = LineHeightStyle ?? parent.LineHeightStyle,
        Indent = Indent ?? parent.Indent,
        IncludeFontPadding = IncludeFontPadding ?? parent.IncludeFontPadding,
        Wrapping = Wrapping?.WithDefaults(parent.Wrapping) ?? parent.Wrapping
    };
}

// Compose merges the text's base style into each annotation before it merges nested annotations.
// Store the innermost style and its ancestors separately so scoped defaults can change without sorting ranges again.
internal readonly record struct UiInlineParagraphRangeStyle(UiInlineParagraphStyle Style, UiInlineParagraphStyle Ancestors = default)
{
    internal UiInlineParagraphRangeStyle NestIn(UiInlineParagraphRangeStyle parent) =>
        new(Style, parent.Style.Merge(parent.Ancestors));

    internal UiInlineParagraphStyle Resolve(UiInlineParagraphStyle defaults) => Style.Merge(defaults.Merge(Ancestors));
}

internal readonly record struct UiInlineParagraphOptions(int MinLines, int MaxLines, UiInlineTextOverflow Overflow,
    UiParagraphAlignment Alignment, bool? RightToLeft, UiInlineTextAutoSize? AutoSize = null,
    UiParagraphLineHeightStyle? LineHeightStyle = null, UiParagraphIndent? Indent = null,
    UiParagraphWrapping Wrapping = default,
    UiTextSizePolicy? AutoSizePolicy = null, UiParagraphDirectionResolver? ResolveDirection = null,
    bool? IncludeFontPadding = null)
{
    internal bool UsesAutoSize => AutoSize.HasValue || AutoSizePolicy is not null;
    internal bool Ellipsis => Overflow is UiInlineTextOverflow.Ellipsis or UiInlineTextOverflow.StartEllipsis or UiInlineTextOverflow.MiddleEllipsis;
    internal bool SingleUnwrappedLine => MaxLines == 1 && Overflow is UiInlineTextOverflow.StartEllipsis or UiInlineTextOverflow.MiddleEllipsis;

    internal UiItemHorizontalAlign PhysicalAlignment(bool rightToLeft) => PhysicalAlignment(Alignment, rightToLeft);

    internal static UiItemHorizontalAlign PhysicalAlignment(UiParagraphAlignment alignment, bool rightToLeft) => alignment switch
    {
        UiParagraphAlignment.Unspecified or UiParagraphAlignment.Start or UiParagraphAlignment.Justify =>
            rightToLeft ? UiItemHorizontalAlign.Right : UiItemHorizontalAlign.Left,
        UiParagraphAlignment.End => rightToLeft ? UiItemHorizontalAlign.Left : UiItemHorizontalAlign.Right,
        UiParagraphAlignment.Left => UiItemHorizontalAlign.Left,
        UiParagraphAlignment.Center => UiItemHorizontalAlign.Center,
        UiParagraphAlignment.Right => UiItemHorizontalAlign.Right,
        _ => throw new ArgumentOutOfRangeException(nameof(alignment))
    };
}
