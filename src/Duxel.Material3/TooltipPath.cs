using Clipper2Lib;
using Duxel.Core;

namespace Duxel.Material3;

internal sealed class TooltipPath(UiPolygon? body, UiPolygon? caret)
{
    internal UiPolygon? Combine(UiVector2 size, UiCornerRadii corners, UiPopupArrow arrow, UiRect bounds)
    {
        PointD Normalize(UiVector2 point) => new(((double)point.X - bounds.X) / bounds.Width,
            ((double)point.Y - bounds.Y) / bounds.Height);
        var bodyPaths = body is null
            ? new PathsD { new(UiPopupCaretOutline.RoundedContour(size, corners).Select(Normalize)) }
            : ReadPaths(body, point => Normalize(new(point.X * size.X, point.Y * size.Y)));

        var start = arrow.BaseStart;
        var end = arrow.BaseEnd;
        var span = new UiVector2(end.X - start.X, end.Y - start.Y);
        var tipStart = new UiVector2(arrow.Tip.X - span.X * .5f, arrow.Tip.Y - span.Y * .5f);
        var caretPaths = caret is null
            ? new PathsD { new() { Normalize(start), Normalize(end), Normalize(arrow.Tip) } }
            : ReadPaths(caret, point => Normalize(new(
                tipStart.X + span.X * point.X + (start.X - tipStart.X) * point.Y,
                tipStart.Y + span.Y * point.X + (start.Y - tipStart.Y) * point.Y)));

        var combined = Clipper.Union(bodyPaths, caretPaths, FillRule.EvenOdd, 8);
        var contours = new List<UiVector2[]>(combined.Count);
        foreach (var path in combined)
        {
            var contour = new List<UiVector2>(path.Count);
            foreach (var point in path)
            {
                var next = new UiVector2((float)Math.Clamp(point.x, 0, 1), (float)Math.Clamp(point.y, 0, 1));
                if (contour.Count == 0 || contour[^1] != next)
                    contour.Add(next);
            }
            if (contour.Count > 1 && contour[0] == contour[^1])
                contour.RemoveAt(contour.Count - 1);
            // Converting the boolean result to GPU coordinates can collapse subpixel slivers.
            if (contour.Count >= 3 && SignedArea(contour) != 0)
                contours.Add(contour.ToArray());
        }
        return contours.Count == 0 ? null : UiPolygon.FromComputedContours(contours);
    }

    private static PathsD ReadPaths(UiPolygon outline, Func<UiVector2, PointD> map)
    {
        var paths = new PathsD();
        var vertices = outline.Vertices;
        for (var i = 0; i < vertices.Length;)
        {
            var end = outline.ContourEnd(i);
            if (end == 0)
                end = vertices.Length;
            var path = new PathD(end - i);
            for (; i < end; i++)
                path.Add(map(vertices[i]));
            paths.Add(path);
        }
        return paths;
    }

    private static double SignedArea(List<UiVector2> contour)
    {
        var sum = 0d;
        var previous = contour[^1];
        foreach (var current in contour)
        {
            sum += (double)previous.X * current.Y - (double)previous.Y * current.X;
            previous = current;
        }
        return sum;
    }
}
