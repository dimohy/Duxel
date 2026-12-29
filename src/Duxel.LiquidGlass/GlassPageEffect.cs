using System.Numerics;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

internal static partial class GlassPageEffect
{
    internal static readonly Lazy<UiBackdropFilterProgram> WaveShader = new(() =>
        UiBackdropFilterProgram.Load(ReadWaveSpirV,
            static () => File.ReadAllText("/.duxel/Duxel.LiquidGlass.backdrop.glsl") + "\n" +
                File.ReadAllText("/.duxel/Duxel.LiquidGlass.wave.glsl"),
            static () => File.ReadAllText("/.duxel/Duxel.LiquidGlass.wave.wgsl"), static () => GlassLens.ReadMetal("wave")));

    internal static void Warm(UiControlContext c) =>
        c.BackdropFilter(new(0, 0, 1, 1), WaveShader.Value, [new Vector4(0, 0, 0, 1)], default);

    internal static void Lean(UiControlContext c, UiRect viewport, GlassSweepOptions options, float pull, float haze, float sink, float dusk)
    {
        if (!c.IsPresentationPass)
            return;
        var at = options.At ?? Mid(viewport);
        var span = Math.Max(1, options.Span ?? Math.Min(viewport.Width, viewport.Height));
        var above = Math.Clamp(options.Above, viewport.Y, viewport.Y + viewport.Height);
        var bounds = viewport with
        {
            Y = above,
            Height = viewport.Y + viewport.Height - above
        };
        if (bounds.Height == 0)
            return;
        var keep = options.Keep.GetValueOrDefault();
        var center = Mid(keep);
        c.Immediate.BackdropFilter(bounds, Shader.Value,
        [
            new(at.X-viewport.X,at.Y-above,-1,span),new(pull,0,0,span*1.15f),new(16*haze,0,0,0),
            new(.16f,.45f,2,28),new(center.X-at.X,center.Y-at.Y,keep.Width*.5f,keep.Height*.5f),
            new(sink,dusk,0,0)
        ], default, 0, 0, bounds, maximumBlur: 16 * haze);
    }

    internal static void ToastHeader(UiControlContext c, UiRect page, UiRect row, float blur, float opacity)
    {
        if (!c.IsPresentationPass || !c.Immediate.SupportsBackdropFilters || blur <= 0 || c.Theme.ForcedColors.HasValue)
            return;
        var field = new UiRect(row.X - 40, row.Y - 50, row.Width + 80, row.Height + 90);
        var clip = UiImmediateContext.IntersectRect(page, field);
        if (clip.Width <= 0 || clip.Height <= 0)
            return;
        c.Immediate.BackdropFilter(clip, Shader.Value,
            [new(field.X - clip.X, field.Y - clip.Y, -2, field.Width), new(field.Height, 2 * blur, opacity, 0)],
            default, 0, blur * 4, clip, maximumBlur: blur * 2);
    }

    internal static float GatherPull(float sec, float from)
    {
        float t = Math.Clamp(sec / .36f, 0, 1);
        return sec < .36f ? from + (1 - from) * GlassMotion.Smooth(t) * t :
            MathF.Pow(Math.Max(0, 1 - (sec - .36f) / .22f), 2);
    }

    internal static void Gather(UiControlContext c, in GlassMotion motion, UiRect area, UiVector2 at, double start, float from)
    {
        float sec = (float)(motion.Now - start);
        if (sec < 0 || sec >= 1.46f)
            return;
        motion.Again();
        if (!c.IsPresentationPass || !c.Immediate.IsHostWindowActive)
            return;
        const float span = 420;
        float reach = span * 1.15f;
        float since = Math.Max(0, sec - .36f);
        float pull = GatherPull(sec, from);
        float k = Math.Clamp(since / 1.1f, 0, 1);
        float front = (1 - .92f * MathF.Pow(1 - k, 2.4f)) * reach;
        float ring = MathF.Pow(1 - k, 1.2f) * GlassMotion.Smooth(since / .14f) * GlassMotion.Smooth(since / .12f);
        var bounds = UiImmediateContext.IntersectRect(area, new(at.X - reach, at.Y - reach, 2 * reach, 2 * reach));
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return;
        Span<Vector4> fields = stackalloc Vector4[6];
        fields[4] = fields[5] = Vector4.Zero;
        fields[0] = new(at.X - bounds.X, at.Y - bounds.Y, -1, span);
        fields[1] = new(pull, front, ring, reach);
        fields[2] = new(40 * pull, 22, 8, 14);
        fields[3] = new(.16f, .45f, 2, 28);
        c.Immediate.BackdropFilter(bounds, Shader.Value, fields, default, 0, 0, bounds,
            maximumBlur: Math.Max(40 * pull, 14 * ring));
    }
}
