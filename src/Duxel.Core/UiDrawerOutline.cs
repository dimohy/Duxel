using System.Numerics;

namespace Duxel.Core;

internal readonly record struct UiDrawerOutline(UiRect LocalBounds, UiRect ScreenBounds,
    UiRoundedSurfaceStyle Style, Matrix3x2 ToScreen, Matrix3x2 FromScreen) : IUiAccessibilityPointGeometry
{
    internal static UiDrawerOutline? Create(UiRect bounds, UiRect screenBounds, UiRoundedSurfaceStyle style,
        float scaleY, Matrix3x2 motion)
    {
        var toScreen = Matrix3x2.CreateScale(1, scaleY, new Vector2(bounds.X, bounds.Y)) * motion;
        return UiWidgetAffineLayout.TryInvert(toScreen, out var fromScreen)
            ? new(bounds, screenBounds, style, toScreen, fromScreen) : null;
    }

    public bool ContainsPoint(float x, float y)
    {
        var screen = new UiVector2(x, y);
        return UiWidgetClipGeometry.Contains(ScreenBounds, screen) &&
            Style.ContainsPointer(LocalBounds, UiWidgetAffineLayout.MapPoint(screen, FromScreen));
    }

    internal UiVector2? FindBackdropPoint(UiRect viewport)
    {
        var clipped = UiImmediateContext.IntersectRect(viewport, ScreenBounds);
        if (clipped.Width <= 0 || clipped.Height <= 0 || LocalBounds.Width <= 0 || LocalBounds.Height <= 0)
            return null;
        var visible = UiWidgetAffineLayout.MapBounds(clipped, FromScreen);
        if (Style.Polygon is { } polygon)
        {
            var normalized = new UiRect((visible.X - LocalBounds.X) / LocalBounds.Width,
                (visible.Y - LocalBounds.Y) / LocalBounds.Height,
                visible.Width / LocalBounds.Width, visible.Height / LocalBounds.Height);
            if (polygon.FindUnfilledPoint(normalized) is { } hole)
            {
                var candidate = new UiVector2(LocalBounds.X + hole.X * LocalBounds.Width, LocalBounds.Y + hole.Y * LocalBounds.Height);
                return ToBackdropPoint(candidate, clipped);
            }
            return null;
        }

        var radius = Style.FitRadius(LocalBounds);
        var corners = Style.Corners ?? new(radius, radius, Style.RoundBottomCorners ? radius : 0,
            Style.RoundBottomCorners ? radius : 0);
        var maxInset = MathF.Min(visible.Width, visible.Height);
        return NearCorner(visible.X, visible.Y, 1, 1, corners.TopLeft, maxInset, clipped)
            ?? NearCorner(visible.X + visible.Width, visible.Y, -1, 1, corners.TopRight, maxInset, clipped)
            ?? NearCorner(visible.X + visible.Width, visible.Y + visible.Height, -1, -1, corners.BottomRight, maxInset, clipped)
            ?? NearCorner(visible.X, visible.Y + visible.Height, 1, -1, corners.BottomLeft, maxInset, clipped);
    }

    private UiVector2? NearCorner(float x, float y, int directionX, int directionY, float corner, float maxInset, UiRect clipped)
    {
        if (corner <= 0)
            return null;
        var inset = MathF.Min(corner, maxInset) / 8;
        return ToBackdropPoint(new(x + inset * directionX, y + inset * directionY), clipped);
    }

    private UiVector2? ToBackdropPoint(UiVector2 local, UiRect clipped)
    {
        var screen = UiWidgetAffineLayout.MapPoint(local, ToScreen);
        return UiWidgetClipGeometry.Contains(clipped, screen) && !ContainsPoint(screen.X, screen.Y) ? screen : null;
    }
}
