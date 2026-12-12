namespace Duxel.Core;

internal static class UiAndroidElevationShadow
{
    private const float LightHeight = 500;
    private const float LightRadius = 800;
    private static readonly UiColor Black = new(0, 0, 0);

    // The Android 16 default disc light and Skia's point-light elevation metrics.
    internal static UiBoxShadowOptions Create(float elevation)
    {
        var height = MathF.Min(elevation, 24);
        if (height == 0)
            return default;

        var ambientOutset = height * .5f;
        var projection = Math.Clamp(height / (LightHeight - height), 0, .95f);
        var spotOutset = LightRadius * projection;
        return new(new UiShadowLayer(default, ambientOutset, Black, .039f) { PenumbraInset = ambientOutset * height / 128 },
            new UiShadowLayer(default, spotOutset, Black, .19f) { ScaleDelta = projection, PenumbraInset = spotOutset })
        {
            NeedsLightPosition = true
        };
    }

    internal static double PenumbraCoverage(double distance, UiShadowLayer layer)
    {
        if (distance >= layer.BlurRadius)
            return 0;
        var progress = Math.Max(0, (distance + layer.PenumbraInset) / (layer.PenumbraInset + layer.BlurRadius));
        return Math.Exp(-4 * progress * progress) - .01831563888873418;
    }
}

public sealed partial class UiImmediateContext
{
    internal UiRect? HostDisplayBounds { get; set; }

    internal UiBoxShadowOptions ResolveElevationShadow(UiBoxShadowOptions shadow, UiRect bounds)
    {
        if (!shadow.NeedsLightPosition)
            return shadow;
        var display = HostDisplayBounds ?? new UiRect(0, 0, _displaySize.X, _displaySize.Y);
        var light = UiWidgetAffineLayout.MapPoint(new(display.X + display.Width * .5f, display.Y), _widgetFromScreen);
        var projection = shadow.Second.ScaleDelta;
        return shadow with
        {
            NeedsLightPosition = false,
            Second = shadow.Second with
            {
                Offset = new((bounds.X + bounds.Width * .5f - light.X) * projection,
                    (bounds.Y + bounds.Height * .5f - light.Y) * projection)
            }
        };
    }
}
