using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Outline, color, tonal elevation, shadow and border of a Material dropdown.</summary>
[UiDslOptions]
public sealed record Material3MenuSurfaceOptions(UiColor? ContainerColor = null, float TonalElevation = 0,
    float ShadowElevation = 3, float? CornerRadius = null, Material3SurfaceBorder? Border = null,
    Material3SurfaceCorners? Corners = null, Material3SurfacePolygon? Polygon = null) : IUiMenuSurface
{
    /// <summary>Uses straight cuts for the specified corner sizes, or for the default corner size.</summary>
    [UiDslOptions] public bool CutCorners { get; init; }

    internal bool UseGroupSurfaces { get; init; }
    bool IUiMenuSurface.PaintBehindGroups => !UseGroupSurfaces;

    (UiRoundedSurfaceStyle Style, UiSurfaceTonalState Tone) IUiMenuSurface.Resolve(
        UiControlContext context, UiRect bounds, bool rightToLeft) => Material.ResolveMenuSurface(this, context, bounds, rightToLeft);
}

public static partial class Material
{
    private static readonly Material3MenuSurfaceOptions DefaultMenuSurface = new();
    private static readonly Material3MenuSurfaceOptions AnchoredMenuSurface = new() { UseGroupSurfaces = true };

    private static Material3MenuSurfaceOptions ValidateMenuSurface(Material3MenuSurfaceOptions surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        if (!ValidSurfaceDimension(surface.TonalElevation) || !ValidSurfaceDimension(surface.ShadowElevation) ||
            surface.CornerRadius is { } radius && !ValidSurfaceDimension(radius) ||
            surface.Border is { } border && !ValidSurfaceDimension(border.Width))
            throw new ArgumentOutOfRangeException(nameof(surface), "Menu dimensions and elevations must be finite and nonnegative.");
        if (surface.CornerRadius.HasValue && (surface.Corners is not null || surface.Polygon is not null) ||
            surface.Polygon is not null && (surface.Corners is not null || surface.CutCorners))
            throw new ArgumentException("Specify one menu outline.", nameof(surface));
        surface.Corners?.Validate();
        return surface;
    }

    internal static (UiRoundedSurfaceStyle Style, UiSurfaceTonalState Tone) ResolveMenuSurface(
        Material3MenuSurfaceOptions options, UiControlContext context, UiRect bounds, bool rightToLeft)
    {
        var theme = context.Theme;
        ref readonly var colors = ref Material3Theme.Colors(theme);
        var forced = theme.ForcedColors;
        var container = options.ContainerColor ?? colors.SurfaceContainer;
        var tone = AddSurfaceElevation(context.Immediate, options.TonalElevation);
        var size = new UiVector2(bounds.Width, bounds.Height);
        var themeShape = options is { CornerRadius: null, Corners: null, Polygon: null, CutCorners: false }
            ? Material3Theme.Shapes(theme)?.ExtraSmall : null;
        var corners = options.Corners?.Resolve(size, rightToLeft) ?? themeShape?.Resolve(size, rightToLeft);
        var cutCorners = options.CutCorners || themeShape?.CutCorners == true;
        var radius = corners is { Uniform: true } uniform ? uniform.TopLeft
            : options.CornerRadius ?? (corners is null && options.Polygon is null ? 4 : 0);
        if (cutCorners)
        {
            corners ??= Material3SurfaceCorners.Fit(new(radius, radius, radius, radius), size);
            radius = 0;
        }
        var style = new UiRoundedSurfaceStyle(forced?.Canvas ?? ElevatedSurfaceColor(in colors, container, tone),
            forced?.CanvasText ?? SurfaceContentColor(in colors, container, colors.OnSurface),
            radius, forced.HasValue ? default : UiAndroidElevationShadow.Create(options.ShadowElevation), default,
            RoundBottomCorners: true, BorderColor: options.Border?.Color ?? colors.Outline,
            BorderWidth: forced.HasValue ? MathF.Max(1, options.Border?.Width ?? 0) : options.Border?.Width ?? 0,
            Polygon: options.Polygon?.Outline, Corners: cutCorners || corners is { Uniform: false } ? corners : null,
            CutCorners: cutCorners);
        return (style, tone);
    }
}
