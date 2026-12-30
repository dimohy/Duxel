using System.Numerics;

namespace Duxel.Core;

public sealed partial class UiOffscreenSurface
{
    // Mirror the material modes and lighting model of mesh.frag in a single-sample, offline pass.
    // Relief changes n, but the light grid is read in front of the smooth surface. The back of a leaf reads above itself.
    private static Vector4 Shade(Vector3 position, Vector3 n, Vector3 smooth, Vector4 tint, in UiMeshInstance instance,
        in UiMeshView view, in RasterState state, out float visibility)
    {
        visibility = 1;
        var color = new Vector3(tint.X, tint.Y, tint.Z);
        var ray = view.Eye - position;
        var distance = ray.Length();
        if (instance.Shader == UiMeshShader.Lit)
        {
            var light = state.Light;
            var h = ray / Math.Max(distance, 1e-5f) + light;
            float gloss = MathF.Pow(Math.Max(0, Vector3.Dot(n, h / Math.Max(h.Length(), 1e-5f))),
                96f - 92f * instance.Roughness);
            var specular = Vector3.Lerp(new Vector3(.10f), color, instance.Metallic);
            var direct = color * (1 - .5f * instance.Metallic) + specular * (gloss * (1 - instance.Roughness));
            var sun = Math.Max(0, Vector3.Dot(n, light)) * view.Intensity;
            Vector4 stored = default, side = default;
            if (state.Cells is { } cells)
            {
                cells.Grid.Sample(cells.Data, position, Vector3.Dot(smooth, ray) < 0 ? Vector3.UnitY : smooth, out stored, out side);
                // Without a view of the sky there is no sun, whatever the shadow map says. Thin walls let a sixteenth pass.
                visibility = Math.Clamp((side.W - .0625f) * (16 / 3f), 0, 1);
                sun *= visibility;
            }
            if (view.ShadowMap.Enabled && sun > 0)
            {
                float unshaded = state.Shadow!.Visibility(view.ShadowMap, position, n);
                visibility *= unshaded;
                sun *= unshaded;
            }
            var lit = state.Cells == null ? color * (view.Ambient * (.84f + .16f * n.Y)) + direct * view.LightColor * sun
                : Combine(state.Cells.Data, color, direct, view.Ambient, view.LightColor * sun, n, stored, side);
            var point = view.PointLight;
            if (point.Intensity > 0)
            {
                var toPoint = point.Position - position;
                var d2 = toPoint.LengthSquared();
                var incidence = Math.Max(0, Vector3.Dot(n, toPoint) / MathF.Sqrt(Math.Max(1e-8f, d2)));
                var falloff = Math.Max(0, 1 - d2 / Math.Max(1e-8f, point.Range * point.Range));
                lit += color * point.Color * (point.Intensity * incidence * falloff * falloff);
            }
            color = lit;
        }
        else if (instance.Shader == UiMeshShader.Normals) color = (n + Vector3.One) * .5f;
        var fog = Math.Max(0, distance - view.FogStart) * view.FogDensity;
        if (fog > 0) color = Vector3.Lerp(view.FogColor, color, MathF.Pow(2, -fog * fog));
        return new Vector4(color, instance.Shader == UiMeshShader.Shadow ? tint.W : 1);
    }

    // Lamps fill up what the sky and the sun leave dark.
    private static Vector3 Combine(in UiLightGridData data, Vector3 color, Vector3 direct, float ambient, Vector3 sun,
        Vector3 n, Vector4 stored, Vector4 side)
    {
        static Vector3 Rgb(Vector4 v) => new(v.X, v.Y, v.Z);
        static float Brightest(Vector3 v) => Math.Max(v.X, Math.Max(v.Y, v.Z));
        float ceiling = data.Room.X, slope = data.Room.Y;
        float Headroom(Vector3 level) => Math.Clamp((ceiling - Brightest(level)) * slope, 0, 1);
        float sky = Math.Clamp(side.W, 0, 1);
        var direction = Rgb(side);
        float facing = 1 - data.Limits.X * (Math.Min(1, direction.Length()) - Math.Max(0, Vector3.Dot(n, direction)));
        var lamp = Rgb(stored);
        float steady = Math.Clamp(stored.W / Math.Max(Brightest(lamp), 1e-6f), 0, 1);
        lamp *= facing * (data.Sky.W + (data.Indoor.W - data.Sky.W) * steady);
        // Overlapping lamps add up, then bend towards a level just below the ceiling.
        float peak = Brightest(lamp) * slope;
        if (peak > .607843f)
        {
            float soft = 1 - .392157f * MathF.Exp((.607843f - peak) * 2.55f);
            lamp *= soft / peak;
            peak = soft;
        }
        var shade = Vector3.Lerp(Rgb(data.Indoor), ambient * Rgb(data.Sky), sky) * (.84f + .16f * n.Y);
        var own = shade + sun;
        float keep = 1 - data.Room.Z * Math.Min(1, 1.275f * peak) * Headroom(own);
        return (color * shade + direct * sun) * keep + color * lamp * Headroom(own * keep);
    }

