namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private string? _tabCompletionOwner;
    internal IReadOnlyList<UiCharEvent> PlacedCharacters => _charEvents;

    internal void ReserveCompletionTab(string resolvedId)
    {
        if (_state.FocusedId == resolvedId)
            _tabCompletionOwner = resolvedId;
    }

    internal void FocusPlacedEditor(string resolvedId, int caret)
    {
        if (!IsControlEnabled || _popupTierDepth < _blockingKeyboardTier)
            return;
        FocusGroupControl(resolvedId, keyboard: true, preserveFocusIndicator: true);
        _state.ActiveId = resolvedId;
        _state.SetCursor(resolvedId, caret);
        _state.SetSelection(resolvedId, new(caret, caret));
        ResetCaretBlink();
        _requestFrame?.Invoke();
    }

    internal void PublishEditorPopup(string resolvedId, UiRect popup, bool expanded)
    {
        _accessibility?.SetExpansion(resolvedId, expanded ? UiAccessibilityExpansionState.Expanded : UiAccessibilityExpansionState.Collapsed);
        if (expanded && popup is { Width: > 0, Height: > 0 })
            _state.AddPopupBlockingRect(popup, _popupTierDepth, UiPopupInputMode.NonModal, resolvedId);
    }

    /// <summary>Paint-only surface. A control kept above an effect uses the next paint layer at the same input tier.</summary>
    internal readonly ref struct OverlayPaintScope
    {
        private readonly UiImmediateContext? _ui;
        internal OverlayPaintScope(UiImmediateContext ui, bool aboveOverlay)
        {
            _ui = ui;
            ui.PushPopup(aboveOverlay ? 1 : 0);
            ui.PushClipRect(new(0, 0, ui._displaySize.X, ui._displaySize.Y), false);
        }
        public void Dispose()
        {
            if (_ui == null)
                return;
            _ui.PopClipRect();
            _ui.PopPopup();
        }
    }
    internal OverlayPaintScope BeginOverlayPaint(bool aboveOverlay = false) => new(this, aboveOverlay);

    /// <summary>Input and accessible action for a custom-painted control in screen coordinates.</summary>
    internal UiButtonInteraction PlacedAction(string id, UiRect bounds, string label,
        UiAccessibilityRole role = UiAccessibilityRole.Button, bool? selected = null,
        bool busy = false, bool retainFocusWhenDisabled = false, string? hint = null,
        bool keyboard = true, bool handlesKeys = false, string? value = null, bool? expanded = null, string? controlledElement = null,
        UiRect? pointerBounds = null)
    {
        var resolved = ResolveId(id);
        _lastItemPos = new(bounds.X, bounds.Y);
        _lastItemSize = new(bounds.Width, bounds.Height);
        var action = ProcessControlPointer(id, pointerBounds ?? bounds, UiButtonActivation.Release);
        if (keyboard)
            action = handlesKeys
                ? ProcessControlKeyboard<RangeControlKeys>(bounds, action, retainFocusWhenDisabled)
                : ProcessControlKeyboard<ActionControlKeys>(bounds, action, retainFocusWhenDisabled);
        ClaimAccessibilityField(resolved);
        action = ApplyAccessibilityInvoke(resolved, bounds, action);
        ExposeAccessibility(resolved, _accessibilityParent, role, label, bounds, value,
            focusable: keyboard, valuePattern: false, busy: busy, hint: hint,
            disabledFocusable: retainFocusWhenDisabled, selected: selected);
        if (controlledElement != null)
            _accessibility?.SetControlledElement(resolved, controlledElement);
        if (expanded.HasValue)
        {
            var request = _accessibility?.Take(resolved, UiAccessibilityAction.Expand)
                ?? _accessibility?.Take(resolved, UiAccessibilityAction.Collapse);
            if (request is not null)
            {
                request.Result = IsControlEnabled ? UiAccessibilityResult.Success : UiAccessibilityResult.Disabled;
                if (IsControlEnabled && (request.Action == UiAccessibilityAction.Expand) != expanded.Value)
                    action = action with
                    {
                        Activated = true
                    };
            }
            _accessibility?.SetExpansion(resolved, expanded.Value ? UiAccessibilityExpansionState.Expanded : UiAccessibilityExpansionState.Collapsed);
        }
        return action;
    }

    /// <summary>One tab stop for a custom range. The caller owns dragging and key-to-step mapping.</summary>
    internal UiButtonInteraction ProcessPlacedRange(string id, UiRect bounds, UiSliderOptions options,
        ref float value, out string resolved, UiRect? pointerBounds = null, bool retainFocusWhenDisabled = false, bool readOnly = false)
    {
        resolved = ResolveId(id);
        _lastItemPos = new(bounds.X, bounds.Y);
        _lastItemSize = new(bounds.Width, bounds.Height);
        var pointer = ProcessControlPointer(id, pointerBounds ?? bounds, UiButtonActivation.Release);
        var action = ProcessControlKeyboard<RangeControlKeys>(bounds, pointer, retainFocusWhenDisabled);
        ClaimAccessibilityField(resolved);
        if (readOnly)
        {
            if (_accessibility?.Take(resolved, UiAccessibilityAction.SetRangeValue) is { } request)
                request.Result = IsControlEnabled ? UiAccessibilityResult.ReadOnly : UiAccessibilityResult.Disabled;
        }
        else if (ApplyAccessibilityRangeValue(resolved, bounds, options, ref value))
        {
            _lastItemEdited = true;
            _requestFrame?.Invoke();
        }
        return action;
    }

    internal void PublishPlacedRange(string resolved, UiRect bounds, string label, UiSliderOptions options,
        float value, float largeChange, bool vertical = false, UiAccessibilityRole role = UiAccessibilityRole.Slider,
        string? text = null, bool busy = false, bool retainFocusWhenDisabled = false,
        bool readOnly = false, bool invalid = false, bool required = false)
        => ExposeAccessibility(resolved, _accessibilityParent, role, label, bounds, text, valuePattern: false, readOnly: readOnly, invalid: invalid, required: required,
            range: new UiAccessibilityRangeInfo(value, options.Minimum, options.Maximum, options.SmallChange,
                largeChange)
            {
                Vertical = vertical
            }, busy: busy, disabledFocusable: retainFocusWhenDisabled);
}
