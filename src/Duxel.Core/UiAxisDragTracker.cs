namespace Duxel.Core;

/// <summary>Tracks one pointer and arbitrates an axis drag against a pending descendant click.</summary>
internal struct UiAxisDragTracker(bool screenSpace)
{
    internal const float StartThreshold = 6;
    private UiVector2 _origin;
    private float _last, _velocity;
    private double _lastTime;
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
        _origin = screenSpace ? ui.ScreenDragPointer : input.MousePosition;
        _last = _velocity = 0;
        _lastTime = ui.DragInputTime;
        return _candidate;
    }

    internal float? StartDisplacement(UiImmediateContext ui, bool enabled, bool horizontal)
    {
        var input = ui.DragPointer;
        if (!enabled || !input.LeftMouseDown)
            _candidate = false;
        if (!_candidate || IsActive || input.LeftMousePressed)
            return null;

        var movement = Displacement(screenSpace ? ui.ScreenDragPointer : input.MousePosition);
        var main = horizontal ? movement.X : movement.Y;
        var cross = horizontal ? movement.Y : movement.X;
        if (MathF.Max(MathF.Abs(main), MathF.Abs(cross)) < StartThreshold)
            return null;

        _candidate = false;
        return MathF.Abs(main) > MathF.Abs(cross) ? main : null;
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
        var movement = Displacement(screenSpace ? ui.ScreenDragPointer : input.MousePosition);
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

    private readonly UiVector2 Displacement(UiVector2 position)
        => new(position.X - _origin.X, position.Y - _origin.Y);
}
