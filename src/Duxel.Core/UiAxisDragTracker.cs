namespace Duxel.Core;

/// <summary>Tracks one pointer and arbitrates an axis drag against a pending descendant click.</summary>
internal struct UiAxisDragTracker(bool screenSpace)
{
    internal const float StartThreshold = 6;
    private UiVector2 _origin;
    private float _last, _velocity;
    private double _lastTime, _lastSample;
    private string? _yieldingChild;
    private bool _candidate;

    internal bool IsActive { get; private set; }
    internal bool IsTracking => _candidate || IsActive;

    internal bool Capture(UiImmediateContext ui, uint clickRevision, bool eligible)
    {
        var input = ui.DragPointer;
        if (!input.LeftMousePressed)
            return false;

        _candidate = eligible && ui.CanStartViewportDrag(clickRevision, out _yieldingChild);
        _origin = ui.ScreenDragPointer;
        _last = _velocity = 0;
        _lastTime = ui.DragInputTime;
        return _candidate;
    }

    internal static UiScrollAxis? Intent(UiVector2 movement)
    {
        float x = MathF.Abs(movement.X);
        float y = MathF.Abs(movement.Y);
        if (MathF.Max(x, y) < StartThreshold)
            return null;
        return x > y ? UiScrollAxis.Horizontal : y > x ? UiScrollAxis.Vertical : UiScrollAxis.Both;
    }

    internal float? StartDisplacement(UiImmediateContext ui, bool enabled, bool horizontal)
    {
        var input = ui.DragPointer;
        if (!enabled || !input.LeftMouseDown)
            _candidate = false;
        if (!_candidate || IsActive || input.LeftMousePressed)
            return null;

        var movement = Displacement(ui);
        if (Intent(movement) is not { } intent)
            return null;

        _candidate = false;
        if (intent != (horizontal ? UiScrollAxis.Horizontal : UiScrollAxis.Vertical))
            return null;
        return horizontal ? movement.X : movement.Y;
    }

    internal UiAxisDrag? TryStart(UiImmediateContext ui, string id, float displacement, bool coalesce)
    {
        if (!ui.TryClaimViewportDrag(id, _yieldingChild, coalesce))
            return null;

        IsActive = true;
        return Track(UiDragPhase.Started, displacement, ui.DragInputTime);
    }

    internal UiAxisDrag? Update(UiImmediateContext ui, string id, bool enabled, bool horizontal, bool coalesce)
    {
        if (!IsActive)
            return null;

        var input = ui.DragPointer;
        var movement = Displacement(ui);
        var main = horizontal ? movement.X : movement.Y;
        var ownsPointer = enabled && ui.MaintainViewportDrag(id, coalesce);
        if (ownsPointer && !input.LeftMouseReleased && input.LeftMouseDown)
            return main == _last ? null : Track(UiDragPhase.Moved, main, ui.DragInputTime);

        ui.ReleaseViewportDrag(id);
        IsActive = _candidate = false;
        return ownsPointer && input.LeftMouseReleased
            ? Track(UiDragPhase.Released, main, ui.DragInputTime)
            : Track(UiDragPhase.Cancelled, _last, ui.DragInputTime);
    }

    // A control which already owns its press does not need a second viewport capture.
    // Report cancellation separately from a release outside the original bounds.
    internal UiAxisDrag? FollowPress(UiImmediateContext ui, UiButtonInteraction hit, bool horizontal = true, float slop = 3)
    {
        var pointer = ui.DragPointer;
        if (pointer.LeftMousePressed && hit.Held && ui.CanTrackViewportDrag)
        {
            _origin = ui.ScreenDragPointer;
            _last = _velocity = 0;
            _lastTime = _lastSample = ui.DragInputTime;
            _candidate = IsActive = true;
            return new(UiDragPhase.Started, 0, 0, 0);
        }
        if (!IsActive) return null;
        var move = Displacement(ui);
        var main = horizontal ? move.X : move.Y;
        var cross = horizontal ? move.Y : move.X;
        bool lost = !ui.CanContinueViewportDrag || !ui.IsHostWindowActive || ui.DirectContactCancelled
            || !pointer.LeftMouseReleased && (!hit.Held || !pointer.LeftMouseDown);
        if (lost || _candidate && ui.IsTouchContact && MathF.Abs(cross) > MathF.Max(slop, MathF.Abs(main)))
        {
            IsActive = _candidate = false;
            return new(UiDragPhase.Cancelled, _last, 0, 0);
        }
        // A stationary hold before a flick is not part of its duration. Retain the
        // last movement timestamp separately so a pause after a drag kills velocity.
        if (main != _last) _lastTime = _lastSample;
        _lastSample = ui.DragInputTime;
        if (pointer.LeftMouseReleased)
        {
            IsActive = _candidate = false;
            return Track(UiDragPhase.Released, main, ui.DragInputTime);
        }
        if (_candidate && MathF.Abs(main) < slop) return null;
        _candidate = false;
        return main == _last ? null : Track(UiDragPhase.Moved, main, ui.DragInputTime);
    }

    private UiAxisDrag Track(UiDragPhase phase, float total, double time)
    {
        var delta = total - _last;
        if (delta != 0)
        {
            if (time > _lastTime)
                _velocity = delta / (float)(time - _lastTime);
            _lastTime = time;
            _last = total;
        }
        return new(phase, total, delta, time - _lastTime <= .12 ? _velocity : 0);
    }

    // The surface may slide below a resting pointer, which is not a drag. So only its size and direction count, never its place.
    private readonly UiVector2 Displacement(UiImmediateContext ui)
    {
        var position = ui.ScreenDragPointer;
        var movement = new UiVector2(position.X - _origin.X, position.Y - _origin.Y);
        return screenSpace ? movement : ui.FromScreenMovement(movement);
    }
}
