// Rounded-corner construction adapted from AndroidX Graphics Shapes RoundedPolygon.kt and Cubic.kt.
// Copyright 2023 The Android Open Source Project
// SPDX-License-Identifier: Apache-2.0

using System.Numerics;
using Duxel.Core;

namespace Duxel.Material3;

internal readonly record struct MaterialOutlineCurve(Vector2 Start, Vector2 Control1, Vector2 Control2, Vector2 End)
{
    internal static MaterialOutlineCurve Line(Vector2 start, Vector2 end)
        => new(start, Vector2.Lerp(start, end, 1f / 3), Vector2.Lerp(start, end, 2f / 3), end);

    internal MaterialOutlineCurve Reverse() => new(End, Control2, Control1, Start);

    internal (MaterialOutlineCurve Before, MaterialOutlineCurve After) Split(float t)
    {
        var a = Vector2.Lerp(Start, Control1, t);
        var b = Vector2.Lerp(Control1, Control2, t);
        var c = Vector2.Lerp(Control2, End, t);
        var d = Vector2.Lerp(a, b, t);
        var e = Vector2.Lerp(b, c, t);
        var middle = Vector2.Lerp(d, e, t);
        return (new(Start, a, d, middle), new(middle, e, c, End));
    }

    internal Vector2 At(float t)
    {
        var u = 1 - t;
        return Start * (u * u * u) + Control1 * (3 * u * u * t) + Control2 * (3 * u * t * t) + End * (t * t * t);
    }

    internal MaterialOutlineCurve Normalize(Vector2 center, float size)
        => new((Start - center) / size, (Control1 - center) / size, (Control2 - center) / size, (End - center) / size);
}

internal sealed class MaterialLoadingOutline(MaterialOutlineCurve[] curves, MaterialLoadingOutline.Corner[] corners, bool isPath = false)
{
    private const float Epsilon = .0001f;
    private UiPolygon? _fillOutline;

    internal readonly record struct Corner(int Curve, Vector2 Middle, bool Convex, bool AtJoin = false);
    private readonly record struct Cut(Vector2 FirstDirection, Vector2 SecondDirection, float Radius, float Length, float Smoothing);

    internal MaterialOutlineCurve[] Curves { get; } = curves;
    internal Corner[] Corners { get; } = corners;
    internal bool IsPath { get; } = isPath;
    internal int FirstRoundedCurve => !IsPath && Corners[0].Curve == 1 ? 1 : -1;
    internal UiPolygon FillOutline => _fillOutline ??= UiOutlinePath.Flatten(
        [new(ToUi(Curves[0].Start), Curves.Select(static curve =>
            new UiOutlineSegment(ToUi(curve.End), ToUi(curve.Control1), ToUi(curve.Control2))).ToArray())]);

    internal static MaterialLoadingOutline FromPath(ReadOnlySpan<UiOutlineCubic> source, ReadOnlySpan<UiVector2> flat)
    {
        var area = 0d;
        var previous = flat[^1];
        foreach (var point in flat)
        {
            area += (double)previous.X * point.Y - (double)previous.Y * point.X;
            previous = point;
        }

        var curves = new List<MaterialOutlineCurve>(source.Length);
        foreach (var segment in source)
        {
            var curve = new MaterialOutlineCurve(ToVector(segment.Start), ToVector(segment.Control1),
                ToVector(segment.Control2), ToVector(segment.End));
            if (curve.Start != curve.End || curve.Start != curve.Control1 || curve.Start != curve.Control2)
                curves.Add(curve);
        }
        if (area < 0)
        {
            curves.Reverse();
            for (var i = 0; i < curves.Count; i++)
                curves[i] = curves[i].Reverse();
        }

        var corners = new List<Corner>();
        var incoming = AlongBeginning(curves[^1].Reverse());
        for (var i = 0; i < curves.Count; i++)
        {
            var curve = curves[i];
            var outgoing = AlongBeginning(curve);
            var turn = -Cross(incoming, outgoing);
            // Tangent-continuous joins need no corner anchor, even when the input subdivides
            // a smooth curve. Pair the actual changes of direction.
            if (MathF.Abs(turn) > Epsilon || Vector2.Dot(incoming, outgoing) > 0)
                corners.Add(new(i, curve.Start, turn > 0, AtJoin: true));
            incoming = AlongBeginning(curve.Reverse());
        }
        return new(curves.ToArray(), corners.ToArray(), isPath: true);
    }

