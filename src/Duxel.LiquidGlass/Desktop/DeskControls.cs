using Duxel.Core;

namespace Duxel.LiquidGlass;

public enum GlassButtonStyle { Standard, Primary, Destructive, Plain, Glass }

public static partial class Glass
{
    public static UiWidget Slider(string label, UiBinding<float> value, float minimum = 0, float maximum = 100,
        float? step = null, float width = 200) =>
        CreateSlider(label, value, minimum, maximum, step, width);

    internal static UiSliderControl CreateSlider(string label, UiBinding<float> value, float minimum, float maximum,
        float? step, float width) =>
        new DesktopSlider(label, value, minimum, maximum, step) { Size = new(width, 16) };

    public static UiWidget SearchBox(string label, UiBinding<string> text, float width = 220, string? placeholder = null,
        string clearLabel = "Clear search", [UiDslIgnore] Action<string>? submitted = null,
        Action? escapePressed = null) =>
        new UiSearchBox<MacSearch>(label, text, options:
            new(width, UiSearchBoxSize.Small, Placeholder: placeholder ?? label, ClearLabel: clearLabel))
            { Submitted=submitted, EscapePressed=escapePressed };

    public static UiWidget SegmentedControl(string label, UiBinding<string?> selection, UiSegmentOption[] items, float width = 288) =>
        new DesktopSegments(label, selection, items, width);

    // NSControl.ControlSize fitting heights, in points, measured by ControlMetrics.swift.
    internal static float ControlHeight(GlassSize size) => size switch
    {
        GlassSize.Small => 20,
        GlassSize.Medium => 24,
        GlassSize.Large => 28,
        GlassSize.ExtraLarge => 36,
        _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    internal static void PaintTextField(UiControlContext c, UiRect bounds, MacPalette p,
        bool plain, bool invalid, bool focused)
    {
        const float radius = 6;
        if (!plain && !SystemPart(c, p, UiSystemControl.TextField, bounds))
        {
            var fill = p.Forced?.Canvas ?? (p.Dark ? new UiColor(23, 23, 23) : p.Window);
            var border = p.Contrast ? p.Ink : p.FieldOutline;
            if (bounds.Height == 24 && bounds.Width >= 28 && !p.Contrast)
                DesktopBezel.TextField(c, bounds, fill, border);
            else
                c.Frame(MacInset(bounds, -1), fill, border, radius + 1, 1);
        }
        if (invalid) c.Frame(bounds, default, p.Forced?.CanvasText ?? new(255, 69, 58), radius, 1.5f);
        if (focused) DesktopBezel.EditorFocus(c, bounds, p, search: false);
    }

    internal static UiRect MacInset(UiRect b, float d) =>
        new(b.X+d, b.Y+d, MathF.Max(0,b.Width-2*d), MathF.Max(0,b.Height-2*d));

    // This scope has no title parameter. Labels, marked text and password
    // contents are never passed to an AppKit field. Active editing needs
    // the full Metal viewport, including focus and validation decorations.
    internal static UiSystemControlScope EditorBezel(UiControlContext c, MacPalette p,
        UiSystemControl part, UiRect bounds, bool decorated)
    {
        if (!p.UsesAppKit || decorated || bounds.Height != 24 ||
            bounds.Width < (part == UiSystemControl.ComboBox ? 40 : 16)) return default;
        return SystemView(c,p,part,bounds);
    }

    // Keep the same actions and layout when an AppKit view supplies the pixels.
    // Editors keep Duxel's caret, marked text and selection above the field.
    private static UiSystemControlScope SystemView(UiControlContext c, MacPalette p, UiSystemControl part,
        UiRect bounds, string title = "", bool selected = false, bool pressed = false, float value = 0,
        int pressedSegment = -1)
    {
        if (!p.UsesAppKit && part is UiSystemControl.Button or UiSystemControl.DefaultButton)
            return DesktopLayers.Command(c,bounds,p,part == UiSystemControl.DefaultButton,pressed);
        if (!p.UsesAppKit || p.Contrast || p.Opaque || c.RightToLeft || c.Immediate.TextScale != 1 ||
            c.Immediate.SystemAppearance is not { ControlImages: not null } system ||
            system.AccentColor != p.Accent || title.Length > 256 || title.AsSpan().IndexOfAny('\n','\r','\0') >= 0)
            return default;
        return c.Immediate.BeginSystemControl(part, bounds, p.Dark, selected, pressed, c.IsEnabled, title, value,
            pressedSegment);
    }

    // Use live platform imagery only for an unmodified system treatment.
    // Custom accents and forced contrast still use the portable painters.
    private static bool SystemPart(UiControlContext c, MacPalette p, UiSystemControl part, UiRect b,
        bool selected = false, bool pressed = false)
    {
        var ui = c.Immediate;
        var system = ui.SystemAppearance;
        return p.UsesAppKit && !p.Contrast && !c.RightToLeft && system.AccentColor == p.Accent &&
            system.ControlImages?.TryPaint(ui,part,b,p.Dark,selected,pressed,c.IsEnabled) == true;
    }

    private static bool SystemCaption(UiControlContext c, MacPalette p, UiSystemControl part, UiRect bounds,
        string caption, bool selected = false, bool pressed = false, float value = 0)
    {
        var ui = c.Immediate;
        var system = ui.SystemAppearance;
        return p.UsesAppKit && ui.TextScale == 1 && !p.Contrast && !c.RightToLeft && system.AccentColor == p.Accent &&
            system.ControlImages?.TryPaintCaption(ui, part, bounds, p.Dark, selected, pressed, c.IsEnabled, caption, value) == true;
    }

    private static void MacFocus(UiControlContext c, UiRect bounds, float radius, MacPalette p)
    {
        c.Frame(MacInset(bounds,-3), default, p.Contrast ? p.Accent : MacPalette.Tint(p.Accent,140), radius+3, 3);
    }

    private static UiColor PaintCommand(UiControlContext c, UiRect b, UiButtonInteraction hit, GlassButtonStyle style, bool disabled)
    {
        var p = MacPalette.For(c);
        bool primary = style == GlassButtonStyle.Primary && !p.Inactive;
        bool plain = style == GlassButtonStyle.Plain;
        var fill = plain ? hit.Held ? p.Pressed : hit.Hovered ? p.Hover : default
            : p.CommandFill(!disabled,primary,hit.Held);
        var ink = !disabled && style == GlassButtonStyle.Destructive && p.Forced is null
            ? p.Dark ? new UiColor(255,105,96) : new UiColor(208,34,24) : p.CommandInk(!disabled,primary);
        const float radius = 6;
        var part = primary ? UiSystemControl.DefaultButton : UiSystemControl.Button;
        if (plain || disabled != !c.IsEnabled || !SystemPart(c,p,part,b,pressed:hit.Held))
        {
            if (!p.Contrast && !plain) DesktopBezel.Command(c,b,fill,primary,!disabled);
            else c.Frame(b,fill,p.Contrast ? p.Separator : default,radius,p.Contrast ? 1 : 0);
        }
        if (hit.FocusVisible) MacFocus(c,b,radius,p);
        return ink;
    }
}
