using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

public enum GlassOver
{
    Neck, Center, Edge
}

[UiDslOptions]
public sealed record GlassPlacement(GlassSide Side = GlassSide.Bottom, GlassAlignment Align = GlassAlignment.Center,
    float? Offset = null, GlassOver Over = GlassOver.Neck, GlassSide From = GlassSide.Top)
{
    internal UiRect Arrange(UiRect anchor, UiVector2 size, UiRect window, float gap)
    {
        float pad = Math.Min(8, Math.Min(window.Width, window.Height) / 4);
        float w = Math.Min(size.X, window.Width - 2 * pad), h = Math.Min(size.Y, window.Height - 2 * pad);
        float x = Mid(anchor).X - w / 2, y = Mid(anchor).Y - h / 2;
        float offset = Offset ?? (Over == GlassOver.Neck ? gap : 0);
        float roomL = anchor.X - window.X - pad, roomT = anchor.Y - window.Y - pad;
        float roomR = window.Width - anchor.Width - roomL - 2 * pad, roomB = window.Height - anchor.Height - roomT - 2 * pad;
        if (Over == GlassOver.Center)
        {
            y += offset;
            if (Align == GlassAlignment.Start)
                x = anchor.X;
            if (Align == GlassAlignment.End)
                x = anchor.X + anchor.Width - w;
        }
        else
        {
            if (Side is GlassSide.Left or GlassSide.Right)
            {
                bool left = Side == GlassSide.Left;
                if ((left ? roomL : roomR) < w + offset && (left ? roomR > roomL : roomL > roomR))
                    left = !left;
                x = left ? anchor.X - w - offset : anchor.X + anchor.Width + offset;
                if (Align == GlassAlignment.Start)
                    y = anchor.Y;
                if (Align == GlassAlignment.End)
                    y = anchor.Y + anchor.Height - h;
            }
            else
            {
                bool top = Side == GlassSide.Top;
                if ((top ? roomT : roomB) < h + offset && (top ? roomB > roomT : roomT > roomB))
                    top = !top;
                // The edge transform is relative to the side chosen after collision handling.
                if (Over == GlassOver.Edge)
                    offset -= anchor.Height;
                y = top ? anchor.Y - h - offset : anchor.Y + anchor.Height + offset;
                if (Align == GlassAlignment.Start)
                    x = anchor.X;
                if (Align == GlassAlignment.End)
                    x = anchor.X + anchor.Width - w;
            }
        }
        return new(Math.Clamp(x, window.X + pad, Math.Max(window.X + pad, window.X + window.Width - pad - w)),
            Math.Clamp(y, window.Y + pad, Math.Max(window.Y + pad, window.Y + window.Height - pad - h)), w, h);
    }
}

internal enum GlassExpansion
{
    Stretch, Morph, Menu
}

