using System.Numerics;

namespace Duxel.Core;

public sealed partial class UiOffscreenSurface
{
    // Mirror the material modes and lighting model of mesh.frag in a single-sample, offline pass.
    private static Vector4 Shade(Vector3 position, Vector3 n, Vector4 tint, in UiMeshInstance instance,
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
            if (view.ShadowMap.Enabled && sun > 0)
            {
                visibility = state.Shadow!.Visibility(view.ShadowMap, position, n);
                sun *= visibility;
            }
            var lit = color * (view.Ambient * (.84f + .16f * n.Y)) + direct * view.LightColor * sun;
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

    private float Visibility(in UiShadowMap sun, Vector3 position, Vector3 n)
    {
        var clip = Vector4.Transform(new Vector4(position + n * sun.NormalBias, 1), sun.ViewProjection);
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
