namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private int MoveMultilineHorizontal(UiTextEditBuffer buffer, string text, int caretIndex,
        UiTextSelection selection, UiVisualTextLines? visual, bool ctrl, bool shift, bool right, bool paragraphDirectional = false)
    {
        if (ctrl)
        {
            visual?.ClearAffinity();
            var word = right ? FindWordBoundaryRight(text, caretIndex) : FindWordBoundaryLeft(text, caretIndex);
            return buffer.SnapTextElement(word, forward: right);
        }
        if (paragraphDirectional && buffer.GetDisplayProjection(text) is null or { HasIdentityMapping: true })
        {
            var rtl = visual?.EditorLineRightToLeft(visual.FindLine(caretIndex)) ?? new UiControlContext(this).RightToLeft;
            visual?.ClearAffinity();
            return MoveParagraphDirectionalCaret(buffer, caretIndex, selection, shift, right != rtl);
        }
        if (!shift && selection.HasSelection)
            return visual?.CollapseHorizontal(selection.Start, selection.End, right)
                ?? (right ? Math.Max(selection.Start, selection.End) : Math.Min(selection.Start, selection.End));
        return visual?.MoveHorizontal(caretIndex, right)
            ?? (right ? buffer.NextTextElement(caretIndex) : buffer.PreviousTextElement(caretIndex));
    }

    private static int MoveParagraphDirectionalCaret(UiTextEditBuffer buffer, int caretIndex,
        UiTextSelection selection, bool extend, bool forward)
    {
        if (!extend && selection.HasSelection)
            return forward ? Math.Max(selection.Start, selection.End) : Math.Min(selection.Start, selection.End);
        return forward ? buffer.NextTextElement(caretIndex) : buffer.PreviousTextElement(caretIndex);
    }
}
