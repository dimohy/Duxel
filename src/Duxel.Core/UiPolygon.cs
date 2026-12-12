namespace Duxel.Core;

/// <summary>Closed contours in normalized coordinates relative to a layout box, filled using the even-odd rule.</summary>
public sealed class UiPolygon
{
    internal const int MaximumVertices = 256;
    private readonly UiVector2[] _vertices;
    private readonly int[]? _contourEnds;

    public UiPolygon(IEnumerable<UiVector2> vertices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        _vertices = vertices.Take(MaximumVertices + 1).ToArray();
        ValidateContour(_vertices);
    }

    private static void ValidateContour(ReadOnlySpan<UiVector2> vertices, int maximumVertices = MaximumVertices)
    {
        if (vertices.Length < 3 || vertices.Length > maximumVertices)
            throw new ArgumentOutOfRangeException(nameof(vertices), $"A polygon has 3 to {maximumVertices} vertices.");

        var hasArea = false;
        var initial = new UiVector2(vertices[1].X - vertices[0].X, vertices[1].Y - vertices[0].Y);
        for (var index = 0; index < vertices.Length; index++)
        {
            var vertex = vertices[index];
            if (vertex == vertices[(index + 1) % vertices.Length] || !IsNormalized(vertex))
                throw new ArgumentException("Vertices must be normalized and consecutive vertices must differ.", nameof(vertices));
            var offset = new UiVector2(vertex.X - vertices[0].X, vertex.Y - vertices[0].Y);
            hasArea |= (double)initial.X * offset.Y != (double)initial.Y * offset.X;
        }
        if (!hasArea)
            throw new ArgumentException("A polygon must enclose an area.", nameof(vertices));
    }

    private UiPolygon(UiVector2[] vertices, int[]? contourEnds) => (_vertices, _contourEnds) = (vertices, contourEnds);

    internal static bool IsNormalized(UiVector2 point) =>
        point.X is >= 0 and <= 1 && point.Y is >= 0 and <= 1;

    internal ReadOnlySpan<UiVector2> Vertices => _vertices;
    internal bool HasMultipleContours => _contourEnds is not null;
    internal bool SameOutline(UiPolygon other)
        => _vertices.AsSpan().SequenceEqual(other._vertices) && _contourEnds.AsSpan().SequenceEqual(other._contourEnds);
    // A nonzero value is the exclusive end index of the contour beginning at index.
    internal int ContourEnd(int index) => _contourEnds?[index] ?? 0;
    internal UiVector2 PreviousVertex(int index)
    {
        var end = ContourEnd(index);
        return _vertices[end != 0 ? end - 1 : index == 0 ? _vertices.Length - 1 : index - 1];
    }

    internal Span<float> ScanlineCrossings(float y, Span<float> storage)
    {
        var count = 0;
        for (var index = 0; index < _vertices.Length; index++)
        {
            var first = PreviousVertex(index);
            var last = _vertices[index];
            if ((first.Y > y) != (last.Y > y))
                storage[count++] = first.X + (last.X - first.X) * ((y - first.Y) / (last.Y - first.Y));
        }
        var crossings = storage[..count];
        crossings.Sort();
        return crossings;
    }

    /// <summary>Creates one even-odd outline from multiple independently closed contours.</summary>
    public static UiPolygon FromContours(IEnumerable<IEnumerable<UiVector2>> contours)
        => CreateContours(contours, MaximumVertices);

    // Boolean operations on bounded input outlines can introduce additional intersection vertices.
    internal static UiPolygon FromComputedContours(IEnumerable<IEnumerable<UiVector2>> contours)
        => CreateContours(contours, int.MaxValue);

    private static UiPolygon CreateContours(IEnumerable<IEnumerable<UiVector2>> contours, int maximumVertices)
    {
        ArgumentNullException.ThrowIfNull(contours);
        var vertices = new List<UiVector2>();
        var ranges = new List<(int Start, int End)>();
        foreach (var contour in contours)
        {
            ArgumentNullException.ThrowIfNull(contour);
            var start = vertices.Count;
            foreach (var vertex in contour)
            {
                if (vertices.Count == maximumVertices)
                    throw new ArgumentOutOfRangeException(nameof(contours), $"Contours may contain at most {maximumVertices} vertices in total.");
                vertices.Add(vertex);
            }
            ValidateContour(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(vertices)[start..], maximumVertices);
            ranges.Add((start, vertices.Count));
        }
        if (ranges.Count == 0)
            throw new ArgumentException("At least one contour is required.", nameof(contours));
        int[]? ends = ranges.Count == 1 ? null : new int[vertices.Count];
        if (ends is not null)
            foreach (var (start, end) in ranges)
                ends[start] = end;
        return new(vertices.ToArray(), ends);
    }

    internal UiPolygon MirrorHorizontally()
    {
        var mirrored = new UiVector2[_vertices.Length];
        for (var i = 0; i < mirrored.Length; i++)
            mirrored[i] = new(1 - _vertices[i].X, _vertices[i].Y);
        return new(mirrored, _contourEnds);
    }

