using Duxel.Core;

namespace Duxel.LiquidGlass;

/// <summary>Text roles for supporting content. Uses the host's typography and fallback fonts.</summary>
public static class GlassText
{
    public static UiWidget Caption(string text, UiColor? color = null) =>
        new UiText<UiFluentTypographyPresentation<UiRegularTypeface, UiFluentType200>>(text, color);

    public static UiWidget Caption(Func<string> text, UiColor? color = null) =>
        new UiText<Func<string>, UiGetterTextSource, UiFluentTypographyPresentation<UiRegularTypeface, UiFluentType200>>(text, color);

    public static UiWidget Body(string text, UiColor? color = null) =>
        new UiText<UiFluentTypographyPresentation<UiRegularTypeface, UiFluentType300>>(text, color);

    public static UiWidget Body(Func<string> text, UiColor? color = null) =>
        new UiText<Func<string>, UiGetterTextSource, UiFluentTypographyPresentation<UiRegularTypeface, UiFluentType300>>(text, color);

    public static UiWidget Strong(string text, UiColor? color = null) =>
        new UiText<UiFluentTypographyPresentation<UiSemiboldTypeface, UiFluentType300>>(text, color);

    public static UiWidget Strong(Func<string> text, UiColor? color = null) =>
        new UiText<Func<string>, UiGetterTextSource, UiFluentTypographyPresentation<UiSemiboldTypeface, UiFluentType300>>(text, color);

    public static UiWidget Subtitle(string text, UiColor? color = null) =>
        new UiText<UiFluentTypographyPresentation<UiSemiboldTypeface, UiFluentType500>>(text, color);

    public static UiWidget Subtitle(Func<string> text, UiColor? color = null) =>
        new UiText<Func<string>, UiGetterTextSource, UiFluentTypographyPresentation<UiSemiboldTypeface, UiFluentType500>>(text, color);

    public static UiWidget Title(string text, UiColor? color = null) =>
        new UiText<UiFluentTypographyPresentation<UiSemiboldTypeface, UiFluentType600>>(text, color);

    public static UiWidget Headline(string text, UiColor? color = null) =>
        new UiText<UiFluentTypographyPresentation<UiSemiboldTypeface, UiFluentType800>>(text, color);

    public static UiWidget Headline(Func<string> text, UiColor? color = null) =>
        new UiText<Func<string>, UiGetterTextSource, UiFluentTypographyPresentation<UiSemiboldTypeface, UiFluentType800>>(text, color);

    /// <summary>A text action for secondary commands. A leading icon can replace the underline.</summary>
    public static UiWidget TextButton(string label, Action onClick, UiMenuIcon icon = default, bool underline = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(onClick);
        return new PlainAction(label, onClick, icon, underline);
    }

    /// <summary>A flat, solid target that can be reflected in a neighboring glass control.</summary>
    public static UiWidget SolidButton(string label, Action onClick, UiVector2 size, UiColor background, UiColor foreground)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(onClick);
        if (!(float.IsFinite(size.X) && float.IsFinite(size.Y) && size.X > 0 && size.Y > 0))
            throw new ArgumentOutOfRangeException(nameof(size));
        return new PlainAction(label, onClick, default, false, size, background, foreground);
    }

    private sealed class PlainAction(string label, Action onClick, UiMenuIcon icon, bool underline,
        UiVector2 size = default, UiColor background = default, UiColor foreground = default) : GlassWidget(null)
    {
        private static readonly UiTransitionOptions Press = new(.15) { Curve = new(.4, 0, .2, 1) };
        private UiFloatTransition _press;
        private bool Solid => size.Y > 0;
        private float IconSpace => icon.IsEmpty ? 0 : 20;

        protected override UiVector2 Measure(UiControlContext c)
        {
            if (Solid)
                return size;
            using var typography = Font(c, 14);
            var text = c.MeasureText(label);
            return new(text.X + IconSpace, Math.Max(24, text.Y + 4));
        }

        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var hit = c.Immediate.PlacedAction(InputId, r, label);
            var contrast = c.Theme.ForcedColors;
            if (Solid)
            {
                var press = _press.Update(hit.Held && !motion.Reduced ? 1 : 0, motion.Now,
                    Press with
                    {
                        ReducedMotion = motion.Reduced
                    });
                if (press.Running)
                    motion.Again();
                float scale = 1 - .03f * press.Value;
                var body = GlassLens.Center(r, r.Width * scale, r.Height * scale);
                using var type = Font(c, 20 * scale, true);
                c.Frame(body, contrast?.Highlight ?? GlassLens.Opacity(background, c.IsEnabled ? 1 : .4f),
                    default, body.Height / 2, 0);
                Label(c, label, body, contrast?.HighlightText ?? foreground);
                if (hit.FocusVisible)
                    c.FocusOutline(GlassLens.Expand(body, 4), body.Height / 2 + 4, contrast?.Highlight ?? background);
            }
            else
            {
                using var type = Font(c, 14);
                var ink = contrast?.Highlight ?? GlassLens.Opacity(c.Theme.Text,
                    !c.IsEnabled ? .4f : hit.Hovered || hit.FocusVisible ? 1 : .65f);
                if (!icon.IsEmpty)
                    icon.Paint(c, new(r.X, r.Y + (r.Height - 14) / 2, 14, 14), ink, hit);
                Label(c, label, new(r.X + IconSpace, r.Y, r.Width - IconSpace, r.Height), ink);
                if (underline)
                {
                    float y = r.Y + r.Height - 2;
                    c.Line(new(r.X + IconSpace, y), new(r.X + r.Width, y), ink, 1);
                }
                Focus(c, r, hit.FocusVisible, 4);
            }
            if (c.IsEnabled && hit.Activated)
            {
                onClick();
                InvalidateState();
            }
        }
    }

    public static UiWidget Display(Func<string> text, UiColor? color = null) =>
        new UiText<Func<string>, UiGetterTextSource, UiFluentTypographyPresentation<UiSemiboldTypeface, UiFluentType1000>>(text, color);
}
