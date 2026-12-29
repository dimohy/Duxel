using Duxel.Core;

[assembly: UiWidgetThemeExport(typeof(Duxel.LiquidGlass.GlassTheme), nameof(Duxel.LiquidGlass.GlassTheme.Widgets), 30)]

namespace Duxel.LiquidGlass;

public enum GlassScheme { System, Light, Dark }

/// <summary>The host may provide native controls. Other hosts always paint through Duxel.</summary>
public enum GlassControlRenderer { Duxel, AppKit }

/// <summary>Host accessibility preferences always take precedence over optional decoration.</summary>
[UiDslOptions]
public sealed record GlassTheme(GlassScheme Scheme = GlassScheme.System, UiColor? Accent = null,
    bool ReduceTransparency = false, bool IncreaseContrast = false, float TintStrength = .6f)
{
    private GlassControlRenderer? _controlRenderer;

    /// <summary>
    /// Choose the painter for standard macOS controls without changing bindings.
    /// A nested provider inherits the choice unless explicitly set. The root defaults to Duxel.
    /// </summary>
    public GlassControlRenderer ControlRenderer
    {
        get => _controlRenderer ?? GlassControlRenderer.Duxel;
        init => _controlRenderer = value;
    }

    public static GlassTheme System { get; } = new();
    public static GlassTheme Light { get; } = new(GlassScheme.Light);
    public static GlassTheme Dark { get; } = new(GlassScheme.Dark);
    public static UiWidgetThemeInfo Widgets { get; } = new("Liquid Glass", OperatingSystem.IsMacOS(),
        static (scheme, appearance) => System.Compile(scheme, appearance));


    /// <summary>Creates a whole-app design. For live system changes use Glass.Provider.</summary>
    public UiCompiledDesign Compile(UiSystemColorScheme? system = null, UiSystemAppearance preferences = default) =>
        Build(Resolve(system == UiSystemColorScheme.Dark, preferences, null));

    internal MacPalette Resolve(bool systemDark, UiSystemAppearance preferences, UiForcedColorPalette? forced,
        bool parentUsesAppKit = false)
    {
        bool night = Scheme switch
        {
            GlassScheme.Light => false,
            GlassScheme.Dark => true,
            GlassScheme.System => systemDark,
            _ => throw new ArgumentOutOfRangeException(nameof(Scheme))
        };
        var accent = forced?.Highlight ?? Accent ?? preferences.AccentColor ??
            new UiColor(0,122,255);
        if (ControlRenderer is not (GlassControlRenderer.Duxel or GlassControlRenderer.AppKit))
            throw new ArgumentOutOfRangeException(nameof(ControlRenderer));
        return new(night, accent, forced.HasValue || ReduceTransparency || preferences.ReduceTransparency,
            forced.HasValue || IncreaseContrast || preferences.IncreaseContrast, forced, TintStrength)
            { UsesAppKit = _controlRenderer is { } renderer ? renderer == GlassControlRenderer.AppKit : parentUsesAppKit };
    }

    internal static UiCompiledDesign Build(MacPalette p)
    {
        if (!float.IsFinite(p.TintStrength) || p.TintStrength is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(TintStrength), "Use a tint strength from zero through one.");
        var design = p.Dark ? UiCompiledDesign.Windows11Dark : UiCompiledDesign.Windows11;
        var theme = design.Theme with
        {
            WidgetSet = GlassWidgetSet.Instance,
            DesignPalette = p, ReduceTransparency = p.Opaque, Text = p.Ink, TextDisabled = p.Disabled, WindowBg = p.Window,
            TitleBg = p.Window, TitleBgActive = p.Window, Separator = p.Separator,
            Border = p.Separator, PopupBg = p.Group, FrameBg = p.Group, FrameBgHovered = p.Hover,
            FrameBgActive = p.Pressed, Button = p.Surface, ButtonHovered = p.Hover, ButtonActive = p.Pressed,
            ButtonBorder = p.Separator, ButtonText = p.Ink, Header = p.Selection, HeaderHovered = p.Hover,
            HeaderActive = p.Pressed, SliderGrab = p.Accent, SliderGrabActive = p.Accent, CheckMark = p.Accent,
            InputBg = p.Surface, InputBgActive = p.Surface, InputBorder = p.Separator, InputBorderActive = p.Accent,
            TextSelectedBg = p.Selection, InputSelectionBg = p.Selection,
            // Overlay scrollbars fade the thumb, not a window-height gutter.
            ScrollbarBg = p.Contrast ? p.Separator : default,
            ScrollbarGrab = p.Secondary, ScrollbarGrabHovered = p.Ink, ScrollbarGrabActive = p.Secondary
        };
        return design with
        {
            Theme = p.Forced?.Apply(theme) ?? theme,
            ControlSkins = new()
            {
                Button = new() { MinimumWidth=24, MinimumHeight=24, PaddingX=12, PaddingY=4, CornerRadius=6, BorderWidth=0 },
                TextField = new() { MinimumHeight=24, CornerRadius=6, BorderWidth=1, FocusedBorderWidth=3 },
                Toggle = new() { SwitchWidth=54, SwitchHeight=24, OnThumbSize=20, OffThumbSize=20,
                    PressedThumbSize=22, CheckboxSize=16, CornerRadius=5, BorderWidth=0 },
                Slider = new() { TrackHeight=6, TrackCornerRadius=3, HandleWidth=20, HandleHeight=16,
                    HandleCornerRadius=8, PressedHandleWidth=22, MinimumHeight=16 },
                Segmented = new() { MinimumHeight=24, CornerRadius=6, ItemCornerRadius=5, Spacing=0 },
                Scrollbar = new() { ThumbCornerRadius=5, AlwaysShowThumb=p.Contrast,
                    Motion = new UiScrollbarMotionOptions { IdleOpacity=0 } }
            },
            Tokens = design.Tokens with
            {
                WindowCornerRadius = 20, ControlCornerRadius = 6, ToggleCornerRadius = 5,
                InputCornerRadius = 12, ControlBorderWidth = p.Contrast ? 1 : 0, FocusRingThickness = 3, ControlPressedOffsetY = 0
            }
        };
    }
}

