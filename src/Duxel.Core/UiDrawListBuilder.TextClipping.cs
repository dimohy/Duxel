namespace Duxel.Core;

public sealed partial class UiDrawListBuilder
{
    internal void AddGeometricTextImage(UiTextureId texture, UiVector2 origin, UiVector2 minimum, UiVector2 maximum,
        UiVector2 uvMinimum, UiVector2 uvMaximum, UiColor color, UiRect clip, UiTextGeometricTransform geometry,
        UiTextBrushPaint? brush = null)
    {
        if (!IsPresentationPass || geometry.ScaleX == 0)
            return;
        var a = Corner(minimum);
        var c = Corner(maximum);
        if (brush is { Solid: null } masked)
        {
            var topRight = Corner(new(maximum.X, minimum.Y));
            var bottomLeft = Corner(new(minimum.X, maximum.Y));
            AddMaskedText(texture, CreateQuadBounds(a, topRight, c, bottomLeft), a, new(topRight.X - a.X, c.Y - a.Y), geometry.SkewX,
                uvMinimum, uvMaximum, clip, masked);
            return;
        }
        color = brush?.Solid ?? color;
        if (geometry.SkewX == 0)
        {
            if (geometry.ScaleX < 0)
                AddTextImage(texture, new(c.X, a.Y), new(a.X, c.Y),
                    new(uvMaximum.X, uvMinimum.Y), new(uvMinimum.X, uvMaximum.Y), color, clip);
            else
                AddTextImage(texture, a, c, uvMinimum, uvMaximum, color, clip);
            return;
        }
        var b = Corner(new(maximum.X, minimum.Y));
        var d = Corner(new(minimum.X, maximum.Y));
        clip = Intersect(clip, _currentClipRect);
        var bounds = CreateQuadBounds(a, b, c, d);
        var visible = Intersect(bounds, clip);
        if (visible.Width <= 0 || visible.Height <= 0)
            return;
        if (bounds == visible)
        {
            AddImageQuad(texture, a, b, c, d, uvMinimum, new(uvMaximum.X, uvMinimum.Y), uvMaximum,
                new(uvMinimum.X, uvMaximum.Y), color, clip);
            return;
        }

        // A sheared selection boundary still needs one fractional edge shared by both paints.
        Span<UiVector2> points = stackalloc UiVector2[8] { a, b, c, d, default, default, default, default };
        Span<UiVector2> scratch = stackalloc UiVector2[8];
        var count = ClipTextPolygon(points[..4], scratch, clip.X, horizontal: true, keepGreater: true);
        count = ClipTextPolygon(scratch[..count], points, clip.X + clip.Width, horizontal: true, keepGreater: false);
        count = ClipTextPolygon(points[..count], scratch, clip.Y, horizontal: false, keepGreater: true);
        count = ClipTextPolygon(scratch[..count], points, clip.Y + clip.Height, horizontal: false, keepGreater: false);
        if (count < 3)
            return;
        var indexCount = (count - 2) * 3;
        EnsureCapacityFor(count, indexCount);
        var firstVertex = (uint)_vertices.Count;
        var firstIndex = (uint)_indices.Count;
        var uScale = (uvMaximum.X - uvMinimum.X) / (maximum.X - minimum.X);
        var vScale = (uvMaximum.Y - uvMinimum.Y) / (maximum.Y - minimum.Y);
        foreach (var point in points[..count])
        {
            var y = point.Y - origin.Y;
            var x = (point.X - origin.X - y * geometry.SkewX) / geometry.ScaleX;
            _vertices.Add(new(point, new(uvMinimum.X + (x - minimum.X) * uScale,
                uvMinimum.Y + (y - minimum.Y) * vScale), color));
        }
        for (uint i = 1; i + 1 < count; i++)
        {
            _indices.Add(firstVertex);
            _indices.Add(firstVertex + i);
            _indices.Add(firstVertex + i + 1);
        }
        AddCommand(new(clip, texture, firstIndex, (uint)indexCount, 0, Bounds: visible, HasBounds: true));

        UiVector2 Corner(UiVector2 point)
        {
            var local = geometry.Apply(point);
            return new(origin.X + local.X, origin.Y + local.Y);
        }
    }

