// Corner correspondence adapted from AndroidX Graphics Shapes FeatureMapping.kt, FloatMapping.kt and Morph.kt.
// Copyright 2023 The Android Open Source Project
// SPDX-License-Identifier: Apache-2.0

using System.Numerics;
using Duxel.Core;

namespace Duxel.Material3;

internal sealed class MaterialLoadingPolygonSequence
{
    private const double BoundaryTolerance = .000001;
    private const double MinimumAngularSpan = .0001;
    private readonly float[][] _morphs;
    private readonly float _scale;

    internal MaterialLoadingPolygonSequence(Material3SurfacePolygon[] polygons, bool cyclic)
    {
        if (polygons.Length < 2)
            throw new ArgumentException("A loading sequence needs at least two polygons.", nameof(polygons));
        var outlines = new MeasuredOutline[polygons.Length];
        var scale = 1f;
        for (var i = 0; i < outlines.Length; i++)
        {
            var polygon = polygons[i] ?? throw new ArgumentException("A loading polygon cannot be null.", nameof(polygons));
            if (polygon.HasMultipleContours)
                throw new ArgumentException("A loading polygon must have a single contour.", nameof(polygons));
            outlines[i] = new(polygon.LoadingOutline);
            scale = MathF.Min(scale, outlines[i].Scale);
        }
        _scale = scale * (38f / 48f);
        _morphs = new float[cyclic ? outlines.Length : outlines.Length - 1][];
        for (var i = 0; i < _morphs.Length; i++)
            _morphs[i] = Match(outlines[i], outlines[(i + 1) % outlines.Length]);
    }

    internal int Count => _morphs.Length;

    internal static float[] MatchOutlines(MaterialLoadingOutline first, MaterialLoadingOutline last)
        => Match(new(first), new(last));

    internal void Paint(UiControlContext context, UiVector2 center, int index, float progress, float angle, float size, UiColor ink)
        => MaterialLoadingMorph.Paint(context, center, _morphs[index], progress, angle, size * _scale, ink, checkRadial: true);

    private readonly record struct Feature(double At, Vector2 Middle, bool Convex);

    private sealed class MeasuredOutline
    {
        internal readonly MaterialOutlineCurve[] Curves;
        internal readonly double[] Ends;
        internal readonly Feature[] Corners;
        internal readonly float Scale;
        internal readonly double? StartAngle;
        private readonly float[][]? _arcLengths;
        private const int LengthSamples = 32;

        internal MeasuredOutline(MaterialLoadingOutline outline)
        {
            var low = new Vector2(float.PositiveInfinity);
            var high = new Vector2(float.NegativeInfinity);
            var firstCorner = outline.FirstRoundedCurve;
            for (var i = 0; i < outline.Curves.Length; i++)
            {
                var curve = outline.Curves[i];
                // AndroidX divides the first rounded corner at its midpoint for drawing and
                // bounds. Feature measurement still uses the original unsplit corner.
                if (i == firstCorner)
                {
                    var (before, after) = curve.Split(.5f);
                    IncludeBounds(before);
                    IncludeBounds(after);
                }
                else
                    IncludeBounds(curve);
            }

            void IncludeBounds(MaterialOutlineCurve curve)
            {
                Include(curve.Start);
                Include(curve.End);
                if (outline.IsPath)
                {
                    IncludeExtrema(curve, curve.Start.X, curve.Control1.X, curve.Control2.X, curve.End.X);
                    IncludeExtrema(curve, curve.Start.Y, curve.Control1.Y, curve.Control2.Y, curve.End.Y);
                }
                else
                {
                    Include(curve.Control1);
                    Include(curve.Control2);
                }
            }

            void Include(Vector2 point)
            {
                low = Vector2.Min(low, point);
                high = Vector2.Max(high, point);
            }

            void IncludeExtrema(MaterialOutlineCurve curve, float start, float first, float second, float end)
            {
                var extrema = UiCubicBezierMath.Extrema(start, first, second, end);
                if (extrema.Count > 0)
                    Include(curve.At(extrema.First));
                if (extrema.Count > 1)
                    Include(curve.At(extrema.Second));
            }
            var center = (low + high) / 2;
            var span = MathF.Max(high.X - low.X, high.Y - low.Y);
            var ends = new double[outline.Curves.Length + 1];
            var normalized = new MaterialOutlineCurve[outline.Curves.Length];
            var radius = 0f;
            var angular = true;
            for (var i = 0; i < normalized.Length; i++)
            {
                var curve = outline.Curves[i].Normalize(center, span);
                normalized[i] = curve;
                radius = MathF.Max(radius, MathF.Max(curve.Start.LengthSquared(), curve.At(.5f).LengthSquared()));
                if (i == firstCorner)
                    radius = MathF.Max(radius, MathF.Max(curve.At(.25f).LengthSquared(), curve.At(.75f).LengthSquared()));
                var sweep = Sweep(curve.Start, curve.End);
                ends[i + 1] = ends[i] + (sweep > Math.Tau - MinimumAngularSpan ? 0 : sweep);
                if (outline.IsPath)
                {
                    for (var sample = 1; sample < 16; sample++)
                        radius = MathF.Max(radius, curve.At(sample / 16f).LengthSquared());
                    angular &= HasForwardSweep(curve, sweep);
                }
            }

            angular &= Math.Abs(ends[^1] - Math.Tau) <= .001;
            if (!angular && !outline.IsPath)
                throw new ArgumentException("A loading outline must make one forward turn around the center of its bounds.", nameof(outline));

            float[][]? lengths = null;
            if (angular)
                StartAngle = Math.Atan2(normalized[0].Start.Y, normalized[0].Start.X);
            else
            {
                // A concave authored path can turn back around the center. Use distance
                // along the same curves so each measure remains ordered.
                lengths = new float[normalized.Length][];
                for (var i = 0; i < normalized.Length; i++)
                {
                    var length = MeasureLength(normalized[i]);
                    lengths[i] = length;
                    ends[i + 1] = ends[i] + length[^1];
                }
            }
            for (var i = 1; i < ends.Length; i++)
                ends[i] /= ends[^1];

            Scale = MathF.Min(1, 1 / (2 * MathF.Sqrt(radius)));
            Corners = new Feature[outline.Corners.Length];
            for (var i = 0; i < Corners.Length; i++)
            {
                var corner = outline.Corners[i];
                Corners[i] = new(corner.AtJoin ? ends[corner.Curve] : (ends[corner.Curve] + ends[corner.Curve + 1]) / 2,
                    (corner.Middle - center) / span, corner.Convex);
            }

            var curves = new List<MaterialOutlineCurve>(normalized.Length);
            var curveEnds = new List<double>(normalized.Length);
            var keptLengths = lengths is null ? null : new List<float[]>(normalized.Length);
            var threshold = outline.IsPath ? BoundaryTolerance : MinimumAngularSpan;
            for (var i = 0; i < normalized.Length; i++)
            {
                if (ends[i + 1] - ends[i] <= threshold)
                    continue;
                curves.Add(normalized[i]);
                curveEnds.Add(ends[i + 1]);
                if (lengths is not null)
                    keptLengths!.Add(lengths[i]);
            }
            curveEnds[^1] = 1;
            Curves = curves.ToArray();
            Ends = curveEnds.ToArray();
            _arcLengths = keptLengths?.ToArray();
        }

