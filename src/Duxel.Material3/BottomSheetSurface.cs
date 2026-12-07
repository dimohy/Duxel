using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static readonly Material3SheetSurfaceOptions DefaultSheetSurface = new();
    private static float SheetSurfaceScale(float height, float visibleHeight)
        => height > 0 && visibleHeight > height ? visibleHeight / height : 1;

    private static void ValidateSheetSurface(Material3SheetSurfaceOptions? options)
    {
        if (options is { } value && (!float.IsFinite(value.TopCornerRadius) || value.TopCornerRadius < 0
            || !float.IsFinite(value.TonalElevation) || value.TonalElevation < 0
            || value.ShadowElevation is { } shadow && (!float.IsFinite(shadow) || shadow < 0)))
            throw new ArgumentOutOfRangeException(nameof(options), "Sheet radius and elevations must be finite and nonnegative.");
    }

    private static UiRoundedSurfaceStyle ResolveSheetSurface(UiControlContext context,
        Material3SheetSurfaceOptions? options, UiSurfaceTonalState tonalState, float defaultShadow, UiColor? scrim = null)
    {
        options ??= DefaultSheetSurface;
        var theme = context.Theme;
        if (theme.ForcedColors is { } forced)
            return new(forced.Canvas, forced.CanvasText, options.TopCornerRadius, default, ScrimColor(theme));

        ref readonly var colors = ref Material3Theme.Colors(theme);
        var background = options.ContainerColor ?? colors.SurfaceContainerLow ?? colors.SurfaceContainer;
        var foreground = options.ContentColor ?? SurfaceContentColor(in colors, background, theme.Text);
        background = ElevatedSurfaceColor(in colors, background, tonalState);

        return new(background, foreground, options.TopCornerRadius,
            MaterialSurfaceShadow(options.ShadowElevation ?? defaultShadow), scrim ?? ScrimColor(theme));
    }
}
