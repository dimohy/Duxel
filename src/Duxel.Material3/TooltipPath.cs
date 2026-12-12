using Clipper2Lib;
using Duxel.Core;

namespace Duxel.Material3;

internal sealed class TooltipOutline(Material3SurfaceCorners? corners, UiPolygon? body, UiPolygon? caret,
    bool useThemeShape, bool isPlain)
{
    private readonly TooltipPath? _explicitPath = body is not null || caret is not null ? new(body, caret) : null;
    private (UiVector2 Size, UiCornerRadii Radii)? _cutKey;
    private UiPopoverOutline _cut;

    internal UiPopoverOutline Resolve(UiControlContext context, UiVector2 size, bool rightToLeft)
    {
        Func<UiVector2, UiCornerRadii, UiPopupArrow, UiRect, UiPolygon?>? combineCaret =
            _explicitPath is { } path ? path.Combine : null;
        if (useThemeShape && Material3Theme.Shapes(context.Theme) is { } shapes &&
            (isPlain ? shapes.ExtraSmall : shapes.Medium) is { } shape)
        {
            var radii = shape.Resolve(size, rightToLeft);
            if (!shape.CutCorners || size.X <= 0 || size.Y <= 0 || radii == default)
                return new(radii, CombineCaret: combineCaret);
            if (_cutKey != (size, radii))
            {
                // At opposite corners of a square, full-edge cuts can collapse the contour to a line.
                var limit = MathF.BitDecrement(MathF.Min(size.X, size.Y));
                var topLeft = MathF.Min(radii.TopLeft, limit);
                var topRight = MathF.Min(radii.TopRight, limit);
                var bottomRight = MathF.Min(radii.BottomRight, limit);
                var bottomLeft = MathF.Min(radii.BottomLeft, limit);
                var polygon = new UiPolygon(new UiVector2[]
                {
                    new(topLeft / size.X, 0), new(1 - topRight / size.X, 0),
                    new(1, topRight / size.Y), new(1, 1 - bottomRight / size.Y),
                    new(1 - bottomRight / size.X, 1), new(bottomLeft / size.X, 1),
                    new(0, 1 - bottomLeft / size.Y), new(0, topLeft / size.Y),
                }.Distinct());
                _cut = new(radii, polygon, new TooltipPath(polygon, caret).Combine);
                _cutKey = (size, radii);
            }
            return _cut;
        }
        return new(corners?.Resolve(size, rightToLeft), body, combineCaret);
    }
}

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
