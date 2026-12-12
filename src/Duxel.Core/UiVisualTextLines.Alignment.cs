namespace Duxel.Core;

internal sealed partial class UiVisualTextLines
{
    private float[] _alignedOffsets = [];
    private int _alignedVersion = -1;
    private float _alignedWidth;
    private UiItemHorizontalAlign _alignment;

    internal static float AlignmentOffset(float width, float lineWidth, UiItemHorizontalAlign alignment, bool allowOverflow = false)
    {
        var free = width - lineWidth;
        if (!allowOverflow)
            free = MathF.Max(0, free);
        return alignment switch
        {
            UiItemHorizontalAlign.Left => 0,
            UiItemHorizontalAlign.Center => free / 2,
            UiItemHorizontalAlign.Right => free,
            _ => throw new ArgumentOutOfRangeException(nameof(alignment))
        };
    }

    internal ReadOnlySpan<float> AlignmentOffsets(float width, UiItemHorizontalAlign alignment)
    {
        var directional = (_styledSource as UiInlineTextSource)?.Paragraph is { ResolveDirection: not null } options
            ? options : (UiInlineParagraphOptions?)null;
        if (_inlineParagraphRows.Count == 0 && !HasInlineIndent && (NativeJustification && StyledParagraphRows.Count == 0 ||
            alignment == UiItemHorizontalAlign.Left && directional is null))
            return default;
        if (_alignedVersion == Version && _alignedWidth == width && _alignment == alignment)
            return _alignedOffsets;
        if (_alignedOffsets.Length != Count)
            _alignedOffsets = new float[Count];
        var ranged = _inlineParagraphRows.Count > 0;
        for (var line = 0; line < Count; line++)
        {
            var indent = InlineIndent(line);
            var rightToLeft = InlineLineRightToLeft(line);
            var leftInset = rightToLeft ? 0 : indent;
            var lineAlignment = ranged ? _inlineParagraphRows[line].Alignment : directional?.PhysicalAlignment(rightToLeft) ?? alignment;
            var justified = ranged ? _inlineParagraphRows[line].Justified && _ellipsisLine?.Line != line
                : NativeJustification && !StyledParagraphRows.ContainsKey(line);
            // End ellipsis uses the full width, but its glyphs still start at the paragraph indent.
            var allowOverflow = ranged && _ellipsisLine?.Line == line && InlineParagraph?.Overflow == UiInlineTextOverflow.Ellipsis;
            _alignedOffsets[line] = justified ? leftInset
                : leftInset + AlignmentOffset(UiResolvedParagraphIndent.Available(width, indent), this[line].Width, lineAlignment, allowOverflow);
        }
        _alignedWidth = width;
        _alignment = alignment;
        _alignedVersion = Version;
        return _alignedOffsets;
    }

    private void ClearAlignment()
    {
        _alignedOffsets = [];
        _alignedVersion = -1;
    }
}
