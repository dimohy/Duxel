namespace Duxel.Core;

internal interface IPlatformOwnedPopupShadow
{
    void SetShadow(UiOwnedPopupShadow? shadow, byte opacity = 255);
}

// Bounds and blur are in physical pixels and remain relative to the native menu when it moves.
internal readonly record struct UiOwnedPopupShadow(UiOwnedPopupOutline Shape, UiBoxShadowOptions Layers, PlatformPopupBounds Bounds)
{
    internal static UiOwnedPopupShadow? Create(UiBoxShadowOptions layers, UiOwnedPopupOutline? outline, UiRect menu,
        PlatformPopupBounds window, float scale, float motionScale = 1)
    {
        if (!layers.First.Visible && !layers.Second.Visible)
            return null;
        var shape = outline ?? new UiOwnedPopupOutline(
            new(menu.X * scale - window.X, menu.Y * scale - window.Y, menu.Width * scale, menu.Height * scale), default, false, null);
        var shadow = new UiBoxShadowOptions(ScaleLayer(layers.First), ScaleLayer(layers.Second));
        var paint = shadow.PaintBounds(shape.Bounds);
        var left = MathF.Floor(paint.X);
        var top = MathF.Floor(paint.Y);
        var size = new UiRect(left, top, MathF.Ceiling(paint.X + paint.Width) - left, MathF.Ceiling(paint.Y + paint.Height) - top);
        if (UiShadowRasterSource.FitResolution(size, 1) != 1)
            return null;
        return new(shape, shadow, new((int)left, (int)top, (int)size.Width, (int)size.Height));

        UiShadowLayer ScaleLayer(UiShadowLayer layer) => layer with
        {
            Offset = new(layer.Offset.X * scale * motionScale, layer.Offset.Y * scale * motionScale),
            BlurRadius = layer.BlurRadius * scale * motionScale,
            PenumbraInset = layer.PenumbraInset * scale * motionScale
        };
    }

    internal static bool Same(UiOwnedPopupShadow? previous, UiOwnedPopupShadow? current)
        => previous == current || previous is { } first && current is { } second &&
            first.Bounds == second.Bounds && first.Layers == second.Layers && UiOwnedPopupOutline.Same(first.Shape, second.Shape);

    internal UiSvgRaster Rasterize()
        => new UiShadowRasterSource(new(Shape.Bounds.Width, Shape.Bounds.Height), 0, 1, Layers,
            Shape.Polygon, Shape.Polygon is null ? Shape.Corners : null, Shape.CutCorners,
            paintBounds: new(Bounds.X - Shape.Bounds.X, Bounds.Y - Shape.Bounds.Y, Bounds.Width, Bounds.Height)).Rasterize();

    internal static void CopyPremultipliedBgra(UiSvgRaster image, Span<uint> destination)
    {
        var rgba = image.Pixels.Span;
        for (var i = 0; i < destination.Length; i++)
        {
            var source = i * 4;
            uint a = rgba[source + 3];
            destination[i] = a << 24 | (rgba[source] * a + 127) / 255 << 16 |
                             (rgba[source + 1] * a + 127) / 255 << 8 | (rgba[source + 2] * a + 127) / 255;
        }
    }
}