internal readonly record struct MacPalette(bool Dark, UiColor Accent, bool Opaque, bool Contrast, UiForcedColorPalette? Forced, float TintStrength)
{
    internal bool UsesAppKit { get; init; }
    internal static MacPalette For(UiControlContext context)
    {
        var theme = context.Theme;
        var p = theme.DesignPalette is MacPalette palette && palette.Forced == theme.ForcedColors
            ? palette : From(context, GlassTheme.System);
        return p with { Inactive = !context.Immediate.IsHostWindowActive && !p.Contrast };
    }

    internal static MacPalette From(UiControlContext context, GlassTheme theme)
    {
        var host = context.Immediate;
        bool dark = host.SystemColorScheme is { } scheme
            ? scheme == UiSystemColorScheme.Dark : context.FluentColorScheme == UiFluentColorScheme.Dark;
        return theme.Resolve(dark, host.SystemAppearance with { ReduceTransparency = host.PrefersReducedTransparency },
            context.Theme.ForcedColors, context.Theme.DesignPalette is MacPalette { UsesAppKit: true });
    }

    // Standard AppKit controls live on opaque content. Only floating surfaces
    // and moving lenses use a material. Keep all metrics in logical points.
    internal UiColor Window => Forced?.Canvas ?? (Dark ? new(30,30,30) : new UiColor(255,255,255));
    internal bool Inactive { get; init; }
    internal UiColor Group => Forced?.Canvas ?? (Dark ? new(37,37,37) : new UiColor(247,247,247));
    internal UiColor Surface => Forced?.ButtonFace ?? (Dark ? new(47,47,47) : new UiColor(236,236,236));
    internal UiColor FieldOutline => Dark ? new(41,41,41) : new(235,235,235);
    // A standard control composites its ink over its own material. The
    // desktop window, rounded bezel and disabled well do not share one gray.
    private static UiColor Gray(byte level) => new(level,level,level);
    internal bool SystemBlue => Accent == new UiColor(0,122,255) && !Contrast;
    // NSColor.keyboardFocusIndicatorColor differs from the standard blue accent.
    internal UiColor EditorFocus => SystemBlue
        ? Dark ? new(28,172,255,127) : new(0,104,245,127)
        : Contrast ? Accent : Tint(Accent,127);
    internal UiColor CaptionInk(bool enabled) => Contrast ? enabled ? Ink : Disabled
        : Dark ? new UiColor(255,255,255,enabled ? (byte)216 : (byte)63)
               : new UiColor(0,0,0,enabled ? (byte)216 : (byte)66);
    internal UiColor CommandFill(bool enabled, bool primary, bool pressed)
    {
        if (Contrast) return primary ? Accent : pressed ? Pressed : Surface;
        if (!enabled)
            return !primary ? Gray(Dark ? (byte)38 : (byte)245) : SystemBlue
                ? Dark ? new(9,93,185) : new(79,163,255) : Tint(Accent,176);
        if (!primary) return !pressed ? Surface : Gray(Dark ? (byte)67 : (byte)213);
        return pressed ? Press(Accent) : Accent;
    }
    internal UiColor CommandInk(bool enabled, bool primary) =>
        !primary || Contrast ? primary && enabled ? OnAccent : CaptionInk(enabled)
            : enabled ? OnAccent : Tint(OnAccent,32);

    internal UiColor MarkFill(bool enabled, bool selected, bool pressed)
    {
        if (Contrast) return selected ? Accent : Track;
        if (!enabled) return selected ? Gray(Dark ? (byte)46 : (byte)236) : Gray(Dark ? (byte)41 : (byte)242);
        if (!selected) return pressed ? Gray(Dark ? (byte)72 : (byte)207) : Track;
        var fill = Inactive ? Gray(Dark ? (byte)62 : (byte)219) : WellAccent;
        return pressed ? Press(fill) : fill;
    }
    internal UiColor MarkInk(bool enabled) => !Contrast && (!enabled || Inactive) ? CaptionInk(enabled) : OnAccent;
    private UiColor Press(UiColor fill) => GlassLens.Mix(fill, Dark ? new(255,255,255) : new(0,0,0), .098f);

    // Inactive and disabled wells transmit part of the material behind
    // them. The same switch can sit on window, group or sidebar backgrounds.
    internal UiColor SwitchTrack(bool enabled, float fraction)
    {
        var selected = SwitchFill(enabled);
        if (!enabled || Contrast || Inactive) fraction = Math.Clamp(fraction, 0, 1);
        if (Contrast || Opaque)
            return GlassLens.SpringTint(MarkFill(enabled, false, false), selected, fraction);

        // Blend coverage as well as color. The same empty well can sit on
        // different materials, including while the spring is settling.
        byte alpha = enabled ? (byte)25 : (byte)13;
        var empty = Dark ? new UiColor(255, 255, 255, alpha) : new UiColor(0, 0, 0, alpha);
        if (fraction == 0) return empty;
        if (fraction == 1) return selected;
        float selectedAlpha = selected.Rgba >> 24;
        float coverage = Math.Clamp(float.Lerp(alpha, selectedAlpha, fraction), 0, 255);
        if (coverage < .5f) return default;
        var tint = GlassLens.SpringTint(empty, selected, selectedAlpha * fraction / coverage);
        return Tint(tint, (byte)MathF.Round(coverage));
    }

    private UiColor SwitchFill(bool enabled)
    {
        if (Contrast) return MarkFill(enabled,true,false);
        if (Inactive) return enabled ? Dark ? new(157,157,157,64) : new(111,111,111,64)
            : Dark ? new(249,249,249,19) : new(0,0,0,19);
        if (enabled) return WellAccent;
        return SystemBlue ? Dark ? new(12,129,255,179) : new(0,117,244,180) : Tint(Accent,178);
    }
    internal UiColor SegmentFill(bool enabled) => Inactive
        ? Dark ? enabled ? new(73,73,73) : new(60,60,60) : enabled ? new(207,207,207) : new(221,221,221)
        : enabled || Contrast ? WellAccent : SystemBlue ? Dark ? new(21,104,193) : new(70,152,242) : Tint(Accent,178);
    internal UiColor SliderFill(bool enabled) => Inactive
        ? Dark ? enabled ? new(81,81,81) : new(67,67,67) : enabled ? new(197,197,197) : new(214,214,214)
        : enabled || Contrast ? WellAccent : Gray(Dark ? (byte)62 : (byte)233);
    internal UiColor Hover => Forced?.ButtonFace ?? (Dark ? new(64,64,64) : new UiColor(230,230,230));
    internal UiColor Pressed => Forced?.ButtonFace ?? (Dark ? new(77,77,77) : new UiColor(211,211,211));
    internal UiColor Ink => Forced?.CanvasText ?? (Dark ? new(222,222,222) : new UiColor(35,35,35));
    internal UiColor Secondary => Forced?.GrayText ?? (Contrast ? Ink : Dark ? new(165,165,165) : new UiColor(110,110,110));
    internal UiColor EditorInk(bool enabled) => Contrast ? enabled ? Ink : Disabled
        : Dark ? new UiColor(255,255,255,enabled ? (byte)218 : (byte)64)
               : new UiColor(0,0,0,enabled ? (byte)217 : (byte)64);
    internal UiColor Disabled => Forced?.GrayText ?? (Contrast ? Ink : Dark ? new(114,114,114) : new UiColor(162,162,162));
    internal UiColor Separator => Forced?.CanvasText ?? (Contrast ? Ink : Dark ? new(255,255,255,27) : new UiColor(0,0,0,25));
    internal UiInputTextPaint EditorPaint(UiColor ink) =>
        new(ink, Selection, Accent) { Typography = true, RoundedCaretWidth = 2 };
    internal UiColor Selection => Forced?.Highlight ?? Tint(Accent, Dark ? (byte)86 : (byte)52);
    // The active well is composited against the content background.
    internal UiColor WellAccent => SystemBlue && !Inactive
        ? Dark ? new(6,125,255) : new(0,119,249) : Accent;
    internal UiColor Track => Forced?.GrayText ?? (Dark ? new(52,52,52) : new UiColor(230,230,230));
    internal UiColor OnAccent => Forced?.HighlightText ?? (Brightness(Accent) >= 160 ? new(17,17,23) : new UiColor(255,255,255));
    internal UiColor Thumb => Forced?.ButtonText ?? new UiColor(255,255,255);
    internal static UiColor Tint(UiColor c, byte opacity) => new((c.Rgba & 0xffffff) | (uint)opacity << 24);
    private static uint Brightness(UiColor c) => (54*(c.Rgba&255) + 183*((c.Rgba>>8)&255) + 19*((c.Rgba>>16)&255)) / 256;
}

