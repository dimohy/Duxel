using System.Numerics;

namespace Duxel.Core;

// The editor owns the gesture until the touch is released. Use input timestamps
// for speed, then sample the same time-based decay as a scroll viewport.
internal struct UiTouchTextPan(UiVector2 origin, double time)
{
    private UiVector2 _last = origin;
    private double _lastTime = time;
    private Vector2 _velocity;
    private UiSplineFling _fling;
    private double _start, _distance;

    internal readonly bool IsCoasting => _fling.Duration > 0;

    internal UiVector2 Track(UiVector2 point, double now)
    {
        var delta = new Vector2(_last.X - point.X, _last.Y - point.Y);
        if (delta == default) return default;

        var elapsed = (float)(now - _lastTime);
        if (elapsed > 0)
        {
            // Average the last few moves. A batched final event alone is a
            // poor estimate of how quickly the finger was moving.
            var sample = delta / elapsed;
            _velocity = _velocity == default || Vector2.Dot(sample, _velocity) < 0
                ? sample : Vector2.Lerp(_velocity, sample, MathF.Min(1, elapsed / .05f));
        }
        _lastTime = now;
        _last = point;
        return new(delta.X, delta.Y);
    }

    internal void Release(UiImmediateContext ui)
    {
        if (ui.HostPrefersReducedMotion || ui.DirectContactCancelled || ui.DragInputTime - _lastTime > .12)
            return;
        var speed = _velocity.Length();
        if (!float.IsFinite(speed) || speed < 50) return;
        // Android's touch fling thresholds are expressed in logical units/s.
        _fling = new(MathF.Min(speed, 8000));
        _velocity /= speed;
        _start = ui.GetTime();
        ui.RequestFrameAt(_start + 1d / 60);
    }

    internal UiVector2 Advance(UiImmediateContext ui)
    {
        var now = ui.GetTime();
        var elapsed = now - _start;
        var distance = _fling.Displacement(elapsed);
        var delta = _velocity * (float)(distance - _distance);
        _distance = distance;
        if (elapsed >= _fling.Duration)
            this = default;
        else
            ui.RequestFrameAt(Math.Min(_start + _fling.Duration, now + 1d / 60));
        return new(delta.X, delta.Y);
    }
}
