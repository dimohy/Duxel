namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private bool ApplyAccessibilityTextEdit(string id, UiTextEditBuffer buffer, ref string text, ref int caret,
        ref UiTextSelection selection, UiRect bounds, int maxLength, bool readOnly, bool multiline = false)
    {
        if (_accessibility?.Take(id, UiAccessibilityAction.EditText) is not { } request)
            return false;
        void Reject(UiAccessibilityResult result) => request.Result = result;
        if (!IsControlEnabled)
        {
            Reject(UiAccessibilityResult.Disabled);
            return false;
        }
        var visible = IntersectRect(CurrentClipRect, bounds);
        if (visible.Width <= 0 || visible.Height <= 0 || _popupTierDepth < _blockingKeyboardTier)
        {
            Reject(UiAccessibilityResult.Unavailable);
            return false;
        }
        if (request.TextEdit is not { } edit || !IsCurrentAccessibilityText(edit.Content, buffer))
        {
            Reject(UiAccessibilityResult.InvalidArgument);
            return false;
        }
        if (edit.Kind != UiAccessibilityTextEditKind.Copy && readOnly)
        {
            Reject(UiAccessibilityResult.ReadOnly);
            return false;
        }
        if (edit.Kind != UiAccessibilityTextEditKind.Copy && _state.ActiveId == id && !string.IsNullOrEmpty(_imeHandler?.GetCompositionText()))
        {
            Reject(UiAccessibilityResult.Busy);
            return false;
        }
        var range = new UiTextSelection(edit.StartUtf16, edit.EndUtf16);
        if (edit.ReplacesAll)
            range = new(0, text.Length);
        else if (edit.Content.DisplayProjection is { } projection)
            range = projection.Source(range);
        if (buffer.AlignTextElements(range) != range)
        {
            Reject(UiAccessibilityResult.InvalidArgument);
            return false;
        }
        if (edit.Kind != UiAccessibilityTextEditKind.Replace && _clipboard is null)
        {
            Reject(UiAccessibilityResult.InvalidOperation);
            return false;
        }
        string replacement = edit.Replacement ?? "";
        UiTextInputResult? transformed = null;
        try
        {
            if (edit.Kind == UiAccessibilityTextEditKind.Paste)
                replacement = _clipboard!.GetText();
            if (UiAccessibilityTree.ContainsControl(replacement, multiline || buffer.PreserveLineBreaks))
            {
                Reject(UiAccessibilityResult.InvalidArgument);
                return false;
            }
            try
            {
                _ = new UiAccessibilityTextContent(replacement);
            }
            catch (ArgumentException) { Reject(UiAccessibilityResult.InvalidArgument); return false; }
            replacement = SanitizeText(replacement, multiline, preserveLineBreaks: buffer.PreserveLineBreaks);
            if (edit.Kind != UiAccessibilityTextEditKind.Copy && buffer.HasInputTransformation)
            {
                transformed = buffer.TransformInput(text, selection, range.Start, range.End, replacement);
                if (transformed is null)
                {
                    Reject(UiAccessibilityResult.InvalidArgument);
                    return false;
                }
            }
            else if (edit.Kind != UiAccessibilityTextEditKind.Copy && (long)text.Length - (range.End - range.Start) + replacement.Length > maxLength)
            {
                Reject(UiAccessibilityResult.InvalidArgument);
                return false;
            }
            if (Volatile.Read(ref request.Canceled))
            {
                Reject(UiAccessibilityResult.Timeout);
                return false;
            }
            if (edit.Kind is UiAccessibilityTextEditKind.Copy or UiAccessibilityTextEditKind.Cut)
                _clipboard!.SetText(edit.Content.Text[edit.StartUtf16..edit.EndUtf16]);
        }
        catch (TimeoutException) { Reject(UiAccessibilityResult.Timeout); return false; }
        catch (IOException) { Reject(UiAccessibilityResult.Failed); return false; }
        if (Volatile.Read(ref request.Canceled))
        {
            Reject(UiAccessibilityResult.Timeout);
            return false;
        }
        if (edit.Kind == UiAccessibilityTextEditKind.Copy)
        {
            request.Result = UiAccessibilityResult.Success;
            return false;
        }
        var previous = text;
        if (transformed is { } accepted)
        {
            buffer.Sync(accepted.Text);
            text = accepted.Text;
            selection = accepted.Selection;
            caret = selection.End;
        }
        else
        {
            buffer.Replace(range.Start, range.End - range.Start, replacement);
            text = buffer.Text;
            caret = range.Start + replacement.Length;
            selection = new(caret, caret);
        }
        _state.SetCursor(id, caret);
        _state.SetSelection(id, selection);
        ResetCaretBlink();
        request.ExpectedText = text;
        request.Result = UiAccessibilityResult.Success;
        return text != previous;
    }
}
