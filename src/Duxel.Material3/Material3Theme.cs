using Duxel.Core;

[assembly: UiWidgetThemeExport(typeof(Duxel.Material3.Material3Theme), nameof(Duxel.Material3.Material3Theme.Widgets), 20)]

namespace Duxel.Material3;

public static partial class Material3Theme
{
    public static UiWidgetThemeInfo Widgets { get; } = new("Material 3", OperatingSystem.IsAndroid(),
        static (scheme, _) => scheme == UiSystemColorScheme.Dark ? Dark : Light);

    public static UiCompiledDesign Light => Create(LightColors);
    public static UiCompiledDesign Dark => Create(DarkColors, dark: true);

    public static UiCompiledDesign Create(Material3ColorScheme colors, bool dark = false)
    {
        var theme = (dark ? UiTheme.ImGuiDark : UiTheme.ImGuiLight) with
        {
            DesignPalette = new Palette(colors),
            WidgetSet = Material.WidgetSet.Instance,
            DefaultTextMotion = UiTextMotion.Static
        };
        theme.FluentColorScheme = dark ? UiFluentColorScheme.Dark : UiFluentColorScheme.Light;
        theme.WindowBg = colors.Surface;
        theme.PopupBg = colors.SurfaceContainer;
        theme.Text = colors.OnSurface;
        theme.TitleBg = colors.Surface;
        theme.TitleBgActive = colors.SurfaceContainer;
        theme.Border = colors.Outline;
        theme.FrameBg = colors.SurfaceContainer;
        theme.FrameBgHovered = Blend(colors.SurfaceContainer, colors.OnSurface, 0.08f);
        theme.FrameBgActive = colors.PrimaryContainer;
        theme.Button = colors.Primary;
        theme.ButtonHovered = Blend(colors.Primary, colors.OnPrimary, 0.08f);
        theme.ButtonActive = Blend(colors.Primary, colors.OnPrimary, 0.12f);
        theme.ButtonText = colors.OnPrimary;
        theme.ButtonBorder = colors.Outline;
        theme.ButtonBorderHovered = colors.OnSurface;
        theme.ButtonBorderActive = colors.Primary;
        theme.Header = colors.PrimaryContainer;
        theme.HeaderHovered = Blend(colors.PrimaryContainer, colors.OnPrimaryContainer, 0.08f);
        theme.HeaderActive = Blend(colors.PrimaryContainer, colors.OnPrimaryContainer, 0.12f);
        theme.InputBg = colors.Surface;
        theme.InputBgHovered = colors.SurfaceContainer;
        theme.InputBgActive = colors.Surface;
        theme.InputBorder = colors.Outline;
        theme.InputBorderHovered = colors.OnSurface;
        theme.InputBorderActive = colors.Primary;
        theme.CheckMark = colors.Primary;
        theme.CheckboxBg = colors.SurfaceContainer;
        theme.CheckboxBgHovered = theme.FrameBgHovered;
        theme.CheckboxBgActive = colors.PrimaryContainer;
        theme.CheckboxBorder = colors.Outline;
        theme.CheckboxBorderHovered = colors.OnSurface;
        theme.CheckboxBorderActive = colors.Primary;
        theme.CheckboxText = colors.OnSurface;
        theme.SliderGrab = colors.Primary;
        theme.SliderGrabActive = colors.Primary;
        theme.PlotHistogram = colors.Primary;
        theme.Separator = colors.Outline;
        theme.InputSelectionBg = theme.TextSelectedBg = SelectionBackground(colors.Primary);

        return new UiCompiledDesign(theme, UiStyle.Default, new UiDesignTokens(
            WindowCornerRadius: 16, ControlCornerRadius: 20, ControlBorderWidth: 1,
            ControlPressedOffsetY: 0, InputCornerRadius: 4, ToggleCornerRadius: 2,
            ProgressCornerRadius: 4, FocusRingThickness: 2))
        {
            ControlSkins = UiControlSkins.Material3Expressive,
        };
    }

    public static UiThemeProvider Scope(UiWidget child, UiCompiledDesign design)
        => new(child, new UiFluentProviderTheme(design.Theme, design.Tokens) { ControlSkins = design.ControlSkins });

    /// <summary>Gets the Material colors in the given theme, with light and dark defaults outside a Material scope.</summary>
    public static ref readonly Material3ColorScheme Colors(in UiTheme theme)
    {
        if (theme.DesignPalette is Palette palette)
            return ref palette.Colors;
        return ref (theme.FluentColorScheme == UiFluentColorScheme.Dark
            ? ref ReferenceColors.Dark : ref ReferenceColors.Light);
    }

    private sealed class Palette(Material3ColorScheme colors, bool expressive = false,
        Material3MotionPreset motionPreset = Material3MotionPreset.Standard, Material3ExpressiveMotion? motion = null,
        Material3ThemeShapes? shapes = null, ThemeTypography? typography = null, Material3MotionScheme? springScheme = null,
        Material3PointerSizing pointerSizing = Material3PointerSizing.Standard,
        Material3TypographyPreset typographyPreset = Material3TypographyPreset.Standard)
    {
        internal readonly Material3ColorScheme Colors = colors;
        internal readonly bool Expressive = expressive;
        internal readonly Material3MotionPreset MotionPreset = motionPreset;
        internal readonly Material3ExpressiveMotion? Motion = motion;
        internal readonly Material3ThemeShapes? Shapes = shapes;
        internal readonly ThemeTypography? Typography = typography;
        internal readonly Material3TypographyPreset TypographyPreset = typographyPreset;
        internal readonly Material3PointerSizing PointerSizing = pointerSizing;
        internal readonly Material3MotionScheme SpringScheme = springScheme ?? (motionPreset == Material3MotionPreset.Expressive
            ? Material3MotionScheme.Expressive : Material3MotionScheme.Standard);
        private MaterialModalSheetMotion? _modalSheetMotion;
        private MaterialNavigationDrawerMotion? _drawerMotion;
        private MaterialTooltipMotion? _tooltipMotion;
        private Material3ThemeShapes? _resolvedShapes;

        internal MaterialModalSheetMotion ModalSheetMotion => _modalSheetMotion ??= new(SpringScheme, Motion);
        internal MaterialNavigationDrawerMotion DrawerMotion => _drawerMotion ??= new(SpringScheme, Motion);
        internal MaterialTooltipMotion TooltipMotion => _tooltipMotion ??= new(SpringScheme);
        internal Material3ThemeShapes ShapeScheme => _resolvedShapes ??= Shapes?.WithDefaults(ShapeDefaults) ?? ShapeDefaults;
    }

    private static class ReferenceColors
    {
        internal static readonly Material3ColorScheme Dark = DarkColors;
        internal static readonly Material3ColorScheme Light = LightColors;
    }

    internal static UiColor WithOpacity(UiColor color, float opacity)
        => new((color.Rgba & 0x00FFFFFF) | ((uint)MathF.Round(opacity * (color.Rgba >> 24)) << 24));

    internal static UiColor SelectionBackground(UiColor primary) => new((primary.Rgba & 0x00FFFFFF) | 0x66000000);

    private static UiColor Rgb(uint hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);

    internal static UiColor Blend(UiColor surface, UiColor overlay, float opacity)
    {
        static byte Channel(uint color, int shift) => (byte)(color >> shift);
        byte Mix(int shift) => (byte)MathF.Round(Channel(surface.Rgba, shift) * (1 - opacity)
            + Channel(overlay.Rgba, shift) * opacity);
        return new(Mix(0), Mix(8), Mix(16));
    }
}
