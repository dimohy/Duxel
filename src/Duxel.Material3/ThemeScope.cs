using Duxel.Core;

namespace Duxel.Material3;

public enum Material3MotionPreset { Standard, Expressive }
public enum Material3PointerSizing { Standard, Precision, Automatic }

/// <summary>A rounded or cut shape with uniform or independently sized logical corners.</summary>
[UiDslOptions]
public sealed record Material3ThemeShape(float Radius = 0, Material3SurfaceCorners? Corners = null, bool CutCorners = false)
{
    internal void Validate()
    {
        if (!float.IsFinite(Radius) || Radius < 0 || Corners is not null && Radius != 0)
            throw new ArgumentOutOfRangeException(nameof(Radius), "Specify a uniform radius or independent corners.");
        Corners?.Validate();
    }

    internal UiCornerRadii Resolve(UiVector2 size, bool rightToLeft, bool topOnly = false)
    {
        var unfitted = ResolveUnfitted(size, rightToLeft);
        if (topOnly)
            unfitted = new(unfitted.TopLeft, unfitted.TopRight, 0, 0);
        return Material3SurfaceCorners.Fit(unfitted, size);
    }

    internal UiCornerRadii ResolveUnfitted(UiVector2 size, bool rightToLeft)
        => Corners?.ResolveUnfitted(size, rightToLeft) ?? new UiCornerRadii(Radius, Radius, Radius, Radius);
}

/// <summary>Configurable Material 3 corner roles. Omitted roles inherit the enclosing theme or the library defaults.</summary>
[UiDslOptions]
public sealed record Material3ThemeShapes(Material3ThemeShape? ExtraSmall = null, Material3ThemeShape? Small = null,
    Material3ThemeShape? Medium = null, Material3ThemeShape? Large = null, Material3ThemeShape? ExtraLarge = null,
    Material3ThemeShape? LargeIncreased = null, Material3ThemeShape? ExtraLargeIncreased = null,
    Material3ThemeShape? ExtraExtraLarge = null)
{
    internal Material3ThemeShapes WithDefaults(Material3ThemeShapes defaults) => new(
        ExtraSmall ?? defaults.ExtraSmall, Small ?? defaults.Small, Medium ?? defaults.Medium,
        Large ?? defaults.Large, ExtraLarge ?? defaults.ExtraLarge, LargeIncreased ?? defaults.LargeIncreased,
        ExtraLargeIncreased ?? defaults.ExtraLargeIncreased, ExtraExtraLarge ?? defaults.ExtraExtraLarge);

    internal void Validate()
    {
        ExtraSmall?.Validate();
        Small?.Validate();
        Medium?.Validate();
        Large?.Validate();
        ExtraLarge?.Validate();
        LargeIncreased?.Validate();
        ExtraLargeIncreased?.Validate();
        ExtraExtraLarge?.Validate();
    }
}

/// <summary>Overrides the specified text properties for a role and inherits the others.</summary>
[UiDslOptions]
public sealed record Material3ThemeTextRole(Material3TextStyle Role, UiTextDefaults Style);

/// <summary>Scoped Material colors, typography, shapes and motion.</summary>
[UiDslOptions]
public sealed record Material3ThemeOptions(Material3ColorScheme? Colors = null, bool? Dark = null,
    Material3ThemeShapes? Shapes = null, Material3ThemeTextRole[]? Typography = null,
    Material3MotionPreset? MotionPreset = null)
{
    public UiDesignTokens? DesignTokens { get; init; }
    [UiDslOptions] public UiTypographyFonts? Fonts { get; init; }
    [UiDslOptions] public Material3ExpressiveMotion? Motion { get; init; }
    [UiDslOptions] public Material3MotionScheme? SpringScheme { get; init; }
    /// <summary>Selects the emphasized type scale. Null inherits unless this is the first Expressive scope.</summary>
    [UiDslOptions] public Material3TypographyPreset? TypographyPreset { get; init; }
    /// <summary>Uses Material's precision-pointer dimensions. Null inherits the setting from the surrounding Material theme.</summary>
    [UiDslOptions] public bool? PrecisionPointerSizing { get; init; }
    /// <summary>Chooses standard, precision, or device-driven sizing. Takes precedence over PrecisionPointerSizing.</summary>
    [UiDslOptions] public Material3PointerSizing? PointerSizing { get; init; }
}

