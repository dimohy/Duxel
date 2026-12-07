namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal (bool Focused, bool Submit, bool Dismiss) RenderSearchBox<TPresentation>(string id, string label,
        UiBinding<string> binding, int maxLength, UiTextInputOwner owner, UiSearchBoxOptions options,
        UiButtonActivation clearPointerActivation, bool observeCommands, UiTextInputNavigation? navigation)
        where TPresentation : IUiSearchBoxPresentation
    {
        var text = UiSearchBox<TPresentation>.ValidateText(binding.Value, maxLength);
        var initial = text;
        if (_currentField is { Invalid: true })
            options = options with
            {
                Invalid = true
            };
        var context = new UiControlContext(this);
        var size = context.ConstrainToLayout(TPresentation.Measure(context, options));
        var origin = AllocateLayoutBox(size);
        var bounds = new UiRect(origin.X, origin.Y,
            TPresentation.EditorRole == UiAccessibilityRole.SearchBox ? MathF.Min(TPresentation.MaximumWidth, size.X) : size.X, size.Y);
        var root = ResolveId(id);
        var clearName = ResolveCachedIdentifier(id, "##clear", false);
        var clearId = ResolveId(clearName);
        using var clip = context.Clip(bounds);
        using var typography = TPresentation.BeginText(context, options);
        try
        {
            owner.Bind(this, root);
            ClaimAccessibilityField(root);
            ClaimFieldFocus(root, bounds);
            var focused = _state.FocusedId == root || _state.ActiveId == root || _state.FocusedId == clearId;
            bool ClearSlot(bool hasFocus, string value) => hasFocus || TPresentation.KeepClearForText && value.Length != 0;
            var clearSlot = ClearSlot(focused, text);
            var showClear = options.AfterSlot is null && !options.ReadOnly && clearSlot;
            var layout = Arrange(clearSlot);
            layout.Validate();
            var clear = default(UiButtonInteraction);
            if (showClear && layout.After is { } clearBounds)
            {
                clear = ProcessButton(clearName, clearBounds, clearPointerActivation);
                clear = ApplyAccessibilityInvoke(clearId, clearBounds, clear);
                _currentTabStops.RemoveAll(stop => stop.Id == clearId);
                if (_state.FocusedId == clearId || clear.Activated)
                {
                    _state.FocusedId = _ownedControlFocus = root;
                    // The clear button retains the opening press until release.
                    if (clear.Activated && !(clearPointerActivation == UiButtonActivation.Press
                        && _leftMouseDown && _state.ActiveId == clearId))
                        _state.ActiveId = root;
                }
            }
            var clearOwnsPress = clear.Activated && clearPointerActivation == UiButtonActivation.Press
                && clear.Hovered && _leftMousePressed;
            RestoreTextInputPosition(navigation, root, text);
            UiInputEditResult edit;
            bool down;
            using (var preview = PreviewTextInputDown(root, navigation))
            {
                down = preview.Taken;
                edit = EditNavigableInput(root, ref text, maxLength, layout, clearId, pointerPressConsumed: clearOwnsPress);
            }
            var editedSource = text;
            if (clear.Activated)
                text = string.Empty;
            if (text != initial)
            {
                binding.Value = text;
                text = UiSearchBox<TPresentation>.ValidateText(binding.Value, maxLength);
            }
            focused = edit.Active || _state.FocusedId == root;
            clearSlot = ClearSlot(focused, text);
            showClear = options.AfterSlot is null && !options.ReadOnly && clearSlot;
            var finalLayout = Arrange(clearSlot);
            finalLayout.Validate();
            edit = ReconcileInputEdit(root, text, edit, preserveHistory: clear.Activated && text != initial,
                editedSource: editedSource, searchLayout: finalLayout) with
            {
                FocusWithin = _state.FocusedId == root
            };
            TPresentation.Paint(context, finalLayout, edit, options, clear, showClear);
            ExposeAccessibility(root, _accessibilityParent, TPresentation.EditorRole, label, bounds, edit.AccessibilityText?.Content.Text ?? text,
                options.ReadOnly, maxLength, invalid: options.Invalid, textInfo: edit.AccessibilityText,
                textLayout: CaptureInputTextLayout(root, edit.AccessibilityText, finalLayout, edit));
            if (options.BeforeSlot is { } before && finalLayout.Before is { } leading)
                RenderAdornment(before, leading, edit, before: true);
            if (options.AfterSlot is { } after && finalLayout.After is { } trailing)
                RenderAdornment(after, trailing, edit, before: false);
            if (showClear && finalLayout.After is { } finalClear)
            {
                var widget = _accessibilityWidget;
                try
                {
                    _accessibilityWidget = null;
                    ExposeAccessibility(clearId, root, UiAccessibilityRole.Button, options.ClearLabel, finalClear,
                        focusable: false, valuePattern: false);
                }
                finally { _accessibilityWidget = widget; }
            }
            var submit = false;
            var dismiss = false;
            if (observeCommands && focused && IsControlEnabled && !edit.HadImeCommit && string.IsNullOrEmpty(edit.CompositionText))
                foreach (var key in _keyEvents)
                {
                    if (!key.IsDown || key.Modifiers != KeyModifiers.None)
                        continue;
                    submit |= key.Key == UiKey.Enter;
                    dismiss |= key.Key == UiKey.Escape;
                }
            RememberTextInputPosition(navigation, root, text);
            ObserveTextInputNavigation(navigation, root, layout.InteractionBounds, down && !edit.HadImeCommit);
            if (navigation is { WasFocused: true } && text.Length > initial.Length)
                navigation.Activate(UiTextInputActivation.TextGrowth);
            return (focused, submit, dismiss);
        }
        finally { FinishLayoutBox(origin, size); }

        UiInputLayout Arrange(bool clearSlot)
        {
            var layout = TPresentation.Arrange(context, bounds, options, clearSlot);
            if (options.Configuration is not { EditingOptions: var input })
                return layout;
            return layout with { Options = input with
            {
                Flags = layout.Options.Flags,
                Placeholder = layout.Options.Placeholder,
                Invalid = layout.Options.Invalid,
                ImeOwnsSearchKeys = layout.Options.ImeOwnsSearchKeys
            } };
        }

        void RenderAdornment(UiInputSlot slot, UiRect slotBounds, UiInputEditResult state, bool before)
        {
            var enabled = IsControlEnabled;
            if (TPresentation.SlotColor(context, options, state, before) is not { } color)
            {
                RenderInteractiveLayoutSlot(slot.Content, slotBounds, root, enabled);
                return;
            }
            using var defaults = BeginTextDefaults(new(Color: color));
            PushStyleColor(UiStyleColor.Text, color);
            try { RenderInteractiveLayoutSlot(slot.Content, slotBounds, root, enabled); }
            finally { PopStyleColor(); }
        }
    }

    private UiInputEditResult ReconcileInputEdit(string id, string text, UiInputEditResult edit, bool preserveHistory = false,
        string? editedSource = null, UiInputLayout? searchLayout = null)
    {
        editedSource ??= edit.Text;
        if (text == editedSource)
            return edit;
        // An accepted auxiliary edit must not be mistaken for an external model replacement.
        var previous = preserveHistory ? editedSource : text;
        var buffer = _state.GetEditBuffer(id, previous);
        buffer.Sync(text);
        _state.GetHistory(id, previous).Push(text);
        _state.SetSelection(id, new(text.Length, text.Length));
        _state.SetCursor(id, text.Length);
        _state.SetScrollX(id, 0);
        var projection = searchLayout.HasValue ? buffer.GetDisplayProjection(text) : null;
        var rendered = projection?.Text ?? text;
        var caret = projection?.Display(text.Length) ?? text.Length;
        var align = searchLayout is { AlignTextRight: true } layout
            ? MathF.Max(0, layout.Content.Width - MeasureTextWidth(rendered, rendered.Length)) : 0;
        return edit with
        {
            Text = rendered,
            CaretIndex = caret,
            Selection = new(caret, caret),
            ScrollX = 0,
            AlignmentOffset = align,
            LineLayout = null,
            CompositionLayout = null,
            DisplayProjection = projection,
            AccessibilityText = CaptureAccessibilityText(id, text, text.Length, text.Length,
                projection: searchLayout is { Options.PublishDisplayText: true } ? projection : null)
        };
    }
}
