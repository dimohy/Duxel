using Duxel.Core;

namespace Duxel.Material3;

internal readonly struct MaterialScrollDecay
{
    private readonly UiSplineFling _spline;
    private readonly Func<double, double>? _sample;
    private readonly double _rate, _distanceScale;

    internal MaterialScrollDecay(float velocity, float friction = 1, bool exponential = false)
    {
        if (!AcceptsVelocity(velocity))
            return;
        if (exponential)
        {
            _rate = 4.2f * Math.Max(.0001, friction);
            _distanceScale = velocity / _rate;
            Duration = Math.Log(Math.Abs(velocity) / .1) / _rate;
        }
        else
        {
            _spline = new(velocity, friction);
            Duration = _spline.Duration;
        }
    }

    internal MaterialScrollDecay(double duration, Func<double, double> displacement)
    {
        if (!double.IsFinite(duration) || duration < 0 || duration > 0 && displacement is null)
            throw new InvalidOperationException("A custom scroll decay requires a finite duration and a displacement function.");
        Duration = duration;
        _sample = displacement;
    }

    internal static bool AcceptsVelocity(float velocity) => float.IsFinite(velocity) && MathF.Abs(velocity) > 1;
    internal double Duration { get; }
    internal double Distance => Displacement(Duration);
    internal UiSplineFling Spline => _spline;

    internal double Displacement(double elapsed)
    {
        if (elapsed <= 0)
            return 0;
        if (_sample is { } sample)
        {
            var value = sample(Math.Min(elapsed, Duration));
            if (!double.IsFinite(value) || Math.Abs(value) > float.MaxValue)
                throw new InvalidOperationException("A custom scroll decay must return a finite, representable distance.");
            return value;
        }
        if (_rate == 0)
            return _spline.Displacement(elapsed);

        var time = Math.Floor(Math.Min(elapsed, Duration) * 1000) / 1000;
        return -_distanceScale * double.ExpM1(-_rate * time);
    }

    internal double TimeAtDisplacement(double position)
    {
        if (_spline.Duration > 0)
            return _spline.TimeAtDisplacement(position);
        var distance = Distance;
        if (distance == 0 || position == 0)
            return 0;
        if (Math.Abs(position) >= Math.Abs(distance))
            return Duration;
        var before = 0d;
        var after = Duration;
        for (var step = 0; step < 64 && after - before > .0001; step++)
        {
            var fraction = before + (after - before) / 2;
            if (fraction == before || fraction == after)
                break;
            if (Math.Abs(Displacement(fraction)) < Math.Abs(position))
                before = fraction;
            else
                after = fraction;
        }
        return after;
    }

    internal float Velocity(double elapsed)
    {
        if (_spline.Duration > 0)
            return _spline.Velocity(elapsed);
        if (elapsed < 0 || elapsed >= Duration)
            return 0;
        if (_sample is null)
            return (float)(_distanceScale * _rate * Math.Exp(-_rate * elapsed));
        var before = Math.Max(0, elapsed - .0005);
        var after = Math.Min(Duration, elapsed + .0005);
        if (before == after)
            return 0;
        var slope = (Displacement(after) - Displacement(before)) / (after - before);
        return (float)Math.Clamp(slope, -float.MaxValue, float.MaxValue);
    }
}