public static partial class Glass
{
    public static UiWidget Provider(UiWidget child, GlassTheme? theme = null, bool paintBackground = true) =>
        new GlassThemeProvider(child, theme ?? GlassTheme.System, null, paintBackground);

    public static UiWidget DynamicProvider(UiWidget child, UiBinding<GlassTheme> theme, bool paintBackground = true) =>
        new GlassThemeProvider(child, GlassTheme.System, theme ?? throw new ArgumentNullException(nameof(theme)), paintBackground);

    private sealed class GlassThemeProvider(UiWidget child, GlassTheme initial, UiBinding<GlassTheme>? source, bool background)
        : UiThemeProvider(child, paintBackground: background)
    {
        private UiFluentProviderTheme? _current;

        protected override UiFluentProviderTheme ResolveTheme(UiControlContext context)
        {
            var palette = MacPalette.From(context, source?.Value ?? initial);
            if (_current?.Palette.DesignPalette is MacPalette previous && previous == palette) return _current;
            var design = GlassTheme.Build(palette);
            return _current = new(design.Theme, design.Tokens) { ControlSkins = design.ControlSkins };
        }
    }
}

/// <summary>Apply the same design to immediate-mode and widget content in a host-owned view.</summary>
public sealed class GlassThemeScope : IDisposable
{
    private readonly UiPaintGroup _sidebar = new();
    private readonly Action<UiControlContext> _paintSidebar;
    private MacPalette? _sidebarPalette;
    private UiRect _sidebarBounds;
    private ulong _sidebarVersion;

