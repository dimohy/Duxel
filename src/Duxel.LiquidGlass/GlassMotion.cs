using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

// Frequencies, damping and stretch follow the upstream spring and pull model.
// The clock belongs to the UI context. There is no fixed-rate background timer.
internal readonly struct GlassMotion(UiControlContext context, GlassAppearance style, UiRect bounds, bool instant = false)
{
    internal bool Reduced => instant || style.ReducedMotion || context.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
    internal bool Quick => (style.Tempo ?? Glass.Tempo) == GlassTempo.Quick;
    internal double Now => context.TimeSeconds;
    internal float Spring(ref UiSpringMotion spring, float target, float omega = 14, float zeta = .75f,
        bool quick = false, float precision = .0005f)
    {
        var result = spring.Advance(Now, target, quick && Quick ? omega * 1.6f : omega, zeta, Reduced, precision);
        if (spring.IsRunning)
            Again();
        return result;
    }
    internal void Again() => context.RequestAnimation(bounds);
    internal float Phase(double start, double seconds)
    {
        float t = Reduced || seconds <= 0 ? 1 : (float)Math.Clamp((Now - start) / seconds, 0, 1);
        if (t < 1)
            Again();
        return t;
    }
    private static readonly UiCubicBezier Fade = new(0, 0, .58, 1);
    internal static float EaseOut(float t) => (float)Fade.Evaluate(Math.Clamp(t, 0, 1));

    // The same sampled entrance curve is used by popup surfaces and notifications.
    internal static float Arrival(float seconds)
    {
        ReadOnlySpan<float> rise = [0, .094f, .303f, .54f, .752f, .914f, 1.02f, 1.076f, 1.094f, 1.089f, 1.07f, 1.048f,
            1.027f, 1.011f, 1, .993f, .991f, .991f, .993f, .995f, 1];
        float point = Math.Clamp(seconds / .6f, 0, 1) * (rise.Length - 1);
        int i = Math.Min(rise.Length - 2, (int)point);
        return rise[i] + (rise[i + 1] - rise[i]) * (point - i);
    }
    internal static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
    internal static float Bridge(float height, float t, bool apart)
    {
        float softness = height * .34f * Smooth(t / .15f) * Smooth((1 - t) / .2f);
        if (apart)
            return softness;
        float half = height / 2, x = 1.25f * half * t;
        return Math.Min(softness, 4 * (MathF.Sqrt(half * half + x * x) - half));
    }

    internal static float Pull(float delta, float limit) =>
        limit > 0 ? delta * .55f / (1 + MathF.Abs(delta) * .55f / limit) : 0;
}

internal struct GlassPress
{
    private UiSpringMotion _x, _y, _press, _light, _dragX, _dragY, _scale;
    private UiVector2 _last, _drift;
    private double _time;
    private UiVector2 _origin;
    private bool _down, _pulsing;
    internal readonly float Pressure => _press.Value;
    internal readonly float Hover => _x.Value;
    private GlassFlash _flash;
    internal GlassLight Light
    {
        readonly get; private set;
    }

    internal UiRect Step(UiControlContext c, in GlassMotion motion, UiRect r, UiButtonInteraction input, bool pull, bool flash = true, bool pulse = false)
    {
        var ui = c.Immediate;
        var pos = ui.GetMousePos();
        bool held = input.Held && ui.IsHostWindowActive;
        if ((held || input.Activated) && !_down)
        {
            _origin = ui.IsMouseDown(0) ? pos : Mid(r);
            if (flash)
                _flash.Start(r, _origin, motion.Now);
        }
        // A success pulse swells like a press but only lights the centre once.
        // It neither holds the flash open nor creates a pointer contact.
        if (pulse && !_pulsing && flash)
        {
            _origin = Mid(r);
            _flash.Start(r, _origin, motion.Now);
        }
        _pulsing = pulse;
        _down = held;
        float hover = input.Hovered && !motion.Reduced ? 1 : 0;
        motion.Spring(ref _press, held || pulse ? 1 : 0, 16, .6f);
        float hx = motion.Spring(ref _x, hover, 17, .42f);
        float hy = motion.Spring(ref _y, hover, 12, .34f);
        float level = motion.Spring(ref _light, held ? 1 : 0, held ? 26 : 15, held ? .8f : 1);
        Light = flash ? _flash.Sample(motion, held, level) : new(_origin, level);

        float extent = MathF.Max(r.Width, r.Height);
        bool small = extent <= 72;
        float reach = small ? 4 + .15f * extent : MathF.Min(10, 3 + .04f * extent);
        bool dragging = pull && held && ui.IsMouseDown(0) && !motion.Reduced;
        float targetX = small ? _origin.X : Math.Clamp(pos.X, r.X, r.X + r.Width);
        float targetY = small ? _origin.Y : Math.Clamp(pos.Y, r.Y, r.Y + r.Height);
        float hz = dragging ? 2 * MathF.PI / (.18f + .0005f * extent) : 12.57f;
        float damping = dragging ? 1 : .58f;
        float dx = motion.Spring(ref _dragX, dragging ? GlassMotion.Pull(pos.X - targetX, reach) : 0, hz, damping);
        float dy = motion.Spring(ref _dragY, dragging ? GlassMotion.Pull(pos.Y - targetY, reach) : 0, hz, damping);
        if (motion.Reduced)
            return r;
        var at = Mid(r);
        float dt = (float)(motion.Now - _time);
        if (dt > 0)
        {
            if (dragging && _time > 0)
            {
                var speed = new UiVector2((at.X - _last.X) / dt, (at.Y - _last.Y) / dt);
                _drift = GlassWidget.Between(_drift, speed, Math.Min(1, dt * 12));
            }
            else
            {
                float decay = MathF.Exp(-10 * dt);
                _drift = new(Math.Abs(_drift.X) < 1 ? 0 : _drift.X * decay, Math.Abs(_drift.Y) < 1 ? 0 : _drift.Y * decay);
            }
        }
        _last = at;
        _time = motion.Now;
        if (_drift != default && !dragging)
            motion.Again();
        float stretchX = 1 + Math.Min(small ? .2f : .12f, .5f * MathF.Abs(dx) / r.Width +
            .00007f * MathF.Abs(_dragX.Velocity) + .00005f * Math.Abs(_drift.X));
        float stretchY = 1 + Math.Min(small ? .2f : .12f, .5f * MathF.Abs(dy) / r.Height +
            .00007f * MathF.Abs(_dragY.Velocity) + .00005f * Math.Abs(_drift.Y));
        float scale = motion.Spring(ref _scale, held || pulse ? 1.08f : hover > 0 ? 1.04f : 1, 16, .6f);
        var center = Move(r, dx, dy);
        float width = (r.Width * scale + r.Height * .16f * hx) * stretchX / MathF.Sqrt(stretchY);
        float height = r.Height * (scale + .16f * hy) * stretchY / MathF.Sqrt(stretchX);
        // Limit the swell, not the resting control or its scroll/drag offset. A button
        // stretched by a layout can already occupy most of a viewport.
        var clip = c.ClipRect;
        width = Fit(width, center.Width, center.X - clip.X, clip.X + clip.Width - center.X - center.Width);
        height = Fit(height, center.Height, center.Y - clip.Y, clip.Y + clip.Height - center.Y - center.Height);
        return Center(center, width, height);

        static float Fit(float expanded, float rest, float before, float after) =>
            Math.Min(expanded, rest + 2 * Math.Max(0, Math.Min(before, after) - 1));
    }
}
