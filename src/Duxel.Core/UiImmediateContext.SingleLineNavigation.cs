namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private int MoveSingleLineHorizontal(UiTextEditBuffer buffer, string text, int caretIndex,
        UiTextSelection selection, bool ctrl, bool shift, bool right, bool paragraphDirectional = false)
    {
        var layout = buffer.SingleLine;
        buffer.PrepareSingleLine(this, text);
        var projection = buffer.GetDisplayProjection(text);
        if (paragraphDirectional && !ctrl && projection is null or { HasIdentityMapping: true })
        {
            var rtl = layout.StyledLines?.EditorLineRightToLeft(0) ?? new UiControlContext(this).RightToLeft;
            layout.ClearAffinity();
            return MoveParagraphDirectionalCaret(buffer, caretIndex, selection, shift, right != rtl);
        }
        if (!buffer.UsesMaskedGeometry && !ctrl && layout.Geometry is { IsHorizontallyCollapsed: false })
        {
            if (projection is not null)
            {
                if (!shift && selection.HasSelection)
                    return buffer.SnapTextElement(projection.Source(layout.Collapse(projection.Display(selection), right)));
                var original = layout.ProjectedCaret(projection, caretIndex);
                var display = original;
                while (true)
                {
                    var target = layout.Move(display, right);
                    if (target == display)
                    {
                        layout.PositionProjectedCaret(original);
                        return caretIndex;
                    }
                    var source = buffer.SnapTextElement(projection.Source(target));
                    if (projection.IsCaretBoundary(source, target))
                        return source;
                    display = target;
                }
            }
            var next = !shift && selection.HasSelection ? layout.Collapse(selection, right) : layout.Move(caretIndex, right);
            // A multi-unit source element may render as adjacent, independently navigable masks.
            while (buffer.HasDisplaySubstitutions && buffer.SnapTextElement(next) != next)
            {
                var moved = layout.Move(next, right);
                if (moved == next)
                    return buffer.SnapTextElement(next, forward: next > caretIndex);
                next = moved;
            }
            return next;
        }
        if (!ctrl && (shift || !selection.HasSelection) && projection is not null)
        {
            var original = layout.ProjectedCaret(projection, caretIndex);
            var destinationDisplay = projection.MoveDisplayCaret(original, right);
            layout.PositionProjectedCaret(destinationDisplay);
            return original == destinationDisplay ? caretIndex : buffer.SnapTextElement(projection.Source(destinationDisplay));
        }
        layout.ClearAffinity();
        var destination = !ctrl && !shift && selection.HasSelection ? right ? Math.Max(selection.Start, selection.End) : Math.Min(selection.Start, selection.End)
            : ctrl ? buffer.SnapTextElement(right ? FindWordBoundaryRight(text, caretIndex) : FindWordBoundaryLeft(text, caretIndex), forward: right)
            : right ? buffer.NextTextElement(caretIndex) : buffer.PreviousTextElement(caretIndex);
        if (!ctrl && projection is not null && destination != caretIndex)
            layout.PositionProjectedCaret(projection.Display(destination, end: right));
        return destination;
    }
}
