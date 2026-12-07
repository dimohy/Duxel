using Duxel.Core;

namespace Duxel.Material3;

// DefaultEffects is critically damped with stiffness 1600 in both 1.5.0 motion schemes.
internal struct MaterialEffectsSpring
{
    private double _position, _velocity, _time;
    private MaterialSpringCurve _curve;
    private double _damping, _stiffness;
    private float _target;
    private bool _initialized;

    internal bool Settled => _position == _target && _velocity == 0;

    internal float SamplePosition(double time) => Settled || time <= _time ? (float)_position
        : (float)(_target + _curve.Sample(_position - _target, _velocity, time - _time).Position);

    internal void Reset(float value, double time, double damping = 1, double stiffness = 1600, float velocity = 0)
    {
        _initialized = true;
        _position = _target = value;
        _velocity = velocity;
        _time = time;
        Configure(damping, stiffness);
    }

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

internal readonly struct MaterialSpringCurve(double damping, double stiffness)
{
    private readonly double _decay = damping * Math.Sqrt(stiffness);
    private readonly double _oscillation = damping < 1 ? Math.Sqrt(stiffness * (1 - damping * damping)) : 0;
    private readonly double _overdampedSlow = damping > 1
        ? stiffness / (damping * Math.Sqrt(stiffness) + Math.Sqrt(stiffness * (damping * damping - 1)))
        : 0;

    internal (double Position, double Velocity) Sample(double difference, double velocity, double time)
    {
        if (_overdampedSlow > 0)
        {
            var fastRate = 2 * _decay - _overdampedSlow;
            var slow = (velocity + fastRate * difference) / (fastRate - _overdampedSlow);
            var slowTerm = slow * Math.Exp(-_overdampedSlow * time);
            var fastTerm = (difference - slow) * Math.Exp(-fastRate * time);
            return (slowTerm + fastTerm, -_overdampedSlow * slowTerm - fastRate * fastTerm);
        }

        var decay = Math.Exp(-_decay * time);
        if (_oscillation == 0)
        {
            var slope = velocity + _decay * difference;
            return ((difference + slope * time) * decay, (velocity - _decay * slope * time) * decay);
        }

        var amplitude = (velocity + _decay * difference) / _oscillation;
        var (sin, cos) = Math.SinCos(_oscillation * time);
        var wave = difference * cos + amplitude * sin;
        return (wave * decay, (_oscillation * (amplitude * cos - difference * sin) - _decay * wave) * decay);
    }
}
