namespace Duxel.Core;

// The ancestor continues the same trajectory from the point the child reached its edge.
internal sealed class UiHorizontalScrollFling(UiSplineFling trajectory, double start, double position, int direction)
{
    private double _position = position;
    internal bool IsActive { get; private set; } = true;
    internal int Direction => Math.Sign(trajectory.Distance) * direction;
    internal double End => start + trajectory.Duration;

    internal double Advance(double now)
    {
        var elapsed = now - start;
        var next = trajectory.Displacement(elapsed);
        var delta = (next - _position) * direction;
        _position = next;
        IsActive = elapsed < trajectory.Duration;
        return delta;
    }
}
