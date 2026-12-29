using System.Globalization;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

/// <summary>Shared measurement, text and focus affordances for the optional widget set.</summary>
internal abstract class GlassWidget : UiControlWidget
{
    internal readonly GlassAppearance Style;
    protected GlassWidget(GlassAppearance? appearance) => Style = appearance?.Validate() ?? GlassAppearance.Default;
    internal override bool AllowsContentOverflow => true;
    protected string InputId => PrimaryInputId("##glass");
    protected virtual float FontSize => 14;
    protected virtual float ResolveFontSize(UiControlContext c) => FontSize;

    internal static UiControlTypographyScope Font(UiControlContext context, float size, bool bold = false) =>
        bold ? context.BeginTypography<UiSemiboldTypeface>(size, MathF.Ceiling(size * 1.4f), 0) :
            context.BeginTypography<UiMediumTypeface>(size, MathF.Ceiling(size * 1.4f), 0);

    protected virtual UiControlTypographyScope BeginContentText(UiControlContext context) =>
        Font(context, ResolveFontSize(context), true);

    protected sealed override UiVector2 MeasureContent(UiControlContext context)
    {
        using var typography = BeginContentText(context);
        return Measure(context);
    }

    protected sealed override void RenderControl(UiImmediateContext ui)
    {
        var c = new UiControlContext(ui);
        using var typography = BeginContentText(c);
        var size = c.ConstrainToLayout(Measure(c));
        var at = ui.AllocateLayoutBox(size);
        if (size.X <= 0 || size.Y <= 0)
            return;
        var r = new UiRect(at.X, at.Y, size.X, size.Y);
        Paint(c, r, new GlassMotion(c, Style, r));
    }

    protected abstract UiVector2 Measure(UiControlContext c);
    protected abstract void Paint(UiControlContext c, UiRect bounds, in GlassMotion motion);

    internal static void Focus(UiControlContext c, UiRect r, bool visible, float? radius = null)
    {
        if (visible)
            c.FocusOutline(Expand(r, 3), (radius ?? r.Height / 2) + 3, c.Theme.ForcedColors?.Highlight ?? new UiColor(50, 145, 255));
    }

    internal static void Label(UiControlContext c, string text, UiRect r, UiColor ink, GlassAlignment align = GlassAlignment.Center, float blur = 0)
    {
        if (text.Length == 0 || r.Width <= 0 || r.Height <= 0)
            return;
        var size = c.MeasureText(text);
        float offset = align switch
        {
            GlassAlignment.Start => 0,
            GlassAlignment.Center => .5f,
            _ => 1
        };
        var pos = new UiVector2(MathF.Round(r.X + (r.Width - size.X) * offset), MathF.Round(r.Y + (r.Height - size.Y) * .5f));
        using var clip = size.X <= r.Width ? default : c.Clip(r);
        if (blur > 0)
            c.Immediate.PaintSoftLabel(text, pos, ink, blur);
        else
            c.Text(text, pos, ink);
    }

    // Same 24-unit path as the slide thumb. Keep its corner connected during
    // both the chevron morph and the action button's stroke reveal.
    internal static void Tick(UiControlContext c, UiRect r, UiColor ink, float fraction = 1, float morph = 1, float weight = 2.5f)
    {
        UiVector2 Point(float x, float y, float toX, float toY) =>
            new(r.X + r.Width * (x + (toX - x) * morph) / 24, r.Y + r.Height * (y + (toY - y) * morph) / 24);
        JoinedStroke(c, Point(9.5f, 5.5f, 4.5f, 12.75f), Point(16, 12, 10.5f, 18.75f),
            Point(9.5f, 18.5f, 19.5f, 5.25f), ink, r.Width * weight / 24, fraction);
    }

