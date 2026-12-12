// Derived from AndroidX Compose Animation Core 1.12.0, SpringEstimation.kt.
// Copyright 2020 The Android Open Source Project
// SPDX-License-Identifier: Apache-2.0

namespace Duxel.Core;

internal static class UiSpringDuration
{
    private const long MaxMilliseconds = long.MaxValue / 1_000_000;

    internal static double ComposeSeconds(float stiffness, float dampingRatio, float difference, float velocity, float threshold)
    {
        if (dampingRatio == 0)
            return MaxMilliseconds / 1000d;
        if (difference == 0 && velocity == 0)
            return 0;

        // FloatSpringSpec normalizes both values in single precision before solving.
        double position = MathF.Abs(difference / threshold);
        double speed = (difference < 0 ? -velocity : velocity) / threshold;
        var damping = 2d * dampingRatio * Math.Sqrt(stiffness);
        var discriminant = damping * damping - 4d * stiffness;
        var realRoot = Math.Sqrt(Math.Max(0, discriminant));
        var first = (-damping + realRoot) / 2;
        var second = (-damping - realRoot) / 2;
        double seconds;
        if (dampingRatio < 1)
        {
            // For an oscillating spring Compose uses the exponential envelope.
            var sine = (speed - first * position) / (Math.Sqrt(Math.Max(0, -discriminant)) / 2);
            seconds = Math.Log(1 / Math.Sqrt(position * position + sine * sine)) / first;
        }
        else if (dampingRatio == 1)
            seconds = Critical(first, position, speed);
        else
            seconds = Overdamped(first, second, position, speed);

        var milliseconds = seconds * 1000;
        return milliseconds > 0 ? (long)Math.Min(milliseconds, MaxMilliseconds) / 1000d : 0;
    }

    private static double Critical(double root, double position, double speed)
    {
        var slope = speed - root * position;
        var firstGuess = -Math.Log(position) / root;
        var lambda = -Math.Log(Math.Abs(slope));
        var secondGuess = lambda;
        for (var index = 0; index < 6; index++)
            secondGuess = lambda - Math.Log(Math.Abs(secondGuess / root));
        var time = ChooseFinite(firstGuess, secondGuess / root);

        var turningPoint = -(root * position + slope) / (root * slope);
        var turningValue = position * Math.Exp(root * turningPoint) + slope * turningPoint * Math.Exp(root * turningPoint);
        var target = 1d;
        if (turningPoint > 0)
        {
            if (-turningValue < 1)
            {
                if (slope < 0 && position > 0)
                    time = 0;
            }
            else
            {
                time = -2 / root - position / slope;
                target = -1;
            }
        }

        for (var index = 0; index < 100; index++)
        {
            var previous = time;
            var decay = Math.Exp(root * time);
            var displacement = (position + slope * time) * decay;
            var derivative = (slope * (root * time + 1) + position * root) * decay;
            time -= (displacement - target) / derivative;
            if (!(Math.Abs(time - previous) > .001))
                break;
        }
        return time;
    }

    private static double Overdamped(double slow, double fast, double position, double speed)
    {
        var fastWeight = (slow * position - speed) / (slow - fast);
        var slowWeight = position - fastWeight;
        var time = ChooseFinite(-Math.Log(Math.Abs(slowWeight)) / slow, -Math.Log(Math.Abs(fastWeight)) / fast);
        var turningPoint = Math.Log((slowWeight * slow) / (-fastWeight * fast)) / (fast - slow);
        var target = 1d;
        if (turningPoint > 0)
        {
            var turningValue = slowWeight * Math.Exp(slow * turningPoint) + fastWeight * Math.Exp(fast * turningPoint);
            if (-turningValue < 1)
            {
                if (fastWeight > 0 && slowWeight < 0)
                    time = 0;
            }
            else
            {
                time = Math.Log(-(fastWeight * fast * fast) / (slowWeight * slow * slow)) / (slow - fast);
                target = -1;
            }
        }

        if (Math.Abs(slowWeight * slow * Math.Exp(slow * time) + fastWeight * fast * Math.Exp(fast * time)) < .0001)
            return time;
        for (var index = 0; index < 100; index++)
        {
            var previous = time;
            var slowDecay = Math.Exp(slow * time);
            var fastDecay = Math.Exp(fast * time);
            var displacement = slowWeight * slowDecay + fastWeight * fastDecay;
            var derivative = slowWeight * slow * slowDecay + fastWeight * fast * fastDecay;
            time -= (displacement - target) / derivative;
            if (!(Math.Abs(time - previous) > .001))
                break;
        }
        return time;
    }

    private static double ChooseFinite(double first, double second) =>
        !double.IsFinite(first) ? second : !double.IsFinite(second) ? first : Math.Max(first, second);
}
