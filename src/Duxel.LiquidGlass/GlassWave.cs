using System.Numerics;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

// Timeline adapted from Jakub Antalik's Distortion Waves (MIT). See ThirdParty.
// The outgoing image is immutable. A separate pass refracts only the newly exposed
// area, so a changing page is not held behind an image of itself after the crest.
internal sealed partial class GlassWave
{
    private readonly Vector4[] _data = new Vector4[32];
    private readonly UiRect _bounds;
    private readonly bool _ring, _band;
    private readonly GlassWaveStyle _profile;
    private readonly GlassSweepTuning _tune;
    private readonly float _unit, _start, _spine, _reach, _distance, _anticipation, _travel, _rimFade, _hairDelay,
        _swell, _hairFade, _life, _length, _particleSize, _turn, _span;
    private readonly UiCubicBezier _ease;
    private static readonly UiCubicBezier RimEase = new(.42, 0, .58, 1);
    internal float Duration
    {
        get;
    }

    internal GlassWave(UiRect bounds, GlassSweepOptions options, bool pulled)
    {
        _bounds = bounds;
        _tune = options.Tune!;
        var w = _profile = _tune.Wave ?? new();
        _ring = options.From == GlassSide.Center;
        _band = _tune.Look == GlassSweepLook.Band;
        _unit = Math.Clamp(MathF.Sqrt(bounds.Width * bounds.Height / (393 * 852)), .6f, 2.2f);
        float width = bounds.Width / _unit, height = bounds.Height / _unit;
        _turn = options.From switch
        {
            GlassSide.Top => 0,
            GlassSide.Bottom => 1,
            GlassSide.Left => 2,
            GlassSide.Right => 3,
            _ => 4
        };
        bool sideways = _turn is 2 or 3;
        // Shader coordinates are local to the captured page. Trigger geometry is in window coordinates.
        UiVector2 Local(UiVector2 p) => new(p.X - bounds.X, p.Y - bounds.Y);
        var at = Local(options.At!.Value);
        UiVector2 center = _ring ? at : _turn switch
        {
            0 => new(bounds.Width / 2, 0),
            1 => new(bounds.Width / 2, bounds.Height),
            2 => new(0, bounds.Height / 2),
            _ => new(bounds.Width, bounds.Height / 2)
        };
        var under = options.Under.GetValueOrDefault();
        if (_ring && under.Width > 0)
            center = Local(Mid(under));
        _start = !_ring ? 20 : under.Width > 0 ? Math.Min(under.Width, under.Height) / _unit / 2 : 29;
        _length = Math.Max(0, (sideways ? height : width) - 48);
        _spine = _ring ? 0 : Math.Max(0, _length / 2 - _start);
        var dx = Math.Max(center.X, bounds.Width - center.X) / _unit;
        var dy = Math.Max(center.Y, bounds.Height - center.Y) / _unit;
        float squash = _ring ? 1 : 1.4f;
        _reach = MathF.Sqrt(sideways ? dx * dx + dy * dy * squash * squash : dx * dx * squash * squash + dy * dy);
        _span = options.Span!.Value / _unit;
        _swell = w.Swell ?? (_ring ? 13.2f : 22);
        _distance = _reach + (_swell + 60) * squash + 100;
        _anticipation = w.Anticipation ?? (_ring ? pulled ? 0 : .25f : .5f);
        _travel = w.Travel ?? (_ring ? 3.43f : 2.28f);
        _rimFade = w.RimFade ?? (_ring ? 2.51f : 3.03f);
        _hairDelay = w.HairlineLinger ?? (_ring ? .96f : .47f);
        _hairFade = w.HairlineFade;
        _life = w.ParticleLife ?? (_ring ? 3.93f : 2.19f);
        _particleSize = w.ParticleSize * MathF.Sqrt(_unit);
        _ease = w.Easing ?? new UiCubicBezier(.22, 1, .36, 1);
        Duration = _band ? _tune.Run * .001f : _anticipation + Math.Max(Math.Max(_travel * .6f, w.Linger + _rimFade),
            Math.Max(w.Linger + _hairDelay + _hairFade, _life));
        if (!float.IsFinite(Duration) || Duration <= 0 || !float.IsFinite(_distance) || !float.IsFinite(_span))
            throw new ArgumentOutOfRangeException(nameof(options));
        _data[0] = new(center.X, center.Y, 0, _unit);
        _data[1] = new(width, height, _turn, 0);
        _data[5] = new(w.Amplitude ?? (_ring ? 20.4f : 34), w.LensWidth ?? (_ring ? 90 : 150), w.Aberration ?? (_ring ? 0 : .78f), 0);
        _data[6] = new(w.BlurAhead ?? (_ring ? 54 : 90), 0, w.Lead ?? (_ring ? 78 : 130), w.Tail ?? (_ring ? 180 : 300));
        _data[7] = new(0, w.RimWidth, w.HairlineWidth / MathF.Sqrt(_unit), 0);
        Palette(options.Colors, _tune.Palette ?? GlassSweepPalette.Default, _data.AsSpan(8, 9));
        _data[8].W = options.Colors is null ? 0 : 1;
        _data[17] = new(w.RimSoftness ?? (_ring ? 205.8f : 343), w.RimPulse, w.RimUnevenness, w.HairlineWhite);
        _data[18] = new(under.Width / _unit / 2, under.Height / _unit / 2, _start, options.CrossControl ? 0 : 1);
        _data[19] = new(_band ? 1 : 0, _tune.Tight, _tune.Soft, _tune.Curve);
        _data[20] = new(_tune.Alpha, _tune.Brightness, _tune.Dim, _tune.Swell);
        _data[21] = new(_tune.Edge, _tune.Tones, _tune.Line, _tune.Linger);
        _data[22] = new(_tune.Dusk, _tune.Dots, _tune.Peek, _tune.Sink);
        _data[23] = new(at.X / _unit, at.Y / _unit, (options.Above - bounds.Y) / _unit, _span);
        _data[24] = new(_tune.Ripple, _tune.RippleRun * .001f, _tune.Release * .001f, _tune.Wake);
        _data[25] = new(pulled || _band ? Math.Max(_tune.Hold, _tune.Strike) : 0, _tune.LetGo * .001f, _tune.Ramp * .001f, 0);
        _data[26] = new(pulled ? 1 : 0, _ring && !pulled ? 1 : 0, 0, 0);
        if (options.Keep is { } area)
        {
            var fixedCenter = Local(Mid(area));
            _data[27] = new Vector4(fixedCenter.X, fixedCenter.Y, area.Width / 2, area.Height / 2) / _unit;
        }
    }

