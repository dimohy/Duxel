using System.Numerics;

namespace Duxel.Core;

public sealed partial class UiOffscreenSurface
{
    // Mirror the material modes and lighting model of mesh.frag in a single-sample, offline pass.
    // Relief changes n, but the light grid is read in front of the smooth surface. The back of a leaf reads above itself.
    private static Vector4 Shade(Vector3 position, Vector3 n, Vector3 smooth, Vector2 uv, Vector4 tint, in UiMeshInstance instance,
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
                visibility = SunExposure(side.W);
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
        else if (instance.Shader >= UiMeshShader.Water && ray.Y > 0)
        {
            var eye = ray / Math.Max(distance, 1e-5f);
            bool refract = instance.Shader == UiMeshShader.RefractiveWater;
            float amplitude = refract ? Math.Clamp(uv.Y, 0, 1) : 1;
            var metres = instance.Shader is UiMeshShader.Water or UiMeshShader.DisturbedWater ? uv : new Vector2(position.X, position.Z);
            var wave = UiWaterWave.Filter(metres, instance.Metallic, eye, distance, instance.Roughness, refract,
                amplitude, out float variance, out var ripples);
            float strength = instance.Roughness * amplitude;
            if (instance.Shader >= UiMeshShader.RefractiveWater && Math.Abs(n.Y) > 1e-4f)
            {
                // Add slopes, not unit normals. A local crest can catch sunlight even without wind.
                wave.X += n.X / n.Y;
                wave.Y += n.Z / n.Y;
                strength = Math.Max(strength, Math.Min(1, 64 * (n.X * n.X + n.Z * n.Z)));
            }
            var normal = UiWaterWave.Normal(wave);
            float rim = Math.Max(0, 1 - eye.Y);
            rim += .81f * (1 - Math.Clamp(Vector3.Dot(eye, normal), 0, 1) - rim);
            float flash = WaterHighlight(eye, state.Light, wave, variance, rim, strength, view.Intensity);
            float sky = view.FogColor == default ? 0 : .62f * rim * rim * rim * rim * rim;
            // Near the camera, preserve the variation of sky and water colour on facets
            // outside the solar reflection. Fade before individual waves become subpixel.
            // A transparent mirror must leave the same waves as bare water. Only the
            // refractive pass computes its own contribution from the submerged image.
            float near = view.FogColor != default && !refract
                ? 1 - SmoothWater(9, 30, distance) : 0;
            float relief = 0;
            if (instance.Shader == UiMeshShader.DisturbedWater && state.Light.Y > 0 && view.Intensity > 0)
            {
                // Signed incidence shows both sides of a pressure wave. Steep water scatters
                // a little light towards the eye. A flat patch contributes exactly zero.
                var tilt = (n.Y < 0 ? -n : n) - Vector3.UnitY;
                float incidence = Vector3.Dot(tilt, state.Light - .5f * eye);
                float steep = n.X * n.X + n.Z * n.Z;
                relief = (.34f * incidence / MathF.Sqrt(.04f + incidence * incidence)
                    + .14f * steep / (.06f + steep)) * Math.Min(1, view.Intensity * 2);
            }
            if (state.Cells is { } cells && (flash > .001f || sky > .001f || near > 0 || relief != 0))
            {
                cells.Grid.Sample(cells.Data, position, Vector3.UnitY, out _, out var side);
                visibility = SunExposure(side.W);
                sky *= Math.Clamp(side.W, 0, 1);
                near *= SmoothWater(.03f, .4f, side.W);
            }
            if (sky > .001f) color = Vector3.Lerp(color, view.FogColor, sky);
            if (instance.Shader == UiMeshShader.ReflectiveWater && state.Texture is { } reflection)
            {
                var offset = new Vector2(wave.X, wave.Y) * .052f + new Vector2(eye.X, eye.Z) * (wave.Z * .015f);
                var sample = reflection.SampleClamped(uv + offset, true);
                color += (new Vector3(sample.X, sample.Y, sample.Z) - color * sample.W) * (.42f + .48f * rim);
            }
            if (visibility > 0 && view.ShadowMap.Enabled && (flash > .001f || near > 0 || relief != 0))
                visibility *= state.Shadow!.Visibility(view.ShadowMap, position, Vector3.UnitY);
            if (near > 0)
            {
                float facing = 2 * eye.Y * state.Light.Y - Vector3.Dot(eye, state.Light);
                float direct = SmoothWater(.12f, .38f, view.Intensity) * SmoothWater(.36f, .74f, facing) * visibility;
                // Only the daytime sky response smooths short crests. Keep the sun,
                // local pressure, height and night-time contrast on the original field.
                float day = SmoothWater(.20f, .48f, Vector3.Dot(view.FogColor, new(.2126f, .7152f, .0722f)));
                var skyNormal = UiWaterWave.Normal(wave - new Vector3(ripples * (.20f * day), 0));
                float shape = eye.Y - Vector3.Dot(eye, skyNormal) + .58f * wave.Z;
                float change = .25f * near * (1 - direct) * shape / MathF.Sqrt(.0169f + shape * shape);
                color = Vector3.Max(default, color + Vector3.Lerp(color, view.FogColor, .42f) * change);
            }
            if (relief != 0 && visibility > 0)
            {
                var scatter = view.LightColor * new Vector3(.55f, .88f, .93f);
                color += (scatter * Math.Max(0, relief) + color * (1.7f * Math.Min(0, relief))) * visibility;
            }
            if (flash > .001f && visibility > 0)
            {
                // Attenuate the resolved highlight. A small opening must not saturate like open sky.
                color += view.LightColor * (2 * (1 - MathF.Pow(2, -.82f * flash)) * visibility);
            }
            if (refract && uv.X > 0 && tint.W < 1 && state.Texture is { } bed)
            {
                // Trace into the submerged-only image using the same view as the water.
                const float eta = .75f;
                float cosine = Vector3.Dot(eye, normal);
                var through = -eye * eta + normal * (eta * cosine - MathF.Sqrt(1 - eta * eta * (1 - cosine * cosine)));
                float travel = Math.Max(uv.X + wave.Z, 0) / Math.Max(-through.Y, .1f);
                var hit = UiMatrix.Transform(new Vector4(position + through * travel, 1), view.ViewProjection);
                if (hit.W > 0 && Math.Abs(hit.X) <= hit.W && Math.Abs(hit.Y) <= hit.W)
                {
                    // Lose the refracted image gradually as the ray leaves the captured
                    // frustum. Scale premultiplied colour and coverage together.
                    float edge = Math.Clamp((1 - Math.Max(Math.Abs(hit.X), Math.Abs(hit.Y)) / hit.W) * 8, 0, 1);
                    var sample = bed.SampleClamped(new(.5f + .5f * hit.X / hit.W, .5f - .5f * hit.Y / hit.W), true)
                        * (edge * edge * (3 - 2 * edge));
                    float cover = sample.W * (1 - tint.W) + tint.W;
                    color = Vector3.Lerp(new(sample.X, sample.Y, sample.Z), color, tint.W) / Math.Max(cover, 1e-5f);
                    tint.W = cover;
                }
            }
        }
        var fog = Math.Max(0, distance - view.FogStart) * view.FogDensity;
        if (fog > 0) color = Vector3.Lerp(view.FogColor, color, MathF.Pow(2, -fog * fog));
        return new Vector4(color, instance.Blended ? tint.W : 1);
    }

