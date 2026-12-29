using Duxel.Core;

namespace Duxel.LiquidGlass;

public static partial class Glass
{
    public static UiWidget Text(Func<string> text) =>
        new UiText<Func<string>, UiGetterTextSource, MacLabel<UiRegularTypeface, Body>>(text);

    public static UiWidget Text(string text, bool emphasized = false) =>
        emphasized ? new UiText<MacLabel<UiSemiboldTypeface, Heading>>(text)
            : new UiText<MacLabel<UiRegularTypeface, Body>>(text);

    internal static UiWidget RoleText(string text, UiTextRole role) => role switch
    {
        UiTextRole.Body => Text(text),
        UiTextRole.Title => Text(text, emphasized: true),
        UiTextRole.Subtitle => new UiText<UiFluentTypographyPresentation<UiSemiboldTypeface, Body>>(text),
        UiTextRole.Description => new UiInlineText([new(text)], true, null, UiWidgetIdentity.Instance,
            UiStyledTextFlags.None, inheritTextDefaults: true,
            paragraphStyle: new UiTextDefaults(Body.FontSize, Body.LineHeight)),
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };

    // Static and bound values share the same system label. User styles,
    // paragraphs and custom colours keep the regular text renderer.
    private readonly struct MacLabel<TTypeface, TMetrics> : IUiTextPresentation
        where TTypeface : IUiTypographyTypeface where TMetrics : IUiTypographyMetrics
    {
        public static bool CanRetainMeasurement => TTypeface.CanRetainMeasurement && TMetrics.CanRetainMeasurement;
        public static bool CanArrange => true;
        public static bool UsesInheritedFontFeatures => true;
        public static bool UsesInheritedTextLocales => true;
        public static bool UsesInheritedTextGeometry => true;
        public static bool UsesInheritedParagraphStyle => true;
        public static bool WrapInheritedParagraph => false;
        public static UiTextDefaults ResolveParagraphStyle(UiControlContext c) =>
            UiFluentTypographyPresentation<TTypeface, TMetrics>.ResolveParagraphStyle(c);
        public static UiVector2 Measure(UiControlContext c, string text)
        {
            var size = UiFluentTypographyPresentation<TTypeface, TMetrics>.Measure(c,text);
            return size with { X = MathF.Ceiling(size.X) };
        }
        public static void Render(UiControlContext c, string text, UiColor? color)
        {
            if (color.HasValue || c.TextDefaults != default ||
                !c.IsEnabled || c.RightToLeft || c.Theme.ForcedColors is not null || text.Length is 0 or > 256 ||
                text.AsSpan().IndexOfAny('\r','\n','\t') >= 0 || c.Immediate.TextScale != 1)
            {
                UiFluentTypographyPresentation<TTypeface, TMetrics>.Render(c, text, color);
                return;
            }
            using var typography = c.BeginTypography<TTypeface, TMetrics>();
            var block = c.MeasureTextBlock(text);
            var layout = c.PlaceText(block.Size with { X = MathF.Ceiling(block.Size.X) });
            if (!layout.Visible) return;
            using var clip = c.Clip(layout.ClipRect);
            var part = typeof(TMetrics) == typeof(Heading) ? UiSystemControl.Heading : UiSystemControl.Label;
            var bounds = new UiRect(layout.Position.X, layout.Position.Y, block.Size.X, block.Size.Y);
            PaintDesktopLabel(c, MacPalette.For(c), part, bounds, text, block);
        }
    }

    private static void PaintDesktopLabel(UiControlContext c, MacPalette palette, UiSystemControl part,
        UiRect bounds, string text, in UiControlTextBlock block)
    {
        // NSTextField alignment rectangles exclude two points of cell padding.
        bounds = bounds with { Width = MathF.Ceiling(bounds.Width) };
        var field = bounds with { X = bounds.X - 2, Width = bounds.Width + 4 };
        using var label = SystemView(c, palette, part, bounds, text);
        if (SystemCaption(c, palette, part, field, text)) return;
        if (part == UiSystemControl.Heading)
        {
            // Align the frame before placing the 15 pt baseline in a 19 pt heading.
            float scale = c.Immediate.ContentScale;
            float y = MathF.Round(bounds.Y * scale, MidpointRounding.AwayFromZero) / scale;
            bounds = bounds with { Y = y - 1 };
        }
        c.TypographyTextBlock(block, bounds, palette.CaptionInk(c.IsEnabled));
    }