/// <summary>One reversible transition. Content uses the same geometry as the active glass.</summary>
internal sealed partial class GlassPopup(GlassPlacement placement, GlassExpansion kind, GlassAppearance appearance,
    GlassAppearance? trigger = null)
{
    private UiSpringMotion _main, _cross, _settle, _reach, _reachAcross, _sway;
    private bool _open, _fresh, _instant;
    private GlassFlash _flash;
    private int _choiceFrame = -1;
    private bool _returning;

    internal bool TakeLabelReturn()
    {
        bool animate = _returning;
        _returning = false;
        return animate;
    }
    private double _since;
    private float _elapsed, _from, _fadeFrom;
    private int _drawn = -1;
    private UiRect _anchor, _final;
    internal GlassAppearance TriggerStyle { get; set; } = trigger ?? GlassAppearance.Default;
    internal GlassAppearance PanelStyle { get; set; } = appearance;
    internal UiRect Surface
    {
        get; private set;
    }
    internal float Opacity
    {
        get; private set;
    }
    internal float SurfaceRadius
    {
        get; private set;
    }
    internal bool Visible
    {
        get; private set;
    }
    internal UiRect Trigger
    {
        get; private set;
    }
    internal float LabelOpacity { get; private set; } = 1;
    internal bool OwnsTrigger
    {
        get; private set;
    }
    private bool Vertical => placement.Side is not (GlassSide.Left or GlassSide.Right);

    internal void Paint(UiControlContext c, UiRect anchor, UiRect final, bool open)
    {
        _anchor = anchor;
        _final = final;
        Trigger = anchor;
        OwnsTrigger = false;
        LabelOpacity = 1;
        if (c.IsPresentationPass && open)
            _drawn = c.Immediate.GetFrameCount();

        // Key navigation must be ready immediately, including the staggered option labels.
        // Latch the modality for the transition so a later hover cannot start a second animation.
        if (_open != open)
            _instant = c.Immediate.LastPressWasKey;
        var motion = new GlassMotion(c, PanelStyle, Join(anchor, final), _instant);
        float speed = !motion.Quick ? 1 : kind switch
        {
            GlassExpansion.Stretch => open ? 2.12f : 1.12f,
            GlassExpansion.Morph => open ? 3.4f : 2.08f,
            _ => open ? .94f / .4f : .56f / .27f
        };
        if (_open != open)
        {
            _returning = false;
            _open = open;
            _since = motion.Now;
            _from = _elapsed;
            _fadeFrom = Opacity;
            _fresh = open && !Visible;
            if (_fresh)
            {
                var point = c.Immediate.GetMousePos();
                _flash.Start(anchor, Contains(anchor, point) ? point : Mid(anchor), _since, morph: kind == GlassExpansion.Morph);
                _main.Reset(0, _since);
                _cross.Reset(0, _since);
                _settle.Reset(0, _since);
                _reach.Reset(0, _since);
                _reachAcross.Reset(0, _since);
                _sway.Reset(0, _since, kind == GlassExpansion.Morph ? speed : 0);
            }
        }
        if (open && _since < motion.Now && c.Immediate.IsMouseClicked(0) && _choiceFrame != c.Immediate.GetFrameCount() &&
            Contains(final, c.Immediate.GetMousePos()))
        {
            _choiceFrame = c.Immediate.GetFrameCount();
            _flash.Start(anchor, c.Immediate.GetMousePos(), motion.Now, choice: true, morph: kind == GlassExpansion.Morph);
        }
        Visible = true;
        float time = (float)(motion.Now - _since) * speed;
        if (kind == GlassExpansion.Stretch)
            Stretch(c, motion, time);
        else if (kind == GlassExpansion.Menu)
            Grow(c, motion, speed);
        else
            Morph(c, motion, time, speed);
        if (!open)
        {
            float fade = kind == GlassExpansion.Stretch ? .07f : .12f;
            Opacity = Math.Min(Opacity, Math.Max(0, _fadeFrom - time / fade));
        }
    }

    // Replay the same stretch backwards. The panel starts five pixels tall, inside
    // the facing edge, so it never unions two full-size copies of the trigger.
    private void Stretch(UiControlContext c, in GlassMotion motion, float time)
    {
        const float duration = .7f;
        _elapsed = motion.Reduced ? (_open ? duration : 0) :
            Math.Clamp(_from + time * (_open ? 1 : -26f / 11), 0, duration);
        if (_elapsed != (_open ? duration : 0))
            motion.Again();
        if (!_open && _elapsed <= 0)
        {
            Land();
            return;
        }
        var a = _anchor;
        var f = _final;
        float t = _elapsed == duration ? 1 : 1 - (1 + 11 * _elapsed) * MathF.Exp(-11 * _elapsed);
        // At 10% travel the attachment spring (28 rad/s) gives way to the
        // separating spring (5.6 rad/s). Carry its velocity through the switch.
        const float detach = .0483465f;
        float u = Math.Min(_elapsed, detach);
        float residual = MathF.Exp(-28 * u);
        float attach = 1 - (1 + 28 * u) * residual;
        float release = _elapsed - u;
        float bridge = Math.Clamp((attach + (784 * u * residual + 5.6f * attach) * release) * MathF.Exp(-5.6f * release), 0, 1);
        if (t >= 1)
            bridge = 0;
        bool vertical = Vertical;
        var start = Mid(a);
        var end = Mid(f);
        float width = vertical ? a.Width : a.Height;
        float height = vertical ? a.Height : a.Width;
        float side = (vertical ? end.Y > start.Y : end.X > start.X) ? 1 : -1;
        float edge = (vertical ? start.Y : start.X) + side * height / 2;
        float center = vertical ? end.Y : end.X;
        float size = vertical ? f.Height : f.Width;
        float near = Lerp(edge - side * 6, center - side * (size / 2 + 11 * bridge), GlassMotion.Smooth(t / .3f));
        float far = Lerp(edge - side, center + side * size / 2, t);
        float depth = Math.Max(1, Math.Abs(far - near));
        float across = Lerp(width * .6f, vertical ? f.Width : f.Height, t);
        float axis = (near + far) / 2;
        float cross = vertical ? Lerp(start.X, end.X, t) : Lerp(start.Y, end.Y, t);
        Surface = vertical ? new(cross - across / 2, axis - depth / 2, across, depth)
            : new(axis - depth / 2, cross - across / 2, depth, across);
        float small = 1 - GlassMotion.Smooth((width / height - 2) / .4f);
        float protrusion = side * (far - edge);
        float softness = Lerp(50, 14, small) * bridge * GlassMotion.Smooth(protrusion / 90);
        float sag = bridge * GlassMotion.Smooth(t / .6f);
        Trigger = vertical ? Move(Center(a, a.Width - 3 * sag, a.Height + 2 * sag), 0, side * 6 * sag)
            : Move(Center(a, a.Width + 2 * sag, a.Height - 3 * sag), side * 6 * sag, 0);
        float corner = Math.Min((PanelStyle.Radius ?? 24) * (1 + .8f * bridge), Math.Min(depth, across) / 2);
        SurfaceRadius = corner;
        Opacity = 1; // Rows enter on their own 220 ms clock, once travel crosses 85%.
        OwnsTrigger = softness > 2 * Math.Max(0, side * (near - edge) - 7 * sag) || side * (near - edge) <= 0 && t < 1;
        var light = _flash.Sample(motion, false, panel: Surface, travel: t, opening: _open);
        if (OwnsTrigger)
        {
            float reach = Math.Max(width * (.2f + .4f * bridge), small * height * (.6f + .6f * bridge));
            Draw(c, Trigger, TriggerStyle, sag, light: light,
                neck: new(Surface, corner, Math.Max(.05f, softness), vertical ? start.X : start.Y, vertical ? reach : -reach),
                radius: Math.Min(Trigger.Height, Trigger.Width) / 2, restHeight: a.Height);
        }
        else
            Draw(c, Surface, PanelStyle, light: light, radius: corner, restHeight: Math.Min(80, a.Height * 1.4f));
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    // The leading edge and the size spring independently. On reversal the five
    // springs retain their velocities and return to the trigger at the same rate.
    private void Grow(UiControlContext c, GlassMotion motion, float speed)
    {
        float Spring(ref UiSpringMotion value, float period, float damping) =>
            motion.Spring(ref value, _open ? 1 : 0, MathF.Tau * speed / (_open ? period : .56f), _open ? damping : .9f);
        float t = _progress = Math.Clamp(Spring(ref _settle, .94f, .82f), 0, 1);
        float reach = Spring(ref _reach, .43f, .53f);
        float size = Spring(ref _main, .33f, 1);
        float reachAcross = Spring(ref _reachAcross, .54f, .72f);
        float sizeAcross = Spring(ref _cross, .58f, .8f);
        if (!_open && t <= .012f && Math.Abs(_settle.Velocity) <= .15f)
        {
            Land();
            return;
        }
        static (float Start, float Size) Axis(float a, float length, float target, float final, float edge, float size)
        {
            float expansion = (final - length) / 2;
            float travel = target - a + expansion;
            float weight = Math.Min(1, Math.Abs(travel) / Math.Max(1, Math.Abs(expansion)));
            float fraction = Lerp(edge, size, weight);
            float half = Math.Max(.5f, length / 2 + expansion * fraction);
            float mid = a + length / 2 + travel * edge + weight * Math.Sign(travel) * expansion * (edge - fraction);
            return (mid - half, half * 2);
        }
        var a = _anchor;
        var f = _final;
        var (x, width) = Axis(a.X, a.Width, f.X, f.Width, Vertical ? reachAcross : reach, Vertical ? sizeAcross : size);
        var (y, height) = Axis(a.Y, a.Height, f.Y, f.Height, Vertical ? reach : reachAcross, Vertical ? size : sizeAcross);
        Surface = new(x, y, width, height);
        float half = Math.Min(width, height) / 2;
        float own = Lerp(Math.Min(a.Width, a.Height) / 2, Math.Min(PanelStyle.Radius ?? 24, half), t);
        float corner = Lerp(half, Math.Min(own, half), GlassMotion.Smooth((t - .55f) / .3f));
        Opacity = GlassMotion.Smooth((t - .3f) / .4f);
        LabelOpacity = 1 - GlassMotion.Smooth((t - .01f) / .11f);
        PaintGrowing(c, corner, GlassMotion.Smooth(t / .3f), _flash.Sample(motion, false));
    }

    private void Morph(UiControlContext c, GlassMotion motion, float time, float speed)
    {
        float direction = placement.From == GlassSide.Bottom ? -1 : 1;
        bool launching = _open && _fresh && !motion.Reduced;
        float Spring(ref UiSpringMotion value, float omega, float damping, float delay = .1f)
        {
            bool pending = launching && time < delay;
            if (pending)
                motion.Again();
            return motion.Spring(ref value, _open && !pending ? 1 : 0, speed * (_open ? omega : 14), _open ? damping : 1);
        }
        float lead = Spring(ref _main, 30, 1);
        float follow = Spring(ref _cross, 16, .58f);
        float calm = _progress = Math.Clamp(Spring(ref _settle, 12, 1), 0, 1);
        float drop = Spring(ref _reach, 9, 1, .2f);
        float throwOffset = motion.Spring(ref _sway, 0, (_open ? 17.5f / MathF.Sqrt(8) : 14) * speed, _open ? .6f : 1) * 80 * direction;
        if (!_open && Math.Max(calm, Math.Max(lead, follow)) < .004f && Math.Abs(throwOffset) < .2f)
        {
            _returning = !motion.Reduced;
            Land();
            return;
        }
        var a = Trigger = Move(_anchor, 0, throwOffset);
        var f = _final;
        bool tall = Math.Abs(f.Height - a.Height) >= Math.Abs(f.Width - a.Width);
        float x = tall ? follow : lead, y = tall ? lead : follow;
        float w = Math.Max(1, Lerp(a.Width, f.Width, x)), h = Math.Max(1, Lerp(a.Height, f.Height, y));
        float lift = direction * 60 * Math.Max(0, Math.Clamp(lead, 0, 1) - drop);
        Surface = new(Lerp(Mid(a).X, Mid(f).X, x) - w / 2, Lerp(Mid(a).Y, Mid(f).Y, y) - h / 2 - lift, w, h);
        float round = Math.Min(w, h) / 2;
        float corner = Lerp(round, Math.Min(PanelStyle.Radius ?? 24, round), GlassMotion.Smooth((calm - .3f) / .7f));
        Opacity = GlassMotion.Smooth(calm / .75f);
        LabelOpacity = _open ? 1 - GlassMotion.Smooth(lead / .02f) : 0;
        PaintGrowing(c, corner, GlassMotion.Smooth(calm / .05f),
            _flash.Sample(motion, false, panel: Surface, travel: lead, opening: _open, backTo: _open ? null : Trigger));
    }

    private void PaintGrowing(UiControlContext c, float corner, float frost, GlassLight light)
    {
        OwnsTrigger = true;
        SurfaceRadius = corner;
        var source = TriggerStyle;
        var target = PanelStyle;
        var material = frost >= 1 ? target : frost <= 0 ? source : source with
        {
            Blur = Lerp(source.Blur, target.Blur, frost),
            Tint = Lerp(source.Tint, target.Tint, frost),
            Dispersion = Lerp(source.ColorSpread, target.ColorSpread, frost),
            Light = Lerp(source.Light, target.Light, frost),
            Saturation = Lerp(source.Saturation, target.Saturation, frost),
            BorderWidth = Lerp(source.BorderWidth, target.BorderWidth, frost),
            Border = Mix(source.Border ?? default, target.Border ?? default, frost),
            DarkBorder = Mix(source.DarkBorder ?? default, target.DarkBorder ?? default, frost)
        };
        Draw(c, Surface, material, light: light, restHeight: Lerp(_anchor.Height, Math.Min(80, _anchor.Height * 1.4f), frost), radius: corner);
    }

    private void Land()
    {
        Visible = OwnsTrigger = false;
        LabelOpacity = 1;
        Opacity = _elapsed = 0;
        Trigger = Surface = _anchor;
        _progress = 0;
    }

    internal bool Close(UiControlContext c)
    {
        if (!Visible)
            return false;
        if (_drawn == c.Immediate.GetFrameCount())
        {
            c.RequestFrameAt(c.TimeSeconds);
            return false;
        }
        using var layer = c.Immediate.BeginOverlayPaint();
        Paint(c, _anchor, _final, false);
        return Opacity > .001f;
    }
}