    public GlassThemeScope() => _paintSidebar = PaintSidebarSurface;
    public void Dispose() => _sidebar.Dispose();

    private UiFluentProviderTheme? _current;

    public static bool IsActive(UiControlContext context) => context.Theme.DesignPalette is MacPalette;

    public UiControlThemeScope Begin(UiImmediateContext ui, GlassTheme? theme = null)
    {
        ArgumentNullException.ThrowIfNull(ui);
        var palette = MacPalette.From(new UiControlContext(ui),theme ?? GlassTheme.System);
        if (_current?.Palette.DesignPalette is not MacPalette previous || previous != palette)
        {
            var design = GlassTheme.Build(palette);
            _current = new(design.Theme,design.Tokens) { ControlSkins=design.ControlSkins };
        }
        return ui.BeginFluentProvider(_current);
    }

    /// <summary>Paint a sidebar flush with the host's leading and vertical edges.</summary>
    public void PaintSidebar(UiImmediateContext ui, UiRect rect)
    {
        if (!ui.IsPresentationPass || rect.Width <= 0 || rect.Height <= 0) return;
        var c = new UiControlContext(ui);
        // The leading pane has its own opaque base. Its optical layer sits
        // behind the navigation items and does not sample the page next to it.
        // Cache only that layer, never the interactive contents or their state.
        var palette = MacPalette.For(c);
        if (_sidebarPalette != palette)
        {
            _sidebarPalette = palette;
            _sidebarVersion++;
        }
        _sidebarBounds = rect;
        // Keep the window colour on the trailing side of the material. The
        // largest navigation blur needs 4*14px + the rim and shadow. Crop
        // the sample padding from the composite, keeping the 1px outer rim.
        var source = rect with { Width = rect.Width + 80 };
        var output = rect with { Width = rect.Width + 1 };
        var uv = new UiImageUvTransform(default, new(output.Width / source.Width, 0), new(0, 1));
        c.PaintGroup(_sidebar, source, _sidebarVersion, _paintSidebar, uv, default, destination: output);
    }

    private void PaintSidebarSurface(UiControlContext c)
    {
        var rect = _sidebarBounds;
        c.Frame(c.ClipRect, c.Theme.WindowBg, default, 0, 0);
        var p = MacPalette.For(c);
        var color = GlassLens.Mix(p.Group, p.Accent, p.Contrast ? 0 : p.Dark ? .046f : .024f);
        c.Frame(rect, color, default, 0, 0);
        if (!p.Opaque && !p.Contrast) Glass.PaintGlass(c, rect, 0, true);
        c.Frame(new(rect.X + rect.Width - 1, rect.Y, 1, rect.Height), p.Separator, default, 0, 0);
    }
}
