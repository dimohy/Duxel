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
        options?.Corners?.Validate();
        if (options is { Polygon: not null } && (options.Corners is not null || options.CutCorners))
            throw new ArgumentException("Specify a corner outline or a sheet polygon.", nameof(options));
    }

    private static UiRoundedSurfaceStyle ResolveSheetSurface(UiControlContext context, UiRect bounds,
        Material3SheetSurfaceOptions? options, UiSurfaceTonalState tonalState, float defaultShadow, UiColor? scrim = null)
    {
        options ??= DefaultSheetSurface;
        var theme = context.Theme;
        ref readonly var colors = ref Material3Theme.Colors(theme);
        var forced = theme.ForcedColors;
        var container = options.ContainerColor ?? colors.SurfaceContainerLow ?? colors.SurfaceContainer;
        var background = forced?.Canvas ?? ElevatedSurfaceColor(in colors, container, tonalState);
        var foreground = forced?.CanvasText ?? options.ContentColor ?? SurfaceContentColor(in colors, container, theme.Text);
        var size = new UiVector2(bounds.Width, bounds.Height);
        var themeShape = options.Corners is null && options.Polygon is null && !options.CutCorners &&
            options.TopCornerRadius == DefaultSheetSurface.TopCornerRadius ? Material3Theme.Shapes(theme)?.ExtraLarge : null;
        var corners = options.Corners?.Resolve(size, context.RightToLeft)
            ?? themeShape?.Resolve(size, context.RightToLeft, topOnly: true);
        var cutCorners = options.CutCorners || themeShape?.CutCorners == true;
        if (cutCorners && corners is null)
            corners = Material3SurfaceCorners.Fit(new(options.TopCornerRadius, options.TopCornerRadius, 0, 0), size);
        var polygon = options.Polygon?.ForDirection(context.RightToLeft);
        var customShape = corners.HasValue || polygon is not null;
        return new(background, foreground, customShape ? 0 : options.TopCornerRadius,
            forced.HasValue ? default : MaterialSurfaceShadow(options.ShadowElevation ?? defaultShadow),
            forced.HasValue ? ScrimColor(theme) : scrim ?? ScrimColor(theme),
            RoundBottomCorners: customShape, Polygon: polygon, Corners: corners, CutCorners: cutCorners);
    }
}
