namespace Duxel.Core;

internal struct UiFloatSpringAnimation
{
    private UiSpringCurve _curve;
    private float _from, _target, _initialVelocity;
    private (float DampingRatio, float Stiffness) _spec;
    private double _started, _endsAt;
    private bool _initialized;

    internal bool IsRunning { get; private set; }
    internal readonly bool IsRunningAt(double time) => time < _endsAt;

    internal void Reset(float value, double time)
    {
        _initialized = true;
        _from = _target = value;
        _initialVelocity = 0;
        _started = _endsAt = time;
        IsRunning = false;
    }

    internal readonly float Sample(double time) => SampleSegment(time).Position;

    private readonly (float Position, float Velocity) SampleSegment(double time) => time < _endsAt
        ? _curve.SampleCompose(_from, _target, _initialVelocity, time - _started)
        : (_target, 0f);

    internal float Advance(double time, float target, bool snap, float dampingRatio, float stiffness)
    {
        if (snap || !_initialized || time < _started)
        {
            Reset(target, time);
            return target;
        }

        var (position, velocity) = SampleSegment(time);
        if (target != _target || _spec != (dampingRatio, stiffness))
        {
            // Keep the value and velocity sampled from the old segment at retargeting.
            // Duration and initial conditions stay fixed until the next change.
            (_from, _target, _initialVelocity, _started) = (position, target, velocity, time);
            if (_spec != (dampingRatio, stiffness))
            {
                _curve = new(dampingRatio, stiffness);
                _spec = (dampingRatio, stiffness);
            }
            _endsAt = time + UiSpringDuration.ComposeSeconds(stiffness, dampingRatio, position - target, velocity, .01f);
        }
        IsRunning = time < _endsAt;
        return IsRunning ? position : _target;
    }
}
