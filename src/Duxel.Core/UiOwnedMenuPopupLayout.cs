using System.Numerics;

namespace Duxel.Core;

internal readonly record struct UiOwnedMenuPopupLayout(string MenuId, UiRect Menu, UiRoundedSurfaceStyle? Surface,
    float ContentScale, PlatformPopupBounds Bounds, bool Animated, bool BitmapPresentation,
    UiOwnedPopupCapturePolicy CapturePolicy)
{
    // Reserve space once for the Material spatial spring's overshoot. The Vulkan
    // swapchain keeps this extent for every frame of the transition.
    private const float Overshoot = .05f;

    internal static UiOwnedMenuPopupLayout Create(string id, UiRect menu, UiRoundedSurfaceStyle? surface, float scale, bool animate,
        bool bitmapPresentation = false, UiOwnedPopupCapturePolicy capturePolicy = UiOwnedPopupCapturePolicy.Inherit)
    {
        var layout = menu;
        if (animate)
        {
            var x = menu.Width * Overshoot;
            var y = menu.Height * Overshoot;
            layout = new(menu.X - x, menu.Y - y, menu.Width + 2 * x, menu.Height + 2 * y);
        }
        return new(id, menu, surface, scale, UiImmediateContext.OwnedMenuPopupBounds(layout, scale), animate, bitmapPresentation, capturePolicy);
    }

    internal UiRect Viewport => new(Bounds.X / ContentScale, Bounds.Y / ContentScale,
        Bounds.Width / ContentScale, Bounds.Height / ContentScale);

    internal static float BoundScale(float scale) => MathF.Min(scale, 1 + Overshoot);

    internal UiOwnedMenuPopup Frame(UiMenuMotionSample sample, Vector2 origin, UiOwnedPopupPresentationState? presentation,
        bool inputEnabled = true)
    {
        var scale = BoundScale(sample.Scale);
        var displayed = scale == 1 ? Menu : UiWidgetAffineLayout.MapBounds(Menu, Matrix3x2.CreateScale(scale, origin));
        UiOwnedPopupBlit? blit = scale == 1 ? null : new(PixelArea(Menu), PixelArea(displayed));
        var opacity = (byte)Math.Clamp((int)MathF.Round(sample.Opacity * 255), 0, 255);
        if (BitmapPresentation)
            return new(MenuId, Bounds, null, null, Blit: blit, Opacity: opacity,
                InputEnabled: inputEnabled, Presentation: presentation, BitmapPresentation: true, CapturePolicy: CapturePolicy);

        var style = Surface ?? default;
        var corners = style.Corners;
        if (scale != 1)
            style = style with
            {
                Radius = style.Radius * scale,
                Corners = corners is { } c ? new(c.TopLeft * scale, c.TopRight * scale, c.BottomRight * scale, c.BottomLeft * scale) : null
            };
        var shape = UiOwnedPopupOutline.Create(style, displayed, Bounds, ContentScale, clipRectangle: Animated);
        var shadow = UiOwnedPopupShadow.Create(style.Shadow, shape, displayed, Bounds, ContentScale, scale);
        return new(MenuId, Bounds, shape, shadow, Blit: blit, Opacity: opacity, InputEnabled: inputEnabled, Presentation: presentation,
            CapturePolicy: CapturePolicy);
    }

    private PlatformPopupBounds PixelArea(UiRect menu)
    {
        var area = UiImmediateContext.OwnedMenuPopupBounds(menu, ContentScale);
        return area with { X = area.X - Bounds.X, Y = area.Y - Bounds.Y };
    }
}