    private static float SmoothWater(float low, float high, float value)
    {
        float t = Math.Clamp((value - low) / (high - low), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static float SunExposure(float sky)
    {
        // A thin wall's 1/16 is stored as 8/127 in the signed, normalized sky channel.
        const float closed = 8f / 127;
        return Math.Clamp((sky - closed) * (1 / (.25f - closed)), 0, 1);
    }

    private static float WaterHighlight(Vector3 eye, Vector3 light, Vector3 wave, float variance,
        float rim, float strength, float intensity)
    {
        if (strength <= 0 || light.Y <= 0 || intensity <= 0) return 0;
        var h = eye + light;
        var aim = new Vector2(h.X, h.Z) / Math.Max(h.Y, 1e-4f);
        if (aim.LengthSquared() >= .36f) return 0;
        var delta = aim - new Vector2(wave.X, wave.Y);
        float error2 = delta.LengthSquared() + 2.1f * delta.Y * delta.Y;
        float width = 1 / (.00028f + variance);
        float glow = 1 / (.014f + variance);
        float flash = (16 * .00028f * width) * MathF.Pow(2, -width * error2) +
            (.65f * .014f * glow) * MathF.Pow(2, -glow * error2);
        return flash * strength * (.78f + 3.6f * rim * rim) * Math.Min(intensity, 1.4f);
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
