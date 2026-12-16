namespace Duxel.Core;

internal interface IUiNotificationPresenter
{
    void RenderNotifications(UiImmediateContext ui, bool takeFocus, bool escape);
}

public sealed partial class UiImmediateContext
{
    internal bool NotificationFocused(UiToastOverlayState input) => OverlayContains(input, _state.FocusedId);

    // Custom stacks get the same popup ownership, portal coordinates and focus restoration as
    // the built-in toaster. A notification is non-modal even when reached from a dialog.
    internal void NotificationOverlay(UiToastOverlayState input, string id, string title, UiRect bounds,
        UiKey? shortcut, IUiNotificationPresenter presenter)
    {
        input.Attach(this);
        input.Surface = ResolveId(id);
        input.SeenFrame = GetFrameCount();
        input.Parent = _drawingOverlay;
        input.Bounds = bounds;
        bool opened = !input.Open;
        bool focused = NotificationFocused(input);
        var before = _state.FocusedId;
        bool toggle = shortcut is { } key && _keyEvents.Any(e => e.IsDown && e.Key == key &&
            (e.Modifiers & (KeyModifiers.Alt | KeyModifiers.Ctrl | KeyModifiers.Super)) == 0);
        if (!focused && (opened || toggle || before != null))
        {
            input.Trigger = before;
            input.TriggerTier = _currentTabStops.FindLast(x => x.Id == before).PopupTier;
            input.TriggerSeenFrame = GetFrameCount();
        }
        if (opened)
            RequestOverlayChange(input, true, false);
        if (toggle && focused)
        {
            if (input.Trigger is { } target)
            {
                FocusGroupControl(target, true);
                _focusedControlSeen = _currentTabStops.Any(stop => stop.Id == target);
                _focusedControlTier = input.TriggerTier;
            }
            else
                _state.FocusedId = null;
            _state.ReleasePreviousPopupKeyboard(input.Surface);
            _blockingKeyboardTier = Math.Max(_state.PreviousPopupKeyboardTier, _state.CurrentPopupKeyboardTier);
        }
        using var screen = BeginWidgetScreenSpace();
        int parentTier = _popupTierDepth;
        _popupTierDepth = Math.Max(ResolveOverlayTier(input, parentTier, opened), _blockingKeyboardTier) - 1;
        PushPopup();
        PushClipRect(new(0, 0, _displaySize.X, _displaySize.Y), false);
        var parent = _accessibilityParent;
        var widget = _accessibilityWidget;
        var drawing = _drawingOverlay;
        int start = _currentTabStops.Count;
        try
        {
            input.Tier = _popupTierDepth;
            input.RegisteredFrame = GetFrameCount();
            _state.AddPopupBlockingRect(bounds, input.Tier, UiPopupInputMode.NonModal, input.Surface);
            _drawingOverlay = input;
            _accessibilityParent = input.Surface;
            _accessibilityWidget = null;
            ExposeAccessibility(input.Surface, parent, UiAccessibilityRole.Group, title, bounds, focusable: false, valuePattern: false);
            presenter.RenderNotifications(this, toggle && !focused, OverlayOwnsEscape(input, false) && IsKeyPressed(UiKey.Escape, false));
            CompleteOverlayFocus(input, input.Surface, bounds, start, opened, false, allowSurfaceFocus: false);
        }
        finally
        {
            _drawingOverlay = drawing;
            _accessibilityParent = parent;
            _accessibilityWidget = widget;
            PopClipRect();
            PopPopup();
            _popupTierDepth = parentTier;
        }
    }
}
