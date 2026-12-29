using Duxel.Core;

namespace Duxel.LiquidGlass;

public static partial class Glass
{
    public static UiWidget PopUpButton(string label, UiBinding<string?> selection, UiSelectOption[] items,
        float width = 176, string? placeholder = null, string expandLabel = "Choose an option") =>
        new DesktopSelect(label, selection, items,
            new(Width: width, Placeholder: placeholder, MaximumPopupHeight: 400, ExpandLabel: expandLabel), false);

    private sealed class DesktopSelect(string label, UiBinding<string?> selection, UiSelectOption[] items,
        UiDropdownOptions options, bool disabled)
        : UiDropdown<UiDefaultDropdownBehavior, PopUpPresentation>(label, selection, items, options)
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            if (disabled) ui.BeginDisabled();
            try { base.RenderControl(ui); }
            finally { if (disabled) ui.EndDisabled(); }
        }
    }

    public static UiWidget ComboBox(string label, UiBinding<string> text, UiBinding<string?> selection, UiSelectOption[] items,
        float width = 176, string? placeholder = null, bool freeform = false, string expandLabel = "Choose an option",
        string emptyText = "No matches") =>
        new UiCombobox<PopUpPresentation>(label, text, selection, items, new(
            Field: new(Width: width, Placeholder: placeholder, MaximumPopupHeight: 400, ExpandLabel: expandLabel),
            Freeform: freeform, EmptyText: emptyText));

    private readonly struct PopUpPresentation : IUiComboboxPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiRect EditorClip(UiRect bounds) => MacInset(bounds,-3);
        public static UiMenuOptions DefaultOptions => new() { UseWindowWorkArea=true };

        public static UiControlTypographyScope BeginText(UiControlContext c, UiDropdownOptions o) =>
            c.BeginTypography<UiRegularTypeface, Body>();

        public static UiInputLayout EditingLayout(UiControlContext c, UiRect b, UiDropdownOptions o)
        {
            float width = MathF.Max(0, b.Width - 34);
            float line = c.TypographyLineHeight;
            var editable = new UiRect(b.X + (o.RightToLeft ? 28 : 6), b.Y, width, b.Height);
            return new(new(b.Width, b.Height), b, editable with { Y = b.Y + (b.Height - line) / 2, Height = line }, default, line)
            {
                Editing = editable,
                Options = new(Placeholder: o.Placeholder, Invalid: o.Invalid)
            };
        }

        public static void PaintEditor(UiControlContext c, UiInputLayout layout, UiInputEditResult edit,
            UiDropdownOptions o, bool open)
        {
            var p = MacPalette.For(c);
            var b = layout.Field;
            bool focused = edit.Active || edit.FocusWithin;
            using var bezel = EditorBezel(c,p,UiSystemControl.ComboBox,b,
                o.RightToLeft || o.Invalid || focused || open);
            if (o.RightToLeft || o.Invalid || !SystemPart(c, p, UiSystemControl.ComboBox, b, pressed: open))
            {
                PaintTextField(c, b, p, false, o.Invalid, false);
                var arrow = ExpandBounds(b, o);
                var plate = new UiRect(arrow.X + (o.RightToLeft ? 4 : -4),b.Y+(b.Height-20)/2,24,19);
                var fill = p.Dark && !p.Contrast && !open
                    ? c.IsEnabled ? new UiColor(41,41,41) : new UiColor(31,31,31)
                    : p.CommandFill(c.IsEnabled,false,open);
                var ink = p.EditorInk(c.IsEnabled);
                using var clipArrow = c.Clip(b);
                c.Frame(plate,fill,default,4.5f,0);
                DesktopGlyphs.Draw(c,DesktopGlyphs.Shape.Expand,new(plate.X+4,plate.Y+2,16,16),ink);
            }
            if (focused) MacFocus(c, b, 6, p);
            using var clip = c.Clip(layout.EditingBounds);
            c.PaintEditableText(layout, edit, p.EditorPaint(p.EditorInk(c.IsEnabled)));
            UiFluentInputFrame.PaintPlaceholder(c, layout, edit, o.Placeholder, o.RightToLeft, p.Secondary);
        }

        public static UiVector2 Measure(UiControlContext c, UiDropdownOptions o)
        {
            using var type = c.BeginTypography<UiRegularTypeface,Body>();
            return new(o.Width,Math.Max(24,c.TypographyLineHeight+4));
        }

        public static UiRect ExpandBounds(UiRect b, UiDropdownOptions o) =>
            new(o.RightToLeft ? b.X : b.X+b.Width-24,b.Y,24,b.Height);

        public static void Paint(UiControlContext c, UiRect b, string text, bool placeholder, UiDropdownOptions o,
            UiButtonInteraction h, bool open, string countText)
        {
            var p = MacPalette.For(c);
            var ink = placeholder && c.IsEnabled ? p.Secondary : p.CaptionInk(c.IsEnabled);
            using var control = !o.RightToLeft && !placeholder && !open && !h.FocusVisible && b.Height == 24
                ? SystemView(c,p,UiSystemControl.PopUp,b,text,pressed:h.Held) : default;
            if (!o.RightToLeft && !placeholder && b.Height == 24 &&
                SystemCaption(c,p,UiSystemControl.PopUp,b,text,pressed:h.Held || open))
            {
                if (h.FocusVisible) MacFocus(c,b,6,p);
                return;
            }
            if (o.RightToLeft || !SystemPart(c,p,UiSystemControl.PopUp,b,pressed:h.Held || open))
            {
                var fill = p.CommandFill(c.IsEnabled,false,h.Held || open);
                if (p.Contrast) c.Frame(b,fill,p.Ink,6,1);
                else DesktopBezel.Command(c,b,fill,false,c.IsEnabled,popup:true);
                var arrow = ExpandBounds(b,o);
                var glyph = new UiRect(arrow.X+(o.RightToLeft ? 7 : 3),arrow.Y+(arrow.Height-16)/2,16,16);
                using var mask = c.Clip(b);
                DesktopGlyphs.Draw(c,DesktopGlyphs.Shape.Chevrons,glyph,ink);
            }
            using var type = c.BeginTypography<UiRegularTypeface,Body>();
            var rect = new UiRect(b.X+(o.RightToLeft ? 24 : 12),b.Y,Math.Max(0,b.Width-36),b.Height);
            if (rect.Width > 0)
            {
                using var clip = c.Clip(rect);
                var fitted = c.MeasureText(text).X <= rect.Width ? text : c.FitTextWithEllipsis(text, rect.Width).Text;
                var size = c.MeasureText(fitted);
                c.TypographyButtonText(fitted,new(o.RightToLeft ? rect.X+rect.Width-size.X : rect.X,rect.Y,size.X,rect.Height),size,ink);
            }
            if (h.FocusVisible) MacFocus(c,b,6,p);
        }

        public static UiVector2 MeasureTrigger(UiControlContext c, string label) => Measure(c,new());
        public static void PaintTrigger(UiControlContext c,string label,UiRect b,UiButtonInteraction hit) =>
            Paint(c,b,label,false,new(),hit,false,string.Empty);
        public static float MeasureItem(UiControlContext c,string label) => UiFluentMenuPresentation.MeasureItem(c,label);
        public static float MeasureItem(UiControlContext c,UiMenuItemContent item) => UiFluentMenuPresentation.MeasureItem(c,item);
        public static float MeasureItemHeight(UiControlContext c,UiMenuItemContent item,float width,UiMenuOptions options) =>
            UiMenuContentLayout.MeasureHeight(c,item,width,options,6,3,wrapLabel:false);

        public static void PaintSurface(UiControlContext c,UiRect b) => PaintGlass(c,b,13,false);
        public static void PaintItem(UiControlContext c,string label,UiRect b,UiButtonInteraction h,UiMenuOptions o) =>
            PaintItem(c,new UiMenuItemContent(label,null,false),b,h,o);

        public static void PaintItem(UiControlContext c,UiMenuItemContent item,UiRect b,UiButtonInteraction h,UiMenuOptions o)
        {
            var p = MacPalette.For(c);
            bool hot = c.IsEnabled && (h.Hovered || h.Held || h.FocusVisible);
            var ink = !c.IsEnabled ? p.Disabled : hot ? p.OnAccent : p.Ink;
            if (hot) c.Frame(b,p.Accent,default,7,0);
            UiMenuContentLayout.Paint(c,item with { Checked=null },b,h,o,ink,ink,hot ? ink : p.Secondary,ink,6,3);
            if (item.Checked == true)
            {
                var slot = UiMenuContentLayout.Arrange(c,item,b,o.RightToLeft,6,3).Checkmark;
                var at = GlassLens.Mid(slot);
                GlassWidget.JoinedStroke(c,new(at.X-4.5f,at.Y),new(at.X-1.5f,at.Y+3),new(at.X+4.5f,at.Y-3.5f),ink,1.75f,1);
            }
        }

        public static void PaintFocus(UiControlContext c,UiRect b,UiButtonInteraction h,UiMenuOptions o)
        {
            if (h.FocusVisible && c.Theme.ForcedColors.HasValue) c.FocusOutline(b,7);
        }
    }
}
