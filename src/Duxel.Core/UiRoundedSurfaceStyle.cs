namespace Duxel.Core;

internal readonly record struct UiRoundedSurfaceStyle(UiColor Background, UiColor Foreground, float Radius,
    UiBoxShadowOptions Shadow, UiColor Backdrop, bool RoundBottomCorners = false,
    UiColor BorderColor = default, float BorderWidth = 0, UiPolygon? Polygon = null, UiCornerRadii? Corners = null,
    bool CutCorners = false)
{
    internal float FitRadius(UiRect bounds)
        => MathF.Min(Radius, MathF.Min(bounds.Width * .5f, RoundBottomCorners ? bounds.Height * .5f : bounds.Height));

    internal UiRect ExtendedShape(UiRect bounds)
        => RoundBottomCorners ? bounds : bounds with { Height = bounds.Height + FitRadius(bounds) };

    internal UiRoundedClipScope ClipContents(UiControlContext context, UiRect bounds, float scaleY = 1)
        => Polygon is { } polygon ? context.PolygonClip(ScaleVertical(bounds, bounds.Y, scaleY), polygon)
            : Corners is { } corners ? context.Immediate.BeginRoundedClip(bounds, corners, cutCorners: CutCorners, scaleY: scaleY)
            : scaleY != 1 ? context.Immediate.BeginScaledRoundedClip(ExtendedShape(bounds), FitRadius(bounds), scaleY)
            : FitRadius(bounds) > 0 ? context.RoundedClip(ExtendedShape(bounds), FitRadius(bounds)) : default;

    internal bool ContainsPointer(UiRect bounds, UiVector2 pointer)
        => UiWidgetClipGeometry.Contains(bounds, pointer) &&
            (Polygon is { } polygon ? polygon.Contains(bounds, pointer)
                : Corners is { } corners ? CutCorners ? ContainsCutCorners(bounds, corners, pointer) : corners.Contains(bounds, pointer)
                : Radius <= 0 || UiImmediateContext.ContainsRoundedRect(ExtendedShape(bounds), FitRadius(bounds), pointer));

    internal void PaintShadow(UiControlContext context, UiRect bounds, UiBoxShadow shadow, float scaleY = 1)
    {
        var outline = ExtendedShape(bounds);
        var radius = FitRadius(bounds);
        if (shadow.Options.IsProjected && Polygon is null && scaleY == 1)
            context.SoftBoxShadow(shadow.Options, outline, radius, Corners, CutCorners);
        else
            context.BoxShadowFittingBudget(shadow, outline, radius, Polygon, Corners, scaleY, CutCorners);
    }

    internal void Paint(UiControlContext context, UiRect bounds, float scaleY = 1)
    {
        if (scaleY != 1)
        {
            using var stretchedClip = ClipContents(context, bounds, scaleY);
            context.Frame(ScaleVertical(bounds, bounds.Y, scaleY), Background, default, 0, 0);
            return;
        }
        using var clip = context.Clip(bounds);
        using var shape = Polygon is { } polygon ? context.PolygonClip(bounds, polygon)
            : Corners is { } corners ? ClipCorners(context, bounds, corners) : default;
        var forced = RoundBottomCorners ? null : context.Theme.ForcedColors;
        context.Frame(ExtendedShape(bounds), Background, forced?.CanvasText ?? default, FitRadius(bounds), forced.HasValue ? 1 : 0);
    }

    internal static UiRect ScaleVertical(UiRect bounds, float top, float scaleY)
        => scaleY == 1 ? bounds : bounds with { Y = top + (bounds.Y - top) * scaleY, Height = bounds.Height * scaleY };

    internal void PaintBorder(UiControlContext context, UiRect bounds)
    {
        var width = MathF.Min(BorderWidth, MathF.Min(bounds.Width, bounds.Height) * .5f);
        if (width > 0)
            PaintOutline(context, bounds, context.Theme.ForcedColors?.CanvasText ?? BorderColor, width);
    }

    internal void PaintOutline(UiControlContext context, UiRect bounds, UiColor color, float width, float strokeInset = 0)
    {
        if (Polygon is { } polygon)
        {
            using var clip = context.PolygonStrokeClip(bounds, polygon, width, strokeInset);
            context.Frame(bounds, color, default, 0, 0);
        }
        else if (Corners is { } corners)
            context.PaintCornerOutline(bounds, corners, color, width, CutCorners, strokeInset);
        else
        {
            var radius = MathF.Max(0, FitRadius(bounds) - strokeInset);
            var strokeBounds = new UiRect(bounds.X + strokeInset, bounds.Y + strokeInset,
                bounds.Width - 2 * strokeInset, bounds.Height - 2 * strokeInset);
            context.Frame(strokeBounds, default, color, radius, width);
        }
    }

    private UiRoundedClipScope ClipCorners(UiControlContext context, UiRect bounds, UiCornerRadii corners)
        => CutCorners ? context.CutCornerClip(bounds, corners) : context.RoundedClip(bounds, corners);

    private static bool ContainsCutCorners(UiRect bounds, UiCornerRadii corners, UiVector2 pointer)
    {
        var x = pointer.X - bounds.X;
        var y = pointer.Y - bounds.Y;
        var right = bounds.Width - x;
        var bottom = bounds.Height - y;
        return x >= 0 && y >= 0 && right > 0 && bottom > 0 &&
            x + y >= corners.TopLeft && right + y >= corners.TopRight &&
            right + bottom >= corners.BottomRight && x + bottom >= corners.BottomLeft;
    }
}
