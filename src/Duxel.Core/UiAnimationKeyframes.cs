namespace Duxel.Core;

/// <summary>Sets an animation value at a fraction of the duration and the easing to the next keyframe.</summary>
[UiDslOptions]
public readonly record struct UiAnimationKeyframe(float Fraction, float Progress, UiAnimationEasing? Easing = null)
{
    /// <summary>Applies a custom cubic curve until the next keyframe. Use this or <see cref="Easing"/>.</summary>
    [UiDslOptions] public UiCubicBezier? Curve { get; init; }
}

public enum UiKeyframeInterpolation
{
    Eased,
    MonotoneSpline
}

public enum UiKeyframeValues
{
    Relative,
    Absolute
}

/// <summary>A reusable sequence of keyframes with optional explicit start and end points.</summary>
public sealed class UiAnimationKeyframes
{
    private readonly UiAnimationKeyframe[] _frames;
    private readonly UiKeyframeValues _values;
    private readonly bool _spline;
    private readonly float? _periodicBias;
    private readonly double[]? _tangents;

    public UiAnimationKeyframes(params UiAnimationKeyframe[] frames) : this(frames, UiKeyframeInterpolation.Eased) { }

    /// <param name="frames">The ordered keyframes, with optional explicit endpoints.</param>
    /// <param name="interpolation">Chooses segment easing or cubic Hermite interpolation.</param>
    /// <param name="periodicBias">Optional endpoint velocity bias, from the last slope at 0 to the first slope at 1.</param>
    /// <param name="values">Interprets the values as fractions of travel or as values in the animated scalar's domain.</param>
    public UiAnimationKeyframes(UiAnimationKeyframe[] frames, UiKeyframeInterpolation interpolation, float? periodicBias,
        UiKeyframeValues values)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (!Enum.IsDefined(interpolation))
            throw new ArgumentOutOfRangeException(nameof(interpolation));
        if (!Enum.IsDefined(values))
            throw new ArgumentOutOfRangeException(nameof(values));
        if (periodicBias is { } bias && (!float.IsFinite(bias) || bias is < 0 or > 1 ||
            interpolation != UiKeyframeInterpolation.MonotoneSpline))
            throw new ArgumentOutOfRangeException(nameof(periodicBias));
        _values = values;
        _spline = interpolation == UiKeyframeInterpolation.MonotoneSpline;
        _periodicBias = periodicBias;
        // Absolute timelines resolve omitted endpoints from the active transition.
        var start = new UiAnimationKeyframe(0, values == UiKeyframeValues.Relative ? 0 : float.NaN);
        var end = new UiAnimationKeyframe(1, values == UiKeyframeValues.Relative ? 1 : float.NaN);
        var snapshot = (UiAnimationKeyframe[])frames.Clone();
        var previous = -1f;
        foreach (var frame in snapshot)
        {
            if (!float.IsFinite(frame.Fraction) || frame.Fraction is < 0 or > 1 || frame.Fraction <= previous ||
                !float.IsFinite(frame.Progress))
                throw new ArgumentException("Use strictly increasing time fractions and finite values.", nameof(frames));
            if (frame.Easing is { } easing && (!Enum.IsDefined(easing) || frame.Curve.HasValue) ||
                _spline && (frame.Easing.HasValue || frame.Curve.HasValue))
                throw new ArgumentException("Choose one segment easing or cubic curve and use eased interpolation.", nameof(frames));
            frame.Curve?.Validate();
            if (values == UiKeyframeValues.Relative &&
                (frame.Progress is < 0 or > 1 || frame.Fraction is 0 or 1 && frame.Progress != frame.Fraction))
                throw new ArgumentException("Relative keyframes require normalized progress with matching endpoints.", nameof(frames));
            previous = frame.Fraction;
        }
        _frames = snapshot switch
        {
            [{ Fraction: 0 }, .., { Fraction: 1 }] => snapshot,
            [{ Fraction: 0 }, ..] => [..snapshot, end],
            [.., { Fraction: 1 }] => [start, ..snapshot],
            _ => [start, ..snapshot, end]
        };
        if (_spline && !float.IsNaN(_frames[0].Progress) && !float.IsNaN(_frames[^1].Progress))
            _tangents = CreateTangents(0, 1);
    }

    public UiAnimationKeyframes(UiAnimationKeyframe[] frames, UiKeyframeInterpolation interpolation, float? periodicBias = null)
        : this(frames, interpolation, periodicBias, UiKeyframeValues.Relative) { }

    internal double[]? PrepareTangents(float from, float to) => _spline ? _tangents ?? CreateTangents(from, to) : null;

    internal float Sample(float fraction, UiAnimationEasing easing) => SampleValue(fraction, easing, 0, 1, PrepareTangents(0, 1));

    internal float SampleValue(float fraction, UiAnimationEasing easing, float from, float to, double[]? tangents)
    {
        var relative = _values == UiKeyframeValues.Relative;
        var value = Interpolate(fraction, easing, relative ? 0 : from, relative ? 1 : to, tangents);
        return (float)(relative ? from + ((double)to - from) * value : value);
    }

    private double Interpolate(float fraction, UiAnimationEasing easing, float source, float target, double[]? tangents)
    {
        if (fraction <= 0)
            return ValueAt(_frames[0], source, target);
        if (fraction >= 1)
            return ValueAt(_frames[^1], source, target);
        var start = 1;
        var end = _frames.Length - 1;
        while (start < end)
        {
            var middle = start + (end - start) / 2;
            if (_frames[middle].Fraction <= fraction)
                start = middle + 1;
            else
                end = middle;
        }
        var from = _frames[start - 1];
        var to = _frames[start];
        var left = (double)ValueAt(from, source, target);
        var difference = ValueAt(to, source, target) - left;
        var duration = (double)to.Fraction - from.Fraction;
        var interval = (fraction - from.Fraction) / duration;
        if (tangents is not null)
        {
            var t = interval;
            var blend = t * t * (3 - 2 * t);
            var tangent = duration * t * (1 - t) * ((1 - t) * tangents[start - 1] - t * tangents[start]);
            return left + difference * blend + tangent;
        }
        var eased = from.Curve is { } curve ? curve.Evaluate(interval) : UiAnimationCurve.Evaluate((float)interval, from.Easing ?? easing);
        return left + difference * eased;
    }

    private static float ValueAt(UiAnimationKeyframe frame, float source, float target)
        => float.IsNaN(frame.Progress) ? frame.Fraction == 0 ? source : target : frame.Progress;

    private double[] CreateTangents(float source, float target)
    {
        var slopes = new double[_frames.Length - 1];
        var tangents = new double[_frames.Length];
        for (var i = 0; i < slopes.Length; i++)
        {
            var from = _frames[i];
            var to = _frames[i + 1];
            slopes[i] = ((double)ValueAt(to, source, target) - ValueAt(from, source, target)) / ((double)to.Fraction - from.Fraction);
            tangents[i] = i == 0 ? slopes[0] : (slopes[i - 1] + slopes[i]) / 2;
        }
        tangents[^1] = slopes[^1];
        if (_periodicBias is { } bias)
        {
            var slope = slopes[^1] * (1 - bias) + slopes[0] * bias;
            slopes[0] = slopes[^1] = tangents[0] = tangents[^1] = slope;
        }
        for (var i = 0; i < slopes.Length; i++)
        {
            var slope = slopes[i];
            if (slope == 0)
            {
                tangents[i] = tangents[i + 1] = 0;
                continue;
            }
            var a = tangents[i] / slope;
            var b = tangents[i + 1] / slope;
            var magnitude = Math.Sqrt(a * a + b * b);
            if (magnitude > 9)
            {
                var factor = 3 / magnitude;
                tangents[i] *= factor;
                tangents[i + 1] *= factor;
            }
        }
        return tangents;
    }
}
