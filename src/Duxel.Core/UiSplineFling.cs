namespace Duxel.Core;

/// <summary>AndroidX Compose 1.12 spline decay expressed in Duxel's logical coordinates.</summary>
internal readonly struct UiSplineFling
{
    private const float Inflection = .35f;
    private const float Friction = .015f;
    private const float PhysicalCoefficient = 9.80665f * 39.37f * 160 * .84f;
    private static readonly float DecelerationRate = (float)(Math.Log(.78) / Math.Log(.9));

    internal UiSplineFling(float velocity, float frictionMultiplier = 1)
    {
        if (!float.IsFinite(velocity) || MathF.Abs(velocity) <= 1)
            return;

        // Both Android's physical coefficient and its pixel velocity scale by density.
        // In logical units those scale factors cancel.
        var coefficient = (double)(Friction * PhysicalCoefficient) * frictionMultiplier;
        var logVelocity = Math.Log(Inflection * MathF.Abs(velocity) / (double)coefficient);
        var exponent = logVelocity / (DecelerationRate - 1d);
        Duration = Math.Floor(1000 * Math.Exp(exponent)) / 1000;
        Distance = Math.CopySign(coefficient * Math.Exp(DecelerationRate * exponent), velocity);
    }

    internal double Duration { get; }
    internal double Distance { get; }

    internal double Displacement(double elapsed)
    {
        if (elapsed <= 0 || Duration <= 0)
            return 0;
        if (elapsed >= Duration)
            return Distance;
        return Distance * Spline.Fraction(Math.Floor(elapsed * 1000) / (Duration * 1000));
    }

    internal float Velocity(double elapsed)
    {
        if (elapsed < 0 || elapsed >= Duration)
            return 0;
        var progress = Math.Floor(elapsed * 1000) / (Duration * 1000);
        return (float)Math.Clamp(Distance / Duration * Spline.Slope(progress), -float.MaxValue, float.MaxValue);
    }

    internal double TimeAtDisplacement(double position) =>
        Distance == 0 ? 0 : Duration * Spline.ProgressAtFraction(Math.Clamp(position / Distance, 0, 1));

    // Compose interpolates 100 samples of the spline. Initialize the table on the first fling.
    private static class Spline
    {
        private const int SampleCount = 100;
        private static readonly float[] Positions = BuildPositions();

        internal static double Fraction(double progress)
        {
            var position = progress * SampleCount;
            var index = Math.Min((int)position, SampleCount - 1);
            return Positions[index] + (Positions[index + 1] - Positions[index]) * (position - index);
        }

        internal static double Slope(double progress)
        {
            var index = Math.Min((int)(progress * SampleCount), SampleCount - 1);
            return (Positions[index + 1] - Positions[index]) * SampleCount;
        }

        internal static double ProgressAtFraction(double fraction)
        {
            if (fraction is <= 0 or >= 1)
                return fraction;
            var lower = 0;
            var upper = SampleCount;
            while (upper - lower > 1)
            {
                var middle = (lower + upper) / 2;
                if (Positions[middle] < fraction)
                    lower = middle;
                else
                    upper = middle;
            }
            var amount = (fraction - Positions[lower]) / (Positions[upper] - Positions[lower]);
            return (lower + amount) / SampleCount;
        }

        private static float[] BuildPositions()
        {
            var positions = new float[SampleCount + 1];
            var curve = new UiCubicBezier(.5 * Inflection, .5, Inflection, 1);
            for (var i = 1; i < SampleCount; i++)
                positions[i] = (float)curve.Evaluate((double)i / SampleCount);
            positions[SampleCount] = 1;
            return positions;
        }
    }
}
