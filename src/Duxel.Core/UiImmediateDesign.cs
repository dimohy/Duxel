namespace Duxel.Core;

/// <summary>Immediate-mode controls with high contrast accents and compact, rounded geometry.</summary>
public readonly struct UiImmediateDesign : IUiDesign
{
    public static UiCompiledDesign Dark { get; } = Build(true);
    public static UiCompiledDesign Light { get; } = Build(false);
    public static UiCompiledDesign Create() => Dark;

    private static UiCompiledDesign Build(bool dark)
    {
        static UiColor Rgb(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        UiColor Pair(uint night, uint day) => Rgb(dark ? night : day);
        var ink = Pair(0xF2FAF9, 0x132F38);
        var accent = Pair(0x81E8C5, 0x006A59);
        var surface = Pair(0x142630, 0xF5FAF8);
        var panel = Pair(0x1D343E, 0xFFFFFF);
        var raised = Pair(0x2B4953, 0xE1F0EB);
        var hover = Pair(0x365C64, 0xCEEAE0);
        var selected = Pair(0x24554F, 0xB8E8D6);
        var border = Pair(0x44616B, 0xA0BEB6);
        var outline = Pair(0x819FA8, 0x648780);
        var palette = new UiTheme
        {
            FluentColorScheme = dark ? UiFluentColorScheme.Dark : UiFluentColorScheme.Light,
            Text = ink, TextDisabled = Pair(0xADC3CA, 0x536F72),
            WindowBg = surface, PopupBg = panel, TitleBg = panel, TitleBgActive = selected, MenuBarBg = surface,
            FrameBg = raised, FrameBgHovered = hover, FrameBgActive = selected, Border = border,
            Button = accent, ButtonHovered = Pair(0xA2F7D8, 0x005546), ButtonActive = Pair(0x54CBA8, 0x003F36),
            Header = raised, HeaderHovered = hover, HeaderActive = selected,
            Tab = panel, TabHovered = hover, TabActive = selected,
            CheckMark = accent, SliderGrab = Pair(0xFFD07D, 0xA44707), SliderGrabActive = accent,
            PlotLines = accent, PlotHistogram = Pair(0xFFD07D, 0xA44707), Separator = border,
            TableHeaderBg = raised, TableRowBg0 = surface, TableRowBg1 = panel, TableBorder = border,
            TextSelectedBg = Pair(0x286463, 0xACE4D8),
            ScrollbarBg = surface, ScrollbarGrab = border, ScrollbarGrabHovered = outline, ScrollbarGrabActive = accent
        };
        palette.InitWidgetDefaults();
        palette.ButtonText = dark ? Rgb(0x09332D) : Rgb(0xFFFFFF);
        palette.ButtonBorder = palette.Button;
        palette.ButtonBorderHovered = palette.ButtonHovered;
        palette.ButtonBorderActive = palette.ButtonActive;
        palette.CheckboxBorder = palette.RadioButtonBorder = palette.InputBorder = outline;
        palette.CheckboxBorderHovered = palette.RadioButtonBorderHovered = palette.InputBorderHovered = accent;
        palette.CheckboxBorderActive = palette.RadioButtonBorderActive = accent;
        palette.InputBg = panel;
        palette.SliderBg = border;
        palette.SliderBgHovered = outline;
        palette.ProgressBarFill = Pair(0x286457, 0xA4E6CD);
        palette.ProgressBarBg = raised;

        return new(palette, UiStyle.Default with { ButtonPadding = new(12, 7), ItemSpacing = new(12, 8) },
            new UiDesignTokens(12, 8, 1, 1, 7, 5, 6, 2))
        {
            ControlSkins = new()
            {
                Button = new() { PaddingX = 14, PaddingY = 7, MinimumHeight = 34, CornerRadius = 8, PressedCornerRadius = 6 },
                TextField = new() { CornerRadius = 7, FocusedBorderWidth = 2, MinimumHeight = 34 },
                Toggle = new() { Appearance = UiToggleAppearance.Switch, SwitchWidth = 40, SwitchHeight = 22,
                    OffThumbSize = 14, OnThumbSize = 14, PressedThumbSize = 16, CornerRadius = 5 },
                Slider = new() { ValueWidth = 64, TrackHeight = 7, TrackCornerRadius = 4, HandleWidth = 16, PressedHandleWidth = 19,
                    HandleHeight = 20, HandleCornerRadius = 7, MinimumHeight = 34 },
                Scrollbar = new() { Width = 10 }
            }
        };
    }
}

public sealed partial class UiImmediateContext
{
    /// <summary>Style one block of immediate controls. Inherit the host's light/dark choice unless explicitly overridden.</summary>
    public UiControlThemeScope UseImmediateStyle(bool? dark = null)
    {
        var scope = new UiControlThemeScope(this);
        var design = (dark ?? (_theme.FluentColorScheme == UiFluentColorScheme.Dark))
            ? UiImmediateDesign.Dark : UiImmediateDesign.Light;
        ApplyControlTheme(design.Theme, design.Tokens, design.ControlSkins);
        return scope;
    }
}