    private static Vector2 AlongBeginning(MaterialOutlineCurve curve)
    {
        var control = curve.Control1 != curve.Start ? curve.Control1
            : curve.Control2 != curve.Start ? curve.Control2 : curve.End;
        return Vector2.Normalize(control - curve.Start);
    }

    internal static MaterialLoadingOutline Create(ReadOnlySpan<UiVector2> input, Material3PolygonRounding? rounding = null)
    {
        var shared = new Material3PolygonCorner(rounding?.Radius ?? 0, rounding?.Smoothing ?? 0);
        Validate(shared);
        var perVertex = rounding?.PerVertex;
        var count = input.Length;
        if (perVertex is not null && perVertex.Length != count)
            throw new ArgumentException("Specify one rounding value for each polygon vertex.", nameof(rounding));

        var vertices = new Vector2[count];
        var winding = 0d;
        for (var i = 0; i < count; i++)
        {
            var a = input[i];
            var b = input[(i + 1) % count];
            vertices[i] = new(a.X, a.Y);
            winding += (double)a.X * b.Y - (double)a.Y * b.X;
        }

        var cuts = new Cut[count];
        for (var i = 0; i < count; i++)
        {
            var corner = perVertex is null ? shared : perVertex[i];
            Validate(corner);
            var point = vertices[i];
            var first = Vector2.Normalize(vertices[(i + count - 1) % count] - point);
            var second = Vector2.Normalize(vertices[(i + 1) % count] - point);
            var cosine = Math.Clamp(Vector2.Dot(first, second), -1, 1);
            var sine = MathF.Sqrt(1 - cosine * cosine);
            cuts[i] = new(first, second, corner.Radius, sine > .001f ? corner.Radius * (cosine + 1) / sine : 0, corner.Smoothing);
        }

        var available = new (float Round, float Smooth)[count];
        for (var i = 0; i < count; i++)
        {
            var j = (i + 1) % count;
            var edgeLength = Vector2.Distance(vertices[i], vertices[j]);
            var round = cuts[i].Length + cuts[j].Length;
            var smooth = cuts[i].Length * cuts[i].Smoothing + cuts[j].Length * cuts[j].Smoothing;
            available[i] = round > edgeLength ? (edgeLength / round, 0)
                : round + smooth > edgeLength ? (1, (edgeLength - round) / smooth) : (1, 1);
        }

        var curves = new List<MaterialOutlineCurve>(count * 4);
        var corners = new Corner[count];
        Span<MaterialOutlineCurve> cornerCurves = stackalloc MaterialOutlineCurve[3];
        // Keep the caller's first vertex. Normalize opposite winding before matching features.
        var reverse = winding < 0;
        for (var i = 0; i < count; i++)
        {
            var j = reverse ? (count - i) % count : i;
            var cut = cuts[j];
            var incoming = available[(j + count - 1) % count];
            var outgoing = available[j];
            var point = vertices[j];
            var left = cut.Length * (incoming.Round + cut.Smoothing * incoming.Smooth);
            var right = cut.Length * (outgoing.Round + cut.Smoothing * outgoing.Smooth);
            var rounded = WriteCorner(cornerCurves, point, cut, left, right);
            var start = reverse ? cornerCurves[rounded - 1].End : cornerCurves[0].Start;
            var end = reverse ? cornerCurves[0].Start : cornerCurves[rounded - 1].End;
            if (i > 0)
                curves.Add(MaterialOutlineCurve.Line(curves[^1].End, start));
            corners[i] = new(curves.Count + rounded / 2, (start + end) / 2,
                (Cross(cut.FirstDirection, cut.SecondDirection) < 0) != reverse);
            for (var k = 0; k < rounded; k++)
                curves.Add(reverse ? cornerCurves[rounded - 1 - k].Reverse() : cornerCurves[k]);
        }
        curves.Add(MaterialOutlineCurve.Line(curves[^1].End, curves[0].Start));
        return new(curves.ToArray(), corners);
    }

