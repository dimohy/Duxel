namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    /// <summary>Reads text state already produced in this render frame, using the current ID scope.</summary>
    public UiAccessibilityTextInfo? GetAccessibilityTextInfo(string id)
    {
        EnsureNotMeasuring();
        ArgumentException.ThrowIfNullOrEmpty(id);
        return _accessibility is { } tree && tree.TryGetStaged(ResolveId(id), out var node) ? node.TextInfo : null;
    }
    /// <summary>Reads immutable paint metadata already produced for this ID in the current render frame.</summary>
    public UiAccessibilityTextAppearance? GetAccessibilityTextAppearance(string id)
    {
        EnsureNotMeasuring();
        ArgumentException.ThrowIfNullOrEmpty(id);
        return _accessibility is { } tree && tree.TryGetStaged(ResolveId(id), out var node) ? node.TextAppearance : null;
    }
    private UiAccessibilityTextInfo? CaptureAccessibilityText(string id, string text, int caret, int anchor, bool canEditText = true,
        UiTextDisplayProjection? projection = null, int? projectedCaret = null)
    {
        if (_accessibility is not { } tree)
            return null;
        var previous = tree.TryGet(id, out var published) ? published.Node.TextInfo : null;
        var content = previous is not null && previous.Content.SourceText == text && ReferenceEquals(previous.Content.DisplayProjection, projection)
            ? previous.Content : new UiAccessibilityTextContent(text, projection);
        if (projection is not null)
        {
            var range = anchor == caret && projectedCaret is { } position
                ? new UiTextSelection(position, position)
                : projection.Display(new UiTextSelection(anchor, caret));
            (anchor, caret) = (range.Start, range.End);
        }
        return previous is { CanSetSelection: true } && ReferenceEquals(previous.Content, content)
            && previous.CaretUtf16 == caret && previous.AnchorUtf16 == anchor && previous.CanEditText == canEditText
            ? previous : new(content, caret, anchor, canSetSelection: true, canEditText: canEditText);
    }

    private void ApplyAccessibilityTextSelection(string id, UiTextEditBuffer buffer, UiRect bounds, ref int caret,
        ref UiTextSelection selection, UiVisualTextLines? visual = null)
    {
        if (_accessibility?.Take(id, UiAccessibilityAction.SetTextSelection) is not { } request)
            return;
        if (!IsControlEnabled)
        {
            request.Result = UiAccessibilityResult.Disabled;
            return;
        }
        var visible = IntersectRect(CurrentClipRect, bounds);
        if (visible.Width <= 0 || visible.Height <= 0 || _popupTierDepth < _blockingKeyboardTier)
        {
            request.Result = UiAccessibilityResult.Unavailable;
            return;
        }
        if (request.TextSelection is not { } desired || !IsCurrentAccessibilityText(desired.Content, buffer))
        {
            request.Result = UiAccessibilityResult.InvalidArgument;
            return;
        }
        var next = new UiTextSelection(desired.AnchorUtf16, desired.CaretUtf16);
        if (desired.Content.DisplayProjection is { } projection)
            next = projection.Source(next);
        var aligned = visual is null ? buffer.AlignTextElements(next) : visual.AlignSelection(next);
        if (aligned != next)
        {
            request.Result = UiAccessibilityResult.InvalidArgument;
            return;
        }
        if (!next.HasSelection && desired.Content.DisplayProjection is { } displayProjection)
        {
            if (visual is null)
            {
                buffer.PrepareSingleLine(this, buffer.Text);
                var display = displayProjection.SnapCaret(next.End, desired.CaretUtf16, buffer.SingleLine.Geometry);
                buffer.SingleLine.PositionProjectedCaret(display);
            }
            else
                visual.PositionProjectedCaret(next.End, desired.CaretUtf16);
        }
        caret = next.End;
        selection = next;
        _state.SetCursor(id, caret);
        _state.SetSelection(id, selection);
        _accessibility.ClearInputTextScroll(id);
        ResetCaretBlink();
        request.Result = UiAccessibilityResult.Success;
    }

    private static bool IsCurrentAccessibilityText(UiAccessibilityTextContent content, UiTextEditBuffer buffer)
        => content.SourceText == buffer.Text && (content.DisplayProjection is null
            || ReferenceEquals(content.DisplayProjection, buffer.GetDisplayProjection(buffer.Text)));
}