    internal void Freeze(UiControlContext c, UiBackdropSnapshot frame) => Submit(c, frame, 1);
    private void Submit(UiControlContext c, UiBackdropSnapshot? frame, float mode)
    {
        _data[0].Z = mode;
        float radius = _band ? 16 : Math.Max(7, _profile.Blur ?? (_ring ? 10.8f : 18));
        c.Immediate.BackdropFilter(_bounds, GlassPageEffect.WaveShader.Value, _data, default, 0, 0, _bounds, frame,
            maximumBlur: _unit * radius);
    }

    // The seven changes in rim thickness travel along the perimeter, not around the
    // centre angle. The first three share otherwise unused band-only RGB slots.
    private void UpdateRim(float seconds)
    {
        float perimeter = 2 * (_data[1].X + _data[1].Y);
        float pulse = _profile.RimPulse;
        for (int i = 0; i < 7; i++)
        {
            float a = Fraction(Math.Sin(i * 12.9898 + 1.3) * 43758.5453);
            float b = Fraction(Math.Sin(i * 78.233 + 4.1) * 43758.5453);
            float c = Fraction(Math.Sin(i * 39.425 + 2.7) * 43758.5453);
            float center = perimeter * (i + .35f * a) / 7 + seconds * (44 * b - 22) * (1 + 2 * pulse);
            float width = perimeter * (.2f + .25f * c) / 7;
            float breath = (.25f + .3f * pulse) * MathF.Sin(seconds * (1.1f + 1.2f * a) * (1 + pulse) + i * 2.4f);
            int slot = i < 3 ? 20 + i : 28 + i - 3;
            _data[slot] = new(center, width, (.2f + 2.6f * b) * (1 + breath), _data[slot].W);
        }

        static float Fraction(double value) => (float)(value - Math.Floor(value));
    }

