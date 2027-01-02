using System.Numerics;

namespace Duxel.Core;

// Shared by mesh displacement, the software rasterizer and gameplay queries.
// Keep the periods, directions and chain rule in sync with mesh_water.glsl and the browser shaders.
internal static class UiWaterWave
{
    internal static float Scale(float strength) => 1.14f * MathF.Sqrt(strength);

    internal static Vector3 Normal(Vector3 wave) => Vector3.Normalize(new Vector3(wave.X, 1, wave.Y));

    internal static Vector3 Filter(Vector2 metres, float phase, Vector3 eye, float distance, float strength,
        bool displaced, float amplitude, out float variance, out Vector2 ripples)
    {
        // The apparent size of a ripple shrinks with distance and at grazing angles.
        // Move its unresolved slope variance into the specular kernel.
        var footprint = distance / Math.Max(eye.Y, .08f);
        var bands = new Vector4(Fade(510, 1200, footprint), Fade(260, 820, footprint),
            Fade(150, 510, footprint), Fade(50, 205, footprint)) * Fade(82, 150, distance);
        float micro = Fade(9, 56, footprint);
        variance = strength * (Vector4.Dot(Vector4.One - bands * bands, new(.0028f, .0058f, .0041f, .0031f)) +
            .0015f * (1 - micro * micro));
        ripples = default;
        if (bands.X <= 0 || strength <= 0 || amplitude <= 0) return default;
        float scale = Scale(strength) * amplitude;
        if (!displaced)
        {
            // One ray step for sparse flat sheets. The short ripples only perturb the normal.
            var p = Tile(metres);
            var a = MathF.Tau * (p.X * new Vector3(5, -8, 3) + p.Y * new Vector3(2, 3, 9) +
                (phase - MathF.Floor(phase)) * new Vector3(-15, 19, -20));
            float height = Vector3.Dot(SinCos(a).Cos, new(.040f, -.025f, -.015f)) * (bands.X * scale);
            metres += new Vector2(eye.X, eye.Z) * (height / Math.Max(eye.Y, .32f));
        }
        var wave = Evaluate(metres, phase, bands * scale, micro * scale, out var swell);
        ripples = new Vector2(wave.X, wave.Y) - swell;
        return wave;

        static float Fade(float start, float end, float value)
        {
            float t = Math.Clamp((value - start) / (end - start), 0, 1);
            return 1 - t * t * (3 - 2 * t);
        }
    }

    // Returns (-dh/dx, -dh/dz, h). Band weights remove subpixel waves from shading only.
    internal static Vector3 Evaluate(Vector2 metres, float phase, Vector4 weight, float micro) =>
        Evaluate(metres, phase, weight, micro, out _);

    private static Vector3 Evaluate(Vector2 metres, float phase, Vector4 weight, float micro, out Vector2 swell)
    {
        Vector2 p = Tile(metres);
        phase -= MathF.Floor(phase);
        Vector3 ax = new(5, -8, 3), az = new(2, 3, 9);
        Vector3 bx = new(15, 21, 12), bz = new(-4, 6, 16);
        Vector3 cx = new(33, -39, 23), cz = new(3, 13, -22);
        Vector3 dx = new(53, 60, 85), dz = new(-7, 20, -26);
        Vector3 ex = new(153, 205, -243), ez = new(49, -86, 33);
        var (a, ca) = SinCos(MathF.Tau * (p.X * ax + p.Y * az + phase * new Vector3(-15, 19, -20)));
        var (b, cb) = SinCos(MathF.Tau * (p.X * bx + p.Y * bz + phase * new Vector3(-27, -31, -30)) + 1.1f * Zxy(a));
        var (c, cc) = SinCos(MathF.Tau * (p.X * cx + p.Y * cz + phase * new Vector3(-38, 43, -38)) + 1.5f * Yzx(a));
        var (d, cd) = SinCos(MathF.Tau * (p.X * dx + p.Y * dz + phase * new Vector3(-50, -55, -65)) + 1.3f * Yzx(b));
        var (e, ce) = SinCos(MathF.Tau * (p.X * ex + p.Y * ez + phase * new Vector3(-86, -103, 110))
            + (1.8f * Zxy(c) + 1.4f * Yzx(b)));
        var aa = new Vector3(.040f, -.025f, -.015f) * weight.X;
        var ab = new Vector3(.022f, -.0135f, .009f) * weight.Y;
        var ac = new Vector3(.007f, .006f, -.005f) * weight.Z;
        var ad = new Vector3(.0037f, -.0029f, .0018f) * weight.W;
        var ae = new Vector3(.00105f, -.00082f, .00056f) * micro;
        float height = Vector3.Dot(ca, aa) + Vector3.Dot(cb, ab) + Vector3.Dot(cc, ac) +
            Vector3.Dot(cd, ad) + Vector3.Dot(ce, ae);
        var se = e * ae;
        var sd = d * ad;
        var sc = c * ac + 1.8f * cc * Yzx(se);
        // Differentiate just the two longest bands for the diffuse sky response.
        var sb = b * ab;
        var broad = a * aa + ca * (1.1f * Yzx(sb));
        swell = new Vector2(Vector3.Dot(broad, ax) + Vector3.Dot(sb, bx),
            Vector3.Dot(broad, az) + Vector3.Dot(sb, bz)) * (MathF.Tau / 32);
        sb += cb * (1.3f * Zxy(sd) + 1.4f * Zxy(se));
        var sa = a * aa + ca * (1.1f * Yzx(sb) + 1.5f * Zxy(sc));
        return new((Vector3.Dot(sa, ax) + Vector3.Dot(sb, bx) + Vector3.Dot(sc, cx) +
                    Vector3.Dot(sd, dx) + Vector3.Dot(se, ex)) * (MathF.Tau / 32),
                   (Vector3.Dot(sa, az) + Vector3.Dot(sb, bz) + Vector3.Dot(sc, cz) +
                    Vector3.Dot(sd, dz) + Vector3.Dot(se, ez)) * (MathF.Tau / 32), height);

        static Vector3 Yzx(Vector3 v) => new(v.Y, v.Z, v.X);
        static Vector3 Zxy(Vector3 v) => new(v.Z, v.X, v.Y);
    }

    private static (Vector3 Sin, Vector3 Cos) SinCos(Vector3 v)
    {
        var x = MathF.SinCos(v.X);
        var y = MathF.SinCos(v.Y);
        var z = MathF.SinCos(v.Z);
        return (new(x.Sin, y.Sin, z.Sin), new(x.Cos, y.Cos, z.Cos));
    }

    private static Vector2 Tile(Vector2 metres)
    {
        var p = metres / 32;
        return new(p.X - MathF.Floor(p.X), p.Y - MathF.Floor(p.Y));
    }
}
