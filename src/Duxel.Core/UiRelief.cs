using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Duxel.Core;

/// <summary>Orthographic, screen-space shadows for layered RGBA8 surfaces. Depth is near 0, far 1.
/// Only the visible surface casts. Use one instance per concurrent renderer to reuse the shadow map.</summary>
public sealed class UiRelief
{
    // The largest packed color without alpha.
    private const uint Transparent = 0xffffff;
    private float[] _map = [];
    private float[] _tileMin = [];

    /// <param name="target">Opaque cutouts write depth. Transparent texels neither cast nor receive.</param>
    /// <param name="cast">Offset in pixels of a near-plane shadow on the far plane.</param>
    /// <param name="opacity">Maximum attenuation in display space. Alpha and depth are preserved.</param>
    /// <param name="radius">Radius of the percentage-closer filter in shadow texels.</param>
    /// <param name="parallel">Allow independent receiver rows to run concurrently.</param>
    /// <param name="bias">Suppress shadows between near-coplanar layers in normalized depth.</param>
    public void Shade(UiOffscreenSurface target, Vector2 cast, float opacity = .35f, int radius = 2,
        bool parallel = true, float bias = 0)
    {
        ArgumentNullException.ThrowIfNull(target);
        int w = target.Width, h = target.Height;
        if (!float.IsFinite(cast.X) || !float.IsFinite(cast.Y) ||
            MathF.Abs(cast.X) > w || MathF.Abs(cast.Y) > h)
            throw new ArgumentOutOfRangeException(nameof(cast));
        if (!(opacity is >= 0 and <= 1)) throw new ArgumentOutOfRangeException(nameof(opacity));
        if (!(bias is >= 0 and <= 1)) throw new ArgumentOutOfRangeException(nameof(bias));
        if ((uint)radius > 8) throw new ArgumentOutOfRangeException(nameof(radius));
        if (cast == Vector2.Zero || opacity == 0) return;
        int border = radius + 1;
        int pitch = checked(w + (int)MathF.Ceiling(MathF.Abs(cast.X)) + border * 2);
        int rows = checked(h + (int)MathF.Ceiling(MathF.Abs(cast.Y)) + border * 2);
        // The filter reads whole vectors, and the last one can end behind the map.
        int count = checked(rows * pitch + Vector<float>.Count);
        if (_map.Length < count) _map = new float[count];
        var map = _map;
        Array.Fill(map, 1f, 0, count);
        float ox = border - Math.Min(0, cast.X) + .5f, oy = border - Math.Min(0, cast.Y) + .5f;

        // One filter footprint spans at most four 16x16 tiles. Skip all comparison
        // samples on flat regions if even the nearest tap cannot cast on the receiver.
        int stride = (pitch + 15) >> 4;
        int tiles = checked(stride * ((rows + 15) >> 4));
        if (_tileMin.Length < tiles) _tileMin = new float[tiles];
        var nearest = _tileMin;
        Array.Fill(nearest, 1f, 0, tiles);

        // A single writer keeps the reduction deterministic even when many layers overlap.
        var pixels = MemoryMarshal.Cast<UiColor, uint>(target.Colors);
        for (int y = 0; y < h; y++)
        {
            var depths = target.Depth.Slice(y * w, w);
            var line = pixels.Slice(y * w, w);
            for (int x = 0, run; x < w; x += run)
            {
                float z = depths[x];
                if (!(z >= 0 && z <= 1))
                    throw new ArgumentException("Depth must be finite and normalized.", nameof(target));
                // Layers are mostly flat, and pixels of the same depth move by the same distance.
                run = x + 1 < w && depths[x + 1] == z ? SameDepth(depths[x..]) : 1;
                if (z == 1) continue;
                int u = x + (int)(ox + cast.X * (1 - z)), v = y + (int)(oy + cast.Y * (1 - z));
                int p = u + v * pitch, tile = (u >> 4) + (v >> 4) * stride;
                if (run == 1)
                {
                    if (line[x] <= Transparent) continue;
                    map[p] = Math.Min(map[p], z);
                    nearest[tile] = Math.Min(nearest[tile], z);
                    continue;
                }
                Lower(map.AsSpan(p, run), line.Slice(x, run), z);
                // Transparent pixels count here too. That costs a comparison later, not a shadow.
                for (int last = tile + ((u & 15) + run - 1 >> 4); tile <= last; tile++)
                    nearest[tile] = Math.Min(nearest[tile], z);
            }
        }

        int side = radius * 2 + 1;
        float scale = 256 * opacity / (side * side);
        // The lanes of each row's last vector that belong to the filter.
        Span<int> lanes = stackalloc int[Vector<int>.Count];
        lanes[..((side - 1) % lanes.Length + 1)].Fill(-1);
        var tail = new Vector<int>(lanes);
        void ShadeRow(int y)
        {
            var line = target.Colors.Slice(y * w, w);
            var z = target.Depth.Slice(y * w, w);
            for (int x = 0; x < w; ++x)
            {
                uint c = line[x].Rgba;
                if (c >> 24 == 0 || z[x] == 0) continue;
                float d = z[x];
                int u = x + (int)(ox + cast.X * (1 - d)), v = y + (int)(oy + cast.Y * (1 - d));
                int l = (u - radius) >> 4, r = (u + radius) >> 4;
                int t = ((v - radius) >> 4) * stride, b = ((v + radius) >> 4) * stride;
                d -= bias;
                if (nearest[t+l] >= d && nearest[t+r] >= d && nearest[b+l] >= d && nearest[b+r] >= d)
                {
                    // The next pixels of the same depth look at the same tiles.
                    int end = Math.Min(w, x + 16 - Math.Max((u - radius) & 15, (u + radius) & 15));
                    while (x + 1 < end && z[x + 1] == z[x]) ++x;
                    continue;
                }
                int blocked = Below(ref map[u - radius + (v - radius) * pitch], pitch, side, tail, d);
                if (blocked == 0) continue;
                uint gain = 256 - (uint)(blocked * scale + .5f);
                uint rb = (((c & 0xff00ff) * gain + 0x800080) >> 8) & 0xff00ff;
                uint g = (((c & 0xff00) * gain + 0x8000) >> 8) & 0xff00;
                line[x] = new UiColor((c & 0xff000000) | rb | g);
            }
        }
        if (parallel && !OperatingSystem.IsBrowser() && Environment.ProcessorCount > 1 && pixels.Length >= 65536)
            Parallel.For(0, h, ShadeRow);
        else
            for (int y = 0; y < h; ++y) ShadeRow(y);
    }

