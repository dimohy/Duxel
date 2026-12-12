namespace Duxel.Core;

/// <summary>Captures touch drags and continues their velocity through the horizontal viewport route.</summary>
internal sealed class UiHorizontalContentScroll
{
    private readonly UiScrollOwner _owner = new();
    private UiAxisDragTracker _drag;
    private WeakReference<UiImmediateContext>? _context;
    private string? _dragId;
    private bool _cancelledTap;

    internal bool IsTracking => _drag.IsTracking || _cancelledTap;
    internal bool IsDragging => _drag.IsActive;
    internal bool IsFlinging => _owner.HasHorizontalFling;
    internal void StopFling() => _owner.StopHorizontalFling();

    internal bool Advance(UiImmediateContext ui, string id, UiRect bounds, UiHorizontalScrollState state,
        bool interrupted, bool allowFling)
    {
        if (!_owner.IsBoundTo(ui, id))
        {
            Release();
            _owner.Bind(ui, id);
            _context ??= new(ui);
            _context.SetTarget(ui);
            _dragId = id;
        }
        var enabled = state.Maximum > 0 && ui.CanContinueViewportDrag && !ui.DirectContactCancelled;
        using var route = ui.BeginScrollContentViewport(bounds, bounds, UiScrollAxis.Horizontal,
            _owner, state.Offset, state.Maximum, rightToLeft: false, interruptedFling: interrupted || !enabled || !allowFling);

        var movement = _drag.Update(ui, id, enabled, horizontal: true, coalesce: true);
        if (movement is null && _drag.IsTracking && !_drag.IsActive)
        {
            if (_drag.StartDisplacement(ui, enabled, horizontal: true) is { } displacement)
                movement = _drag.TryStart(ui, id, displacement, coalesce: true);
            // Yield an off-axis swipe to its enclosing viewport without treating its release as a tap.
            if (!_drag.IsTracking && ui.DragPointer.LeftMouseDown)
                _cancelledTap = true;
        }
        if (movement is { } drag)
        {
            if (drag.Delta != 0)
                ui.RouteHorizontalDrag(0, ui.BeforeHorizontalDrag(-drag.Delta));
            if (drag.Phase == UiDragPhase.Released && _owner.AllowsHorizontalFling)
            {
                var fling = new UiSplineFling(-drag.Velocity);
                if (fling.Duration > 0)
                    _owner.ContinueHorizontalFling(new(fling, ui.GetTime(), 0, 1));
            }
        }
        var movedByFling = IsFlinging;
        route.AdvanceHorizontalFling();
        state.SetOffset((float)route.HorizontalOffsetOr(state.Offset));
        var cancelledTap = _cancelledTap;
        if (!ui.DragPointer.LeftMouseDown)
            _cancelledTap = false;
        return movement.HasValue || _drag.IsActive || movedByFling || cancelledTap;
    }

    internal void Capture(UiImmediateContext ui, uint clickRevision, bool press, bool stopAndHold)
    {
        if (_drag.Capture(ui, clickRevision, press) && stopAndHold && _dragId is { } id)
            _drag.TryStart(ui, id, 0, coalesce: true);
    }

    internal void Release()
    {
        if (_dragId is { } id && _context is not null && _context.TryGetTarget(out var ui))
            ui.ReleaseViewportDrag(id);
        _dragId = null;
        _owner.Release();
        _drag = default;
        _cancelledTap = false;
    }
}
