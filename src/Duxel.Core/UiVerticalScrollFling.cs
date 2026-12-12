namespace Duxel.Core;

/// <summary>Applies a released content velocity to its captured scroll route.</summary>
internal struct UiVerticalScrollFling
{
    private readonly float _velocity;
    private readonly UiSplineFling _trajectory;
    private double? _start;
    private double _position;

    internal UiVerticalScrollFling(float velocity)
    {
        _velocity = velocity;
        _trajectory = new(_velocity);
    }

    internal readonly bool IsActive => _trajectory.Duration > 0;

    internal float TransferAtStart(UiVerticalScrollRoute route)
    {
        var available = _velocity;
        this = default;
        return route.AfterFling(0, available);
    }

    internal bool Advance(UiImmediateContext ui, UiVerticalScrollRoute route, bool reducedMotion, out float edgeVelocity)
    {
        var now = ui.GetTime();
        _start ??= now;
        var elapsed = now - _start.Value;
        var position = _trajectory.Displacement(elapsed);
        var delta = position - _position;
        var remainder = !reducedMotion && delta != 0 ? route.Scroll(delta, UiNestedScrollSource.Fling) : 0;
        _position = position;

        var reachedEdge = Math.Abs(remainder) > .5;
        edgeVelocity = 0;
        if (reducedMotion || reachedEdge || elapsed >= _trajectory.Duration)
        {
            if (reducedMotion)
                route.AfterFling(0, 0);
            else if (reachedEdge)
            {
                // The sampled frame can run past the boundary. Transfer only the
                // velocity at the distance the scroll route actually reached.
                var boundary = position - remainder;
                var available = Math.Abs(boundary) < .001 ? _velocity : _trajectory.Velocity(_trajectory.TimeAtDisplacement(boundary));
                available = Math.Clamp(available, MathF.Min(0, _velocity), MathF.Max(0, _velocity));
                edgeVelocity = route.AfterFling(_velocity - available, available);
            }
            else
                route.AfterFling(_velocity, 0);
            this = default;
            return true;
        }

        ui.RequestFrameAt(Math.Min(_start.Value + _trajectory.Duration, now + 1d / 60));
        return false;
    }
}
