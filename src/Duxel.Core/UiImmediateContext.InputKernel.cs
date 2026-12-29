namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal bool HasTextInputLayoutFocus(string id)
    {
        var resolved = ResolveId(id);
        return _state.ActiveId == resolved || _textContextMenu?.Editor == resolved ||
            !_state.PopupKeyboardSuppressed && _popupTierDepth >= _blockingKeyboardTier &&
            _accessibility?.HasPendingAction(resolved, UiAccessibilityAction.Focus) == true;
    }

    internal bool HasTextInputLayoutComposition(string id) =>
        _state.ActiveId == ResolveId(id) && _imeHandler?.GetCompositionText() is { Length: > 0 };

    public bool InputText<TBehavior, TPresentation>(string label, ref string value, int maxLength, float width = 0, UiTextInputOwner? owner = null)
        where TBehavior : IUiTextInputBehavior where TPresentation : IUiInputPresentation =>
        InputText<TBehavior, TPresentation>(label, label, ref value, maxLength, width, owner);

    internal bool InputText<TBehavior, TPresentation>(string id, string label, ref string value, int maxLength, float width, UiTextInputOwner? owner)
        where TBehavior : IUiTextInputBehavior where TPresentation : IUiInputPresentation =>
        InputText<TBehavior, TPresentation>(id, label, ref value, maxLength, width, owner, default);

    public bool InputText<TBehavior, TPresentation>(string label, ref string value, int maxLength, UiInputOptions options, float width = 0, UiTextInputOwner? owner = null)
        where TBehavior : IUiTextInputBehavior where TPresentation : IUiInputPresentation =>
        InputText<TBehavior, TPresentation>(label, label, ref value, maxLength, width, owner, options);

    public bool InputText<TBehavior, TPresentation>(string label, ref string value, int maxLength, UiInputOptions options, float width, bool constrainLayout, UiTextInputOwner? owner = null)
        where TBehavior : IUiTextInputBehavior where TPresentation : IUiInputPresentation =>
        InputText<TBehavior, TPresentation>(label, label, ref value, maxLength, width, owner, options, null, constrainLayout);

    internal bool InputText<TBehavior, TPresentation>(string id, string label, ref string value, int maxLength, float width, UiTextInputOwner? owner, UiInputOptions options, UiInputChildren? children = null, bool constrainLayout = false)
        where TBehavior : IUiTextInputBehavior where TPresentation : IUiInputPresentation
    {
        options.Validate();
        if (options.PreserveLineBreaks && !options.ObscuredText)
            options = options with { PublishDisplayText = true };
        if (_currentField is { Invalid: true } || options.ValidationState?.Value == true)
            options = options with
            {
                Invalid = true
            };
        var before = children?.Before;
        var after = children?.After;
        if ((before.HasValue || after.HasValue) && !TPresentation.SupportsChildren)
            throw new NotSupportedException("This input presentation does not support child slots.");
        if (before.HasValue && options.ContentBefore is not null || after.HasValue && options.ContentAfter is not null)
            throw new InvalidOperationException("A slot cannot contain both text data and an owned child.");
        label ??= "Input";
        id ??= label;
        value ??= string.Empty;
        if (maxLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxLength), "Max length must be positive.");
        if (!float.IsFinite(width) || width < 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        owner?.Validate();
        var context = new UiControlContext(this);
        using var textMotion = BeginEditorTextMotion(options.TextMotion);
        using var typography = TPresentation.BeginText<TPresentation>(context, options);
        using var textGeometry = BeginTextEditorGeometry(options.TextGeometricTransform);
        using var shaping = BeginEditorShaping(options.Shaping);
        var displayLabel = GetDisplayLabel(label);
        var local = MeasureInputLocal<TPresentation>(context, displayLabel, width, options, children, constrainLayout);
        var position = AdvanceCursor(local.Size);
        var layout = AlignEditorPlaceholder(TPresentation.Place(context, local, position)) with
        {
            Options = options
        };
        if (_anchoredMenuEditorCapture is not null)
            layout = WithMenuEditorKeyboardOptions(layout);
        layout.Validate();
        if (constrainLayout && layout.Size != local.Size)
            throw new InvalidOperationException("Input placement changed the assigned control size.");
        var resolvedId = ResolveId(id);
        var obscured = options.ObscuredText;
        var exposesText = !obscured && TBehavior.AccessibilityValue;
        owner?.Bind(this, resolvedId);
        ClaimAccessibilityField(resolvedId);
        var accessibilityParent = _accessibilityParent;
        _accessibilityParent = resolvedId;
        try
        {
            ClaimFieldFocus(resolvedId, layout.InteractionBounds);
            TPresentation.PaintBeforeEdit(context, displayLabel, layout);
            if (!before.HasValue && !after.HasValue)
            {
                var plain = TBehavior.Process(context, resolvedId, ref value, maxLength, layout);
                ObserveAnchoredMenuEditor(resolvedId, layout, plain.HadImeCommit);
                plain = plain with { ExternalInteractions = ObserveTextInteraction(owner?.Interaction, resolvedId, plain.Hovered) };
                options.ScrollState?.Publish(plain.ScrollX, plain.MaximumScrollX, layout.Content.Width);
                TPresentation.Paint(context, displayLabel, layout, plain);
                ObserveInputTextLayout(layout, plain);
                if (plain.IsAutofilled && IsPresentationPass)
                    TPresentation.PaintAutofillHighlight(context, layout);
                ExposeAccessibility(resolvedId, accessibilityParent, options.EditorRole ?? UiAccessibilityRole.Edit, label, layout.Field,
                    obscured ? null : plain.AccessibilityText?.Content.Text ?? value,
                    (options.Flags & UiInputTextFlags.ReadOnly) != 0, maxLength, TBehavior.AccessibilityFocus, exposesText,
                    invalid: options.Invalid, textInfo: exposesText ? plain.AccessibilityText : null,
                    textLayout: exposesText ? CaptureInputTextLayout(resolvedId, plain.AccessibilityText, layout, plain) : null,
                    hint: options.AccessibilityHint ?? options.Placeholder, isPassword: obscured, validationMessage: options.ValidationMessage,
                    acceptsLineBreaks: options.PreserveLineBreaks, required: options.Required);
                return plain.Changed;
            }
            var deferred = BeginInputSlotCapture();
            var completed = false;
            try
            {
                var beforeFocused = before is { } beforeSlot && RenderAllocatedChild(deferred, beforeSlot.Content, layout.Before!.Value, layout.Field);
                var edit = TBehavior.Process(context, resolvedId, ref value, maxLength, layout);
                var afterFocused = after is { } afterSlot && RenderAllocatedChild(deferred, afterSlot.Content, layout.After!.Value, layout.Field);
                ObserveAnchoredMenuEditor(resolvedId, layout, edit.HadImeCommit);
                var focusWithin = beforeFocused || afterFocused;
                edit = edit with
                {
                    FocusWithin = focusWithin,
                    Held = edit.Held || (focusWithin && _leftMouseDown),
                    ExternalInteractions = ObserveTextInteraction(owner?.Interaction, resolvedId, edit.Hovered)
                };
                options.ScrollState?.Publish(edit.ScrollX, edit.MaximumScrollX, layout.Content.Width);
                TPresentation.Paint(context, displayLabel, layout, edit);
                ObserveInputTextLayout(layout, edit);
                ExposeAccessibility(resolvedId, accessibilityParent, options.EditorRole ?? UiAccessibilityRole.Edit, label, layout.Field,
                    obscured ? null : edit.AccessibilityText?.Content.Text ?? value,
                    (options.Flags & UiInputTextFlags.ReadOnly) != 0, maxLength, TBehavior.AccessibilityFocus, exposesText,
                    invalid: options.Invalid, textInfo: exposesText ? edit.AccessibilityText : null,
                    textLayout: exposesText ? CaptureInputTextLayout(resolvedId, edit.AccessibilityText, layout, edit) : null,
                    hint: options.AccessibilityHint ?? options.Placeholder, isPassword: obscured, validationMessage: options.ValidationMessage,
                    acceptsLineBreaks: options.PreserveLineBreaks, required: options.Required);
                _builder.AppendDeferredFrom(deferred);
                completed = true;
                if (edit.IsAutofilled && IsPresentationPass)
                    TPresentation.PaintAutofillHighlight(context, layout);
                return edit.Changed;
            }
            finally { EndInputSlotCapture(deferred, completed); }
        }
        finally { _accessibilityParent = accessibilityParent; }
    }

    private UiInteraction ObserveTextInteraction(UiControlInteraction? tracker, string id, bool hovered)
    {
        if (tracker is null)
            return UiInteraction.None;
        ref var contact = ref _state.TouchTextSelection;
        var held = _leftMouseDown && !_leftMouseReleased && (_state.OwnsTextDrag(id)
            || contact.Owner == id && contact.Phase != UiTouchTextPhase.Idle);
        // The editor prepares a touch selection before a new tap commits its focus interaction.
        var focusPending = _leftMouseDown && KeepTouchTextViewport(id) && !tracker.IsLocallyFocused;
        return tracker.Update(this, new(false, hovered, held) { Focused = _state.FocusedId == id && !focusPending },
            IsControlEnabled);
    }
    internal bool LegacyInputSelectAllOnFocus => CurrentTextFieldSkin.SelectAllOnFocus;
    internal UiInputLayout MeasureContextInput(string displayLabel, float requestedWidth)
    {
        var textSize = MeasureTextInternal(displayLabel, _textSettings, _lineHeight);
        var inputTextLineHeight = GetTextLineHeight();
        var frameHeight = MathF.Max(GetFrameHeight(), CurrentTextFieldSkin.MinimumHeight);
        var height = MathF.Max(textSize.Y, frameHeight);
        var hasLabel = !string.IsNullOrEmpty(displayLabel);
        var labelWidth = hasLabel ? textSize.X + ItemSpacingX : 0f;
        var availableWidth = GetContentRegionAvail().X;
        var defaultInputWidth = float.IsFinite(availableWidth) && availableWidth > 0f
            ? MathF.Max(1f, availableWidth - labelWidth)
            : InputWidth;
        var inputWidth = ResolveItemWidth(requestedWidth > 0 ? requestedWidth : defaultInputWidth);
        var totalSize = new UiVector2(labelWidth + inputWidth, height);
        var field = new UiRect(labelWidth, (height - frameHeight) * .5f, inputWidth, frameHeight);
        return new(totalSize, field, new(field.X + 6, field.Y + (frameHeight - inputTextLineHeight) * .5f, MathF.Max(0, inputWidth - 12), inputTextLineHeight),
            new(0, (height - textSize.Y) * .5f), inputTextLineHeight);
    }
    internal UiInputLayout ArrangeContextInput(in UiInputLayout local, UiVector2 allocatedSize)
    {
        var field = local.Field with
        {
            Y = 0,
            Width = MathF.Max(0, allocatedSize.X - local.Field.X),
            Height = allocatedSize.Y
        };
        return local with
        {
            Size = allocatedSize,
            Field = field,
            Content = new(field.X + 6, (field.Height - local.LineHeight) / 2, MathF.Max(0, field.Width - 12), local.LineHeight),
            LabelPosition = local.LabelPosition with
            {
                Y = local.LabelPosition.Y + (allocatedSize.Y - local.Size.Y) / 2
            }
        };
    }
    internal UiInputLayout PlaceContextInput(in UiInputLayout local, UiVector2 origin) => local.At(origin);

    internal UiInputEditResult EditSingleLineInput(string id, ref string value, int maxLength, in UiInputLayout layout, bool selectAllOnFocus)
        => EditSingleLineInput(id, ref value, maxLength, layout, selectAllOnFocus, false);

    internal UiInputEditResult EditSingleLineInput(string id, ref string value, int maxLength, in UiInputLayout layout,
        bool selectAllOnFocus, bool keepFocus, bool pointerPressConsumed = false)
    {
        EnsureNotMeasuring();
        if (maxLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxLength));
        if (_accessibility?.Take(id, UiAccessibilityAction.Focus) is { } focusRequest)
        {
            ApplyAccessibilityFocus(id, layout.InteractionBounds, focusRequest);
            if (focusRequest.Result == UiAccessibilityResult.Success)
            {
                _accessibility.ClearInputTextScroll(id);
                _state.ActiveId = id;
                ResetCaretBlink();
            }
        }
        var readOnly = (layout.Options.Flags & UiInputTextFlags.ReadOnly) != 0;
        selectAllOnFocus |= (layout.Options.Flags & UiInputTextFlags.AutoSelectAll) != 0;
        var buffer = _state.GetEditBuffer(id, value);
        buffer.SingleLine.SetViewportWidth(layout.Content.Width);
        var obscured = layout.Options.ObscuredText;
        var secureEditor = obscured ? buffer : null;
        buffer.ConfigureObfuscation(layout.Options);
        var displayChanged = buffer.ConfigureDisplayTransformation(layout.Options);
        buffer.ConfigureInputTransformation(layout.Options.InputRules, layout.Options.InputTransformation, maxLength);
        var text = buffer.Text;
        if (obscured)
            _state.ClearTextHistory(id);
        var history = obscured ? null : _state.GetHistory(id, text);
        var accessibilityChanged = !obscured && ApplyAccessibilityValue(id, ref value, maxLength, readOnly, layout.Field, editor: buffer);
        if (accessibilityChanged)
        {
            buffer.Sync(value);
            text = buffer.Text;
            history!.Push(text);
        }
        var selection = _state.GetSelection(id);

        var inputRect = layout.InteractionBounds;
        var hovered = ItemHoverable(id, inputRect);
        var visibleInput = IntersectRect(CurrentClipRect, inputRect);
        var handlePointer = layout.Options.TouchSelectionHandles && TouchTextHandleOwnsPointer(id, text);
        var dragAvailable = IsControlEnabled && !_layoutPointerBlocked
            && visibleInput.Width > 0 && visibleInput.Height > 0 && layout.Content.Width > 0
            && _blockingKeyboardTier <= _popupTierDepth
            && !IsMouseOverHigherTierPopup(handlePointer ? _state.TouchTextSelection.HandleTier : _popupTierDepth)
            && (_popupTierDepth != 0 || !IsMouseOverAnyOpenMenuPopup());
        if (layout.Options.BeginEditing && dragAvailable && !readOnly && _state.ActiveId != id)
        {
            FocusGroupControl(id, keyboard: true, preserveFocusIndicator: true);
            _state.ActiveId = id;
            _fieldFocusedControlId = id;
            if (selectAllOnFocus)
                selection = new(0, text.Length);
            ResetCaretBlink();
        }
        if (!dragAvailable)
            _state.ReleaseTextDrag(id);
        var caretIndex = buffer.SnapTextElement(ClampCaret(text, _state.GetCursor(id, text.Length)));
        if (!obscured)
        {
            ApplyAccessibilityTextSelection(id, buffer, layout.Field, ref caretIndex, ref selection);
            accessibilityChanged |= ApplyAccessibilityTextEdit(id, buffer, ref text, ref caretIndex, ref selection, layout.EditingBounds, maxLength, readOnly);
        }
        var pointerSourcePreedit = _state.ActiveId == id && !readOnly ? _imeHandler?.GetCompositionText() : null;
        var pointerPreedit = buffer.VisualComposition(pointerSourcePreedit, this);
        var now = _state.TimeSeconds;
        if (buffer.RevealDeadline > 0 && (now >= buffer.RevealDeadline || _state.ActiveId != id
            || !IsHostWindowActive || !IsControlEnabled || _leftMousePressed || !string.IsNullOrEmpty(pointerPreedit)))
            buffer.HideTypedElement();
        if (!string.IsNullOrEmpty(pointerPreedit))
        {
            selection = ClampSelection(selection, text.Length, caretIndex);
            NormalizeSingleLineElements(buffer, ref caretIndex, ref selection);
        }
        var pointerComposition = string.IsNullOrEmpty(pointerPreedit) ? null
            : PrepareInputComposition(buffer, text, selection, caretIndex, pointerSourcePreedit!, buffer.VisualText(text, this),
                SingleLineProjectedCaret(buffer, text, caretIndex), pointerPreedit);
        var initialCaretIndex = caretIndex;
        var caretMoved = false;
        var suggestTouchSelection = false;
        var supportsSmartSelection = !obscured && layout.Options.PresentationData is IUiTextContextMenuPresentation;
        var scrollX = _state.GetScrollX(id);
        var initialScrollX = scrollX;
        var contextTrigger = layout.Options.PresentationData is IUiTextContextMenuPresentation && !pointerPressConsumed
            && string.IsNullOrEmpty(pointerPreedit)
            ? GetTextContextTrigger(id, hovered, dragAvailable, visibleInput) : TextContextTrigger.None;
        UiRect contextAnchor = default;
        if (contextTrigger != TextContextTrigger.None)
        {
            buffer.HideTypedElement();
            var display = buffer.VisualText(text, this);
            buffer.PrepareSingleLine(this, text);
            var anchorCaret = SingleLineProjectedCaret(buffer, text, caretIndex);
            var origin = layout.Content.X - scrollX;
            if (!buffer.SingleLine.HasParagraphFormatting && (layout.AlignTextRight || layout.CenterText))
                origin += layout.TextAlignmentOffset(InputRunAdvance(buffer.SingleLine, display, null));
            if (contextTrigger == TextContextTrigger.Keyboard)
            {
                var x = origin + (buffer.SingleLine.Geometry is not null ? buffer.SingleLine.X(anchorCaret) : MeasureTextWidth(display, anchorCaret));
                contextAnchor = ContextMenuCaretAnchor(x, layout.Content.Y, layout.LineHeight, visibleInput);
            }
            else if (!selection.HasSelection)
            {
                caretIndex = GetSingleLineElementHit(buffer, text, origin, layout.Options.UseParagraphCaretNavigation);
                selection = new(caretIndex, caretIndex);
            }
        }
        var desktopMenu = ProcessTextMenus(id, buffer, text, selection, visibleInput, readOnly, obscured,
                layout.Options.GeneratePassword ? null : layout.Options.AutofillHint,
                layout.Options.PresentationData, contextTrigger, contextAnchor,
                layout.Options.TouchSelectionHandles && !pointerPressConsumed, out var toolbarPointer, out var toolbarAction,
                out var processingAction);
        if (!desktopMenu && !toolbarPointer && toolbarAction == UiTextEditCommand.None && !pointerPressConsumed && layout.Options.AutofillSuggestionLabel is not null)
            toolbarPointer = TakeAutofillSuggestionInput(id, layout.Options.AutofillHint, obscured, text,
                !readOnly && !selection.HasSelection && string.IsNullOrEmpty(pointerPreedit), out toolbarAction, layout.Options.GeneratePassword);
        var pointerPressed = _leftMousePressed && !pointerPressConsumed && !toolbarPointer && !desktopMenu;
        var editorPressed = false;
        if (pointerPressed && !(handlePointer && dragAvailable && BeginTouchTextHandleDrag(id, selection)))
        {
            if (hovered)
            {
                editorPressed = true;
                var newlyFocused = _state.ActiveId != id;
                _state.ActiveId = id;
                if (dragAvailable)
                {
                    _state.SetPointerControlFocus(id);
                    ObserveControlFocus(id);
                }
                _state.PendingTextInputFocusId = null;
                var originX = layout.Content.X - scrollX;
                if (layout.AlignTextRight || layout.CenterText)
                {
                    var display = buffer.VisualText(text, this);
                    buffer.PrepareSingleLine(this, text);
                    var pointerAdvance = InputRunAdvance(buffer.SingleLine, display, pointerComposition);
                    if (!buffer.SingleLine.HasParagraphFormatting)
                        originX += layout.TextAlignmentOffset(pointerAdvance);
                }
                var caret = GetSingleLineElementHit(buffer, text, originX, layout.Options.UseParagraphCaretNavigation, pointerComposition);
                var touchOnText = layout.Options.TouchSelectionHandles && IsTouchContact
                    && _mousePosition.Y >= layout.Content.Y && _mousePosition.Y < layout.Content.Y + layout.Content.Height
                    && _mousePosition.X >= originX && _mousePosition.X < originX
                        + InputRunAdvance(buffer.SingleLine, buffer.VisualText(text, this), pointerComposition);
                if (!layout.Options.TouchSelectionHandles || !BeginTouchTextPress(id, dragAvailable, text, caret, touchOnText))
                {
                    if (dragAvailable && _leftMouseDown && !_leftMouseReleased)
                        _state.BeginTextDrag(id);
                    ApplySingleLineClick(id, text, caretIndex, ref caret, ref selection, secureEditor);
                    if (newlyFocused && selectAllOnFocus)
                    {
                        selection = new UiTextSelection(0, text.Length);
                        caret = text.Length;
                    }
                    else
                        TrackSmartMouseSelection(id, text, selection, supportsSmartSelection && dragAvailable && _state.WidgetClickCount is 2 or 3);
                    caretIndex = caret;
                    caretMoved = true;
                    _state.SetCursor(id, caretIndex);
                }
            }
            else if (!_pointerPressPreservesEditorFocus && _state.ActiveId == id && _fieldFocusedControlId != id && _accessibilityFocus != id)
            {
                _state.ActiveId = null;
                _state.PendingTextInputFocusId = null;
                _imeHandler?.SetCompositionOwner(null);
            }
        }

        var active = _state.ActiveId == id || desktopMenu && _textContextMenu?.Editor == id;
        if (active && !IsControlEnabled)
        {
            _state.ActiveId = null;
            _state.PendingTextInputFocusId = null;
            _imeHandler?.SetCompositionOwner(null);
            active = false;
        }
        ObserveSoftwareKeyboardTap(id, editorPressed, active && !readOnly && !desktopMenu && !toolbarPointer
            && dragAvailable && hovered);
        var changed = accessibilityChanged;
        var historyChanged = false;
        selection = ClampSelection(selection, text.Length, caretIndex);
        NormalizeSingleLineElements(buffer, ref caretIndex, ref selection);

        var committedText = desktopMenu ? null : _imeHandler?.ConsumeCommittedText(id);
        var keyboardOptions = layout.Options.KeyboardOptions;
        var imeOwnsKeys = layout.Options.ImeOwnsSearchKeys || keyboardOptions?.HasAction == true;
        var imeComposing = imeOwnsKeys && !string.IsNullOrEmpty(pointerPreedit);
        var hadImeCommit = !string.IsNullOrEmpty(committedText);
        if (IsControlEnabled && !readOnly && !string.IsNullOrEmpty(committedText))
        {
            var committedInsert = SanitizeText(committedText, false, buffer);
            if (!string.IsNullOrEmpty(committedInsert))
            {
                if (InsertSingleLineText(ref buffer, ref text, ref caretIndex, ref selection, committedInsert, maxLength,
                    reveal: active))
                {
                    changed = true;
                    CompleteSingleLineInsertion(buffer, text, ref caretIndex, ref selection);
                }
            }
        }

        if (active && !changed && string.IsNullOrEmpty(pointerPreedit) && processingAction is not null)
            RunTextProcessingAction(processingAction, buffer, text, selection, readOnly, obscured);

        if (active && toolbarAction != UiTextEditCommand.None && !changed && string.IsNullOrEmpty(pointerPreedit))
        {
            var edited = RunTextMenuCommand(id, toolbarAction, buffer, ref text, ref caretIndex, ref selection,
                maxLength, false, layout.Options.PublishDisplayText, readOnly, obscured, layout.Options.AutofillHint, layout.Options.GeneratePassword);
            changed |= edited;
            if (edited && toolbarAction == UiTextEditCommand.Paste)
                CompleteSingleLineInsertion(buffer, text, ref caretIndex, ref selection);
            caretMoved = true;
        }
        var dragging = false;
        if (active && !desktopMenu)
        {
            SetTextEditorCompositionOwner(id, readOnly, obscured, keyboardOptions);
            if (layout.Options.TouchSelectionHandles && !toolbarPointer)
            {
                caretMoved |= UpdateTouchTextPress(id, dragAvailable && !changed && string.IsNullOrEmpty(pointerPreedit),
                    text, !readOnly, ref caretIndex, ref selection, out var pan, out suggestTouchSelection, secureEditor);
                if (pan.X != 0)
                {
                    var display = buffer.VisualText(text, this);
                    buffer.PrepareSingleLine(this, text);
                    scrollX = Math.Clamp(scrollX + pan.X, 0, MathF.Max(0,
                        InputRunAdvance(buffer.SingleLine, display, pointerComposition) - layout.Content.Width));
                    dragging = true;
                }
            }

            if (dragAvailable && _leftMouseDown && !_leftMousePressed
                && _state.ContinueTextDrag(id, out var dragDelta) && (IsTouchTextDrag(id) || _state.WidgetClickCount <= 1))
            {
                dragging = true;
                var left = layout.Content.X;
                var display = buffer.VisualText(text, this);
                buffer.PrepareSingleLine(this, text);
                var dragAdvance = InputRunAdvance(buffer.SingleLine, display, pointerComposition);
                var maxScroll = MathF.Max(0, dragAdvance - layout.Content.Width);
                if (!buffer.SingleLine.HasParagraphFormatting)
                    left += layout.TextAlignmentOffset(dragAdvance);
                scrollX = Math.Clamp(scrollX, 0, maxScroll);
                var visibleContent = IntersectRect(CurrentClipRect, layout.Content);
                var viewport = visibleContent is { Width: > 0, Height: > 0 } ? visibleContent : visibleInput;
                scrollX = ApplyTextDragScroll(viewport, new(scrollX, 0), new(maxScroll, 0), TextDragPoint(id), dragDelta, out var pointer).X;
                var dragCaret = GetSingleLineElementHit(buffer, text, left - scrollX, pointer.X, layout.Options.UseParagraphCaretNavigation, pointerComposition);
                MoveTouchTextSelection(id, text, dragCaret, ref caretIndex, ref selection, secureEditor);
                caretMoved = true;
            }

            foreach (var keyEvent in _keyEvents)
            {
                if (!keyEvent.IsDown ||
                    QueueTextKeyboardAction(id, keyboardOptions, keyEvent, multiline: false, readOnly, imeComposing, hadImeCommit) ||
                    imeOwnsKeys && ImeOwnsSearchKey(keyEvent.Key, imeComposing, hadImeCommit))
                {
                    continue;
                }
                if (toolbarAction == UiTextEditCommand.Autofill && IsAutofillSuggestionShortcut(keyEvent))
                    continue;

                var ctrl = (keyEvent.Modifiers & KeyModifiers.Ctrl) != 0;
                var shift = (keyEvent.Modifiers & KeyModifiers.Shift) != 0;
                if (keyEvent.Key is UiKey.Home or UiKey.PageUp or UiKey.PageDown)
                    buffer.SingleLine.ClearAffinity();
                NormalizeSingleLineElements(buffer, ref caretIndex, ref selection, forward: changed);
                if (keyEvent.Key is UiKey.LeftArrow or UiKey.RightArrow or UiKey.Home or UiKey.End or UiKey.PageUp or UiKey.PageDown)
                    caretMoved = true;

                var command = ctrl ? ShortcutEditCommand(keyEvent.Key) : UiTextEditCommand.None;
                if (command != UiTextEditCommand.None)
                {
                    if (command == UiTextEditCommand.SelectAll)
                    {
                        buffer.SingleLine.ClearAffinity();
                        caretMoved = true;
                    }
                    var edited = RunTextEditCommand(command, buffer, ref text, ref caretIndex, ref selection,
                        maxLength, false, layout.Options.PublishDisplayText, readOnly, obscured);
                    changed |= edited;
                    if (edited && command == UiTextEditCommand.Paste)
                        CompleteSingleLineInsertion(buffer, text, ref caretIndex, ref selection);
                    continue;
                }

                if (readOnly && ((ctrl && keyEvent.Key is UiKey.Z or UiKey.Y) || keyEvent.Key is UiKey.Backspace or UiKey.Delete))
                    continue;

                if (ctrl && keyEvent.Key == UiKey.Z)
                {
                    if (history is not null && history.Undo(out var undoValue))
                    {
                        buffer.Sync(undoValue);
                        text = buffer.Text;
                        caretIndex = text.Length;
                        selection = new UiTextSelection(caretIndex, caretIndex);
                        changed = true;
                    }
                    historyChanged = true;
                    continue;
                }

                if (ctrl && keyEvent.Key == UiKey.Y)
                {
                    if (history is not null && history.Redo(out var redoValue))
                    {
                        buffer.Sync(redoValue);
                        text = buffer.Text;
                        caretIndex = text.Length;
                        selection = new UiTextSelection(caretIndex, caretIndex);
                        changed = true;
                    }
                    historyChanged = true;
                    continue;
                }

                if (keyEvent.Key is UiKey.Backspace or UiKey.Delete)
                    changed |= DeleteAdjacentText(ref buffer, ref text, ref caretIndex, ref selection, ctrl,
                        forward: keyEvent.Key == UiKey.Delete);
                else if (keyEvent.Key is UiKey.LeftArrow or UiKey.RightArrow)
                {
                    var next = MoveSingleLineHorizontal(buffer, text, caretIndex, selection, ctrl, shift,
                        right: keyEvent.Key == UiKey.RightArrow, paragraphDirectional: layout.Options.UseParagraphCaretNavigation);
                    ApplyCaretMove(ref caretIndex, ref selection, next, shift);
                }
                else if (keyEvent.Key == UiKey.Home)
                {
                    var next = ctrl ? 0 : buffer.SnapTextElement(GetLineStartIndex(text, caretIndex));
                    if (buffer.GetDisplayProjection(text) is { } projected)
                        next = projected.Source(projected.Display(next, end: true));
                    buffer.SingleLine.ClearAffinity();
                    ApplyCaretMove(ref caretIndex, ref selection, next, shift);
                }
                else if (keyEvent.Key == UiKey.End)
                {
                    MoveSingleLineEnd(buffer, text, ref caretIndex, ref selection, ctrl, shift);
                }
                else if (keyEvent.Key == UiKey.PageUp)
                {
                    if (obscured)
                        continue;
                    var visibleLines = Math.Max(1, (int)MathF.Floor((inputRect.Height - 8f) / _lineHeight));
                    var next = buffer.SnapTextElement(MoveCaretVertical(text, caretIndex, -visibleLines));
                    ApplyCaretMove(ref caretIndex, ref selection, next, shift);
                }
                else if (keyEvent.Key == UiKey.PageDown)
                {
                    if (obscured)
                        continue;
                    var visibleLines = Math.Max(1, (int)MathF.Floor((inputRect.Height - 8f) / _lineHeight));
                    var next = buffer.SnapTextElement(MoveCaretVertical(text, caretIndex, visibleLines), forward: true);
                    ApplyCaretMove(ref caretIndex, ref selection, next, shift);
                }
                else if (keyEvent.Key == UiKey.Enter || keyEvent.Key == UiKey.Escape)
                {
                    var canFinish = keyEvent.Key != UiKey.Enter || layout.Options.Submit?.Invoke() != false;
                    if (!keepFocus && canFinish)
                    {
                        _state.ActiveId = null;
                        _state.PendingTextInputFocusId = null;
                        _imeHandler?.SetCompositionOwner(null);
                    }
                }
            }

            NormalizeSingleLineElements(buffer, ref caretIndex, ref selection, forward: changed);
            var repeatedNavigation = false;
            if (!imeComposing && !(imeOwnsKeys && hadImeCommit) &&
                HandleRepeatSingleLine(buffer, ref text, ref caretIndex, ref selection, out repeatedNavigation, readOnly))
            {
                changed = true;
            }
            caretMoved |= repeatedNavigation;

            var skipCharEventsForIme = _imeHandler?.SuppliesCommittedText == true;
            if (!readOnly && !skipCharEventsForIme)
            {
                var insertedCharacters = false;
                foreach (var charEvent in _charEvents)
                {
                    if (!buffer.HasInputTransformation && text.Length >= maxLength && !selection.HasSelection)
                    {
                        break;
                    }

                    var rune = new System.Text.Rune((int)charEvent.CodePoint);
                    if (rune.Value < 0x20)
                    {
                        continue;
                    }

                    var insert = SanitizeText(rune.ToString(), false, buffer);
                    if (!string.IsNullOrEmpty(insert))
                    {
                        if (InsertSingleLineText(ref buffer, ref text, ref caretIndex, ref selection, insert, maxLength))
                        {
                            changed = true;
                            insertedCharacters = true;
                            NormalizeSingleLineElements(buffer, ref caretIndex, ref selection, forward: true);
                        }
                    }
                }
                if (insertedCharacters)
                    CompleteSingleLineInsertion(buffer, text, ref caretIndex, ref selection);
            }
        }

        if (_state.TextAutofill is { } autofill && (active || autofill.Proposal is not null) &&
            ApplyCompletedTextAutofill(id, layout.Options.AutofillHint, obscured,
                !changed && !readOnly && string.IsNullOrEmpty(pointerPreedit)
                && (toolbarAction == UiTextEditCommand.Autofill || !desktopMenu && !_leftMousePressed && !_keyEvents.Any(key => key.IsDown)),
                buffer, ref text, ref caretIndex, ref selection, maxLength, multiline: false,
                layout.Options.GeneratePassword, layout.Options.PasswordReview, fieldAvailable: !readOnly && IsControlEnabled))
        {
            changed = true;
            CompleteSingleLineInsertion(buffer, text, ref caretIndex, ref selection);
        }
        caretMoved |= UpdateSmartTextSelection(id, buffer, text, ref caretIndex, ref selection,
            supportsSmartSelection && active && _state.FocusedId == id && IsHostWindowActive && !changed
            && string.IsNullOrEmpty(pointerPreedit) && visibleInput is { Width: > 0, Height: > 0 },
            suggestTouchSelection, desktopMenu);
        NormalizeSingleLineElements(buffer, ref caretIndex, ref selection, forward: changed);
        if (active || changed)
        {
            _state.SetCursor(id, caretIndex);
        }

        if (active && (caretMoved || caretIndex != initialCaretIndex))
        {
            ResetCaretBlink();
        }

        _state.SetSelection(id, selection);

        if (changed && !historyChanged)
        {
            history?.Push(text);
        }

        var preedit = active && !readOnly && !desktopMenu ? _imeHandler?.GetComposition() ?? default : default;
        var compositionText = buffer.VisualComposition(preedit.Text, this);
        CaptureTextKeyboardQuery(id, text, selection, caretIndex, compositionText);
        var compositionCaret = buffer.VisualCompositionCaret(preedit);
        if (layout.Options.TouchSelectionHandles && (changed || !string.IsNullOrEmpty(compositionText) || _keyEvents.Any(key => key.IsDown)))
            ClearTouchTextSelection(id);
        if (buffer.RevealDeadline > 0)
        {
            if (_state.ActiveId != id || !string.Equals(_state.FocusedId, id, StringComparison.Ordinal)
                || selection.HasSelection || caretIndex != buffer.RevealEnd || !string.IsNullOrEmpty(compositionText))
                buffer.HideTypedElement();
            else
                RequestFrameAt(buffer.RevealDeadline);
        }
        var displayText = buffer.VisualText(text, this);
        var projection = buffer.SingleLineProjection(text, this);
        var compositionWidth = !string.IsNullOrEmpty(compositionText)
            ? MeasureTextWidth(compositionText, compositionText.Length)
            : 0f;

        var visibleWidth = layout.Content.Width;
        var lineLayout = buffer.SingleLine;
        buffer.PrepareSingleLine(this, text);
        var displayCaret = projection is not null ? lineLayout.ProjectedCaret(projection, caretIndex) : caretIndex;
        var displaySelection = projection?.Display(selection) ?? selection;
        var compositionLayout = string.IsNullOrEmpty(compositionText) ? null
            : PrepareInputComposition(buffer, text, selection, caretIndex, preedit.Text!, displayText, displayCaret, compositionText);
        if (compositionLayout is null)
        {
            lineLayout.ClearComposition();
            buffer.DisplayFormatter?.ClearComposition();
        }
        var scrollState = layout.Options.ScrollState;
        var inputActivity = (scrollState is not null || !obscured && _accessibility is not null) &&
            (displayChanged || !string.IsNullOrEmpty(compositionText)
                || active && (caretMoved || changed || pointerPressed || _keyEvents.Any(key => key.IsDown)));
        var keepAccessibilityScroll = !obscured && _accessibility?.KeepInputTextScroll(id, text, caretIndex, selection.Start,
            visibleWidth, scrollX, LayoutMeasurementKey, active, inputActivity) == true;
        var caretPixel = 0f;
        if (active && visibleWidth > 0f)
        {
            caretPixel = compositionLayout is not null ? InputCompositionCaretX(compositionLayout, compositionCaret)
                : lineLayout.Geometry is not null || lineLayout.StyledLines is not null ? lineLayout.X(displayCaret)
                : MeasureTextWidth(displayText, displayCaret);
        }
        var advance = active || scrollX != 0 || layout.AlignTextRight || layout.CenterText || scrollState is not null ||
            layout.Options.LayoutObserver is not null
            ? InputRunAdvance(lineLayout, displayText, compositionLayout) : 0;
        var maxInputScroll = MathF.Max(0, advance - visibleWidth);
        var requestedOffset = scrollState?.TakeRequest();
        scrollX = requestedOffset ?? scrollX;
        scrollX = Math.Clamp(scrollX, 0f, maxInputScroll);
        if (active && visibleWidth > 0f)
        {
            var followCaret = !dragging && !keepAccessibilityScroll && !KeepTouchTextViewport(id) &&
                (scrollState is null || inputActivity || requestedOffset is null && _state.PreviousActiveId != id);
            if (followCaret && caretPixel - scrollX > visibleWidth)
            {
                scrollX = MathF.Min(maxInputScroll, caretPixel - visibleWidth + 4f);
            }
            else if (followCaret && caretPixel - scrollX < 0f)
            {
                scrollX = MathF.Max(0f, caretPixel - 4f);
            }
            scrollX = Math.Clamp(scrollX, 0f, maxInputScroll);
        }
        if (active || scrollX != initialScrollX)
            _state.SetScrollX(id, scrollX);

        if (_state.ActiveId == id && _state.FocusedId == id && _ownedControlFocus == id)
            ObserveControlFocus(id);
        UpdateTextAutofillSuggestion(id, layout.Options.AutofillHint, layout.Options.AutofillSuggestionLabel, obscured, text,
            active && !readOnly && !desktopMenu && !selection.HasSelection && !buffer.IsAutofilled && string.IsNullOrEmpty(compositionText)
            && visibleInput.Width > 0 && visibleInput.Height > 0, layout.Options.GeneratePassword);
        value = text;
        var edit = new UiInputEditResult(id, displayText, displaySelection, displayCaret, scrollX, compositionText, compositionWidth, active, hovered, changed)
        {
            MaximumScrollX = maxInputScroll,
            HadImeCommit = hadImeCommit,
            LineShapeRevision = (compositionLayout?.Layout ?? lineLayout).ShapeRevision,
            TextAdvance = advance,
            IsAutofilled = buffer.IsAutofilled,
            LineLayout = lineLayout.Geometry is not null || lineLayout.StyledLines is not null ? lineLayout : null,
            CompositionLayout = compositionLayout,
            CompositionCaretOffset = compositionCaret,
            DisplayProjection = projection,
            AlignmentOffset = (compositionLayout?.Layout ?? lineLayout).HasParagraphFormatting ? 0 : layout.TextAlignmentOffset(advance),
            Held = active && _leftMouseDown,
            AccessibilityText = obscured ? null : CaptureAccessibilityText(id, text, caretIndex, selection.Start,
                projection: layout.Options.PublishDisplayText ? projection : null, projectedCaret: displayCaret)
        };
        return obscured ? edit : ApplyInputAccessibilityScroll(id, layout, edit, caretIndex, selection.Start);
    }

    private UiSingleLineComposition PrepareInputComposition(UiTextEditBuffer buffer, string source, UiTextSelection selection, int sourceCaret,
        string sourcePreedit, string display, int displayCaret, string displayPreedit)
    {
        if (buffer.DisplayFormatter is { } formatter)
        {
            var map = UiCompositionTextMap.FromSelection(selection, sourceCaret, sourcePreedit.Length);
            return buffer.SingleLine.PrepareComposition(this, source, map, sourcePreedit, formatter, formatter.Project(source));
        }
        var displayed = buffer.SingleLineProjection(source, this)?.Display(selection) ?? selection;
        var displayMap = UiCompositionTextMap.FromSelection(displayed, displayCaret, displayPreedit.Length);
        return buffer.SingleLine.PrepareComposition(this, display, displayMap, displayPreedit);
    }

    private float InputCompositionCaretX(UiSingleLineComposition composition, int offset)
        => composition.Layout.Geometry is not null || composition.Layout.StyledLines is not null ? composition.CaretX(offset)
            : MeasureTextWidth(composition.Text, composition.CaretIndex(offset));

    private float InputRunAdvance(UiSingleLineTextLayout layout, string text, UiSingleLineComposition? composition)
    {
        if (composition?.Layout is { } composed && (composed.Geometry is not null || composed.StyledLines is not null))
            return composition.Layout.Width;
        if (composition is not null)
            return MeasureTextWidth(composition.Text, composition.Text.Length);
        return layout.Geometry is not null || layout.StyledLines is not null ? layout.Width : MeasureTextWidth(text, text.Length);
    }
    private void MoveSingleLineEnd(UiTextEditBuffer buffer, string text, ref int caretIndex,
        ref UiTextSelection selection, bool ctrl, bool shift)
    {
        var next = ctrl ? text.Length : buffer.SnapTextElement(GetLineEndIndex(text, caretIndex));
        ApplyCaretMove(ref caretIndex, ref selection, next, shift);
        // The logical end follows the last text element, which can lie inside the visual line.
        buffer.PrepareSingleLine(this, text);
        buffer.SingleLine.RememberTrailingCaret(buffer.SingleLineProjection(text, this)?.Display(caretIndex) ?? caretIndex);
    }

    private void CompleteSingleLineInsertion(UiTextEditBuffer buffer, string text, ref int caretIndex, ref UiTextSelection selection)
    {
        NormalizeSingleLineElements(buffer, ref caretIndex, ref selection, forward: true);
        buffer.PrepareSingleLine(this, text);
        buffer.SingleLine.RememberTrailingCaret(buffer.SingleLineProjection(text, this)?.Display(caretIndex, end: true) ?? caretIndex);
    }

    private int SingleLineProjectedCaret(UiTextEditBuffer buffer, string text, int source) =>
        buffer.SingleLineProjection(text, this) is { } projection ? buffer.SingleLine.ProjectedCaret(projection, source) : source;

    private bool DeleteAdjacentText(ref UiTextEditBuffer buffer, ref string text, ref int caret,
        ref UiTextSelection selection, bool ctrl, bool forward, UiVisualTextLines? visual = null)
    {
        if (selection.HasSelection)
            return DeleteSelection(ref buffer, ref text, ref caret, ref selection);

        UiTextSelection range;
        if (!ctrl && buffer.GetDisplayProjection(text) is { } projection)
        {
            var display = visual?.ProjectedCaret(caret) ?? buffer.SingleLine.ProjectedCaret(projection, caret);
            range = projection.DeletionAt(caret, display, forward);
        }
        else
        {
            if (forward ? caret >= text.Length : caret <= 0)
                return false;
            var adjacent = ctrl
                ? buffer.SnapTextElement(forward ? FindWordBoundaryRight(text, caret) : FindWordBoundaryLeft(text, caret), forward)
                : forward ? visual?.Next(caret) ?? buffer.NextTextElement(caret)
                    : visual?.Previous(caret) ?? buffer.PreviousTextElement(caret);
            range = forward ? new(caret, adjacent) : new(adjacent, caret);
        }
        return range.HasSelection &&
            ApplyUserTextChange(buffer, ref text, ref caret, ref selection, range.Start, range.End, string.Empty);
    }

    private static void NormalizeSingleLineElements(UiTextEditBuffer buffer, ref int caretIndex,
        ref UiTextSelection selection, bool forward = false)
    {
        if (selection.HasSelection)
        {
            selection = buffer.AlignTextElements(selection);
            caretIndex = selection.End;
        }
        else
        {
            caretIndex = buffer.SnapTextElement(caretIndex, forward);
            selection = new(caretIndex, caretIndex);
        }
    }

    private void ApplySingleLineClick(string id, string text, int previousCaret, ref int caret, ref UiTextSelection selection,
        UiTextEditBuffer? secureEditor)
    {
        var clicks = _state.RegisterClick(id, _mousePosition);
        if ((_state.Modifiers & KeyModifiers.Shift) != 0)
            selection = new(previousCaret, caret);
        else if (clicks == 2)
            SelectInputWordAt(text, ref caret, ref selection, secureEditor);
        else if (clicks >= 3)
        {
            caret = text.Length;
            selection = new(0, caret);
        }
        else
            selection = new(caret, caret);
    }

    private void SelectInputWordAt(string text, ref int caret, ref UiTextSelection selection, UiTextEditBuffer? secureEditor)
    {
        var projection = secureEditor?.SingleLineProjection(text, this);
        caret = projection?.Display(caret) ?? caret;
        SelectWordAt(secureEditor?.VisualText(text, this) ?? text, ref caret, ref selection);
        if (projection is null)
            return;
        selection = secureEditor!.AlignTextElements(new(projection.Source(selection.Start), projection.Source(selection.End)));
        caret = selection.End;
    }

    private int GetSingleLineElementHit(UiTextEditBuffer buffer, string text, float origin, bool primaryCaret,
        UiSingleLineComposition? composition = null)
        => GetSingleLineElementHit(buffer, text, origin, _mousePosition.X, primaryCaret, composition);

    private int GetSingleLineElementHit(UiTextEditBuffer buffer, string text, float origin, float pointerX, bool primaryCaret,
        UiSingleLineComposition? composition = null)
    {
        var projection = buffer.SingleLineProjection(text, this);
        var layout = buffer.SingleLine;
        if (composition is not null)
        {
            var x = pointerX - origin;
            var displayHit = composition.Layout.Geometry is not null ? composition.Layout.Hit(x)
                : composition.Layout.StyledLines is { } composed ? composed.Hit(x, 0, composed.Height)
                : GetCaretIndexFromText(composition.Text.AsSpan(), MathF.Max(0, x));
            var committed = composition.Source(displayHit);
            return projection is not null && !composition.UsesSourceCoordinates ? ProjectedHit(committed) : buffer.SnapTextElement(committed);
        }
        text = buffer.VisualText(text, this);
        layout.Prepare(this, text, projection?.Styling?.AsSingleLineSource());
        if (projection is not null)
        {
            var usePrimaryCaret = primaryCaret && projection.HasIdentityMapping;
            var target = layout.Geometry is not null ? layout.Hit(pointerX - origin, usePrimaryCaret)
                : layout.StyledLines is { } styled ? styled.Hit(pointerX - origin, 0, styled.Height, usePrimaryCaret)
                : GetCaretIndexFromText(text.AsSpan(), MathF.Max(0, pointerX - origin));
            return ProjectedHit(target);
        }
        if (layout.Geometry is not null && !buffer.UsesMaskedGeometry)
        {
            var x = pointerX - origin;
            var position = layout.Hit(x, primaryCaret && !buffer.HasDisplaySubstitutions);
            if (!buffer.HasDisplaySubstitutions)
                return position;
            var first = buffer.SnapTextElement(position);
            if (first == position)
                return position;
            var last = buffer.SnapTextElement(position, forward: true);
            return MathF.Abs(x - layout.X(first)) <= MathF.Abs(x - layout.X(last)) ? first : last;
        }
        var hit = GetCaretIndexFromText(text.AsSpan(), MathF.Max(0, pointerX - origin));
        var start = buffer.SnapTextElement(hit);
        var end = buffer.SnapTextElement(hit, forward: true);
        if (start == end)
            return hit;
        var middle = (MeasureTextWidth(text, start) + MeasureTextWidth(text, end)) * 0.5f;
        return pointerX - origin < middle ? start : end;

        int ProjectedHit(int display)
        {
            var candidate = projection!.Source(display);
            var source = buffer.SnapTextElement(candidate);
            if (buffer.UsesMaskedGeometry && source != candidate)
            {
                var following = buffer.SnapTextElement(candidate, forward: true);
                var first = projection.Display(source);
                var last = projection.Display(following);
                if (first != display && display - first >= last - display)
                    source = following;
            }
            layout.PositionProjectedCaret(projection.SnapCaret(source, display, layout.Geometry));
            return source;
        }
    }

    internal void PaintContextInputLabel(string label, in UiInputLayout layout)
    {
        if (label.Length != 0)
            AddTextInternal(_builder, label, new(layout.LabelPosition.X, ControlTextY(label, layout.Field.Y + layout.Field.Height * .5f)),
                _theme.InputText, CurrentClipRect, _textSettings, _lineHeight);
    }
    internal void PaintContextInput(in UiInputLayout layout, in UiInputEditResult edit)
    {
        var inputRect = layout.Field;
        var active = edit.Active;
        var hovered = edit.Hovered;
        var borderColor = active ? _theme.InputBorderActive : hovered ? _theme.InputBorderHovered : _theme.InputBorder;
        if (active && CurrentTextFieldSkin.Appearance == UiTextFieldAppearance.Frame)
        {
            AddFocusRing(inputRect, _theme.InputBorderActive, _designTokens.InputCornerRadius);
        }

        DrawTextFieldFrame(inputRect, borderColor, active);
        if (!active && edit.Text.Length == 0 && !string.IsNullOrWhiteSpace(layout.Options.Placeholder))
        {
            var hint = layout.Options.Placeholder;
            var origin = new UiVector2(layout.Content.X, ControlTextY(hint, inputRect.Y + inputRect.Height * .5f));
            AddTextInternal(_builder, hint, origin, _theme.TextDisabled, IntersectRect(CurrentClipRect, inputRect), _textSettings, _lineHeight);
        }
        PaintEditableInputText(layout, edit, new(_theme.InputText, _theme.InputSelectionBg, _theme.InputText), centerInk: true);
    }
    internal void PaintEditableInputText(in UiInputLayout layout, in UiInputEditResult edit, in UiInputTextPaint paint, bool centerInk = false)
    {
        if (edit.AccessibilityText is { } info && string.IsNullOrEmpty(edit.CompositionText))
        {
            if (edit.LineLayout?.StyledLines is { } styles && styles.StyledSource?.Projection.Text == info.Content.Text)
                CaptureStyledTextPaint(edit.Id, info, styles, paint.Text);
            else
                CaptureAccessibilityTextAppearance(edit.Id, info, paint, projected: edit.DisplayProjection is not null);
        }
        var inputRect = layout.EditingBounds;
        var inputClip = IntersectRect(CurrentClipRect, inputRect);
        if (layout.Editing.HasValue && (inputRect.Width <= 0 || inputRect.Height <= 0))
            return;
        var inputTextLineHeight = (edit.CompositionLayout?.Layout ?? edit.LineLayout)?.StyledLines?.Height ?? layout.LineHeight;
        var text = edit.Text;
        var lineLayout = edit.LineLayout;
        var active = edit.Active;
        var selection = edit.Selection;
        var caretIndex = edit.CaretIndex;
        var compositionText = edit.CompositionText;
        var compositionWidth = edit.CompositionWidth;
        var composition = edit.CompositionLayout;
        var nativeComposition = composition?.Layout.Geometry is not null;
        var displayLayout = composition?.Layout ?? lineLayout;
        var styledLines = displayLayout?.StyledLines;
        var compositionMap = new UiCompositionTextMap(caretIndex, compositionText?.Length ?? 0);
        var displayText = composition?.Text ?? (active && selection.HasSelection && compositionMap.Length > 0
            ? string.Concat(text.AsSpan(0, caretIndex), compositionText, text.AsSpan(caretIndex)) : text);
        var textPos = new UiVector2(layout.Content.X + edit.AlignmentOffset - edit.ScrollX, layout.Content.Y);
        var displaySelection = composition?.Display(selection) ?? compositionMap.Display(selection);
        var selectedForeground = active && displaySelection.HasSelection ? _theme.ForcedColors?.HighlightText : null;
        if (styledLines is not null)
            PaintVisualLines(styledLines, textPos, inputTextLineHeight, paint.Text, inputClip, paint.Typography,
                phase: UiStyledTextPaintPhase.Background);
        PlatformTextSelectionFragment[]? selectedFragments = null;
        var selectedScale = 1f;
        if (active && displaySelection.HasSelection)
        {
            var (first, last) = GetSelectionRange(displaySelection);
            var top = paint.Typography ? layout.Content.Y : inputRect.Y + 2f;
            var height = paint.Typography ? inputTextLineHeight : inputRect.Height - 4f;
            if (displayLayout is { Geometry: { } geometry } native)
            {
                selectedFragments = geometry.SelectionFragments(first, last);
                selectedScale = native.Scale;
                foreach (var fragment in selectedFragments)
                    _builder.AddRectFilled(new(textPos.X + native.HorizontalOffset + fragment.Left * native.Scale, top, fragment.Width * native.Scale, height),
                        paint.Selection, _whiteTexture, inputClip);
            }
            else
            {
                var startX = textPos.X + (styledLines?.X(first, 0) ?? MeasureTextWidth(displayText, first));
                var endX = textPos.X + (styledLines?.X(last, 0) ?? MeasureTextWidth(displayText, last));
                _builder.AddRectFilled(new(startX, top, endX - startX, height), paint.Selection, _whiteTexture, inputClip);
                if (selectedForeground.HasValue)
                    selectedFragments = [new(startX - textPos.X, endX - startX)];
            }
        }

        // Keep the caret, selection, IME anchor and touch handles on a stable line box.
        // Prefix, composition and suffix share a single ink origin.
        var inkPos = textPos;
        if (centerInk && styledLines is null)
        {
            string run = composition is null && !string.IsNullOrEmpty(compositionText) ? compositionText : displayText;
            inkPos = textPos with { Y = ControlTextY(run, layout.Field.Y + layout.Field.Height * .5f) };
        }
        if (styledLines is not null)
            PaintVisualLines(styledLines, inkPos, inputTextLineHeight, paint.Text, inputClip, paint.Typography,
                displaySelection, selectedForeground, UiStyledTextPaintPhase.Content);
        else if (selectedForeground is { } selectedColor)
            PaintSelectedInputRun(displayText, inkPos, paint.Text, selectedColor, inputClip, paint.Typography,
                selectedFragments, selectedScale);
        else if (composition is not null)
            PaintEditableRun(displayText, inkPos, paint.Text, inputClip, paint.Typography);
        else if (!string.IsNullOrEmpty(compositionText))
        {
            if (caretIndex > 0)
            {
                PaintEditableRun(text[..caretIndex], inkPos, paint.Text, inputClip, paint.Typography);
            }
            if (caretIndex < text.Length)
            {
                var afterX = InputCompositionSuffixX(inkPos.X, text, caretIndex, compositionWidth);
                PaintEditableRun(text[caretIndex..], new(afterX, inkPos.Y), paint.Text, inputClip, paint.Typography);
            }
        }
        else
        {
            PaintEditableRun(text, inkPos, paint.Text, inputClip, paint.Typography);
        }

        if (active)
        {
            bool rounded = paint.RoundedCaretWidth > 0;
            var caretX = textPos.X + (composition is not null ? InputCompositionCaretX(composition, edit.CompositionCaretOffset)
                : lineLayout?.X(caretIndex) ?? MeasureTextWidth(text, caretIndex));
            if (!rounded) caretX = MathF.Round(caretX);
            var drawCaretX = caretX;
            if (composition is null && !string.IsNullOrEmpty(compositionText))
                drawCaretX += edit.CompositionCaretOffset == compositionText.Length
                    ? compositionWidth : MeasureTextWidth(compositionText, edit.CompositionCaretOffset);
            if (!rounded) drawCaretX = MathF.Round(drawCaretX);
            var caretWidth = rounded ? paint.RoundedCaretWidth : MathF.Max(0.75f, 1f / MathF.Max(1f, _textSettings.Scale));
            var inset = rounded ? 0f : 1f;
            var caretTop = MathF.Round(textPos.Y + inset);
            var caretHeight = MathF.Max(1f, inputTextLineHeight - 2 * inset);
            GetImeFontMetrics(composition?.Text ?? text,
                composition is not null ? composition.CaretIndex(edit.CompositionCaretOffset) : caretIndex,
                out var fontPixelHeight, out var fontPixelWidth);
            if ((layout.Options.Flags & UiInputTextFlags.ReadOnly) == 0)
                _imeHandler?.SetCaretRect(new UiRect(drawCaretX, textPos.Y, caretWidth, inputTextLineHeight), inputRect, fontPixelHeight, fontPixelWidth);
            if (nativeComposition)
            {
                var thickness = MathF.Max(1, 1 / MathF.Max(1, _textSettings.Scale));
                var y = MathF.Min(textPos.Y + inputTextLineHeight - thickness, inputRect.Y + inputRect.Height - thickness);
                foreach (var fragment in composition!.Layout.Geometry!.SelectionFragments(composition.Start, composition.End))
                        _builder.AddRectFilled(new(textPos.X + composition.Layout.HorizontalOffset + fragment.Left * composition.Layout.Scale, y,
                        fragment.Width * composition.Layout.Scale, thickness), paint.Text, _whiteTexture, inputClip);
            }
            else if (composition is not null && styledLines is not null)
                PaintVisualComposition(styledLines, composition.Start, composition.End,
                    textPos, inputTextLineHeight, inputClip, paint.Text);
            else if (composition is not null)
            {
                var first = MeasureTextWidth(displayText, composition.Start);
                var last = MeasureTextWidth(displayText, composition.End);
                var y = MathF.Min(textPos.Y + inputTextLineHeight - 1, inputRect.Y + inputRect.Height - 1);
                if (last > first)
                    _builder.AddRectFilled(new(textPos.X + first, y, last - first, 1), paint.Text, _whiteTexture, inputClip);
            }
            else if (!string.IsNullOrEmpty(compositionText))
            {
                if (paint.Typography || selectedForeground.HasValue)
                {
                    if (!selectedForeground.HasValue)
                        PaintEditableRun(compositionText, new(caretX, textPos.Y), paint.Text, inputClip, true);
                    DrawImeCompositionUnderline(compositionText, caretX, textPos.Y, inputRect, inputClip,
                        paint.Typography ? layout.LineHeight : _lineHeight, paint.Text);
                }
                else
                    DrawImeCompositionInline(compositionText, caretX, inkPos.Y, textPos.Y, inputRect, inputClip, paint.Text);
            }

            caretWidth = MathF.Min(caretWidth, inputRect.Width);
            caretHeight = MathF.Min(caretHeight, inputRect.Height);
            // Center the ink only. The IME and selection use the insertion point.
            var caretLeft = Math.Clamp(rounded ? drawCaretX - caretWidth / 2 : drawCaretX,
                inputRect.X, inputRect.X + MathF.Max(0, inputRect.Width - caretWidth));
            caretTop = Math.Clamp(caretTop, inputRect.Y, inputRect.Y + MathF.Max(0, inputRect.Height - caretHeight));
            var caretRect = new UiRect(caretLeft, caretTop, caretWidth, caretHeight);
            // A rounded insertion bar is hidden over a selection, except while
            // the IME needs to show its insertion point inside marked text.
            bool showCaret = !rounded || !displaySelection.HasSelection || !string.IsNullOrEmpty(compositionText);
            if (showCaret && _textContextMenu?.Editor != edit.Id && IsCaretBlinkOn())
            {
                PaintInputCaret(caretRect, paint.Caret, inputClip, rounded);
            }
            var toolbarAnchor = layout.InteractionBounds;
            if (layout.Options.TouchSelectionHandles && ShowsTouchTextHandles(edit.Id))
            {
                var bottom = textPos.Y + inputTextLineHeight;
                var rtl = displayLayout?.StyledLines?.EditorLineRightToLeft(0) ?? layout.AlignTextRight;
                var reversed = selection.Start > selection.End;
                (UiVector2 Point, bool RightToLeft) At(int offset, bool trailing)
                {
                    if (selection.HasSelection && lineLayout?.Geometry?.SelectionEdge(offset, trailing) is { } edge)
                        return (new(textPos.X + lineLayout.HorizontalOffset + edge.X * lineLayout.Scale, bottom), edge.RightToLeft);
                    return (new(textPos.X + (lineLayout?.X(offset) ?? MeasureTextWidth(text, offset)), bottom), rtl);
                }
                var first = At(selection.Start, reversed);
                var second = selection.HasSelection ? At(selection.End, !reversed) : first;
                toolbarAnchor = TouchToolbarAnchor(first.Point, inputTextLineHeight, second.Point, inputTextLineHeight, inputClip);
                PaintTouchTextHandles(edit.Id, first.Point, selection.HasSelection ? second.Point : null, inputClip,
                    paint.TouchHandleColor ?? paint.Caret, first.RightToLeft, second.RightToLeft, reversed);
            }
            if (layout.Options.TouchSelectionHandles
                && ShowsTouchTextMagnifier(edit.Id, text.Length, compositionText, paint.TouchMagnifier))
                PaintSingleLineTouchMagnifier(edit.Id, text, textPos, inputTextLineHeight, inputClip,
                    lineLayout, selection, caretIndex, paint, selectedForeground, selectedFragments, selectedScale);
            if (layout.Options.TouchSelectionHandles)
                PaintTouchTextToolbar(edit.Id, toolbarAnchor, inputClip, text.Length, selection,
                    (layout.Options.Flags & UiInputTextFlags.ReadOnly) != 0, paint.TouchToolbar, layout.Options.ObscuredText,
                    layout.Options.GeneratePassword ? null : layout.Options.AutofillHint);
            PaintAutofillSuggestion(edit.Id, layout.Options.AutofillSuggestionLabel, layout.InteractionBounds, paint.TouchToolbar);
        }

    }
    private float InputCompositionSuffixX(float origin, string text, int caret, float width)
        => MathF.Round(origin + MeasureTextWidth(text, caret) + width);

    private void PaintEditableRun(string text, UiVector2 position, UiColor color, UiRect clip, bool typography)
        => PaintInputRun(text, position, color, clip, typography, _editorTextGeometry);

    private void PaintInputRun(string text, UiVector2 position, UiColor color, UiRect clip, bool typography,
        UiTextGeometricTransform? geometry = null)
    {
        if (text.Length == 0 || geometry is { ScaleX: 0 })
            return;
        if (!typography)
        {
            if (geometry is null)
                AddTextInternal(_builder, text, position, color, clip, _textSettings, _lineHeight);
            else if (!TryRenderDirectText(_builder, text, position, color, clip, _textSettings, out _, geometry))
                throw new NotSupportedException("Editor text geometry requires native text rendering.");
            return;
        }
        var leading = (_controlTypographyHeight - (_controlTypographyMetrics.Ascent + _controlTypographyMetrics.Descent) / _contentScale) / 2;
        PaintControlTypographyRun(text, position with
        {
            Y = position.Y + leading
        }, color, clip, geometry);
    }
    internal UiInputEditResult EditNavigableInput(string id, ref string value, int maxLength, in UiInputLayout layout,
        string? retainedPointerOwner = null, bool pointerPressConsumed = false)
    {
        EnsureNotMeasuring();
        var hovered = ItemHoverable(id, layout.Field);
        _lastItemId = id;
        _lastItemFlags = _currentItemFlags;
        _lastItemEdited = false;
        var editableHovered = !pointerPressConsumed && ItemHoverable(id, layout.InteractionBounds);
        var nav = ProcessControlKeyboard<RangeControlKeys>(layout.InteractionBounds, new(false, editableHovered, false),
            textEditor: (layout.Options.Flags & UiInputTextFlags.ReadOnly) == 0);
        var retainingPointer = retainedPointerOwner is not null && _state.ActiveId == retainedPointerOwner && _leftMouseDown;
        if (!retainingPointer && nav.Focused && (!_leftMousePressed || _fieldFocusedControlId == id || _accessibilityFocus == id) && _state.ActiveId != id)
        {
            _state.ActiveId = id;
            if ((layout.Options.Flags & UiInputTextFlags.AutoSelectAll) != 0)
            {
                _state.SetSelection(id, new(0, value.Length));
                _state.SetCursor(id, value.Length);
            }
            ResetCaretBlink();
        }
        else if (!nav.Focused && !_leftMousePressed && _state.ActiveId == id)
        {
            _state.ActiveId = null;
            _imeHandler?.SetCompositionOwner(null);
        }
        if (editableHovered && IsControlEnabled)
            SetMouseCursor(UiMouseCursor.TextInput);
        var edit = EditSingleLineInput(id, ref value, maxLength, layout, false, true, pointerPressConsumed);
        _lastItemEdited = edit.Changed;
        return edit with
        {
            Hovered = hovered
        };
    }
    internal void RestartInputCaretBlink()
    {
        EnsureNotMeasuring();
        ResetCaretBlink();
    }
    internal void ReleaseOwnedTextInput(string id)
    {
        var hadInput = _state.HasTextInputStorage(id);
        var active = _state.ActiveId == id;
        _state.ReleaseTextInput(id);
        if (hadInput && active)
            _imeHandler?.SetCompositionOwner(null);
        _imeHandler?.ReleaseInput(id);
    }
}
