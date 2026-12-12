using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Timing choices for spatial movement and changes in color or opacity.</summary>
[UiDslOptions]
public readonly record struct Material3ExpressiveMotion(UiTransitionOptions Spatial, UiTransitionOptions Effects)
{
    public static Material3ExpressiveMotion Default { get; } = new(new(.26, UiAnimationEasing.OutCubic), new(.18, UiAnimationEasing.OutCubic));
}

[UiDslOptions]
public sealed record Material3ExpressiveOptions(Material3ColorScheme? Colors = null, bool? Dark = null,
    UiDesignTokens? DesignTokens = null, UiTypographyFonts? Fonts = null,
    Material3ExpressiveMotion? Motion = null, UiTextDefaults? DefaultTextStyle = null)
{
    [UiDslOptions] public Material3ThemeShapes? Shapes { get; init; }
    [UiDslOptions] public Material3ThemeTextRole[]? Typography { get; init; }
    [UiDslOptions] public Material3MotionPreset? MotionPreset { get; init; }
    [UiDslOptions] public Material3MotionScheme? SpringScheme { get; init; }
    [UiDslOptions] public Material3TypographyPreset? TypographyPreset { get; init; }
    [UiDslOptions] public bool? PrecisionPointerSizing { get; init; }
    [UiDslOptions] public Material3PointerSizing? PointerSizing { get; init; }
}

public static partial class Material
{
    /// <summary>Scopes the Material 3 Expressive palette and default text style to a retained subtree.</summary>
    /// <param name="content">The content rendered inside the theme.</param>
    /// <param name="dark">The color mode. Null follows the enclosing theme.</param>
    public static UiWidget MaterialExpressiveTheme(UiWidget content, bool? dark = null)
        => MaterialExpressiveTheme(content, new Material3ExpressiveOptions(Dark: dark));

    /// <summary>Scopes the Expressive theme with overrides for its spring motion roles.</summary>
    public static UiWidget MaterialExpressiveTheme(UiWidget content, Material3MotionScheme springScheme, bool? dark = null)
    {
        ArgumentNullException.ThrowIfNull(springScheme);
        return MaterialExpressiveTheme(content, new Material3ExpressiveOptions(Dark: dark) { SpringScheme = springScheme });
    }

    /// <summary>Starts an Expressive theme with the same scoped color, shape, typography and motion options as MaterialTheme.</summary>
    public static UiWidget MaterialExpressiveTheme(UiWidget content, Material3ThemeOptions themeOptions)
    {
        ArgumentNullException.ThrowIfNull(themeOptions);
        return Material3Theme.CreateScope(content, themeOptions, startsExpressive: true);
    }

    public static UiWidget MaterialExpressiveTheme(UiWidget content, Material3ExpressiveOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Material3Theme.CreateScope(content,
            new(options.Colors, options.Dark, options.Shapes, options.Typography, options.MotionPreset)
            {
                DesignTokens = options.DesignTokens,
                Fonts = options.Fonts,
                Motion = options.Motion,
                SpringScheme = options.SpringScheme,
                TypographyPreset = options.TypographyPreset,
                PrecisionPointerSizing = options.PrecisionPointerSizing,
                PointerSizing = options.PointerSizing
            }, startsExpressive: true, defaultTextStyle: options.DefaultTextStyle);
    }

    /// <summary>Scopes the Expressive theme with separately timed movement and visual effects.</summary>
    public static UiWidget MaterialExpressiveTheme(UiWidget content, float spatialDurationSeconds, float effectsDurationSeconds,
        UiAnimationEasing spatialEasing = UiAnimationEasing.OutCubic, UiAnimationEasing effectsEasing = UiAnimationEasing.OutCubic,
        bool? dark = null)
        => MaterialExpressiveTheme(content, new Material3ExpressiveOptions(Dark: dark,
            Motion: new(new(spatialDurationSeconds, spatialEasing), new(effectsDurationSeconds, effectsEasing))));
}

public static partial class Material3Theme
{
    // The 1.5.0 expressive light scheme changes these four on-container roles to the 30-tone palette.
    public static Material3ColorScheme ExpressiveLightColors => LightColors with
    {
        OnPrimaryContainer = new(79, 55, 139),
        OnSecondaryContainer = new(74, 68, 88),
        OnTertiaryContainer = new(99, 59, 72),
        OnErrorContainer = new(140, 29, 24),
    };

    public static UiCompiledDesign ExpressiveLight => CreateExpressive(ExpressiveLightColors, false);
    public static UiCompiledDesign ExpressiveDark => CreateExpressive(DarkColors, true);

    private static UiCompiledDesign CreateExpressive(Material3ColorScheme colors, bool dark)
    {
        var design = Create(colors, dark);
        return design with
        {
            Theme = design.Theme with { DesignPalette = new Palette(colors, expressive: true, Material3MotionPreset.Expressive) }
        };
    }

    internal static UiTransitionOptions SpatialMotion(UiControlContext context, double standardSeconds, bool reducedMotion)
        => Motion(context, standardSeconds, reducedMotion, spatial: true);
    internal static UiTransitionOptions EffectsMotion(UiControlContext context, double standardSeconds, bool reducedMotion)
        => Motion(context, standardSeconds, reducedMotion, spatial: false);

    internal static bool IsExpressive(UiTheme theme) => theme.DesignPalette is Palette { Expressive: true };
    internal static bool UsesExpressiveMotion(UiTheme theme) =>
        theme.DesignPalette is Palette { MotionPreset: Material3MotionPreset.Expressive };
    internal static Material3ExpressiveMotion? CustomMotion(UiTheme theme) => (theme.DesignPalette as Palette)?.Motion;

    private static UiTransitionOptions Motion(UiControlContext context, double seconds, bool reducedMotion, bool spatial)
    {
        var motion = CustomMotion(context.Theme) ?? (UsesExpressiveMotion(context.Theme) ? Material3ExpressiveMotion.Default : null);
        if (motion is { } expressive)
        {
            var timing = spatial ? expressive.Spatial : expressive.Effects;
            return timing with { ReducedMotion = reducedMotion || timing.ReducedMotion };
        }
        return new(seconds, UiAnimationEasing.OutCubic, reducedMotion);
    }

}