        internal MaterialOutlineCurve Section(int index, double start, double end)
        {
            var curve = Curves[index];
            var curveStart = index == 0 ? 0 : Ends[index - 1];
            var scale = 1 / (Ends[index] - curveStart);
            var lengths = _arcLengths?[index];
            var before = Parameter(curve, (start - curveStart) * scale, lengths);
            var after = Parameter(curve, (end - curveStart) * scale, lengths);
            var prefix = after == 1f ? curve : curve.Split(after).Before;
            return before == 0f ? prefix : prefix.Split(before / after).After;
        }

        private static bool HasForwardSweep(MaterialOutlineCurve curve, double sweep)
        {
            if (sweep >= Math.PI - BoundaryTolerance)
                return false;
            var previous = 0d;
            for (var i = 1; i <= 8; i++)
            {
                var next = SignedAngle(curve.Start, curve.At(i / 8f));
                if (next + BoundaryTolerance < previous)
                    return false;
                previous = next;
            }
            return true;
        }

        private static float[] MeasureLength(MaterialOutlineCurve curve)
        {
            var lengths = new float[LengthSamples + 1];
            var previous = curve.Start;
            for (var i = 1; i < lengths.Length; i++)
            {
                var point = curve.At((float)i / LengthSamples);
                lengths[i] = lengths[i - 1] + Vector2.Distance(previous, point);
                previous = point;
            }
            return lengths;
        }

        private static float Parameter(MaterialOutlineCurve curve, double amount, float[]? lengths)
        {
            if (amount <= BoundaryTolerance)
                return 0;
            if (amount >= 1 - BoundaryTolerance)
                return 1;

            if (lengths is not null)
            {
                var distance = lengths[^1] * (float)amount;
                var index = Array.BinarySearch(lengths, distance);
                if (index >= 0)
                    return (float)index / LengthSamples;
                var next = ~index;
                var previous = next - 1;
                return (previous + (distance - lengths[previous]) / (lengths[next] - lengths[previous])) / LengthSamples;
            }

            var target = amount * Sweep(curve.Start, curve.End);
            var low = 0f;
            var high = 1f;
            for (var i = 0; i < 23; i++)
            {
                var middle = (low + high) / 2;
                // Near the start of a tiny curve a positive-modulo angle can wrap from a few
                // ulps below zero to a full turn. The measured forward sweep is less than π.
                if (SignedAngle(curve.Start, curve.At(middle)) < target)
                    low = middle;
                else
                    high = middle;
            }
            return (low + high) / 2;
        }
    }

