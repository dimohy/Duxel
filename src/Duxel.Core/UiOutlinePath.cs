namespace Duxel.Core;

/// <summary>A line, quadratic curve or cubic curve ending at a normalized point.</summary>
public readonly record struct UiOutlineSegment(UiVector2 End, UiVector2? Control1 = null, UiVector2? Control2 = null);

/// <summary>Path segments closed by a line back to their normalized starting point.</summary>
public sealed record UiOutlineContour(UiVector2 Start, IReadOnlyList<UiOutlineSegment> Segments);

internal readonly record struct UiOutlineCubic(UiVector2 Start, UiVector2 Control1, UiVector2 Control2, UiVector2 End, bool IsLine = false);

public static class UiOutlinePath
{
    /// <summary>Flattens closed Bézier contours to an even-odd outline with a maximum normalized error of 1/4096.</summary>
    public static UiPolygon Flatten(IEnumerable<UiOutlineContour> contours)
    {
        ArgumentNullException.ThrowIfNull(contours);
        return UiPolygon.FromContours(contours.Select(static contour => FlattenContour(ReadContour(contour))));
    }

    internal static UiPolygon FlattenCubics(IEnumerable<UiOutlineCubic[]> contours) =>
        UiPolygon.FromContours(contours.Select(FlattenContour));

    internal static IEnumerable<UiOutlineCubic> ReadContour(UiOutlineContour contour)
    {
        ArgumentNullException.ThrowIfNull(contour);
        ArgumentNullException.ThrowIfNull(contour.Segments);
        var start = Validate(contour.Start);
        foreach (var segment in contour.Segments)
        {
            var end = Validate(segment.End);
            if (segment.Control1 is { } first)
            {
                Validate(first);
                if (segment.Control2 is { } second)
                    yield return new(start, first, Validate(second), end);
                else
                    yield return new(start, QuadraticControl(start, first), QuadraticControl(end, first), end);
            }
            else if (segment.Control2.HasValue)
                throw new ArgumentException("A second Bézier control requires a first control.", nameof(contour));
            else
                yield return Line(start, end);
            start = end;
        }
        if (start != contour.Start)
            yield return Line(start, contour.Start);
    }

    private static UiVector2[] FlattenContour(IEnumerable<UiOutlineCubic> curves)
    {
        var vertices = new List<UiVector2>();
        foreach (var curve in curves)
        {
            if (vertices.Count == 0)
                vertices.Add(curve.Start);
            if (curve.IsLine)
                AddVertex(vertices, curve.End);
            else
                Subdivide(vertices, curve.Start, curve.Control1, curve.Control2, curve.End);
        }
        if (vertices.Count > 1 && vertices[^1] == vertices[0])
            vertices.RemoveAt(vertices.Count - 1);
        return vertices.ToArray();
    }

    private static UiOutlineCubic Line(UiVector2 start, UiVector2 end) =>
        new(start, Lerp(start, end, 1f / 3), Lerp(end, start, 1f / 3), end, IsLine: true);

    private static UiVector2 Validate(UiVector2 point) => UiPolygon.IsNormalized(point)
        ? point
        : throw new ArgumentOutOfRangeException(nameof(point), "Path points and controls must lie in the normalized layout box.");

    private static void Subdivide(List<UiVector2> vertices, UiVector2 start, UiVector2 first, UiVector2 second, UiVector2 end)
    {
        const double maximumErrorSquared = 1.0 / (4096 * 4096);
        if (DistanceSquared(first, start, end) <= maximumErrorSquared && DistanceSquared(second, start, end) <= maximumErrorSquared)
        {
            AddVertex(vertices, end);
            return;
        }
        var a = Midpoint(start, first);
        var b = Midpoint(first, second);
        var c = Midpoint(second, end);
        var d = Midpoint(a, b);
        var e = Midpoint(b, c);
        var middle = Midpoint(d, e);
        Subdivide(vertices, start, a, d, middle);
        Subdivide(vertices, middle, e, c, end);
    }

    private static void AddVertex(List<UiVector2> vertices, UiVector2 end)
    {
        if (vertices[^1] == end)
            return;
        // Allow a repeated closing endpoint, which is removed before polygon construction.
        if (vertices.Count > UiPolygon.MaximumVertices || vertices.Count == UiPolygon.MaximumVertices && end != vertices[0])
            throw new ArgumentException("The curve exceeds the outline's 256-vertex limit.", nameof(vertices));
        vertices.Add(end);
    }

    private static UiVector2 Midpoint(UiVector2 a, UiVector2 b) => new((a.X + b.X) / 2, (a.Y + b.Y) / 2);
    private static UiVector2 QuadraticControl(UiVector2 end, UiVector2 control)
        => new((end.X + 2 * control.X) / 3, (end.Y + 2 * control.Y) / 3);
    private static UiVector2 Lerp(UiVector2 a, UiVector2 b, float amount)
        => new(a.X + (b.X - a.X) * amount, a.Y + (b.Y - a.Y) * amount);

    private static double DistanceSquared(UiVector2 point, UiVector2 start, UiVector2 end)
    {
        var dx = (double)end.X - start.X;
        var dy = (double)end.Y - start.Y;
        var x = (double)point.X - start.X;
        var y = (double)point.Y - start.Y;
        var length = dx * dx + dy * dy;
        var position = length == 0 ? 0 : Math.Clamp((x * dx + y * dy) / length, 0, 1);
        x -= dx * position;
        y -= dy * position;
        return x * x + y * y;
    }
}