    // A rectangle spanning this vertical band cannot cross an edge. Project the clipped
    // edges onto X, then find the widest interior gap in their union.
    internal (float Start, float End) FindContentBand(float top, float bottom, bool preferRight)
    {
        if (top >= bottom)
            return default;
        Span<(float Start, float End)> edges = stackalloc (float, float)[_vertices.Length];
        var count = 0;
        for (var index = 0; index < _vertices.Length; index++)
        {
            var last = PreviousVertex(index);
            var vertex = _vertices[index];
            var (low, high) = last.Y <= vertex.Y ? (last, vertex) : (vertex, last);
            if (low.Y >= bottom || high.Y <= top)
                continue;
            var start = low.X;
            var end = high.X;
            if (high.Y > low.Y)
            {
                var deltaY = high.Y - low.Y;
                var deltaX = high.X - low.X;
                if (low.Y < top)
                    start = Math.Clamp(low.X + (top - low.Y) / deltaY * deltaX, 0, 1);
                if (high.Y > bottom)
                    end = Math.Clamp(low.X + (bottom - low.Y) / deltaY * deltaX, 0, 1);
            }
            edges[count++] = (MathF.Min(start, end), MathF.Max(start, end));
        }
        edges = edges[..count];
        edges.Sort();
        var best = (Start: 0f, End: 0f);
        var cursor = 0f;
        var y = (top + bottom) / 2;
        // Iteration also considers the interval from the final edge to the right boundary.
        for (var i = 0; i <= edges.Length; i++)
        {
            var next = i < edges.Length ? edges[i] : (Start: 1f, End: 1f);
            if (next.Start > cursor)
            {
                var width = next.Start - cursor;
                var bestWidth = best.End - best.Start;
                var center = (cursor + next.Start) / 2;
                var distance = MathF.Abs(center - .5f);
                var bestDistance = MathF.Abs((best.Start + best.End) / 2 - .5f);
                const float tolerance = .00001f;
                var better = width > bestWidth + tolerance || MathF.Abs(width - bestWidth) <= tolerance &&
                    (distance < bestDistance - tolerance || MathF.Abs(distance - bestDistance) <= tolerance && preferRight);
                if ((bestWidth == 0 || better) && Contains(new(0, 0, 1, 1), new(center, y)))
                    best = (cursor, next.Start);
            }
            cursor = MathF.Max(cursor, next.End);
        }
        return best;
    }

    /// <summary>Creates a regular polygon with its vertices on the ellipse inscribed in the layout box.</summary>
    public static UiPolygon Regular(int sides, float rotationDegrees = -90)
    {
        if (sides is < 3 or > 256)
            throw new ArgumentOutOfRangeException(nameof(sides));
        if (!float.IsFinite(rotationDegrees))
            throw new ArgumentOutOfRangeException(nameof(rotationDegrees));
        var rotation = rotationDegrees % 360 * (Math.PI / 180);
        var vertices = new UiVector2[sides];
        for (var index = 0; index < vertices.Length; index++)
        {
            var angle = rotation + Math.Tau * index / sides;
            vertices[index] = new((float)(.5 + Math.Cos(angle) * .5), (float)(.5 + Math.Sin(angle) * .5));
        }
        return new(vertices, null);
    }

    /// <summary>Uses the even-odd fill rule. Points on the outline belong to the shape.</summary>
    public bool Contains(UiRect bounds, UiVector2 point)
        => point.X >= bounds.X && point.Y >= bounds.Y &&
            point.X <= bounds.X + bounds.Width && point.Y <= bounds.Y + bounds.Height
            && SignedDistance(bounds, point) <= 0;

    internal double SignedDistance(UiRect bounds, UiVector2 point)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return double.PositiveInfinity;
        var inside = false;
        var minSquared = double.PositiveInfinity;
        for (var index = 0; index < _vertices.Length; index++)
        {
            var last = PreviousVertex(index);
            var vertex = _vertices[index];
            var ax = (double)last.X * bounds.Width + bounds.X;
            var ay = (double)last.Y * bounds.Height + bounds.Y;
            var bx = (double)vertex.X * bounds.Width + bounds.X;
            var by = (double)vertex.Y * bounds.Height + bounds.Y;
            var dx = bx - ax;
            var dy = by - ay;
            var px = point.X - ax;
            var py = point.Y - ay;
            var edgeLengthSquared = dx * dx + dy * dy;
            var t = edgeLengthSquared == 0 ? 0 : Math.Clamp((px * dx + py * dy) / edgeLengthSquared, 0, 1);
            var sx = px - dx * t;
            var sy = py - dy * t;
            minSquared = Math.Min(minSquared, sx * sx + sy * sy);
            if ((ay > point.Y) != (by > point.Y) && px < dx * py / dy)
                inside = !inside;
        }
        return Math.Sqrt(minSquared) * (inside ? -1 : 1);
    }

    // The backdrop has no rectangular strip outside a full-size sheet. Search the
    // remaining even-odd gaps on horizontal lines between the visible contour rows.
    internal UiVector2? FindUnfilledPoint(UiRect visible)
    {
        var left = Math.Max(0, visible.X);
        var right = Math.Min(1, visible.X + visible.Width);
        var top = Math.Max(0, visible.Y);
        var bottom = Math.Min(1, visible.Y + visible.Height);
        if (left >= right || top >= bottom)
            return null;
        var capacity = _vertices.Length + 2;
        Span<float> rows = capacity <= MaximumVertices + 2 ? stackalloc float[capacity] : new float[capacity];
        Span<float> crossings = capacity <= MaximumVertices + 2 ? stackalloc float[capacity] : new float[capacity];
        rows[0] = top;
        var rowCount = 1;
        foreach (var vertex in _vertices)
            if (vertex.Y > top && vertex.Y < bottom)
                rows[rowCount++] = vertex.Y;
        rows[rowCount++] = bottom;
        rows[..rowCount].Sort();
        for (var row = 1; row < rowCount; row++)
        {
            if (rows[row] <= rows[row - 1])
                continue;
            var y = (rows[row] + rows[row - 1]) / 2;
            var edges = ScanlineCrossings(y, crossings);
            var count = edges.Length;
            for (var i = 0; i <= count; i += 2)
            {
                var from = i == 0 ? left : MathF.Max(left, edges[i - 1]);
                var to = i == count ? right : MathF.Min(right, edges[i]);
                if (from < to)
                    return new((from + to) / 2, y);
            }
        }
        return null;
    }
}
