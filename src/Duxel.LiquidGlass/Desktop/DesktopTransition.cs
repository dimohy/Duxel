using Duxel.Core;

namespace Duxel.LiquidGlass;

// A captured pointer can reverse a transition before its last frame. Sample
// the outgoing curve on the UI clock first, including after a suspended frame.
internal struct DesktopTransition
{
    private double _start, _duration, _delay;
    private UiCubicBezier _curve;
    private UiSpringCurve? _spring;
    private double _initialVelocity;
    private float _from, _target;
    private bool _initialized;
    internal readonly bool Running => _duration > 0;

    internal float Spring(in GlassMotion motion, float target, double delay = 0,
        double frequency = 13.6, double damping = .71, bool snap = false, double duration = .75,
        double? startTime = null) =>
        Sample(motion, target, snap ? 0 : duration, default, delay, new UiSpringCurve(damping, frequency * frequency), startTime);

    internal float Sample(in GlassMotion motion, float target, double seconds, UiCubicBezier curve, double delay = 0,
        UiSpringCurve? spring = null, double? startTime = null)
    {
        double now = motion.Now;
        if (!_initialized || motion.Reduced || seconds <= 0 || now < _start)
        {
            _initialized = true;
            _duration = 0;
            _start = now;
            return _target = target;
        }
        if (target != _target)
        {
            // Retarget at the actual handoff. A frame arriving later must
            // sample both curves, including the time already spent returning.
            double at = startTime is { } t ? Math.Clamp(t, _start, now) : now;
            _from = ValueAt(at, out double speed);
            _target = target;
            _start = at;
            _duration = _from == target ? 0 : seconds;
            _delay = delay;
            _curve = curve;
            _spring = spring;
            _initialVelocity = speed;
        }
        float current = ValueAt(now, out _);
        if (Running) motion.Again();
        return current;
    }

    private float ValueAt(double now, out double speed)
    {
        var current = _target;
        speed = 0;
        if (Running)
        {
            double elapsed = Math.Max(0, now - _start - _delay);
            if (elapsed >= _duration) _duration = 0;
            else if (_spring is { } active)
            {
                var sample = active.Sample(_from - _target, _initialVelocity, elapsed);
                current += (float)sample.Position;
                speed = sample.Velocity;
            }
            else current = _from + (_target - _from) * (float)_curve.Evaluate(elapsed / _duration);
        }
        return current;
    }
}