    private float Visibility(in UiShadowMap sun, Vector3 position, Vector3 n)
    {
        var clip = UiMatrix.Transform(new Vector4(position + n * sun.NormalBias, 1), sun.ViewProjection);
        if (clip.W <= 0 || clip.Z < 0 || clip.Z > clip.W) return 1;
        var edge = Math.Max(Math.Abs(clip.X), Math.Abs(clip.Y)) / clip.W;
        if (edge >= 1) return 1;
        var p = Project(clip);
        var centerX = (int)(p.X + .5f);
        var centerY = (int)(p.Y + .5f);
        var z = clip.Z / clip.W - sun.Bias;
        float occluded = 0, total = 0;
        for (int y = centerY - 1; y <= centerY + 1; ++y)
        for (int x = centerX - 1; x <= centerX + 1; ++x)
        {
            float weight = (1.5f - Math.Abs(x - p.X)) * (1.5f - Math.Abs(y - p.Y));
            int index = Math.Clamp(y, 0, Height - 1) * Width + Math.Clamp(x, 0, Width - 1);
            if (z > _depth[index]) occluded += weight;
            total += weight;
        }
        return 1 - sun.Strength * occluded / total * (1 - Smooth((edge - .9f) * 10));
    }

    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Apply the mesh layer's exposure, saturation, glow and vignette in a separate target. Depth is preserved.</summary>
    public void ApplyEffects(UiOffscreenSurface source, UiMeshPostEffects effects)
    {
        if (!UiMeshBatch.ValidEffects(effects)) throw new ArgumentOutOfRangeException(nameof(effects));
        var exposure = MathF.Pow(2, effects.Exposure);
        var luma = new Vector3(.2126f, .7152f, .0722f);
        Vector3 Highlight(int x, int y)
        {
            int i = Math.Clamp(y, 0, Height - 1) * Width + Math.Clamp(x, 0, Width - 1);
            var v = Unpack(source.Colors[i]);
            var c = new Vector3(v.X, v.Y, v.Z) * v.W;
            return c * Smooth((Vector3.Dot(luma, c) - .65f) / .35f);
        }

        void Filter(UiSurfaceView input, UiSurfaceView _, double time, float mix, int y,
            Span<UiColor> colors, Span<float> depth)
        {
            input.Depth.Slice(y * Width, Width).CopyTo(depth);
            var row = input.Colors.Slice(y * Width, Width);
            float dy = (2f * y + 1) / Height - 1;
            for (int x = 0; x < Width; x++)
            {
                var v = Unpack(row[x]);
                var c = new Vector3(v.X, v.Y, v.Z);
                c = Vector3.Lerp(new Vector3(Vector3.Dot(luma, c)), c, 1 + effects.Saturation);
                c = Vector3.Clamp(c * exposure, Vector3.Zero, Vector3.One);
                if (effects.Glow > 0 && v.W > 0)
                {
                    var glow = Vector3.Zero;
                    for (int i = -1; i <= 1; i += 2)
                    for (int j = -1; j <= 1; j += 2)
                        glow += Highlight(x + i * 2, y + j * 2) + Highlight(x + i * 4, y + j * 4) * .5f;
                    c += glow * (effects.Glow / (6 * v.W));
                }
                float dx = (2f * x + 1) / Width - 1;
                float vignette = 1 - effects.Vignette * Smooth((dx * dx + dy * dy - .18f) / 1.57f);
                colors[x] = Pack(new Vector4(c * vignette, v.W));
            }
        }
        Composite(source, source, 0, 0, Filter);
    }
}