    private static float[] Match(MeasuredOutline first, MeasuredOutline last)
    {
        var phase = first.StartAngle is { } a && last.StartAngle is { } b ? (a - b) / Math.Tau : 0;
        var map = new CornerMap(first.Corners, last.Corners, phase);
        var cut = map.Forward(0);

        // Work from the start of the first outline. The second outline may begin inside a curve.
        var boundaries = new List<double>(first.Ends.Length + last.Ends.Length + 2) { 0, 1 };
        boundaries.AddRange(first.Ends);
        foreach (var end in last.Ends)
        {
            var value = Phase(map.Back(end));
            if (value > BoundaryTolerance && value < 1 - BoundaryTolerance)
                boundaries.Add(value);
        }
        boundaries.Sort();

        var coordinates = new List<float>((boundaries.Count - 1) * 16);
        var previous = 0d;
        var previousMapped = cut;
        var fromIndex = 0;
        var toIndex = 0;
        var secondTurn = 0;
        for (var i = 1; i < boundaries.Count; i++)
        {
            var boundary = boundaries[i];
            if (boundary - previous <= BoundaryTolerance)
                continue;
            if (1 - boundary <= BoundaryTolerance)
                boundary = 1;
            var mapped = boundary == 1 ? cut + 1 : map.Forward(boundary);
            if (mapped < cut)
                mapped += 1;

            var firstMiddle = (previous + boundary) / 2;
            while (first.Ends[fromIndex] < firstMiddle)
                fromIndex++;
            var secondMiddle = (previousMapped + mapped) / 2;
            if (secondMiddle >= 1 && secondTurn == 0)
            {
                secondTurn = 1;
                toIndex = 0;
            }
            while (last.Ends[toIndex] < secondMiddle - secondTurn)
                toIndex++;
            Append(coordinates, first.Section(fromIndex, previous, boundary));
            Append(coordinates, last.Section(toIndex, previousMapped - secondTurn, mapped - secondTurn));
            previous = boundary;
            previousMapped = mapped;
        }
        return coordinates.ToArray();
    }

    private static void Append(List<float> coordinates, MaterialOutlineCurve curve)
    {
        coordinates.Add(curve.Start.X);
        coordinates.Add(curve.Start.Y);
        coordinates.Add(curve.Control1.X);
        coordinates.Add(curve.Control1.Y);
        coordinates.Add(curve.Control2.X);
        coordinates.Add(curve.Control2.Y);
        coordinates.Add(curve.End.X);
        coordinates.Add(curve.End.Y);
    }

    private sealed class CornerMap
    {
        private readonly double[] _from;
        private readonly double[] _to;
        private readonly double _phase;

        internal CornerMap(Feature[] first, Feature[] second, double phase)
        {
            var swapped = first.Length > second.Length;
            var fewer = swapped ? second : first;
            var more = swapped ? first : second;
            _from = new double[fewer.Length];
            _to = new double[fewer.Length];
            if (fewer.Length == 0)
            {
                _phase = phase;
                return;
            }
            var start = Find(fewer[0], more, 0, more.Length - 1);
            var last = start;
            for (var i = 0; i < fewer.Length; i++)
            {
                if (i > 0)
                    last = Find(fewer[i], more, last + 1, start + more.Length - (fewer.Length - i));
                var a = fewer[i].At;
                var b = more[last % more.Length].At;
                _from[i] = swapped ? b : a;
                _to[i] = swapped ? a : b;
            }
            if (_from.Length == 1)
                _phase = _to[0] - _from[0];
        }

        internal double Forward(double value) => _from.Length < 2 ? Phase(value + _phase) : Map(_from, _to, value);
        internal double Back(double value) => _to.Length < 2 ? Phase(value - _phase) : Map(_to, _from, value);

        private static int Find(Feature source, Feature[] target, int start, int end)
        {
            var selected = start;
            var best = float.PositiveInfinity;
            for (var i = start; i <= end; i++)
            {
                var candidate = target[i % target.Length];
                var distance = candidate.Convex == source.Convex ? Vector2.DistanceSquared(source.Middle, candidate.Middle) : float.MaxValue;
                if (distance < best)
                {
                    best = distance;
                    selected = i;
                }
            }
            return selected;
        }

        private static double Map(double[] from, double[] to, double value)
        {
            value = Phase(value);
            for (var i = 0; i < from.Length; i++)
            {
                var next = (i + 1) % from.Length;
                var span = Phase(from[next] - from[i]);
                if (span == 0)
                    continue;
                var distance = Phase(value - from[i]);
                if (distance <= span + 1e-12)
                    return Phase(to[i] + Phase(to[next] - to[i]) * Math.Min(1, distance / span));
            }
            throw new InvalidOperationException("The loading outline's corner mapping is not continuous.");
        }
    }

    private static double Phase(double value) => value - Math.Floor(value);
    private static double SignedAngle(Vector2 a, Vector2 b) =>
        Math.Atan2((double)a.X * b.Y - (double)a.Y * b.X, (double)a.X * b.X + (double)a.Y * b.Y);
    private static double Sweep(Vector2 a, Vector2 b)
    {
        var angle = SignedAngle(a, b);
        return angle < 0 ? angle + Math.Tau : angle;
    }
}
