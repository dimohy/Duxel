using System;
using Duxel.Core;

namespace Duxel.Scenes;

/// <summary>Two ways to tessellate a cubic Bézier curve. Coordinates and tolerance use the same units.</summary>
public sealed class BezierComparison
{
    private const int Depth = 10;
    public const int Samples = 257;
    private readonly UiVector2[] _fixed = new UiVector2[65];
    private readonly UiVector2[] _adaptive = new UiVector2[(1 << Depth) + 1];
    private Curve _curve;
    private float _tolerance;

    public readonly record struct Curve(UiVector2 Start, UiVector2 First, UiVector2 Second, UiVector2 End)
    {
        public UiVector2 At(float t)
        {
            var s = 1 - t;
            var a = s * s * s;
            var b = 3 * s * s * t;
            var c = 3 * s * t * t;
            var d = t * t * t;
            return new(a * Start.X + b * First.X + c * Second.X + d * End.X,
                a * Start.Y + b * First.Y + c * Second.Y + d * End.Y);
        }
    }

    public readonly record struct Reading(int Segments, float SampledError);
    public Reading Fixed { get; private set; }
    public Reading Adaptive { get; private set; }
    public ReadOnlySpan<UiVector2> FixedPoints => _fixed.AsSpan(0, Fixed.Segments + 1);
    public ReadOnlySpan<UiVector2> AdaptivePoints => _adaptive.AsSpan(0, Adaptive.Segments + 1);

    public void Update(Curve curve, int segments, float tolerance)
    {
        if (segments is < 1 or > 64) throw new ArgumentOutOfRangeException(nameof(segments));
        if (!float.IsFinite(tolerance) || tolerance <= 0) throw new ArgumentOutOfRangeException(nameof(tolerance));
        var changed = curve != _curve;
        if (changed || Fixed.Segments != segments)
        {
            for (var i = 0; i <= segments; i++) _fixed[i] = curve.At((float)i / segments);
            Fixed = Measure(curve, _fixed.AsSpan(0, segments + 1));
        }
        if (changed || _tolerance != tolerance)
        {
            var count = 1;
            _adaptive[0] = curve.Start;
            Split(curve, tolerance * tolerance, Depth, ref count);
            Adaptive = Measure(curve, _adaptive.AsSpan(0, count));
            _tolerance = tolerance;
        }
        _curve = curve;
    }

    private void Split(Curve curve, float toleranceSquared, int depth, ref int count)
    {
        var (a, b, c, d) = curve;
        // Use the finite chord. Collinear handles can extend past the endpoints.
        if (depth == 0 || DistanceSquared(b, a, d) <= toleranceSquared && DistanceSquared(c, a, d) <= toleranceSquared)
        {
            _adaptive[count++] = d;
            return;
        }

        static UiVector2 Mid(UiVector2 p, UiVector2 q) => new((p.X + q.X) * .5f, (p.Y + q.Y) * .5f);
        var ab = Mid(a, b);
        var bc = Mid(b, c);
        var cd = Mid(c, d);
        var left = Mid(ab, bc);
        var right = Mid(bc, cd);
        var center = Mid(left, right);
        Split(new(a, ab, left, center), toleranceSquared, depth - 1, ref count);
        Split(new(center, right, cd, d), toleranceSquared, depth - 1, ref count);
    }

    private static float DistanceSquared(UiVector2 point, UiVector2 a, UiVector2 b)
    {
        var x = b.X - a.X;
        var y = b.Y - a.Y;
        var dx = point.X - a.X;
        var dy = point.Y - a.Y;
        var lengthSquared = x * x + y * y;
        var t = lengthSquared > 0 ? Math.Clamp((dx * x + dy * y) / lengthSquared, 0, 1) : 0;
        dx -= t * x;
        dy -= t * y;
        return dx * dx + dy * dy;
    }

    // A sampled maximum, not an analytic bound. Run only when the geometry changes.
    private static Reading Measure(Curve curve, ReadOnlySpan<UiVector2> points)
    {
        var max = 0f;
        for (int i = 0; i < Samples; i++)
        {
            var sample = curve.At((float)i / (Samples - 1));
            var nearest = float.PositiveInfinity;
            for (int j = 1; j < points.Length; j++)
                nearest = MathF.Min(nearest, DistanceSquared(sample, points[j - 1], points[j]));
            max = MathF.Max(max, nearest);
        }
        return new(points.Length - 1, MathF.Sqrt(max));
    }

    /// <summary>Draw both paths over the same coordinate system or translate one for side-by-side comparison.</summary>
    public void Paint(UiDrawListBuilder draw, UiTextureId white, UiVector2 offset, bool adaptive, UiColor color, bool vertices)
    {
        if (Fixed.Segments == 0) throw new InvalidOperationException("Call Update before painting.");
        UiVector2 Move(UiVector2 p) => new(p.X + offset.X, p.Y + offset.Y);
        var points = adaptive ? AdaptivePoints : FixedPoints;
        if (adaptive)
        {
            Span<UiVector2> shifted = stackalloc UiVector2[points.Length];
            for (var i = 0; i < points.Length; i++) shifted[i] = Move(points[i]);
            draw.AddPolyline(shifted, false, color, 3);
        }
        else
            draw.AddBezierCubic(Move(_curve.Start), Move(_curve.First), Move(_curve.Second), Move(_curve.End),
                color, 3, Fixed.Segments);
        if (vertices)
            foreach (var point in points)
            {
                draw.AddCircleFilled(Move(point), 4, color, white);
                draw.AddCircleFilled(Move(point), 1.9f, new(15, 28, 47), white);
            }
    }
}
