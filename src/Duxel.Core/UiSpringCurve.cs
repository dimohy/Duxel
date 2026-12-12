namespace Duxel.Core;

internal readonly struct UiSpringCurve(double damping, double stiffness)
{
    private readonly double _decay = damping * Math.Sqrt(stiffness);
    private readonly double _oscillation = damping < 1 ? Math.Sqrt(stiffness * (1 - damping * damping)) : 0;
    private readonly double _overdampedSlow = damping > 1
        ? stiffness / (damping * Math.Sqrt(stiffness) + Math.Sqrt(stiffness * (damping * damping - 1)))
        : 0;

    internal (float Position, float Velocity) SampleCompose(float from, float target, float initialVelocity, double elapsed)
    {
        // FloatSpringSpec samples at whole milliseconds. The epsilon only corrects
        // round-off when subtracting two absolute frame times on an exact millisecond.
        var milliseconds = Math.Floor(Math.Max(0, elapsed) * 1000 + 1e-9);
        var (difference, velocity) = Sample(from - target, initialVelocity, milliseconds / 1000);
        return ((float)(target + difference), (float)velocity);
    }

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