    private static float Fade(float t, float range) => GlassMotion.Smooth(t / Math.Max(.001f, range));
    internal void Render(UiControlContext c, UiBackdropSnapshot? frame, float seconds)
    {
        if (!c.IsPresentationPass)
            return;
        var w = _profile;
        var light = !Dark(c.Theme.WindowBg);
        float color = light ? .6f : 1;
        float launch = seconds - _anticipation;
        float time = Math.Clamp(launch / _travel, 0, 1);
        float progress = Math.Clamp(seconds / Duration, 0, 1);
        float opening = (float)_ease.Evaluate(time);
        float gathered = Fade(seconds, _anticipation);
        float settling = 1 - Fade(time - .2f, .35f);
        float offset = Math.Max(0, w.LaunchGap) + _start;
        bool snapped = _ring && _data[26].X != 0;
        float radius = launch < 0 ? offset + (w.Inhale ?? (_ring ? 33.6f : 56)) * (1 - gathered) : offset + (_distance - offset) * opening;
        float squash = _ring ? 1 : 1 + .4f * Fade(opening, .5f);
        float energy = Fade(time, .05f) * settling;
        float glow0 = Math.Min(1, (w.GatherGlow ?? (_ring ? 0 : .33f)) * .5f * color);
        float glow = launch < 0 ? glow0 * gathered : (glow0 + (1 - glow0) * Fade(time, .07f)) * settling;
        float rim = (w.RimStrength ?? (_ring ? .6f : .82f)) * color * Fade(time, .1f) * (1 - Fade(progress - .9f, .1f));
        float soft = _data[17].X, lo = _start - soft, hi = _reach + (soft + _swell) * (_ring ? 1 : 1.4f);
        float Clear(float t, float duration) => lo + (hi - lo) * (float)RimEase.Evaluate(Math.Clamp((t - w.Linger) / Math.Max(.01f, duration), 0, 1));
        _data[1].W = seconds;
        _data[2] = new(_spine * (1 - Fade(opening, .45f)), radius, squash, _swell * Fade(opening, .3f));
        _data[3] = new((w.Pull ?? (snapped ? 0 : _ring ? 14.4f : 24)) * gathered * (1 - Fade(launch, .22f)), energy, glow, rim);
        _data[4] = new(Clear(launch, _rimFade), Clear(launch - _hairDelay, _hairFade), launch > 0 ? 1 : 0, light ? 1 : 0);
        _data[5].W = (w.Blur ?? (_ring ? 10.8f : 18)) * (light ? .35f : 1);
        _data[6].Y = (w.BlurBehind ?? (_ring ? 144 : 240)) * (light ? .5f : 1);
        _data[7].X = (w.Strength ?? (_ring ? .6f : .92f)) * color;
        _data[7].W = w.HairlineOpacity * color;
        _data[26].Z = progress;
        _data[26].W = _band ? seconds : Math.Max(0, launch);
        if (!_band)
            UpdateRim(seconds);
        if (frame == null || !_band && radius > _distance - 100)
            Submit(c, null, 4);
        else
        {
            if (_band || launch >= 0 && (energy > 0 || _data[3].X > 0))
                Submit(c, null, 3);
            Submit(c, frame, 2);
        }
        if (!_band)
            Particles(c, seconds, launch, light);
    }

    // Perceptual colour interpolation avoids a grey seam between the saturated stops.
    private static void Palette(UiColor[]? colors, GlassSweepPalette palette, Span<Vector4> output)
    {
        static Vector3 Color(UiColor c) => new Vector3(c.Rgba & 255, (c.Rgba >> 8) & 255, (c.Rgba >> 16) & 255) / 255;
        Vector3 Ramp(float t)
        {
            var v = (t * palette.C + palette.D) * MathF.Tau;
            var values = new Vector3(MathF.Cos(v.X), MathF.Cos(v.Y), MathF.Cos(v.Z));
            return Vector3.Clamp(palette.A + palette.B * values, Vector3.Zero, Vector3.One);
        }
        if (colors == null)
        {
            for (int i = 0; i < 7; i++)
                output[i] = Lab(Ramp(i / 7f));
            output[7] = Lab(Vector3.Lerp(Ramp(.2f), Vector3.One, .45f));
            output[8] = Lab(Ramp(.7f) * .7f);
            return;
        }
        var deep = Color(colors[0]);
        var vivid = Color(colors[1]);
        var light = Color(colors[2]);
        var pale = Color(colors[3]);
        output[0] = output[4] = Lab(vivid);
        output[1] = Lab(light);
        output[2] = output[8] = Lab(deep);
        output[3] = output[7] = Lab(pale);
        output[5] = Lab((light + pale) * .5f);
        output[6] = Lab((vivid + deep) * .5f);
    }

    private static Vector4 Lab(Vector3 rgb)
    {
        static float Linear(float c) => c <= .04045f ? c / 12.92f : MathF.Pow((c + .055f) / 1.055f, 2.4f);
        var v = new Vector3(Linear(rgb.X), Linear(rgb.Y), Linear(rgb.Z));
        float l = MathF.Cbrt(Vector3.Dot(v, new(.41222147f, .53633254f, .05144599f)));
        float m = MathF.Cbrt(Vector3.Dot(v, new(.21190350f, .68069955f, .10739696f)));
        float s = MathF.Cbrt(Vector3.Dot(v, new(.08830246f, .28171884f, .62997870f)));
        return new(.21045426f * l + .79361779f * m - .00407205f * s, 1.97799850f * l - 2.42859221f * m + .45059371f * s,
            .02590404f * l + .78277177f * m - .80867577f * s, 0);
    }
}
