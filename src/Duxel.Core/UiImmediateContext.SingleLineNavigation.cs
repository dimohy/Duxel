namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private int MoveSingleLineHorizontal(UiTextEditBuffer buffer, string text, int caretIndex,
        UiTextSelection selection, bool ctrl, bool shift, bool right)
    {
        var layout = buffer.SingleLine;
        layout.Prepare(this, buffer.VisualText(text, this));
        if (!buffer.UsesMaskedGeometry && !ctrl && layout.Geometry is not null)
        {
            if (buffer.GetDisplayProjection(text) is { } projection)
            {
                if (!shift && selection.HasSelection)
                    return buffer.SnapTextElement(projection.Source(layout.Collapse(projection.Display(selection), right)));
                var display = projection.Display(caretIndex);
                while (true)
                {
                    var target = layout.Move(display, right);
                    if (target == display)
                        return caretIndex;
                    var source = buffer.SnapTextElement(projection.Source(target));
                    if (source != caretIndex)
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
        layout.ClearAffinity();
        return !ctrl && !shift && selection.HasSelection ? right ? Math.Max(selection.Start, selection.End) : Math.Min(selection.Start, selection.End)
            : ctrl ? buffer.SnapTextElement(right ? FindWordBoundaryRight(text, caretIndex) : FindWordBoundaryLeft(text, caretIndex), forward: right)
            : right ? buffer.NextTextElement(caretIndex) : buffer.PreviousTextElement(caretIndex);
    }
}
