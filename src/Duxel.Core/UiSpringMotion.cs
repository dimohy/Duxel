namespace Duxel.Core;

/// <summary>A time-based spring for interactive values. A new target preserves current velocity.</summary>
/// <remarks>Keep one instance per moving value. Use the same clock for every sample.</remarks>
public struct UiSpringMotion
{
    private double _time, _position, _velocity;
    private bool _initialized;
    private float _target;
    public readonly float Value => (float)_position;
    public readonly float Velocity => (float)_velocity;
    public bool IsRunning
    {
        get; private set;
    }

    public void Reset(float value, double time, float velocity = 0)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(nameof(value));
        if (!double.IsFinite(time))
            throw new ArgumentOutOfRangeException(nameof(time));
        if (!float.IsFinite(velocity))
            throw new ArgumentOutOfRangeException(nameof(velocity));
        _position = value;
        _target = value;
        _velocity = velocity;
        _time = time;
        IsRunning = velocity != 0;
        _initialized = true;
    }

    /// <summary>Samples a target in seconds with angular frequency in radians per second.</summary>
    public float Advance(double time, float target, float angularFrequency, float dampingRatio,
        bool reducedMotion = false, float tolerance = .0005f)
    {
        if (!(angularFrequency > 0 && float.IsFinite(angularFrequency)))
            throw new ArgumentOutOfRangeException(nameof(angularFrequency));
        if (!(dampingRatio > 0 && float.IsFinite(dampingRatio)))
            throw new ArgumentOutOfRangeException(nameof(dampingRatio));
        if (!(tolerance > 0 && float.IsFinite(tolerance)))
            throw new ArgumentOutOfRangeException(nameof(tolerance));
        if (!double.IsFinite(time))
            throw new ArgumentOutOfRangeException(nameof(time));
        if (!float.IsFinite(target))
            throw new ArgumentOutOfRangeException(nameof(target));

        if (!_initialized || reducedMotion || time < _time)
        {
            Reset(target, time);
            return target;
        }
        // A render and an input pass can share a frame. The second pass advances by zero.
        double dt = time - _time;
        // An idle event-driven host may skip seconds. A newly delivered input did
        // not act throughout that pause. Advance only the preceding goal over the gap.
        if (_target != target && dt > .1)
        {
            var previous = new UiSpringCurve(dampingRatio, (double)angularFrequency * angularFrequency);
            var rest = previous.Sample(_position - _target, _velocity, dt);
            _position = _target + rest.Item1;
            _velocity = rest.Item2;
            dt = 0;
        }
        _target = target;
        _time = time;
        if (_position == target && _velocity == 0)
            return target;
        var curve = new UiSpringCurve(dampingRatio, (double)angularFrequency * angularFrequency);
        var (delta, speed) = curve.Sample(_position - target, _velocity, dt);
        _position = target + delta;
        _velocity = speed;
        double threshold = tolerance * Math.Max(1, Math.Abs(target));
        IsRunning = Math.Abs(delta) >= threshold || Math.Abs(speed) >= 10 * threshold;
        if (!IsRunning)
            Reset(target, time);
        return Value;
    }
}