    private static int WriteCorner(Span<MaterialOutlineCurve> target, Vector2 point, Cut cut, float incoming, float outgoing)
    {
        var amount = MathF.Min(cut.Length, MathF.Min(incoming, outgoing));
        if (amount < Epsilon || cut.Radius < Epsilon)
        {
            target[0] = MaterialOutlineCurve.Line(point, point);
            return 1;
        }
        var radius = cut.Radius * amount / cut.Length;
        var center = point + Vector2.Normalize(cut.FirstDirection + cut.SecondDirection) *
            MathF.Sqrt(radius * radius + amount * amount);
        var first = point + cut.FirstDirection * amount;
        var last = point + cut.SecondDirection * amount;
        var smoothIn = Math.Clamp((incoming - cut.Length) / cut.Length, 0, cut.Smoothing);
        var smoothOut = Math.Clamp((outgoing - cut.Length) / cut.Length, 0, cut.Smoothing);
        target[0] = Flank(point, center, first, last, cut.FirstDirection, radius, amount, smoothIn);
        target[2] = Flank(point, center, last, first, cut.SecondDirection, radius, amount, smoothOut).Reverse();
        target[1] = Arc(center, target[0].End, target[2].Start);
        return target.Length;
    }

    private static MaterialOutlineCurve Flank(Vector2 point, Vector2 center, Vector2 tangentPoint, Vector2 opposite,
        Vector2 side, float radius, float cut, float smoothing)
    {
        var start = point + side * (cut * (1 + smoothing));
        var end = center + Vector2.Normalize(Vector2.Lerp(tangentPoint, (tangentPoint + opposite) / 2, smoothing) - center) * radius;
        var perpendicular = end - center;
        var den = Vector2.Dot(side, perpendicular);
        var num = Vector2.Dot(end - point, perpendicular);
        var control = MathF.Abs(den) < Epsilon * MathF.Max(1, MathF.Abs(num)) ? tangentPoint : point + side * (num / den);
        return new(start, (start + 2 * control) / 3, control, end);
    }

    private static MaterialOutlineCurve Arc(Vector2 center, Vector2 start, Vector2 end)
    {
        var first = Vector2.Normalize(start - center);
        var second = Vector2.Normalize(end - center);
        var cosine = Math.Clamp(Vector2.Dot(first, second), -1, 1);
        if (cosine > .999f)
            return MaterialOutlineCurve.Line(start, end);
        var factor = Vector2.Distance(start, center) * 4f / 3 *
            (MathF.Sqrt(2 * (1 - cosine)) - MathF.Sqrt(1 - cosine * cosine)) / (1 - cosine);
        factor = MathF.CopySign(factor, Cross(first, second));
        return new(start, start + new Vector2(-first.Y, first.X) * factor,
            end - new Vector2(-second.Y, second.X) * factor, end);
    }

    private static void Validate(Material3PolygonCorner? corner)
    {
        if (corner is null || !(corner.Radius is >= 0 and <= 1) || !(corner.Smoothing is >= 0 and <= 1))
            throw new ArgumentOutOfRangeException(nameof(corner), "Radius and smoothing must be between zero and one.");
    }

    internal static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    private static UiVector2 ToUi(Vector2 point) => new(point.X, point.Y);
    private static Vector2 ToVector(UiVector2 point) => new(point.X, point.Y);
}