    private static int ClipTextPolygon(ReadOnlySpan<UiVector2> source, Span<UiVector2> target,
        float edge, bool horizontal, bool keepGreater)
    {
        if (source.IsEmpty)
            return 0;
        var previous = source[^1];
        var previousDistance = Distance(previous);
        var count = 0;
        foreach (var point in source)
        {
            var distance = Distance(point);
            if (distance != 0 && previousDistance != 0 && (distance < 0) != (previousDistance < 0))
            {
                var t = previousDistance / (previousDistance - distance);
                var intersection = horizontal ? new UiVector2(edge, previous.Y + (point.Y - previous.Y) * t)
                    : new UiVector2(previous.X + (point.X - previous.X) * t, edge);
                target[count++] = intersection;
            }
            if (distance >= 0)
                target[count++] = point;
            previous = point;
            previousDistance = distance;
        }
        return count;

        float Distance(UiVector2 point)
        {
            var delta = (horizontal ? point.X : point.Y) - edge;
            return keepGreater ? delta : -delta;
        }
    }

    // Integer GPU scissors can overlap at a fractional text-selection boundary.
    // Clip the textured quad itself so adjacent regions share one geometric edge.
    internal void AddTextImage(UiTextureId texture, UiVector2 minimum, UiVector2 maximum,
        UiVector2 uvMinimum, UiVector2 uvMaximum, UiColor color, UiRect clip, UiTextBrushPaint? brush = null)
    {
        if (!IsPresentationPass)
            return;
        if (brush is { Solid: null } masked)
        {
            var size = new UiVector2(maximum.X - minimum.X, maximum.Y - minimum.Y);
            AddMaskedText(texture, new(minimum.X, minimum.Y, size.X, size.Y), minimum, size, 0,
                uvMinimum, uvMaximum, clip, masked);
            return;
        }
        color = brush?.Solid ?? color;
        clip = Intersect(clip, _currentClipRect);
        var left = MathF.Max(minimum.X, clip.X);
        var top = MathF.Max(minimum.Y, clip.Y);
        var right = MathF.Min(maximum.X, clip.X + clip.Width);
        var bottom = MathF.Min(maximum.Y, clip.Y + clip.Height);
        if (right <= left || bottom <= top)
            return;
        if (left == minimum.X && top == minimum.Y && right == maximum.X && bottom == maximum.Y)
        {
            AddImage(texture, minimum, maximum, uvMinimum, uvMaximum, color, clip);
            return;
        }
        var uScale = (uvMaximum.X - uvMinimum.X) / (maximum.X - minimum.X);
        var vScale = (uvMaximum.Y - uvMinimum.Y) / (maximum.Y - minimum.Y);
        var first = new UiVector2(uvMinimum.X + (left - minimum.X) * uScale,
            uvMinimum.Y + (top - minimum.Y) * vScale);
        var last = new UiVector2(uvMinimum.X + (right - minimum.X) * uScale,
            uvMinimum.Y + (bottom - minimum.Y) * vScale);
        AddImage(texture, new(left, top), new(right, bottom), first, last, color, clip);
    }

    private void AddMaskedText(UiTextureId texture, UiRect bounds, UiVector2 maskOrigin, UiVector2 maskSize,
        float skew, UiVector2 uvMinimum, UiVector2 uvMaximum, UiRect clip, UiTextBrushPaint brush)
    {
        clip = Intersect(clip, _currentClipRect);
        var visible = Intersect(bounds, clip);
        if (visible.Width <= 0 || visible.Height <= 0 || maskSize.X == 0 || maskSize.Y == 0 || brush.Opacity == 0)
            return;

        var stops = brush.Stops;
        var offset = checked((uint)_rectFilledPrimitives.Count);
        _rectFilledPrimitives.Add(new(visible, default, BorderThickness: brush.Opacity));
        var paint = new UiRect(brush.Origin.X, brush.Origin.Y, brush.Parameters.X, brush.Parameters.Y);
        _rectFilledPrimitives.Add(stops is null
            ? new(paint, default, CornerRadius: brush.ShaderUvOrigin.X, BorderThickness: brush.ShaderUvOrigin.Y)
            : new(paint, new((uint)stops.Count), BorderThickness: (float)brush.TileMode, BorderColor: new((uint)brush.Kind)));
        _rectFilledPrimitives.Add(new(new(maskOrigin.X, maskOrigin.Y, maskSize.X, maskSize.Y), default, CornerRadius: skew));
        _rectFilledPrimitives.Add(new(new(uvMinimum.X, uvMinimum.Y, uvMaximum.X, uvMaximum.Y), default));
        if (stops is not null)
            foreach (ref readonly var stop in stops.Records)
                _rectFilledPrimitives.Add(stop);
        AddRectFilledPrimitiveCommand(clip, texture, offset, visible,
            (uint)(stops is null ? UiRectGeometryVariant.TextShader : UiRectGeometryVariant.TextGradient),
            checked((uint)_rectFilledPrimitives.Count - offset), tintFromTextureAlpha: true, textBrushTexture: brush.ShaderTexture);
    }
}
