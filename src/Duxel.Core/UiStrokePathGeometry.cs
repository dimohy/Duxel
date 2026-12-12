using Clipper2Lib;

namespace Duxel.Core;

internal static class UiStrokePathGeometry
{
    internal const float MinimumInterval = .05f;
    internal const double CurveTolerance = .025;
    private const int MaximumDashSegments = 1_000_000;

    internal readonly record struct Contour(PathD Points, bool Closed);

    internal static void ValidateDashes(float[]? intervals)
    {
        if (intervals is not null && (intervals.Length < 2 || intervals.Length % 2 != 0
            || intervals.Any(length => !float.IsFinite(length) || length < MinimumInterval)))
            throw new ArgumentException("Specify alternating dash and gap lengths of at least 0.05 DIP.", nameof(intervals));
    }

    internal static PathsD Inflate(List<Contour> paths, float width, JoinType join, EndType cap, float miterLimit)
    {
        var open = new PathsD();
        var closed = new PathsD();
        foreach (var path in paths)
            (path.Closed ? closed : open).Add(path.Points);
        var outline = Clipper.InflatePaths(open, width / 2, join, cap, miterLimit, precision: 4, arcTolerance: CurveTolerance);
        if (closed.Count == 0)
            return outline;
        var closedOutline = Clipper.InflatePaths(closed, width / 2, join, EndType.Joined,
            miterLimit, precision: 4, arcTolerance: CurveTolerance);
        return outline.Count == 0 ? closedOutline : Clipper.Union(outline, closedOutline, FillRule.NonZero, precision: 4);
    }

    internal static PathD RoundCorners(PathD points, float radius, bool closed)
    {
        var result = new PathD();
        for (var index = 0; index < points.Count; index++)
        {
            var corner = points[index];
            if (!closed && (index == 0 || index == points.Count - 1))
            {
                AddPoint(result, corner);
                continue;
            }
            var before = points[(index + points.Count - 1) % points.Count];
            var after = points[(index + 1) % points.Count];
            if ((corner.x - before.x) * (after.y - corner.y) == (corner.y - before.y) * (after.x - corner.x))
            {
                AddPoint(result, corner);
                continue;
            }
            var start = Interpolate(corner, before, Math.Min(.5, radius / Distance(corner, before)));
            var end = Interpolate(corner, after, Math.Min(.5, radius / Distance(corner, after)));
            AddPoint(result, start);
            AddQuadratic(result, start, corner, end);
        }
        return result;
    }

    internal static void AddQuadratic(PathD path, PointD start, PointD control, PointD end)
    {
        var middle = Interpolate(start, end, .5);
        var steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(Distance(middle, control) / (2 * CurveTolerance))));
        for (var step = 1; step <= steps; step++)
        {
            var fraction = (double)step / steps;
            AddPoint(path, Interpolate(Interpolate(start, control, fraction), Interpolate(control, end, fraction), fraction));
        }
    }

    internal static List<Contour> Dash(PathD points, float[] intervals, float offset, bool closed, float scale = 1)
    {
        var period = intervals.Sum(static length => (double)length);
        var scaledOffset = (double)offset % period;
        var phase = (scaledOffset + period) % period;
        var index = 0;
        while (index < intervals.Length - 1 && phase >= intervals[index])
            phase -= intervals[index++];
        var remaining = (intervals[index] - phase) * scale;
        var startsPainted = (index & 1) == 0;
        var paths = new PathsD();
        PathD? dash = null;
        var edgeCount = closed ? points.Count : points.Count - 1;
        for (var edge = 0; edge < edgeCount; edge++)
        {
            var a = points[edge];
            var b = points[(edge + 1) % points.Count];
            var distance = Distance(a, b);
            var position = 0d;
            while (position < distance)
            {
                var available = distance - position;
                var end = position + Math.Min(remaining, available);
                if ((index & 1) == 0)
                {
                    if (dash is null)
                    {
                        if (paths.Count == MaximumDashSegments)
                            throw new InvalidOperationException("The dash effect exceeds the path segment limit.");
                        dash = new PathD { Interpolate(a, b, position / distance) };
                        paths.Add(dash);
                    }
                    AddPoint(dash, Interpolate(a, b, end / distance));
                }
                if (remaining <= available)
                {
                    index = (index + 1) % intervals.Length;
                    remaining = (double)intervals[index] * scale;
                    dash = null;
                }
                else
                    remaining -= available;
                position = end;
            }
        }
        // If both sides of the seam are painted, use a join there instead of two caps.
        if (closed && startsPainted && paths.Count > 1 && Near(paths[^1][^1], points[0]))
        {
            paths[^1].AddRange(paths[0].Skip(1));
            paths.RemoveAt(0);
        }
        var result = new List<Contour>(paths.Count);
        foreach (var path in paths)
        {
            if (path.Count < 2)
                continue;
            var loop = closed && path.Count > 2 && Near(path[0], path[^1]);
            if (loop)
                path.RemoveAt(path.Count - 1);
            result.Add(new(path, loop));
        }
        return result;
    }

    internal static void AddPoint(PathD path, PointD point)
    {
        if (path.Count == 0 || !Near(path[^1], point))
            path.Add(point);
    }

    private static bool Near(PointD left, PointD right)
        => Math.Abs(left.x - right.x) < .000001 && Math.Abs(left.y - right.y) < .000001;

    internal static PointD Interpolate(PointD start, PointD end, double fraction)
        => new(double.Lerp(start.x, end.x, fraction), double.Lerp(start.y, end.y, fraction));

    internal static double Distance(PointD left, PointD right) => double.Hypot(right.x - left.x, right.y - left.y);
}
