namespace Duxel.Core;

internal interface IUiTextContextMenuPresentation : IUiInputPresentationData
{
    UiTextEditMenuLabels EditMenuLabels { get; }
    string? RenderTextContextMenu(UiImmediateContext ui, UiMenuInputState menu, UiMenuOption[] items,
        UiRect anchor, float viewportWidth, bool opening, bool focusOnOpen);
}

public sealed partial class UiImmediateContext
{
    private enum TextContextTrigger { None, Pointer, Keyboard, TouchActions }

    private sealed record TextContextMenu(string Editor, string Text, UiTextSelection Selection,
        bool ReadOnly, bool Password, string? AutofillHint, IUiTextContextMenuPresentation Presentation,
        UiTextEditCommand[] Commands, UiTextProcessingAction[] ProcessingActions, IUiTextProcessingActionSource? Source,
        UiTextProcessingAction[] ExternalActions, UiRect Anchor, bool HidePrimary, bool FocusOnOpen)
    {
        internal readonly UiMenuInputState Menu = new();
        internal UiTextProcessingAction[]? SuggestedActions;
        internal UiMenuOption[] Items = [];
        internal TextContextMenuAction[] Actions = [];

        internal void UpdateItems(string root, UiTextProcessingAction[] suggestions)
        {
            if (ReferenceEquals(SuggestedActions, suggestions))
                return;
            SuggestedActions = suggestions;
            var focused = (uint)Menu.Focused < (uint)Items.Length ? Items[Menu.Focused].Value : null;
            var items = new List<UiMenuOption>(Commands.Length + ProcessingActions.Length + ExternalActions.Length + suggestions.Length + 3);
            var actions = new List<TextContextMenuAction>(items.Capacity);
            if (!HidePrimary && suggestions.Length > 0)
            {
                AddAction("##classified-primary", suggestions[0]);
                if (Commands.Length != 0 || suggestions.Length > 1 || ProcessingActions.Length != 0)
                    Add(UiMenuOption.Separator("##classified-primary-separator"));
            }
            foreach (var command in Commands)
                Add(new(Suffix(command), Presentation.EditMenuLabels.For(command)), new(command, null));
            if (Commands.Length != 0 && suggestions.Length > 1)
                Add(UiMenuOption.Separator("##classified-secondary-separator"));
            for (var i = 1; i < suggestions.Length; i++)
                AddAction("##classified-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), suggestions[i]);
            for (var i = 0; i < ProcessingActions.Length; i++)
                AddAction("##text-processing-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), ProcessingActions[i]);
            if (ExternalActions.Length != 0 && items.Count != 0)
                Add(UiMenuOption.Separator("##external-text-processing-separator"));
            for (var i = 0; i < ExternalActions.Length; i++)
                AddAction("##external-text-processing-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), ExternalActions[i]);
            Items = items.ToArray();
            Actions = actions.ToArray();
            Menu.Prepare(root, Items);
            if (focused is not null)
                Menu.Focused = Array.FindIndex(Items, item => item.Value == focused);

            void AddAction(string value, UiTextProcessingAction action)
                => Add(new(value, action.Label) { Icon = action.Icon }, new(UiTextEditCommand.None, action));
            void Add(UiMenuOption item, TextContextMenuAction action = default)
            {
                items.Add(item);
                actions.Add(action);
            }
        }
    }

    private readonly record struct TextContextMenuAction(UiTextEditCommand Command, UiTextProcessingAction? Process);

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

    private bool ProcessTextMenus(string id, UiTextEditBuffer buffer, string text, UiTextSelection selection, UiRect clip,
        bool readOnly, bool password, string? autofillHint, IUiInputPresentationData? presentation,
        TextContextTrigger trigger, UiRect caretAnchor, bool allowToolbar, out bool toolbarPointer,
        out UiTextEditCommand command, out UiTextProcessingAction? processingAction)
    {
        command = UiTextEditCommand.None;
        processingAction = null;
        toolbarPointer = false;
        if ((trigger != TextContextTrigger.None || _textContextMenu?.Editor == id)
            && ProcessTextContextMenu(id, buffer, text, selection, clip, readOnly, password, autofillHint,
                presentation, trigger, caretAnchor, null, out command, out processingAction))
            return true;

        toolbarPointer = allowToolbar && TakeTouchTextToolbarInput(id, text, out command);
        if (command == UiTextEditCommand.ClassifiedPrimary)
        {
            var toolbar = _state.TouchTextSelection.Toolbar!;
            if (!password && selection.HasSelection && toolbar.PrimaryAction is { } primary
                && GetSmartTextActions(id, text, selection, CreateSmartTextRequest(buffer, text, selection))
                    is { Actions.Length: > 0 } cache && ReferenceEquals(cache.Actions[0], primary))
            {
                processingAction = primary;
                _state.TouchTextSelection.ToolbarRequested = false;
                _state.TouchTextSelection.Toolbar = null;
            }
            command = UiTextEditCommand.None;
        }
        if (command != UiTextEditCommand.TextActions)
            return false;

        var overflow = _state.TouchTextSelection.Toolbar!;
        return ProcessTextContextMenu(id, buffer, text, selection, clip, readOnly, password, autofillHint,
            presentation, TextContextTrigger.TouchActions, overflow.Bounds, overflow, out command, out processingAction);
    }

    private bool ProcessTextContextMenu(string id, UiTextEditBuffer buffer, string text, UiTextSelection selection, UiRect clip,
        bool readOnly, bool password, string? autofillHint, IUiInputPresentationData? presentation,
        TextContextTrigger trigger, UiRect caretAnchor, UiTouchTextToolbar? overflow,
        out UiTextEditCommand action, out UiTextProcessingAction? processingAction)
    {
        action = UiTextEditCommand.None;
        processingAction = null;
        var processingActions = selection.HasSelection ? _state.TextProcessingActions : Array.Empty<UiTextProcessingAction>();
        var source = selection.HasSelection ? _state.TextProcessingActionSource : null;
        var popup = _textContextMenu;
        if (popup?.Editor == id && (!IsControlEnabled || !IsHostWindowActive || clip.Width <= 0 || clip.Height <= 0
            || !ReferenceEquals(popup.Text, text) || popup.Selection != selection
            || popup.ReadOnly != readOnly || popup.Password != password || popup.AutofillHint != autofillHint
            || !ReferenceEquals(popup.Presentation, presentation) || !ReferenceEquals(popup.ProcessingActions, processingActions)
            || !ReferenceEquals(popup.Source, source)
            || _blockingKeyboardTier > (popup.Menu.Open ? popup.Menu.BlockingTier : _popupTierDepth)
            || _rightMousePressed && !IsScreenHovering(popup.Menu.BlockingRect)))
        {
            CancelTextMenuSmartActions(popup.Menu);
            CloseMenu(popup.Menu, restoreFocus: _state.FocusedId == popup.Menu.Root, dismissal: false);
            _textContextMenu = popup = null;
        }

        var opening = trigger != TextContextTrigger.None && presentation is IUiTextContextMenuPresentation;
        if (opening)
        {
            var style = (IUiTextContextMenuPresentation)presentation!;
            Span<UiTextEditCommand> available = stackalloc UiTextEditCommand[4];
            var count = trigger == TextContextTrigger.TouchActions ? 0 : GetTextEditCommands(available, text.Length,
                selection, readOnly, password, !readOnly && (_clipboard?.HasText() ?? false), autofillHint);
            var canClassify = !password && selection.HasSelection && _state.SmartTextSelectionProvider is IUiSmartTextClassificationProvider;
            var external = overflow?.ExternalActionsFor(source) ?? SnapshotTextActions(source?.GetActions());
            if (count + processingActions.Length + external.Length == 0 && !canClassify)
                return false;
            if (popup is not null)
            {
                CancelTextMenuSmartActions(popup.Menu);
                CancelMenuPopup(popup.Menu);
            }
            ClearTouchTextSelection(id);
            _imeHandler?.SetCompositionOwner(null);
            _state.ActiveId = id;
            _state.PendingTextInputFocusId = null;
            var anchor = trigger == TextContextTrigger.Pointer ? new(_mousePosition.X, _mousePosition.Y, 1, 1) : caretAnchor;
            var commands = available[..count].ToArray();
            _textContextMenu = popup = new(id, text, selection, readOnly, password, autofillHint, style, commands,
                processingActions, source, external, anchor, overflow?.PrimaryAction is not null,
                FocusOnOpen: trigger == TextContextTrigger.Keyboard);
            popup.Menu.TriggerId = id;
            popup.Menu.FocusOwnerId = id;
        }
        if (popup is null || popup.Editor != id)
            return false;
        if (!opening && !popup.Menu.Open && (_leftMousePressed || _keyEvents.Any(key => key.IsDown)))
        {
            CancelTextMenuSmartActions(popup.Menu);
            _textContextMenu = null;
            return false;
        }
        var recommendations = UpdateTextMenuSmartActions(id, buffer, text, selection, password, popup.Menu);
        popup.UpdateItems(ResolveCachedIdentifier(id, "##text-context-menu", false), recommendations);
        if (popup.Items.Length == 0)
        {
            if (popup.Menu.Open)
                CloseMenu(popup.Menu, restoreFocus: true, dismissal: false);
            if (_state.SmartTextSelection?.Menu != popup.Menu)
                _textContextMenu = null;
            return false;
        }

        var previousParent = _accessibilityParent;
        var previousWidget = _accessibilityWidget;
        _accessibilityParent = id;
        _accessibilityWidget = null;
        try
        {
            var invoked = popup.Presentation.RenderTextContextMenu(this, popup.Menu, popup.Items,
                popup.Anchor, _displaySize.X, !popup.Menu.Open, popup.FocusOnOpen);
            if (invoked is not null)
                for (var i = 0; i < popup.Items.Length; i++)
                    if (popup.Items[i].Value == invoked)
                    {
                        action = popup.Actions[i].Command;
                        processingAction = popup.Actions[i].Process;
                        break;
                    }
            if (!popup.Menu.Open)
            {
                CancelTextMenuSmartActions(popup.Menu);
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
