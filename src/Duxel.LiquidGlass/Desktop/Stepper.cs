using Duxel.Core;

namespace Duxel.LiquidGlass;

public static partial class Glass
{
    public static UiWidget Stepper(string label, UiBinding<int> value, int minimum = 0, int maximum = 100,
        int step = 1, float width = 120, string incrementLabel = "Increment value", string decrementLabel = "Decrement value")
    {
        ArgumentNullException.ThrowIfNull(value);
        var number = value.Map<double?>(current => current,
            (current, next) => next is { } v ? checked((int)Math.Round(v)) : current);
        return new UiSpinButton<MacStepper>(label, number, new(Minimum: minimum, Maximum: maximum, Step: step,
            PageStep: step * 10d, Precision: 0, Width: width, IncrementLabel: incrementLabel, DecrementLabel: decrementLabel));
    }

    public static UiWidget Stepper(string label, UiBinding<double?> value, double minimum = 0, double maximum = 100,
        double step = 1, float width = 120, string incrementLabel = "Increment value", string decrementLabel = "Decrement value")
        => new UiSpinButton<MacStepper>(label, value, new(Minimum: minimum, Maximum: maximum, Step: step, PageStep: step * 10,
            Width: width, IncrementLabel: incrementLabel, DecrementLabel: decrementLabel));

    private readonly struct MacStepper : IUiSpinButtonPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiRect EditorClip(UiRect bounds) => MacInset(bounds,-3);
        public static UiControlTypographyScope BeginText(UiControlContext c, UiSpinButtonOptions o) =>
            c.BeginTypography<UiRegularTypeface, Body>();

        public static UiVector2 Measure(UiControlContext c, UiSpinButtonOptions o)
        {
            using var type = BeginText(c, o);
            return new(o.Width, MathF.Max(24, type.LineHeight + 8));
        }

        public static UiSpinButtonLayout Arrange(UiControlContext c, UiRect b, UiSpinButtonOptions o)
        {
            bool rtl = c.RightToLeft || o.RightToLeft;
            float w = MathF.Min(20, b.Width), h = MathF.Min(24, b.Height);
            var up = new UiRect(rtl ? b.X : b.X + b.Width - w, b.Y + (b.Height - h) / 2, w, h / 2);
            var down = up with { Y = up.Y + up.Height };
            var field = new UiRect(rtl ? b.X + w + 5 : b.X, b.Y, MathF.Max(0, b.Width - w - 5), b.Height);
            float line = c.TypographyLineHeight;
            var text = new UiRect(field.X + 6, field.Y + (field.Height - line) / 2, Math.Max(0, field.Width - 12), line);
            var layout = new UiInputLayout(new(b.Width, b.Height), field, text, default, line)
            {
                Editing = field,
                Options = new(o.ReadOnly ? UiInputTextFlags.ReadOnly : UiInputTextFlags.None, Invalid: o.Invalid)
            };
            return new(layout, up, down);
        }

        public static void Paint(UiControlContext c, UiSpinButtonLayout layout, UiInputEditResult edit,
            UiSpinButtonOptions o, UiButtonInteraction up, UiButtonInteraction down, bool canIncrement, bool canDecrement)
        {
            var p = MacPalette.For(c);
            if (layout.Input.Field.Width > 0)
            {
                using var bezel = EditorBezel(c,p,UiSystemControl.TextField,layout.Input.Field,
                    o.Invalid || edit.Active || edit.FocusWithin);
                PaintTextField(c, layout.Input.Field, p, false, o.Invalid, edit.Active || edit.FocusWithin);
                using var clip = c.Clip(layout.Input.Field);
                c.PaintEditableText(layout.Input, edit,
                    p.EditorPaint(p.EditorInk(c.IsEnabled)));
            }
            var pair = layout.Increment with { Height = layout.Increment.Height + layout.Decrement.Height };
            using var control = !up.Held && !down.Held && canIncrement && canDecrement && pair.Height == 24
                ? SystemView(c,p,UiSystemControl.Stepper,pair) : default;
            if (!up.Held && !down.Held && canIncrement && canDecrement && SystemPart(c, p, UiSystemControl.Stepper, pair)) return;
            var face = p.CommandFill(c.IsEnabled,false,false);
            c.Frame(pair, face, p.Contrast ? p.Ink : default, c.IsEnabled ? 6.08f : 6.24f, p.Contrast ? 1 : 0);
            if (pair.Width > 6)
            {
                var rule = new UiRect(pair.X+3,layout.Decrement.Y,pair.Width-6,1);
                int channel = (int)(face.Rgba & 255);
                byte shade = (byte)(p.Dark ? channel+32 : channel-32);
                c.Frame(rule,p.Contrast ? p.Ink : new(shade,shade,shade),default,0,0);
            }
            using var mask = c.RoundedClip(pair, 6);
            PaintArrow(c, p, layout.Increment, -1, up, canIncrement);
            PaintArrow(c, p, layout.Decrement, 1, down, canDecrement);
        }

        private static void PaintArrow(UiControlContext c, MacPalette p, UiRect b, float direction,
            UiButtonInteraction hit, bool enabled)
        {
            bool active = c.IsEnabled && enabled;
            var ink = p.Contrast ? p.EditorInk(active) : p.Dark
                ? new UiColor(255,255,255,p.Inactive ? (byte)140 : active ? (byte)229 : (byte)64)
                : new UiColor(0,0,0,p.Inactive ? (byte)128 : active ? (byte)216 : (byte)65);
            if (hit.Held && enabled) c.Frame(b, p.Pressed, default, 0, 0);
            using var clip = c.Clip(b);
            var mark = direction < 0 ? DesktopGlyphs.Shape.Increment : DesktopGlyphs.Shape.Decrement;
            var y = direction < 0 ? b.Y : b.Y+b.Height-16;
            DesktopGlyphs.Draw(c,mark,new(b.X+(b.Width-16)/2,y,16,16),ink);
        }
    }
}
