namespace Duxel.Core;

// A triangle whose base meets a rounded rectangle shares a single outside contour with it.
internal static class UiPopupCaretOutline
{
    internal static UiRect IncludeTip(UiRect body, UiVector2 tip)
    {
        var x = MathF.Min(body.X, tip.X);
        var y = MathF.Min(body.Y, tip.Y);
        return new(x, y, MathF.Max(body.X + body.Width, tip.X) - x, MathF.Max(body.Y + body.Height, tip.Y) - y);
    }

    internal static UiPolygon? Create(UiVector2 size, UiCornerRadii corners, UiPopupArrow arrow, UiRect bounds)
    {
        var body = RoundedContour(size, corners);
        // For the bottom and left edges, increasing screen coordinates run against the outline.
        if (body.Count < 3)
            return null;
        var reversed = arrow.Tip.Y > size.Y || arrow.Tip.X < 0;
        var start = FindJoin(body, arrow.Tip, reversed ? arrow.BaseEnd : arrow.BaseStart);
        var end = FindJoin(body, arrow.Tip, reversed ? arrow.BaseStart : arrow.BaseEnd);
        if (start is not { } first || end is not { } last || first.Point == last.Point)
            return null;

        var combined = new List<UiVector2>(body.Count + 3);
        AddPoint(last.Point);
        for (var i = (last.Edge + 1) % body.Count; ; i = (i + 1) % body.Count)
        {
            AddPoint(body[i]);
            if (i == first.Edge)
                break;
        }
        AddPoint(first.Point);
        AddPoint(arrow.Tip);
        return new(combined);

        void AddPoint(UiVector2 point) => Append(combined, new(
            Math.Clamp((point.X - bounds.X) / bounds.Width, 0, 1),
            Math.Clamp((point.Y - bounds.Y) / bounds.Height, 0, 1)));
    }

    internal static List<UiVector2> RoundedContour(UiVector2 size, UiCornerRadii corners)
    {
        var body = new List<UiVector2>();
        var (topLeft, topRight, bottomRight, bottomLeft) = corners;
        AddCorner(body, new(topLeft, topLeft), topLeft, Math.PI, new(0, topLeft), new(topLeft, 0));
        AddCorner(body, new(size.X - topRight, topRight), topRight, Math.PI * 1.5, new(size.X - topRight, 0), new(size.X, topRight));
        AddCorner(body, new(size.X - bottomRight, size.Y - bottomRight), bottomRight, 0,
            new(size.X, size.Y - bottomRight), new(size.X - bottomRight, size.Y));
        AddCorner(body, new(bottomLeft, size.Y - bottomLeft), bottomLeft, Math.PI * .5,
            new(bottomLeft, size.Y), new(0, size.Y - bottomLeft));
        if (body[^1] == body[0])
            body.RemoveAt(body.Count - 1);
        return body;
    }

    private static void AddCorner(List<UiVector2> path, UiVector2 center, float radius, double angle, UiVector2 start, UiVector2 end)
    {
        Append(path, start);
        if (radius > 0)
        {
            // Keep the chord error below a fraction of a layout unit, within the polygon's vertex budget.
            var step = 2 * Math.Acos(Math.Clamp(1 - .05 / radius, -1, 1));
            var segments = (int)Math.Clamp(Math.Ceiling(Math.PI * .5 / step), 1, 60);
            for (var i = 1; i < segments; i++)
            {
                var theta = angle + Math.PI * .5 * i / segments;
                Append(path, new(center.X + radius * (float)Math.Cos(theta), center.Y + radius * (float)Math.Sin(theta)));
            }
        }
        Append(path, end);
    }

    private static void Append(List<UiVector2> points, UiVector2 point)
    {
        if (points.Count == 0 || points[^1] != point)
            points.Add(point);
    }

    private static (int Edge, UiVector2 Point)? FindJoin(List<UiVector2> path, UiVector2 tip, UiVector2 endpoint)
    {
        var ray = new UiVector2(endpoint.X - tip.X, endpoint.Y - tip.Y);
        var nearest = double.PositiveInfinity;
        (int Edge, UiVector2 Point)? join = null;
        for (var i = 0; i < path.Count; i++)
        {
            var p = path[i];
            var q = path[(i + 1) % path.Count];
            var edge = new UiVector2(q.X - p.X, q.Y - p.Y);
            var delta = new UiVector2(p.X - tip.X, p.Y - tip.Y);
            var divider = Cross(ray, edge);
            if (divider == 0)
                continue;
            var alongRay = Cross(delta, edge) / divider;
            var alongEdge = Cross(delta, ray) / divider;
            const double edgeTolerance = .000001;
            if (alongRay <= 0 || alongRay >= nearest || alongEdge < -edgeTolerance || alongEdge > 1 + edgeTolerance)
                continue;
            nearest = alongRay;
            join = (i, alongEdge <= edgeTolerance ? p : alongEdge >= 1 - edgeTolerance ? q
                : new(p.X + (float)(edge.X * alongEdge), p.Y + (float)(edge.Y * alongEdge)));
        }
        return join;
    }

    private static double Cross(UiVector2 a, UiVector2 b) => (double)a.X * b.Y - (double)a.Y * b.X;
}
