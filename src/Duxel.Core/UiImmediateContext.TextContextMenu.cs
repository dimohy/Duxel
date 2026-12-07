namespace Duxel.Core;

internal interface IUiTextContextMenuPresentation : IUiInputPresentationData
{
    UiTextEditMenuLabels EditMenuLabels { get; }
    string? RenderTextContextMenu(UiImmediateContext ui, UiMenuInputState menu, UiMenuOption[] items,
        UiRect anchor, float viewportWidth, bool opening);
}

public sealed partial class UiImmediateContext
{
    private enum TextContextTrigger { None, Pointer, Keyboard }

    private sealed record TextContextMenu(string Editor, string Text, UiTextSelection Selection,
        bool ReadOnly, bool Password, string? AutofillHint, IUiTextContextMenuPresentation Presentation,
        UiMenuOption[] Items, UiTextEditCommand[] Commands, UiRect Anchor)
    {
        internal readonly UiMenuInputState Menu = new();
    }

    private TextContextMenu? _textContextMenu;
    private string? _textContextPressOwner;

    private static bool IsContextMenuKey(UiKeyEvent key) => key.IsDown &&
        (key.Key == UiKey.ContextMenu && key.Modifiers == 0 || key.Key == UiKey.F10 && key.Modifiers == KeyModifiers.Shift);

    private TextContextTrigger GetTextContextTrigger(string id, bool hovered, bool pointerAvailable, UiRect clip)
    {
        if (!IsControlEnabled || !IsHostWindowActive || clip.Width <= 0 || clip.Height <= 0 || _blockingKeyboardTier > _popupTierDepth)
            return TextContextTrigger.None;
        if (hovered && pointerAvailable && !IsTouchContact)
        {
            if (_rightMousePressed)
                _textContextPressOwner = id;
            if (_rightMouseReleased && _textContextPressOwner == id)
            {
                _textContextPressOwner = null;
                return TextContextTrigger.Pointer;
            }
        }
        return _state.FocusedId == id && _keyEvents.Any(key => !key.IsRepeat && IsContextMenuKey(key))
            ? TextContextTrigger.Keyboard : TextContextTrigger.None;
    }

    private static UiRect ContextMenuCaretAnchor(float x, float y, float height, UiRect clip)
    {
        var top = Math.Clamp(y, clip.Y, clip.Y + clip.Height);
        var bottom = Math.Clamp(y + height, top, clip.Y + clip.Height);
        return new(Math.Clamp(x, clip.X, clip.X + clip.Width), top, 1, MathF.Max(1, bottom - top));
    }

    private bool ProcessTextContextMenu(string id, string text, UiTextSelection selection, UiRect clip,
        bool readOnly, bool password, string? autofillHint, IUiInputPresentationData? presentation,
        TextContextTrigger trigger, UiRect caretAnchor, out UiTextEditCommand action)
    {
        action = UiTextEditCommand.None;
        var popup = _textContextMenu;
        if (popup?.Editor == id && (!IsControlEnabled || !IsHostWindowActive || clip.Width <= 0 || clip.Height <= 0
            || !ReferenceEquals(popup.Text, text) || popup.Selection != selection
            || popup.ReadOnly != readOnly || popup.Password != password || popup.AutofillHint != autofillHint
            || !ReferenceEquals(popup.Presentation, presentation) || _blockingKeyboardTier > popup.Menu.BlockingTier
            || _rightMousePressed && !IsScreenHovering(popup.Menu.BlockingRect)))
        {
            CloseMenu(popup.Menu, restoreFocus: _state.FocusedId == popup.Menu.Root, dismissal: false);
            _textContextMenu = popup = null;
        }

        var opening = trigger != TextContextTrigger.None && presentation is IUiTextContextMenuPresentation;
        if (opening)
        {
            var style = (IUiTextContextMenuPresentation)presentation!;
            Span<UiTextEditCommand> available = stackalloc UiTextEditCommand[4];
            var count = GetTextEditCommands(available, text.Length, selection, readOnly, password,
                !readOnly && (_clipboard?.HasText() ?? false), autofillHint);
            if (count == 0)
                return false;
            if (popup is not null)
                CancelMenuPopup(popup.Menu);
            ClearTouchTextSelection(id);
            _imeHandler?.SetCompositionOwner(null);
            _state.ActiveId = id;
            _state.PendingTextInputFocusId = null;
            var anchor = trigger == TextContextTrigger.Pointer ? new(_mousePosition.X, _mousePosition.Y, 1, 1) : caretAnchor;
            var items = new UiMenuOption[count];
            var commands = available[..count].ToArray();
            for (var i = 0; i < count; i++)
                items[i] = new(Suffix(commands[i]), style.EditMenuLabels.For(commands[i]));
            _textContextMenu = popup = new(id, text, selection, readOnly, password, autofillHint, style, items, commands, anchor);
            popup.Menu.Prepare(ResolveCachedIdentifier(id, "##text-context-menu", false), items);
            popup.Menu.TriggerId = id;
            popup.Menu.FocusOwnerId = id;
        }
        if (popup is null || popup.Editor != id || !opening && !popup.Menu.Open)
            return false;

        var previousParent = _accessibilityParent;
        var previousWidget = _accessibilityWidget;
        _accessibilityParent = id;
        _accessibilityWidget = null;
        try
        {
            var invoked = popup.Presentation.RenderTextContextMenu(this, popup.Menu, popup.Items,
                popup.Anchor, _displaySize.X, opening);
            if (invoked is not null)
                for (var i = 0; i < popup.Items.Length; i++)
                    if (popup.Items[i].Value == invoked)
                    {
                        action = popup.Commands[i];
                        break;
                    }
            if (!popup.Menu.Open)
            {
                _textContextMenu = null;
                if (_state.FocusedId == id)
                    _state.ActiveId = id;
                else if (_state.ActiveId == id)
                    _state.ActiveId = null;
            }
        }
        finally
        {
            _accessibilityParent = previousParent;
            _accessibilityWidget = previousWidget;
        }
        return true;
    }
}
