namespace Duxel.Core;

internal readonly record struct UiDrawerSwipeUpdate(UiDragPhase Phase, float Reveal, bool? TargetOpen, float RevealVelocity)
{
    internal bool Finished => Phase is UiDragPhase.Released or UiDragPhase.Cancelled;
}

/// <summary>Tracks the horizontal offset between a navigation drawer's closed and open anchors.</summary>
internal struct UiDrawerHorizontalSwipe(bool screenSpace)
{
    private UiAxisDragTracker _drag = new(screenSpace);
    private float _width, _start;
    private bool _openAtStart, _rightToLeftAtStart;

    internal void Capture(UiImmediateContext ui, uint clickRevision, bool eligible, float width)
    {
        if (_drag.Capture(ui, clickRevision, eligible && width > 0 && float.IsFinite(width)))
            _width = width;
    }

    internal UiDrawerSwipeUpdate? Update(UiImmediateContext ui, string id, bool enabled, bool open,
        bool rightToLeft, float reveal)
    {
        enabled &= !_drag.IsActive || _openAtStart == open && _rightToLeftAtStart == rightToLeft;
        var movement = _drag.Update(ui, id, enabled, horizontal: true, coalesce: false);
        if (movement is null && _width > 0 &&
            _drag.StartDisplacement(ui, enabled, horizontal: true) is { } displacement)
        {
            var opening = (displacement < 0) == rightToLeft;
            if ((opening ? reveal < 1 : reveal > 0) &&
                _drag.TryStart(ui, id, displacement, coalesce: false) is { } started)
            {
                _start = reveal;
                _openAtStart = open;
                _rightToLeftAtStart = rightToLeft;
                movement = started;
            }
        }
        if (movement is not { } drag)
            return null;

        var direction = _rightToLeftAtStart ? -1 : 1;
        var progress = Math.Clamp(_start + drag.Total * direction / _width, 0, 1);
        bool? target = null;
        if (drag.Phase == UiDragPhase.Released)
        {
            var velocity = drag.Velocity * direction;
            target = MathF.Abs(velocity) >= 400 ? velocity > 0
                : progress > .5f || progress == .5f && !_openAtStart;
        }
        var releaseVelocity = drag.Phase == UiDragPhase.Released ? drag.Velocity * direction / _width : 0;
        return new(drag.Phase, progress, target, releaseVelocity);
    }
}
