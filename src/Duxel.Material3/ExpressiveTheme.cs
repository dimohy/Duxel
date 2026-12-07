using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Timing choices for spatial movement and changes in color or opacity.</summary>
public readonly record struct Material3ExpressiveMotion(UiTransitionOptions Spatial, UiTransitionOptions Effects)
{
    public static Material3ExpressiveMotion Default { get; } = new(new(.26, UiAnimationEasing.OutCubic), new(.18, UiAnimationEasing.OutCubic));
}

public sealed record Material3ExpressiveOptions(Material3ColorScheme? Colors = null, bool? Dark = null,
    UiDesignTokens? DesignTokens = null, UiTypographyFonts? Fonts = null,
    Material3ExpressiveMotion? Motion = null, UiTextDefaults? DefaultTextStyle = null);

public static partial class Material
{
    /// <summary>Scopes the Material 3 Expressive palette and default text style to a retained subtree.</summary>
    /// <param name="content">The content rendered inside the theme.</param>
    /// <param name="dark">The color mode. Null follows the enclosing theme.</param>
    public static UiWidget MaterialExpressiveTheme(UiWidget content, bool? dark = null)
        => MaterialExpressiveTheme(content, new Material3ExpressiveOptions(Dark: dark));

    public static UiWidget MaterialExpressiveTheme(UiWidget content, Material3ExpressiveOptions options)
        => Material3Theme.CreateExpressiveScope(content, options);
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

    public static UiCompiledDesign ExpressiveLight => CreateExpressive(ExpressiveLightColors, false, Material3ExpressiveMotion.Default);
    public static UiCompiledDesign ExpressiveDark => CreateExpressive(DarkColors, true, Material3ExpressiveMotion.Default);

    internal static UiWidget CreateExpressiveScope(UiWidget content, Material3ExpressiveOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Motion is { } motion)
        {
            motion.Spatial.Validate();
            motion.Effects.Validate();
        }
        var text = options.DefaultTextStyle is { } selected ? new UiTextDefaultsProvider(content, selected) : content;
        return new ExpressiveScope(Material.ProvideTextStyle(text, Material3TextStyle.BodyLarge), options) { Fonts = options.Fonts };
    }

    private static UiCompiledDesign CreateExpressive(Material3ColorScheme colors, bool dark, Material3ExpressiveMotion motion,
        bool customMotion = false)
    {
        var design = Create(colors, dark);
        return design with { Theme = design.Theme with { DesignPalette = new Palette(colors, motion, customMotion) } };
    }

    internal static UiTransitionOptions SpatialMotion(UiControlContext context, double standardSeconds, bool reducedMotion)
        => Motion(context, standardSeconds, reducedMotion, spatial: true);
    internal static UiTransitionOptions EffectsMotion(UiControlContext context, double standardSeconds, bool reducedMotion)
        => Motion(context, standardSeconds, reducedMotion, spatial: false);

    internal static bool IsExpressive(UiTheme theme) => theme.DesignPalette is Palette { Motion: not null };
    internal static Material3ExpressiveMotion? CustomSheetMotion(UiTheme theme) =>
        theme.DesignPalette is Palette { CustomMotion: true } palette ? palette.Motion : null;

    private static UiTransitionOptions Motion(UiControlContext context, double seconds, bool reducedMotion, bool spatial)
    {
        if (context.Theme.DesignPalette is Palette { Motion: { } expressive })
        {
            var timing = spatial ? expressive.Spatial : expressive.Effects;
            return timing with { ReducedMotion = reducedMotion || timing.ReducedMotion };
        }
        return new(seconds, UiAnimationEasing.OutCubic, reducedMotion);
    }

    private sealed class ExpressiveScope(UiWidget content, Material3ExpressiveOptions options) : UiThemeProvider(content)
    {
        private Palette? _parent;
        private UiDesignTokens _tokens;
        private UiFluentProviderTheme? _resolved;
        private bool _dark;

        protected override UiFluentProviderTheme? ResolveTheme(UiTheme inherited, UiDesignTokens inheritedTokens)
        {
            var parent = inherited.DesignPalette as Palette;
            var nested = parent?.Motion is not null;
            if (nested && options is { Colors: null, Dark: null, DesignTokens: null, Motion: null })
                return null;
            var dark = options.Dark ?? (inherited.FluentColorScheme == UiFluentColorScheme.Dark);
            if (_resolved is not null && ReferenceEquals(parent, _parent) && inheritedTokens == _tokens && dark == _dark)
                return _resolved;

            var colors = options.Colors ?? (nested && !options.Dark.HasValue ? parent!.Colors : dark ? DarkColors : ExpressiveLightColors);
            var motion = options.Motion ?? parent?.Motion ?? Material3ExpressiveMotion.Default;
            var design = CreateExpressive(colors, dark, motion, options.Motion.HasValue || parent?.CustomMotion == true);
            _resolved = new(design.Theme, options.DesignTokens ?? (nested ? inheritedTokens : design.Tokens))
            {
                ControlSkins = design.ControlSkins,
            };
            _parent = parent;
            _tokens = inheritedTokens;
            _dark = dark;
            return _resolved;
        }
    }
}