    internal static void JoinedStroke(UiControlContext c, UiVector2 start, UiVector2 corner, UiVector2 end,
        UiColor ink, float width, float fraction = 1)
    {
        if (!c.IsPresentationPass || fraction <= 0 || width <= 0)
            return;
        static float Length(UiVector2 a, UiVector2 b) =>
            MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        float first = Length(start, corner), last = Length(corner, end);
        float distance = Math.Min(1, fraction) * (first + last);
        float radius = width / 2;
        if (distance <= first)
        {
            end = Between(start, corner, distance / first);
            c.Line(start, end, ink, width);
        }
        else
        {
            end = Between(corner, end, (distance - first) / last);
            // A short bevel rounds off the outside of the miter. Both legs
            // share vertices instead of ending at two separate butt caps.
            float bend = Math.Min(radius * .5f, (distance - first) * .5f);
            c.Polyline([start, Between(corner, start, bend / first),
                Between(corner, end, bend / (distance - first)), end], ink, width);
        }
        c.Circle(start, radius, ink);
        c.Circle(end, radius, ink);
    }
    internal static UiVector2 Between(UiVector2 a, UiVector2 b, float t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    internal static void Chevron(UiControlContext c, UiRect r, UiColor color, float direction = 1, bool horizontal = false)
    {
        var p = Mid(r);
        float d = MathF.Min(r.Width, r.Height) * .24f, s = direction * d * .5f;
        if (horizontal)
            c.Polyline([new(p.X - s, p.Y - d), new(p.X + s, p.Y), new(p.X - s, p.Y + d)], color, 1.7f);
        else
            c.Polyline([new(p.X - d, p.Y - s), new(p.X, p.Y + s), new(p.X + d, p.Y - s)], color, 1.7f);
    }
}

/// <summary>Swap whole grapheme clusters, including combining marks and emoji.</summary>
internal struct GlassSwap
{
    private static readonly UiCubicBezier QuickEase = new(.23, 1, .32, 1);
    private string? _last;
    private string[]? _letters;
    private double _since;

    internal void Paint(UiControlContext c, in GlassMotion motion, string text, UiRect bounds, UiColor color,
        bool restart = false, bool quick = false, float blur = 0, bool useBaseline = false, float inkGain = 1)
    {
        if (_last != text || restart)
        {
            bool changed = restart || _last != null;
            _last = text;
            _since = motion.Now;
            _letters = null;
            if (changed && text.Length > 0 && !motion.Reduced)
            {
                var starts = StringInfo.ParseCombiningCharacters(text);
                _letters = new string[starts.Length];
                for (int i = 0; i < starts.Length; ++i)
                    _letters[i] = text[starts[i]..(i + 1 < starts.Length ? starts[i + 1] : text.Length)];
            }
        }
        quick |= motion.Quick;
        double duration = quick ? .25 : .4;
        double elapsed = motion.Now - _since;
        if (_letters is not { } letters || motion.Reduced || elapsed >= duration + .01 * (letters.Length - 1))
        {
            _letters = null;
            if (useBaseline)
                c.Immediate.PaintTypographyButtonText(text, bounds, c.MeasureText(text), color, inkGain: inkGain);
            else
                GlassWidget.Label(c, text, bounds, color, blur: blur);
            return;
        }

        motion.Again();
        var size = c.MeasureText(text);
        var center = Mid(bounds);
        float y = MathF.Round(center.Y - size.Y * .5f);
        float x = center.X - size.X * .5f;
        using var clip = c.Clip(Expand(bounds, 8));
        for (int i = 0; i < letters.Length && elapsed > .01 * i; ++i)
        {
            var glyph = letters[i];
            float progress = (float)Math.Min(1, (elapsed - .01 * i) / duration);
            float t = quick ? (float)QuickEase.Evaluate(progress) : GlassMotion.EaseOut(progress);
            var ink = Mix(default, color, t); // fade brightness and alpha together
            c.Immediate.PaintSoftLabel(glyph, new(MathF.Round(x), y), ink, 10 * (1 - t));
            x += c.MeasureText(glyph).X;
        }
    }
}
