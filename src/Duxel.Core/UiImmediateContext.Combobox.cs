namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal bool RenderCombobox<TBehavior, TPresentation>(string id, string label, ref string text, UiOptionSelection selection,
        UiFilteredOptionSelection filtered, UiMenuInputState popup, UiMenuInputState logical, UiTextInputOwner owner,
        UiComboboxOptions options, UiBinding<bool>? controlledOpen, UiComboboxCompletion? completion = null)
        where TBehavior : IUiMenuBehavior
        where TPresentation : IUiComboboxPresentation
    {
        var initialText = text;
        var selectedBefore = selection.Count;
        filtered.EmptyText = options.EmptyText;
        var field = options.FieldOptions.WithInheritedDirection(RightToLeft);
        var primaryEnabled = field.IsPrimaryMenuAnchorEnabled;
        var secondaryEnabled = field.IsSecondaryMenuAnchorEnabled;
        if (_currentField is { Invalid: true })
            field = field with
            {
                Invalid = true
            };
        var context = new UiControlContext(this);
        var size = context.ConstrainToLayout(TPresentation.Measure(context, field));
        var origin = AllocateLayoutBox(size);
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var root = ResolveId(id);
        var editorId = ResolveCachedIdentifier(root, "##editor", false);
        var arrowName = ResolveCachedIdentifier(id, "##expand", false);
        var arrowId = ResolveId(arrowName);
        var menuId = ResolveCachedIdentifier(root, "##menu", false);
        var parent = _accessibilityParent;
        var widget = _accessibilityWidget;
        var previousBlocking = _blockingKeyboardTier;
        var secondaryAction = completion?.SecondaryAction;
        // Before the first popup is created, both identifiers can be null.
        // A missing focus owner must not transfer focus into this editor.
        bool MenuHasFocus() => popup.Root is { } ownerId && _state.FocusedId == ownerId;
        var menuHadFocus = popup.Open && popup.Root is { } popupRoot && !_state.IsControlFocusLeaving(popupRoot);
        if (popup.Open && IsRegisteredMenu(popup))
            _blockingKeyboardTier = _popupTierDepth;
        using var clip = context.Clip(secondaryAction is null ? TPresentation.EditorClip(bounds) : completion!.Anchor);
        using var typography = TPresentation.BeginText(context, field);
        try
        {
            var available = IsControlEnabled && _popupTierDepth >= _blockingKeyboardTier;
            owner.Bind(this, editorId);
            if (completion is not null)
            {
                completion.EditorId = editorId;
                if (completion.FocusRequested && available)
                {
                    FocusGroupControl(editorId, keyboard: true);
                    completion.FocusRequested = false;
                }
            }
            ClaimAccessibilityField(root);
            ClaimFieldFocus(editorId, bounds);
            if (_accessibility?.Take(root, UiAccessibilityAction.Focus) is { } focus)
                ApplyAccessibilityFocus(editorId, bounds, focus);
            ApplyAccessibilityValue(root, ref text, options.MaxLength, false, bounds);
            if (!options.SplitMenuAnchors && MenuHasFocus())
                _state.FocusedId = _ownedControlFocus = editorId;
            var arrowFrame = bounds;
            if (secondaryAction is not null)
            {
                var anchor = completion!.Anchor;
                arrowFrame = new(anchor.X + 4, anchor.Y, MathF.Max(0, anchor.Width - 8), anchor.Height);
            }
            var arrowBounds = TPresentation.ExpandBounds(arrowFrame, field);
            var arrow = default(UiButtonInteraction);
            var secondaryInvoked = false;
            if (secondaryEnabled)
            {
                arrow = options.SplitMenuAnchors
                    ? ProcessSecondaryComboboxAnchor(arrowName, arrowBounds, filtered, TBehavior.TriggerActivation)
                    : ProcessButton(arrowName, arrowBounds, TBehavior.TriggerActivation);
                arrow = ApplyAccessibilityInvoke(arrowId, arrowBounds, arrow, out secondaryInvoked);
                _currentTabStops.RemoveAll(stop => stop.Id == arrowId);
            }
            else
                filtered.SecondaryAnchorPointer = default;
            if (_state.FocusedId == arrowId)
                _state.FocusedId = _ownedControlFocus = editorId;
            if (options.SplitMenuAnchors && arrow.Held && _state.ActiveId == editorId)
                _state.FocusedId = _ownedControlFocus = editorId;
            var secondaryMovesFocus = options.SplitMenuAnchors && arrow.Activated && (secondaryInvoked || HostScreenReaderEnabled);
            if (arrow.Activated && !secondaryMovesFocus)
            {
                if (options.SplitMenuAnchors)
                    _state.FocusedId = _ownedControlFocus = editorId;
                _state.ActiveId = editorId;
            }
            var layout = TPresentation.EditingLayout(context, bounds, field);
            if (options.SplitMenuAnchors)
                layout = WithMenuEditorKeyboardOptions(layout);
            if (secondaryAction is not null)
                layout = layout with { After = arrowBounds };
            layout.Validate();
            var keys = _keyEvents;
            var characters = _charEvents;
            filtered.EditorKeys.Clear();
            filtered.EditorCharacters.Clear();
            foreach (var key in keys)
                if (!primaryEnabled || (key.Key is not (UiKey.UpArrow or UiKey.DownArrow)
                    && !(popup.Open && filtered.Navigated && key.Key is UiKey.Home or UiKey.End or UiKey.PageUp or UiKey.PageDown)))
                    filtered.EditorKeys.Add(key);
            foreach (var character in characters)
                if (!(popup.Open && filtered.Navigated && character.CodePoint == ' '))
                    filtered.EditorCharacters.Add(character);
            var selectionBeforeEdit = _state.GetSelection(editorId);
            var preserveEditorUntilDismissal = popup.Open && controlledOpen is not null && field.OnMenuDismissRequest is not null &&
                _leftMousePressed && _state.ActiveId == editorId && !_state.IsControlFocusLeaving(editorId) &&
                !Contains(bounds, _mousePosition);
            var previousPointerPreserve = _pointerPressPreservesEditorFocus;
            if (preserveEditorUntilDismissal)
            {
                // The app has not decided whether this press dismisses the menu.
                CancelControlPointerFocus(restoreNavigationCursor: true);
                _pointerPressPreservesEditorFocus = true;
            }
            var editorWasComposing = options.SplitMenuAnchors && !string.IsNullOrEmpty(_imeHandler?.GetCompositionText());
            UiInputEditResult edit;
            try
            {
                _keyEvents = filtered.EditorKeys;
                _charEvents = filtered.EditorCharacters;
                // Let the popup row or embedded control finish its pointer gesture before the editor claims input again.
                var popupOwnsPointer = popup.Open && _state.ActiveId is { } active
                    && (active == popup.Root || active == popup.ContentPointerOwner);
                edit = popupOwnsPointer
                    ? EditSingleLineInput(editorId, ref text, options.MaxLength, layout, false, true, pointerPressConsumed: true)
                    : EditNavigableInput(editorId, ref text, options.MaxLength, layout, arrowId,
                        pointerPressConsumed: options.SplitMenuAnchors && arrow.Held);
            }
            finally
            {
                _keyEvents = keys;
                _charEvents = characters;
                _pointerPressPreservesEditorFocus = previousPointerPreserve;
            }
            // The editor keeps its own caret direction. When it is empty, the
            // arrow towards the preceding tokens follows the composite layout.
            var towardTokens = field.RightToLeft && text.Length == 0 ? UiKey.RightArrow : UiKey.LeftArrow;
            if (completion is not null && edit.Active && !edit.Changed && selectionBeforeEdit.Start == 0 && selectionBeforeEdit.End == 0
                && string.IsNullOrEmpty(edit.CompositionText)
                && HasTokenNavigation())
            {
                var previous = completion.PreviousGroup;
                for (var i = previous.Ids.Length - 1; i >= 0; i--)
                {
                    var index = previous.OptionIndices[i];
                    if (!selection.Selected[index] || !selection.Options[index].Enabled) continue;
                    if (popup.Open) CloseMenu(popup, restoreFocus: false);
                    FocusGroupControl(previous.Ids[i], keyboard: true);
                    edit = edit with { Active = false, FocusWithin = false };
                    break;
                }
            }
            var editedSource = text;
            var editedText = edit.Changed || text != initialText;
            var focusOutside = _state.FocusedId != editorId && !MenuHasFocus() && _state.FocusedId != root;
            if (!options.Freeform && (popup.DismissalVersion != filtered.HandledDismissalVersion
                || filtered.HadFocus && !edit.Active && focusOutside && !popup.Open))
                text = selection.Multiple ? string.Empty : selection.Text;
            var externalTextChanged = filtered.LastText is { } previousText && previousText != initialText;
            var textChanged = text != initialText || externalTextChanged;
            logical.Prepare(menuId, selection.MenuItems);
            var nativeSelected = (primaryEnabled || popup.Open) && ProcessOptionSelectionRequests(selection, logical, available);
            if (nativeSelected && !selection.Multiple)
            {
                text = selection.Text;
                if (popup.Open)
                    CloseMenu(popup, restoreFocus: options.SplitMenuAnchors);
            }
            textChanged = text != initialText || externalTextChanged;
            if (textChanged || !popup.Open)
                filtered.Navigated = false;
            var composing = editorWasComposing || !string.IsNullOrEmpty(edit.CompositionText);
            var canActivateWithEnter = primaryEnabled && edit.Active && !filtered.Navigated && !composing && !edit.HadImeCommit;
            var activateWithEnter = options.SplitMenuAnchors
                ? popup.ProcessEditorEnter(keys, canActivateWithEnter)
                : canActivateWithEnter && keys.Any(key => key.IsDown && key.Key == UiKey.Enter && key.Modifiers == 0);
            var typedCommit = !options.SplitMenuAnchors && activateWithEnter;
            if (typedCommit)
            {
                if (completion is null)
                    selection.CommitText(ref text, options.Freeform);
                else
                {
                    filtered.Filter(text);
                    var first = Array.FindIndex(filtered.Items, static item => item.Enabled);
                    if (first >= 0) filtered.Activate(first);
                }
                if (popup.Open && !selection.Multiple)
                    CloseMenu(popup, restoreFocus: true);
            }
            if (completion is not null && selection.Count != selectedBefore)
            {
                text = string.Empty;
                if (popup.Open) CloseMenu(popup, restoreFocus: true);
            }
            var expansionRequest = primaryEnabled
                ? _accessibility?.Take(root, UiAccessibilityAction.Expand) ?? _accessibility?.Take(root, UiAccessibilityAction.Collapse)
                : null;
            // Explicit expansion restores the complete collection; typed and external query edits filter it.
            if (arrow.Activated || expansionRequest is { Action: UiAccessibilityAction.Expand } && !popup.Open)
                filtered.Filter(string.Empty);
            else if (textChanged || typedCommit)
                filtered.Filter(text);
            else
                filtered.Filter(popup.IdentityItems is null ? text : filtered.CurrentFilter);
            filtered.Synchronize();
            if (popup.IdentityItems is { } previousItems && !ReferenceEquals(previousItems, filtered.Items))
                popup.ReconcileItems(previousItems, filtered.Items);
            popup.Prepare(menuId, filtered.Items);
            popup.TriggerId = root;
            popup.TriggerMenuActivationDisabled = !primaryEnabled;
            popup.FocusOwnerId = editorId;
            popup.EnterFromEditorOnTab = options.SplitMenuAnchors && primaryEnabled;
            ExposeAccessibility(root, parent, primaryEnabled ? UiAccessibilityRole.ComboBox : UiAccessibilityRole.Group, label,
                secondaryAction is null ? bounds : completion!.Anchor, primaryEnabled ? text : null,
                focusable: primaryEnabled, valuePattern: primaryEnabled, maxLength: options.MaxLength, invalid: field.Invalid);
            if (primaryEnabled)
                _accessibility?.SetSelectionPolicy(root, selection.Multiple);
            _accessibilityWidget = null;
            _accessibilityParent = root;
            ExposeAccessibility(editorId, root, UiAccessibilityRole.Edit, label, layout.InteractionBounds, text,
                maxLength: options.MaxLength, invalid: field.Invalid);
            if (secondaryAction is not null)
                completion!.SecondaryFocused = RenderAllocatedChild(_builder, secondaryAction, completion.SecondaryBounds,
                    completion.Anchor, constrainLayout : true);
            if (secondaryEnabled)
                ExposeAccessibility(arrowId, root, UiAccessibilityRole.Button, field.ExpandLabel, arrowBounds, focusable: false, valuePattern: false);
            if (!primaryEnabled)
                filtered.EditorAnchorPress = null;
            var editorAnchorActivated = primaryEnabled && (options.SplitMenuAnchors
                ? TrackMenuEditorAnchor(editorId, ref filtered.EditorAnchorPress, layout.InteractionBounds, !arrow.Hovered) || activateWithEnter
                : _leftMousePressed && Contains(layout.InteractionBounds, _mousePosition));
            var activateEditor = primaryEnabled && !typedCommit && !nativeSelected && edit.Active &&
                (options.SplitMenuAnchors ? editorAnchorActivated : !popup.Open && (editedText || editorAnchorActivated));
            var interaction = new UiButtonInteraction(arrow.Activated || activateEditor,
                edit.Hovered || options.SplitMenuAnchors && arrow.Hovered, edit.Held)
            {
                Focused = edit.Active || _state.FocusedId == editorId
            };
            var editorFocused = _state.FocusedId == editorId;
            var enteringThroughTab = popup.Open && _menuEnteringThroughTab == popup;
            var chooseFromMenu = options.SplitMenuAnchors && (secondaryMovesFocus || enteringThroughTab
                || primaryEnabled && editorFocused && !composing && !edit.HadImeCommit
                    && keys.Any(static key => key.IsDown && key.Modifiers == 0 && key.Key is UiKey.UpArrow or UiKey.DownArrow));
            if (popup.Open && editorFocused && primaryEnabled)
                _state.FocusedId = _ownedControlFocus = popup.Root;
            if (enteringThroughTab)
            {
                _state.NavCursorVisible = true;
                filtered.Navigated = true;
            }
            var popupKeys = _keyEvents;
            if (composing)
                _keyEvents = Array.Empty<UiKeyEvent>();
            else if (edit.HadImeCommit || completion is not null && typedCommit ||
                options.SplitMenuAnchors && popupKeys.Any(static key => key.IsImeAction))
            {
                var menuKeys = filtered.EditorKeys;
                menuKeys.Clear();
                foreach (var key in popupKeys)
                    if (!(edit.HadImeCommit && ImeOwnsSearchKey(key.Key, composing: false, committed: true) ||
                        key.Key == UiKey.Enter && (completion is not null && typedCommit || options.SplitMenuAnchors && key.IsImeAction)))
                        menuKeys.Add(key);
                _keyEvents = menuKeys;
            }
            string? invoked;
            try
            {
                var anchor = completion?.Anchor ?? bounds;
                invoked = RenderMenuPopup<TPresentation>(id, label, filtered.Items,
                    SelectionMenuOptions<TPresentation>(anchor.Width, field),
                    popup, anchor, interaction, filtered, controlledOpen?.Value, expansionRequest, TBehavior.OptionActivation,
                    focusOnOpen: secondaryMovesFocus ? true : null, focusedEditor: editorFocused ? editorId : null);
            }
            finally { _keyEvents = popupKeys; }
            if (options.SplitMenuAnchors && popup.Open && chooseFromMenu && MenuHasFocus())
            {
                filtered.Navigated = true;
                _state.NavCursorVisible = true;
                if (_state.ActiveId == editorId)
                {
                    _state.ActiveId = null;
                    _imeHandler?.SetCompositionOwner(null);
                }
            }
            else if ((!options.SplitMenuAnchors || !menuHadFocus || !popup.Open || editorFocused || arrow.Activated) &&
                (MenuHasFocus() || _state.FocusedId == root || editorFocused && popup.Open))
                _state.FocusedId = _ownedControlFocus = editorId;
            if (preserveEditorUntilDismissal && !popup.Open && _state.FocusedId != editorId && _state.ActiveId == editorId)
            {
                _state.ActiveId = null;
                _imeHandler?.SetCompositionOwner(null);
                edit = edit with { Active = false, FocusWithin = false };
            }
            if (completion is not null && selection.Count != selectedBefore)
            {
                text = string.Empty;
                if (popup.Open) CloseMenu(popup, restoreFocus: true);
            }
            if (invoked is not null && !selection.Multiple)
                text = selection.Text;
            if (!options.Freeform && popup.DismissalVersion != filtered.HandledDismissalVersion)
                text = selection.Multiple ? string.Empty : selection.Text;
            filtered.HandledDismissalVersion = popup.DismissalVersion;
            filtered.HadFocus = _state.ActiveId == editorId || _state.FocusedId == editorId;
            if (popup.PublishedFrame != GetFrameCount() || popup.PublishedRoot != popup.Root)
            {
                if (primaryEnabled)
                    PublishClosedOptionList(selection, logical, root, label, available);
            }
            else if (_accessibility is { } tree)
            {
                var visible = filtered.VisibleIndices;
                var visibleIndex = 0;
                for (var i = 0; i < selection.Options.Length; i++)
                {
                    if (visibleIndex < visible.Length && visible[visibleIndex] == i)
                    {
                        visibleIndex++;
                        continue;
                    }
                    tree.Add(new(logical.ItemIds[selection.MenuRow(i)], menuId, UiAccessibilityRole.Option,
                        selection.Options[i].Text, default, available && selection.Options[i].Enabled, true, false,
                        Focusable: false, ValuePattern: false)
                    {
                        Selected = selection.Selected[i]
                    });
                }
            }
            // The popup published the current projection already. Rebuild it only
            // after hidden options have been published against that same projection.
            if (completion is not null && selection.Count != selectedBefore)
                filtered.Filter(text);
            if (primaryEnabled)
            {
                _accessibility?.SetControlledElement(root, menuId);
                _accessibility?.SetControlValue(root, text);
            }
            edit = ReconcileInputEdit(editorId, text, edit, layout, editedSource: editedSource);
            _accessibility?.SetControlValue(editorId, text, edit.AccessibilityText,
                CaptureInputTextLayout(editorId, edit.AccessibilityText, layout, edit));
            TPresentation.PaintEditorField<TPresentation>(context with { MotionKey = root }, layout, edit, field, popup.Open, label);
            UpdateMenuExpansion(popup);
            filtered.LastText = text;
            return text != initialText;

            bool HasTokenNavigation()
            {
                foreach (var key in keys)
                    if (key.IsDown && key.Modifiers == 0 && (key.Key == towardTokens || key.Key == UiKey.Backspace))
                        return true;
                return false;
            }
        }
        finally
        {
            _accessibilityWidget = widget;
            _accessibilityParent = parent;
            _blockingKeyboardTier = _activeMenu is { Open: true }
                ? Math.Max(previousBlocking, _blockingKeyboardTier) : _popupTierDepth;
            FinishLayoutBox(origin, size);
        }
    }

    private UiButtonInteraction ProcessSecondaryComboboxAnchor(string id, UiRect bounds, UiFilteredOptionSelection filtered,
        UiButtonActivation activation)
    {
        var editor = _state.ExchangePopupPointer(filtered.SecondaryAnchorPointer);
        try
        {
            return ProcessControlPointer(id, bounds, activation);
        }
        finally
        {
            filtered.SecondaryAnchorPointer = _state.ExchangePopupPointer(editor);
        }
    }

    private bool TrackMenuEditorAnchor(string id, ref UiVector2? pressPosition, UiRect bounds, bool pointerAllowed)
    {
        var hovered = pointerAllowed && ItemHoverable(id, bounds, setHovered: false);
        if (_leftMousePressed)
            pressPosition = hovered ? _mousePosition : null;
        if (pressPosition is not { } press)
            return false;
        if (!_leftMouseDown && !_leftMouseReleased || MathF.Abs(_mousePosition.X - press.X) >= 3 || MathF.Abs(_mousePosition.Y - press.Y) >= 3)
        {
            pressPosition = null;
            return false;
        }
        if (!_leftMouseReleased)
            return false;
        pressPosition = null;
        return hovered;
    }
}