    /// <summary>Frame for an embedded document or settings window. Use the host for OS window management.</summary>
    public static UiWidget Window(UiWidget child) =>
        new UiContainerBox<UiBoxContainerLayout, WindowSurface>(child,new(Padding:new(1)));

    public static UiWidget Group(UiWidget child, float padding = 12) =>
        new UiContainerBox<UiBoxContainerLayout, GroupSurface>(child,new(Padding: new(padding)));

    public static UiWidget Divider(float? width = null)
    {
        if (width is { } w && !(w > 0 && float.IsFinite(w))) throw new ArgumentOutOfRangeException(nameof(width));
        return new DividerControl(width);
    }

    private sealed class DividerControl(float? width) : UiControlWidget
    {
        internal override bool AllowsContentOverflow => true;
        protected override bool CanRetainMeasurement => true;
        protected override UiVector2 MeasureContent(UiControlContext c) =>
            new(width ?? (float.IsFinite(c.LayoutConstraints.MaxWidth) ? c.LayoutConstraints.MaxWidth : c.LayoutConstraints.MinWidth), 1);

        protected override void RenderControl(UiImmediateContext ui)
        {
            var c = new UiControlContext(ui);
            var size = c.ConstrainToLayout(MeasureContent(c));
            var origin = ui.AllocateLayoutBox(size);
            if (size.X <= 0 || size.Y <= 0) return;
            var p = MacPalette.For(c);
            var separator = p.Contrast ? p.Ink : p.Dark ? new UiColor(255,255,255,30) : new UiColor(0,0,0,26);
            float y = MathF.Floor((origin.Y - .5f) * ui.ContentScale) / ui.ContentScale;
            c.Frame(new(origin.X,y,size.X,1), separator, default, 0, 0);
        }
    }

    public static UiWidget Toolbar(UiWidget child) =>
        new UiContainerBox<UiBoxContainerLayout, BarSurface>(child,new(Padding: new(8,6)));

    public static UiWidget Sidebar(UiWidget child, float width = 206, float? height = null) =>
        new UiContainerBox<UiBoxContainerLayout, SidebarSurface>(child,new(Padding: new(10,12), Width: width, Height: height));

    public static UiWidget Sheet(string title, UiBinding<bool> open, UiWidget content, UiWidget[]? actions = null, float width = 400) =>
        new UiDialog<UiReleaseButtonBehavior, SheetSurface>(title,content,actions,
            new(Width: width, LightDismiss: false, ShowCloseButton: actions is not { Length: > 0 })) { Open = open };

    private readonly struct Heading : IUiTypographyMetrics
    {
        public static bool CanRetainMeasurement => true;
        public static float FontSize => 16;
        public static float LineHeight => 19;
    }

    private readonly struct Body : IUiTypographyMetrics
    {
        public static bool CanRetainMeasurement => true;
        public static float FontSize => 13;
        public static float LineHeight => 16;
    }

    // Matching the AppKit content controls does not require refraction. Reserve
    // the shader for the navigation layer, floating bars and picked-up thumbs.
    private static readonly GlassAppearance NavigationGlass = new(
        Tint: .67f, Blur: 9, Refraction: .33f, Saturation: 1.26f, Light: .42f, Shadow: .68f,
        Border: new(255,255,255,112), DarkBorder: new(255,255,255,38), BorderWidth: .75f,
        Optics: new(ClearBlur: .28f, ClearBlurEdge: 1.2f, Rim: .48f, Bevel: .58f, Reflection: .36f, Caustic: .36f))
        { ShadowSoftness = .72f, ShadowOffset = .38f };
    private static readonly GlassAppearance SliderLens = new(
        Tint: .03f, Blur: .2f, Refraction: .25f, Magnify: .05f, Light: .17f, Shadow: 1.45f,
        Border: new(0,0,0,42), DarkBorder: new(0,0,0,140), BorderWidth: .85f);
    private static readonly GlassAppearance ThumbGlass = new(
        Tint: .28f, Blur: .45f, Refraction: .9f, Magnify: .1f, Light: .28f, Shadow: 1, Saturation: 1,
        Border: new(255,255,255,158), DarkBorder: new(0,0,0,126), BorderWidth: 4.7f);

