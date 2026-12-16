using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassWave
{
    private void Particles(UiControlContext c, float time, float flight, bool light)
    {
        if (flight >= _life || _particleSize <= 0)
            return;
        var w = _profile;
        float spread = Math.Clamp(w.ParticleSpread ?? (_ring ? .64f : 1), 0, 1);
        int count = w.ParticleCount ?? (_ring ? 89 : 64);
        for (int i = 1; i <= count; i++)
        {
            float Scatter(double seed) => (float)(i * seed % 1);
            float life = _life * (.4f + .6f * Scatter(.6457513111));
            if (flight >= life)
                continue;
            var phase = Scatter(.6180339887) * MathF.Tau;
            var heading = Scatter(.7548776662);
            float column = (heading * 2 - 1) * .92f;
            float angle = heading * MathF.Tau;
            var (sin, cos) = MathF.SinCos(angle);
            float x, y, alpha;
            if (flight < 0)
            {
                float hop = time / (.16f + .14f * Scatter(.1231056256)) + Scatter(.472135955);
                float q = hop - MathF.Floor(hop);
                float travel = w.ParticleFlight ?? (_ring ? 18 : 30);
                float near = (w.ParticleGap ?? (_ring ? 11 : 24)) + travel;
                float far = w.ParticleReach ?? (_ring ? 90 : 150);
                float d = _start + near + Math.Max(far - near, 0) * Scatter(.42547524) - travel * q * q;
                alpha = Fade(q, .25f) * (1 - Fade(q - .55f, .45f)) * Fade(time, _anticipation * .35f) * (w.GatherDots ?? (_ring ? 0 : 1));
                x = _ring ? cos * d : column * (_length * .5f + 24);
                y = _ring ? sin * d : d;
            }
            else
            {
                float pace = .35f + .72f * MathF.Sqrt(Scatter(.8191725134));
                float drift = (15 + 50 * Scatter(.6710436067)) * flight;
                float sway = (3 + 11 * Scatter(.4142135624)) * MathF.Sin((2.5f + 3.5f * Scatter(.7320508076)) * flight + phase)
                    * Math.Min(flight / .25f, 1);
                float d = _start + (_data[2].Y - _start) * pace * spread;
                alpha = 1 - Fade(flight - .55f * life, .45f * life);
                x = _ring ? cos * (d + drift * spread) - sin * sway :
                    column * _length * .5f * (1 + .22f * Math.Min(1, flight / _travel) * pace * spread) + sway;
                y = _ring ? sin * (d + drift * spread) + cos * sway : d * (1 - .3f * column * column) + drift * spread;
            }
            if (_turn is 2 or 3)
                (x, y) = (y, x);
            if (_turn == 1)
                y = -y;
            if (_turn == 3)
                x = -x;
            var p = new UiVector2(_data[0].X + x * _unit, _data[0].Y + y * _unit);
            if (!Contains(_bounds, p))
                continue;
            float intensity = (.3f + .7f * Scatter(.6055512755)) * (.85f + .15f * MathF.Sin(time * (8 + 12 * Scatter(.2360679775)) + phase));
            float small = Scatter(.5497004779);
            float size = _particleSize * (.55f + .45f * small * small);
            c.Circle(p, size, Opacity(light ? Black : White, intensity * alpha));
        }
    }
}
