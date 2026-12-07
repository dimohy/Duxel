using Duxel.Core;

namespace Duxel.Material3;

internal static class MaterialCarouselParallax
{
    internal static (UiRect Mask, UiRect Content) Resolve(UiRect item, UiRect viewport, bool horizontal)
    {
        var (start, extent, cross, viewportStart, viewportExtent) = horizontal
            ? (item.X, item.Width, item.Height, viewport.X, viewport.Width)
            : (item.Y, item.Height, item.Width, viewport.Y, viewport.Height);
        var leading = viewportStart - start;
        var trailing = (start - viewportStart) + extent - viewportExtent;
        if (extent <= 0 || cross <= 0 || (leading <= 0 && trailing <= 0)
            || leading >= extent || trailing >= extent)
            return (item, item);

        var intensity = MaskIntensity(extent / cross);
        var clipped = leading > 0 ? leading : trailing;
        var maskTrim = clipped * (1 - intensity);
        var shift = clipped * intensity * (leading > 0 ? 1 : -1);
        var maskStart = leading > 0 ? start + maskTrim : start;
        return horizontal
            ? (item with { X = maskStart, Width = extent - maskTrim }, item with { X = start + shift })
            : (item with { Y = maskStart, Height = extent - maskTrim }, item with { Y = start + shift });
    }

    private static float MaskIntensity(float aspect) => aspect switch
    {
        > 16f / 9f => .5f,
        > 1 and < 16f / 9f => 1f / 3f + (aspect - 1) / (16f / 9f - 1) * (1f / 6f),
        > 9f / 16f and < 1 => .25f + (aspect - 9f / 16f) / (1 - 9f / 16f) * (1f / 12f),
        _ => .25f
    };
}
