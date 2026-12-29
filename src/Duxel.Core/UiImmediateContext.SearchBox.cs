namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal (bool Focused, bool Submit, bool Dismiss) RenderSearchBox<TPresentation>(string id, string label,
        UiBinding<string> binding, int maxLength, UiTextInputOwner owner, UiSearchBoxOptions options,
        UiButtonActivation clearPointerActivation, bool observeCommands, UiTextInputNavigation? navigation)
        where TPresentation : IUiSearchBoxPresentation
    {
        var text = UiSearchBox<TPresentation>.ValidateText(binding.Value, maxLength, options.PreserveLineBreaks);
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
        using var clip = context.Clip(TPresentation.PaintBounds(bounds));
        using var typography = TPresentation.BeginText(context, options);
        using var textGeometry = BeginTextEditorGeometry(options.TextGeometricTransform
            ?? options.Configuration?.EditingOptions.TextGeometricTransform);
        using var shaping = BeginEditorShaping(options.Configuration?.EditingOptions.Shaping ?? options.Shaping);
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
                clear = ProcessSearchClear(root, clearName, clearId, clearBounds, clearPointerActivation);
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
                text = UiSearchBox<TPresentation>.ValidateText(binding.Value, maxLength, options.PreserveLineBreaks);
            }
            var cleared = clear.Activated && text.Length == 0;
            var clearedComposition = cleared && !string.IsNullOrEmpty(edit.CompositionText);
            if (cleared)
            {
                if (clearedComposition || !string.IsNullOrEmpty(_imeHandler?.GetCompositionText()))
                    _imeHandler?.DiscardComposition(root);
                CancelTextKeyboardAction(root);
            }
            else
                UseAcceptedTextKeyboardQuery(root, text);
            focused = edit.Active || _state.FocusedId == root;
            clearSlot = ClearSlot(focused, text);
            showClear = options.AfterSlot is null && !options.ReadOnly && clearSlot;
            var finalLayout = Arrange(clearSlot);
            finalLayout.Validate();
            edit = ReconcileInputEdit(root, text, edit, finalLayout, preserveHistory: clear.Activated && text != initial,
                editedSource: editedSource, clearedComposition: clearedComposition) with
            {
                FocusWithin = _state.FocusedId == root,
                ExternalInteractions = ObserveTextInteraction(owner.Interaction, root, edit.Hovered),
            };
            finalLayout.Options.ScrollState?.Publish(edit.ScrollX, edit.MaximumScrollX, finalLayout.Content.Width);
            TPresentation.Paint(context, finalLayout, edit, options, clear, showClear);
            ExposeAccessibility(root, _accessibilityParent, TPresentation.EditorRole, label, bounds, edit.AccessibilityText?.Content.Text ?? text,
                options.ReadOnly, maxLength, invalid: options.Invalid, textInfo: edit.AccessibilityText,
                textLayout: CaptureInputTextLayout(root, edit.AccessibilityText, finalLayout, edit),
                acceptsLineBreaks: options.PreserveLineBreaks, itemStatus: navigation?.ItemStatus);
            if (options.BeforeSlot is { } before && finalLayout.Before is { } leading)
                RenderAdornment(before, leading, edit, before: true);
            if (options.AfterSlot is { } after && finalLayout.After is { } trailing)
                RenderAdornment(after, trailing, edit, before: false);
            if (showClear && finalLayout.After is { } finalClear)
                ExposeSearchClear(root, clearId, options.ClearLabel, finalClear);
            var submit = false;
            var dismiss = false;
            if (observeCommands && focused && IsControlEnabled && !edit.HadImeCommit && string.IsNullOrEmpty(edit.CompositionText))
                foreach (var key in _keyEvents)
                {
                    if (!key.IsDown || key.Modifiers != KeyModifiers.None)
                        continue;
                    submit |= key.Key == UiKey.Enter && options.KeyboardOptions?.HasAction != true;
                    dismiss |= key.Key == UiKey.Escape;
                }
            RememberTextInputPosition(navigation, root, text);
            ObserveTextInputNavigation(navigation, root, layout.InteractionBounds, down && !edit.HadImeCommit);
            ObserveTextGrowth(navigation, root, initial.Length, text.Length);
            return (focused, submit, dismiss);
        }
        finally { FinishLayoutBox(origin, size); }

        UiInputLayout Arrange(bool clearSlot)
        {
            var layout = AlignEditorPlaceholder(TPresentation.Arrange(context, bounds, options, clearSlot));
            var input = options.Configuration?.EditingOptions ?? layout.Options;
            return layout with { Options = input with
            {
                Flags = layout.Options.Flags,
                Placeholder = layout.Options.Placeholder,
                Invalid = layout.Options.Invalid,
                ImeOwnsSearchKeys = layout.Options.ImeOwnsSearchKeys,
                ScrollState = options.ScrollState,
                KeyboardOptions = options.KeyboardOptions,
                DisplayTransformation = options.DisplayTransformation ?? input.DisplayTransformation,
                PreserveLineBreaks = options.PreserveLineBreaks,
                PublishDisplayText = options.PreserveLineBreaks || input.PublishDisplayText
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

    private UiButtonInteraction ProcessSearchClear(string editor, string name, string id, UiRect bounds, UiButtonActivation activation)
    {
        var pointer = ProcessControlPointer(name, bounds, activation, retainedTextInput: editor);
        var clear = ApplyAccessibilityInvoke(id, bounds, ProcessControlKeyboard<ActionControlKeys>(bounds, pointer));
        _currentTabStops.RemoveAll(stop => stop.Id == id);
        if (_state.FocusedId == id || clear.Activated)
        {
            _state.FocusedId = _ownedControlFocus = editor;
            // Leave pointer capture on the button until release.
            if (clear.Activated && !(activation == UiButtonActivation.Press && _leftMouseDown && _state.ActiveId == id))
                _state.ActiveId = editor;
        }
        return clear;
    }

    private void ExposeSearchClear(string editor, string id, string label, UiRect bounds)
    {
        var widget = _accessibilityWidget;
        try
        {
            _accessibilityWidget = null;
            ExposeAccessibility(id, editor, UiAccessibilityRole.Button, label, bounds, focusable: false, valuePattern: false);
        }
        finally { _accessibilityWidget = widget; }
    }

    internal UiInputEditResult ReconcileInputEdit(string id, string text, UiInputEditResult edit, in UiInputLayout layout,
        bool preserveHistory = false, string? editedSource = null, bool clearedComposition = false)
    {
        editedSource ??= edit.Text;
        if (text == editedSource && !clearedComposition)
            return edit;
        // An accepted auxiliary edit must not be mistaken for an external model replacement.
        var previous = preserveHistory ? editedSource : text;
        var buffer = _state.GetEditBuffer(id, previous);
        buffer.Sync(text);
        _state.GetHistory(id, previous).Push(text);
        _state.SetSelection(id, new(text.Length, text.Length));
        _state.SetCursor(id, text.Length);
        _state.SetScrollX(id, 0);
        var projection = buffer.SingleLineProjection(text, this);
        var rendered = projection?.Text ?? text;
        var caret = projection?.Display(text.Length) ?? text.Length;
        var line = buffer.SingleLine;
        line.SetViewportWidth(layout.Content.Width);
        buffer.PrepareSingleLine(this, text);
        var advance = InputRunAdvance(line, rendered, null);
        return edit with
        {
            Text = rendered,
            CaretIndex = caret,
            Selection = new(caret, caret),
            ScrollX = 0,
            MaximumScrollX = MathF.Max(0, advance - layout.Content.Width),
            AlignmentOffset = line.HasParagraphFormatting ? 0 : layout.TextAlignmentOffset(advance),
            TextAdvance = advance,
            LineShapeRevision = line.ShapeRevision,
            LineLayout = line.Geometry is not null || line.StyledLines is not null ? line : null,
            CompositionText = clearedComposition ? null : edit.CompositionText,
            CompositionWidth = clearedComposition ? 0 : edit.CompositionWidth,
            CompositionCaretOffset = clearedComposition ? 0 : edit.CompositionCaretOffset,
            CompositionLayout = null,
            DisplayProjection = projection,
            AccessibilityText = CaptureAccessibilityText(id, text, text.Length, text.Length,
                projection: layout.Options.PublishDisplayText ? projection : null, projectedCaret: caret)
        };
    }
}
