namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private void ProcessTooltipAccessibilityAction(UiPopoverInputState input, string? anchorId, string surfaceId,
        string label, bool persistent)
    {
        if (_accessibility is not { } tree || anchorId is null || !tree.TryGetStaged(anchorId, out var anchor)
            || !anchor.Enabled || anchor.Offscreen)
            return;

        var longPress = tree.TryAddLongPressAction(anchorId, label);
        var id = anchorId;
        if (!longPress)
        {
            // The anchor's own hold action belongs to its original control.
            id = surfaceId + "##show-tooltip";
            // This separate action has no physical hit region.
            var actionBounds = new UiRect(anchor.Bounds.X, anchor.Bounds.Y, 0, 0);
            using var screen = BeginWidgetScreenSpace();
            tree.Add(new(id, anchorId, UiAccessibilityRole.Button, label, actionBounds,
                true, false, false, Focusable: false, ValuePattern: false));
        }

        if (tree.Take(id, longPress ? UiAccessibilityAction.LongPress : UiAccessibilityAction.Invoke) is not { } request)
            return;
        if (input.Open && input.TooltipPriority > UiTooltipOpenPriority.Programmatic)
        {
            request.Result = UiAccessibilityResult.Success;
            tree.MarkInvoked(id, longPress);
            return;
        }

        input.BeginTooltipShowRequest?.Invoke();
        var accepted = RequestTooltipOpen(input, UiTooltipOpenPriority.Programmatic);
        request.Result = accepted ? UiAccessibilityResult.Success : UiAccessibilityResult.InvalidOperation;
        if (accepted)
        {
            if (!persistent)
                input.ProgrammaticCloseAt = _state.TimeSeconds + 1.5;
            tree.MarkInvoked(id, longPress);
        }
    }

    private bool TryNavigateTooltipAction(bool reverse)
    {
        if (_overlays is not { } overlays || _state.FocusedId is not { } focused)
            return false;
        for (var index = overlays.Count - 1; index >= 0; index--)
        {
            if (overlays[index] is not UiPopoverInputState { Open: true, TransfersTabToAction: true } tooltip ||
                tooltip.Tier < _blockingKeyboardTier || tooltip.Members.Count == 0)
                continue;

            if (focused == tooltip.Trigger && tooltip.TriggerTier >= _blockingKeyboardTier)
            {
                tooltip.AutomaticFocus = true;
                FocusGroupControl(tooltip.Members[0], keyboard: true);
                return true;
            }

            // Multiple Tab key events can arrive before this popup's exclusive tier is published.
            if (tooltip.AutomaticFocus && !tooltip.WasExclusive)
            {
                var member = tooltip.Members.IndexOf(focused);
                if (member >= 0)
                {
                    var next = (member + (reverse ? -1 : 1) + tooltip.Members.Count) % tooltip.Members.Count;
                    FocusGroupControl(tooltip.Members[next], keyboard: true);
                    return true;
                }
            }
        }
        return false;
    }

    private bool RequestTooltipOpen(UiPopoverInputState input, UiTooltipOpenPriority priority)
    {
        var order = priority == UiTooltipOpenPriority.Programmatic ? input.TooltipRequestOrder?.Invoke() ?? 0 : 0;
        if (input.Open)
        {
            if (priority >= input.TooltipPriority)
            {
                input.TooltipPriority = priority;
                input.TooltipOrder = order;
            }
            return true;
        }
        if (input.TooltipGroup is { } group && _overlays is { } overlays)
        {
            for (var i = overlays.Count - 1; i >= 0; i--)
            {
                if (overlays[i] is not UiPopoverInputState { Open: true } current || !ReferenceEquals(current.TooltipGroup, group))
                    continue;
                if (priority < current.TooltipPriority || priority == UiTooltipOpenPriority.Programmatic
                    && order < (current.TooltipRequestOrder?.Invoke() ?? current.TooltipOrder))
                    return false;
                // A surface cannot replace the overlay it is physically nested inside.
                for (var ancestor = input.Parent; ancestor is not null; ancestor = ancestor.Parent)
                    if (ReferenceEquals(ancestor, current))
                        return false;
                if (!RequestOverlayChange(current, false, false, animateClose: false))
                    return false;
                break;
            }
        }
        if (!RequestOverlayChange(input, true, false))
            return false;
        CancelOtherTooltipExits(input);
        input.TooltipPriority = priority;
        input.TooltipOrder = order;
        return true;
    }

    private bool AdvanceTooltipContact(UiPopoverInputState input, UiTooltipPopoverBehavior options, string id, UiRect trigger, bool available)
    {
        var point = ScreenDragPointer;
        if (IsTouchContact)
            input.LastTooltipContact = point;
        else if (input.LastTooltipContact != point)
            input.LastTooltipContact = null;

        if (_state.ActiveId == id && _leftMouseDown && available && IsHostWindowActive)
            MaintainViewportDrag(id, coalesce: false);
        if (input.TooltipHeldAt is { } held && (!available || !IsHostWindowActive || !IsTouchContact ||
            !_leftMouseDown || _leftMouseReleased || DirectContactCancelled || _state.ActiveId != id ||
            DistanceSquared(held, point) > DirectContactSlop * DirectContactSlop))
            RequestOverlayChange(input, false, false);
        if (input.TooltipContact is not { } press)
            return false;
        if (!available || !options.EnableUserInput || !IsHostWindowActive || !IsTouchContact || DirectContactCancelled
            || (!_leftMouseDown && !_leftMouseReleased) || _state.ActiveId != press.YieldingChild
            || !ItemHoverable(id, trigger, setHovered: false)
            || DistanceSquared(press.Origin, point) > DirectContactSlop * DirectContactSlop)
        {
            input.TooltipContact = null;
            return false;
        }
        var remaining = press.Deadline - _state.InputTimeSeconds;
        if (remaining > 0)
        {
            if (_leftMouseReleased)
                input.TooltipContact = null;
            else
                RequestFrameAt(_state.TimeSeconds + remaining);
            return false;
        }

        input.TooltipContact = null;
        if (!TryClaimViewportDrag(id, press.YieldingChild, coalesce: false))
            return false;
        if (options.DismissOnTouchRelease && _leftMouseReleased)
            return false;
        var wasOpen = input.Open;
        var opened = RequestTooltipOpen(input, UiTooltipOpenPriority.DirectInput) && !wasOpen;
        if (opened && options.DismissOnTouchRelease)
            input.TooltipHeldAt = press.Origin;
        else if (opened && !options.Persistent)
            input.ProgrammaticCloseAt = _state.TimeSeconds + 1.5;
        return opened;
    }

    private void ProcessTooltipPopoverTrigger(UiPopoverInputState input, UiTooltipPopoverBehavior options, double leaveDelay,
        UiRect trigger, bool hovered, bool anchorFocused, bool available, bool focusable)
    {
        if (input.ProgrammaticCloseAt is { } timeout && _state.TimeSeconds >= timeout)
            RequestOverlayChange(input, false, false);
        if (!available || !options.EnableUserInput || !IsHostWindowActive)
        {
            input.HoverOpenAt = input.HoverCloseAt = null;
            input.HoverInside = input.AnchorKeyboardFocused = false;
            return;
        }

        var now = _state.TimeSeconds;
        // The focusable tooltip blocks anchor input. Keep tracking its hover so dismissal doesn't look like a fresh entry.
        var inside = !IsTouchContact && input.LastTooltipContact is null
            && (hovered || input.Open && (focusable && Contains(trigger, _mousePosition) && !IsMouseOverHigherTierPopup(input.Tier)
                || OverlayPointerInside(input, trigger)));
        var entered = inside && !input.HoverInside;
        var left = !inside && input.HoverInside;
        var keyboardFocus = anchorFocused && _state.NavCursorVisible && !_state.FocusWithoutKeyboard;
        var focused = keyboardFocus && !input.AnchorKeyboardFocused;
        input.HoverInside = inside;
        input.AnchorKeyboardFocused = keyboardFocus;
        if (hovered && (_leftMousePressed || _rightMousePressed || _middleMousePressed))
        {
            input.HoverOpenAt = null;
            if (input.Open)
                RequestOverlayChange(input, false, false);
            return;
        }
        if (!input.Open)
        {
            if (entered)
                input.HoverOpenAt = now + options.HoverDelaySeconds;
            if (!inside)
                input.HoverOpenAt = null;
            if (focused || input.HoverOpenAt is { } show && now >= show)
            {
                input.HoverOpenAt = null;
                RequestTooltipOpen(input, focused ? UiTooltipOpenPriority.DirectInput : UiTooltipOpenPriority.Hover);
            }
            else if (input.HoverOpenAt is { } next)
                RequestFrameAt(next);
            return;
        }

        if (inside || keyboardFocus || OverlayContains(input, _state.FocusedId) || options.Persistent)
            input.HoverCloseAt = null;
        else if (left)
            input.HoverCloseAt = now + leaveDelay;
        if (input.HoverCloseAt is { } hide && now >= hide)
            RequestOverlayChange(input, false, false);
    }

    private bool OpenPopoverAt(UiPopoverInputState input, UiVector2 point)
    {
        point = WidgetScreenPoint(point);
        var previous = input.ContextPoint;
        if (!RequestOverlayChange(input, true, false))
            return false;
        if (input.Open)
        {
            input.ContextPoint = point;
            if (previous != point)
                _requestFrame?.Invoke();
        }
        return true;
    }
    private void ProcessPopoverPointerTrigger(UiPopoverInputState input, UiPopoverOptions options, UiRect trigger, bool hovered, bool available)
    {
        if (!available)
        {
            input.HoverCloseAt = null;
            input.HoverInside = input.ContextPress = false;
            return;
        }
        if (options.TriggerMode == UiPopoverTriggerMode.Context)
        {
            if (_rightMousePressed)
                input.ContextPress = hovered;
            var keyboard = _state.FocusedId == input.Trigger && _keyEvents.Any(IsContextMenuKey);
            if (_rightMouseReleased && input.ContextPress && hovered)
                OpenPopoverAt(input, _mousePosition);
            else if (keyboard)
                OpenPopoverAt(input, new(trigger.X + trigger.Width / 2, trigger.Y + trigger.Height / 2));
            if (!_rightMouseDown || _rightMouseReleased)
                input.ContextPress = false;
            return;
        }
        if (options.TriggerMode != UiPopoverTriggerMode.Hover)
            return;
        var inside = hovered || input.Open && OverlayPointerInside(input, trigger);
        var entered = inside && !input.HoverInside;
        var left = !inside && input.HoverInside;
        input.HoverInside = inside;
        if (inside)
        {
            input.HoverCloseAt = null;
            if (entered && !input.Open)
                RequestOverlayChange(input, true, false);
        }
        else if (left && input.Open)
            input.HoverCloseAt = _state.TimeSeconds + options.MouseLeaveDelaySeconds;
        if (!inside && input.HoverCloseAt is { } deadline && _state.TimeSeconds >= deadline)
        {
            input.HoverCloseAt = null;
            RequestOverlayChange(input, false, false);
        }
    }
}