public static partial class Material
{
    /// <summary>Applies a Material theme to the content and inherits any omitted theme settings.</summary>
    public static UiWidget MaterialTheme(UiWidget content, Material3ThemeOptions? options = null)
        => Material3Theme.CreateScope(content, options ?? new());
}

public static partial class Material3Theme
{
    private static readonly Material3ThemeShapes ShapeDefaults = new(new(4), new(8), new(12), new(16), new(28), new(20), new(32), new(48));

    /// <summary>Gets all eight corner roles with the scope's overrides applied to the Material defaults.</summary>
    public static Material3ThemeShapes ShapeScheme(in UiTheme theme)
        => (theme.DesignPalette as Palette)?.ShapeScheme ?? ShapeDefaults;

    internal static Material3ThemeShapes? Shapes(in UiTheme theme) => (theme.DesignPalette as Palette)?.Shapes;
    internal static bool UsesPrecisionPointerSizing(UiControlContext context) => (context.Theme.DesignPalette as Palette)?.PointerSizing switch
    {
        Material3PointerSizing.Precision => true,
        Material3PointerSizing.Automatic => (context.Immediate.InputDevices & (UiInputDevices.Mouse | UiInputDevices.Keyboard))
            == (UiInputDevices.Mouse | UiInputDevices.Keyboard),
        _ => false
    };

    internal static Material3ThemeShape? ButtonShape(in UiTheme theme, Material3ButtonSize size, bool pressed)
    {
        var shapes = Shapes(theme);
        return size switch
        {
            Material3ButtonSize.ExtraSmall or Material3ButtonSize.Small => pressed ? shapes?.Small : shapes?.Medium,
            Material3ButtonSize.Medium => pressed ? shapes?.Medium : shapes?.Large,
            _ => pressed ? shapes?.Large : shapes?.ExtraLarge
        };
    }

    internal static UiTextDefaults? TextRole(in UiTheme theme, Material3TextStyle role)
    {
        var palette = theme.DesignPalette as Palette;
        var local = palette?.Typography?.Get(role);
        if (role < Material3TextStyle.DisplayLargeEmphasized || palette?.TypographyPreset == Material3TypographyPreset.Emphasized)
            return local;

        // Android's default Typography aliases each emphasized role to its corresponding standard role.
        var standardRole = Material3TextStyle.DisplayLarge + (role - Material3TextStyle.DisplayLargeEmphasized);
        var standard = Material.ToTextDefaults(standardRole);
        return local?.Merge(standard) ?? standard;
    }

    internal static UiWidget CreateScope(UiWidget content, Material3ThemeOptions options, bool startsExpressive = false,
        UiTextDefaults? defaultTextStyle = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        options.Shapes?.Validate();
        if (options.MotionPreset is { } preset && !Enum.IsDefined(preset))
            throw new ArgumentOutOfRangeException(nameof(options.MotionPreset));
        if (options.TypographyPreset is { } typographyPreset && !Enum.IsDefined(typographyPreset))
            throw new ArgumentOutOfRangeException(nameof(options.TypographyPreset));
        if (options.PointerSizing is { } pointer && !Enum.IsDefined(pointer))
            throw new ArgumentOutOfRangeException(nameof(options.PointerSizing));
        if (options.Motion is { } motion)
        {
            motion.Spatial.Validate();
            motion.Effects.Validate();
        }
        options.SpringScheme?.Validate();

        var typography = options.Typography is { } roles ? new ThemeTypography(roles) : null;
        var text = defaultTextStyle is { } style ? new UiTextDefaultsProvider(content, style) : content;
        return new ThemeScope(Material.ProvideTextStyle(text, Material3TextStyle.BodyLarge), options, typography, startsExpressive)
        {
            Fonts = options.Fonts
        };
    }

