using Duxel.Core;

namespace Duxel.Material3;

// DefaultEffects is critically damped with stiffness 1600 in both 1.5.0 motion schemes.
internal struct MaterialEffectsSpring
{
    private double _position, _velocity, _time;
    private UiSpringCurve _curve;
    private double _damping, _stiffness;
    private float _target;
    private bool _initialized;

    internal bool Settled => _position == _target && _velocity == 0;

    internal float SamplePosition(double time) => Sample(time).Position;

    internal (float Position, float Velocity) Sample(double time)
    {
        if (Settled || time <= _time)
            return ((float)_position, (float)_velocity);
        var (position, velocity) = _curve.Sample(_position - _target, _velocity, time - _time);
        return ((float)(_target + position), (float)velocity);
    }

    internal void Reset(float value, double time, double damping = 1, double stiffness = 1600, float velocity = 0)
    {
        _initialized = true;
        _position = _target = value;
        _velocity = velocity;
        _time = time;
        Configure(damping, stiffness);
    }

    internal void Reset(float value, double time, Material3SpringSpec spring, float velocity = 0)
        => Reset(value, time, spring.DampingRatio, spring.Stiffness, velocity);

    private void Configure(double damping, double stiffness)
    {
        if (damping == _damping && stiffness == _stiffness)
            return;
        _damping = damping;
        _stiffness = stiffness;
        _curve = new(damping, stiffness);
    }

    internal float Update(UiImmediateContext ui, float target, bool snap, double? damping = null, double? stiffness = null)
    {
        var now = ui.GetTime();
        var value = Advance(now, target, snap, damping ?? (_damping > 0 ? _damping : 1),
            stiffness ?? (_stiffness > 0 ? _stiffness : 1600), .05, .5);
        if (!Settled)
            ui.RequestFrameAt(now + 1d / 60);
        return value;
    }

    internal float Update(UiImmediateContext ui, float target, bool snap, Material3SpringSpec spring)
        => Update(ui, target, snap, spring.DampingRatio, spring.Stiffness);

    internal float Advance(double now, float target, bool snap, Material3SpringSpec spring,
        double positionTolerance, double velocityTolerance)
        => Advance(now, target, snap, spring.DampingRatio, spring.Stiffness, positionTolerance, velocityTolerance);

    internal float Advance(double now, float target, bool snap, double damping, double stiffness,
        double positionTolerance, double velocityTolerance)
    {
        if (snap || !_initialized || now < _time)
        {
            _initialized = true;
            _position = _target = target;
            _velocity = 0;
        }
        else if (_position != _target || _velocity != 0)
        {
            var time = now - _time;
            var difference = _position - _target;
            var sample = _curve.Sample(difference, _velocity, time);
            _position = _target + sample.Position;
            _velocity = sample.Velocity;
        }
        Configure(damping, stiffness);
        _target = target;
        _time = now;
        if (Math.Abs(_position - target) < positionTolerance && Math.Abs(_velocity) < velocityTolerance)
        {
            _velocity = 0;
            return (float)(_position = target);
        }
        return (float)_position;
    }
}