    /// <summary>How many values at the start are the same.</summary>
    private static int SameDepth(ReadOnlySpan<float> depths)
    {
        int run = 1;
        var first = new Vector<float>(depths[0]);
        while (run + Vector<float>.Count <= depths.Length && Vector.EqualsAll(new Vector<float>(depths[run..]), first))
            run += Vector<float>.Count;
        while (run < depths.Length && depths[run] == depths[0]) run++;
        return run;
    }

    /// <summary>Move the texels below visible pixels up to a depth.</summary>
    private static void Lower(Span<float> texels, ReadOnlySpan<uint> pixels, float z)
    {
        int i = 0;
        for (; i + Vector<float>.Count <= texels.Length; i += Vector<float>.Count)
        {
            var old = new Vector<float>(texels[i..]);
            var visible = Vector.GreaterThan(new Vector<uint>(pixels[i..]), new Vector<uint>(Transparent));
            Vector.ConditionalSelect(Vector.AsVectorInt32(visible), Vector.Min(old, new Vector<float>(z)), old).CopyTo(texels[i..]);
        }
        for (; i < texels.Length; i++)
            if (pixels[i] > Transparent) texels[i] = Math.Min(texels[i], z);
    }

    /// <summary>Count the texels of a square that are nearer than a depth.</summary>
    private static int Below(ref float corner, int pitch, int side, Vector<int> tail, float depth)
    {
        int count = 0;
        var level = new Vector<float>(depth);
        for (int column = 0; column < side; column += Vector<float>.Count)
        {
            var nearer = Vector<int>.Zero;
            for (int row = 0; row < side; row++)
                nearer -= Vector.LessThan(Vector.LoadUnsafe(ref Unsafe.Add(ref corner, row * pitch + column)), level);
            count += Vector.Sum(column + Vector<float>.Count < side ? nearer : nearer & tail);
        }
        return count;
    }
}