    private sealed class ThemeScope(UiWidget content, Material3ThemeOptions options, ThemeTypography? typography, bool startsExpressive)
        : UiThemeProvider(content, paintBackground: false)
    {
        private Palette? _parent;
        private UiDesignTokens _tokens;
        private UiFluentProviderTheme? _resolved;
        private bool _dark;

        protected override UiFluentProviderTheme? ResolveTheme(UiTheme inherited, UiDesignTokens inheritedTokens)
        {
            var parent = inherited.DesignPalette as Palette;
            var newExpressive = startsExpressive && parent?.Expressive != true;
            var dark = options.Dark ?? (inherited.FluentColorScheme == UiFluentColorScheme.Dark);
            if (_resolved is not null && ReferenceEquals(parent, _parent) && inheritedTokens == _tokens && dark == _dark)
                return _resolved;
            if (parent is not null && !newExpressive &&
                options is { Colors: null, Dark: null, Shapes: null, Typography: null, MotionPreset: null, Motion: null,
                    DesignTokens: null, SpringScheme: null, TypographyPreset: null, PrecisionPointerSizing: null, PointerSizing: null })
                return null;

            var expressive = startsExpressive || parent?.Expressive == true;
            var colors = options.Colors ?? (parent is not null && !newExpressive && !options.Dark.HasValue
                ? parent.Colors : dark ? DarkColors : expressive ? ExpressiveLightColors : LightColors);
            var motionPreset = options.MotionPreset ?? (newExpressive ? Material3MotionPreset.Expressive
                : parent?.MotionPreset ?? Material3MotionPreset.Standard);
            var motion = options.Motion ?? (!newExpressive && !options.MotionPreset.HasValue ? parent?.Motion : null);
            var inheritedSpringScheme = !newExpressive && !options.MotionPreset.HasValue && parent is not null
                ? parent.SpringScheme : motionPreset == Material3MotionPreset.Expressive
                    ? Material3MotionScheme.Expressive : Material3MotionScheme.Standard;
            var springScheme = options.SpringScheme?.Resolve(inheritedSpringScheme) ?? inheritedSpringScheme;
            var inheritedShapes = newExpressive ? null : parent?.Shapes;
            var shapes = options.Shapes is { } localShapes && inheritedShapes is not null
                ? localShapes.WithDefaults(inheritedShapes) : options.Shapes ?? inheritedShapes;
            var inheritedTypography = newExpressive ? null : parent?.Typography;
            var resolvedTypography = typography?.WithDefaults(inheritedTypography) ?? inheritedTypography;
            var typePreset = options.TypographyPreset ?? (newExpressive ? Material3TypographyPreset.Standard
                : parent?.TypographyPreset ?? Material3TypographyPreset.Standard);
            var pointerSizing = options.PointerSizing ?? (options.PrecisionPointerSizing switch
            {
                true => Material3PointerSizing.Precision,
                false => Material3PointerSizing.Standard,
                _ => parent?.PointerSizing ?? Material3PointerSizing.Standard
            });
            var design = Create(colors, dark);
            var theme = design.Theme with
            {
                DesignPalette = new Palette(colors, expressive, motionPreset, motion, shapes, resolvedTypography, springScheme,
                    pointerSizing, typePreset),
                LayoutStyleKey = shapes is null && resolvedTypography is null && pointerSizing == Material3PointerSizing.Standard
                    && typePreset == Material3TypographyPreset.Standard ? null
                    : new LayoutOverrides(shapes, resolvedTypography, pointerSizing, typePreset)
            };
            _resolved = new(theme, options.DesignTokens ?? (parent is not null && !newExpressive ? inheritedTokens : design.Tokens))
            {
                ControlSkins = design.ControlSkins
            };
            _parent = parent;
            _tokens = inheritedTokens;
            _dark = dark;
            return _resolved;
        }
    }

    private sealed record LayoutOverrides(Material3ThemeShapes? Shapes, ThemeTypography? Typography,
        Material3PointerSizing PointerSizing, Material3TypographyPreset TypographyPreset);

    private sealed class ThemeTypography
    {
        private readonly UiTextDefaults?[] _roles;

        internal ThemeTypography(Material3ThemeTextRole[] roles)
        {
            _roles = new UiTextDefaults?[Enum.GetValues<Material3TextStyle>().Length];
            foreach (var role in roles)
            {
                ArgumentNullException.ThrowIfNull(role);
                var index = (int)role.Role;
                if ((uint)index >= (uint)_roles.Length || _roles[index].HasValue)
                    throw new ArgumentException("Typography must contain one entry at most for each Material role.", nameof(roles));
                _roles[index] = role.Style.Validate();
            }
        }

        private ThemeTypography(UiTextDefaults?[] roles) => _roles = roles;

        internal ThemeTypography WithDefaults(ThemeTypography? inherited)
        {
            if (inherited is null)
                return this;

            var resolved = new UiTextDefaults?[_roles.Length];
            for (var index = 0; index < resolved.Length; index++)
            {
                var local = _roles[index];
                resolved[index] = inherited._roles[index] is { } outer ? local?.Merge(outer) ?? outer : local;
            }
            return new ThemeTypography(resolved);
        }

        internal UiTextDefaults? Get(Material3TextStyle role) => _roles[(int)role];
    }
}