    internal static void PaintGlass(UiControlContext c, UiRect bounds, float corner, bool sidebar)
    {
        var p = MacPalette.For(c);
        if (p.Opaque || p.Contrast)
        {
            c.Frame(bounds,p.Group,p.Separator,corner,1);
            return;
        }
        // The macOS 27 appearance setting moves continuously from clear to tinted.
        float strength = p.TintStrength;
        float tint = (sidebar ? .22f : .13f) + strength * (sidebar ? .73f : .82f);
        var baseColor = sidebar ? GlassLens.Mix(p.Group,p.Accent,p.Dark ? .058f : .035f) : p.Window;
        var material = NavigationGlass with { Blur = 3 + 11 * strength, Refraction = .48f - .35f * strength };
        // A stationary navigation pane is lit by the window. Pointer glints
        // belong to the interactive glass above it.
        if (sidebar) material = material with { Optics = material.Optics! with { CursorLight = false } };
        GlassLens.Draw(c,bounds,material,color:baseColor,tint:tint,radius:corner,restHeight:sidebar ? 50 : 32);
    }

    private readonly struct WindowSurface : IUiContainerPresentation
    {
        public static void Paint(UiControlContext c, UiRect b)
        {
            var p = MacPalette.For(c);
            c.Frame(b,p.Window,p.Separator,17,1);
        }
    }

    private readonly struct GroupSurface : IUiContainerPresentation
    {
        public static void Paint(UiControlContext c, UiRect b)
        {
            var p = MacPalette.For(c);
            if (p.Contrast) c.Frame(b,p.Group,p.Separator,12,1);
            else DesktopBezel.Container(c,b,p.Group);
        }
    }

    private readonly struct BarSurface : IUiContainerPresentation
    {
        public static void Paint(UiControlContext c, UiRect b) => PaintGlass(c,b,Math.Min(20,b.Height/2),false);
    }

    private readonly struct SidebarSurface : IUiContainerPresentation
    {
        public static void Paint(UiControlContext c, UiRect b)
        {
            // The sidebar meets the full height of the window and has a straight inner edge.
            using var clip = c.Clip(b);
            PaintGlass(c,b with { Width=b.Width+16 },16,true);
            c.Frame(new(b.X+b.Width-1,b.Y,1,b.Height),MacPalette.For(c).Separator,default,0,0);
        }
    }

    private readonly struct SheetSurface : IUiDialogPresentation
    {
        public static UiDialogMetrics Metrics => new(20,14,20,1,36);
        public static UiControlTypographyScope BeginBodyText(UiControlContext c) => c.BeginTypography<UiRegularTypeface,Body>();
        public static UiVector2 MeasureTitle(UiControlContext c, string title) =>
            c.MeasureTypography<UiSemiboldTypeface,Heading>(title,wrap:true);
        public static void PaintTitle(UiControlContext c, string title, UiColor? color) =>
            c.TypographyWrapped<UiSemiboldTypeface,Heading>(title,color);
        public static UiBoxShadowOptions Shadow(UiControlContext c) =>
            new(new(new(0,10),24,new(0,0,0,60)),new(new(0,2),5,new(0,0,0,28)));
        public static UiColor Background(UiControlContext c) => MacPalette.For(c).Window;
        public static UiColor Foreground(UiControlContext c) => MacPalette.For(c).Ink;
        public static UiColor Backdrop(UiControlContext c) => new(0,0,0,72);
        public static void PaintClose(UiControlContext c, UiRect b, UiButtonInteraction hit)
        {
            var p = MacPalette.For(c);
            var x = b.X+b.Width/2;
            var y = b.Y+b.Height/2;
            c.Circle(new(x,y),10,hit.Hovered ? p.Pressed : p.Surface);
            c.Line(new(x-3,y-3),new(x+3,y+3),p.Ink,1.5f);
            c.Line(new(x-3,y+3),new(x+3,y-3),p.Ink,1.5f);
            if (hit.FocusVisible) MacFocus(c,b,12,p);
        }
    }
}
