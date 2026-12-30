using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Wasm;

namespace Duxel.Core;

/// <summary>
/// Soft, additive diffusion of bright areas on an sRGB offscreen surface. The threshold is in
/// linear light, and radius is the approximate standard deviation in physical pixels. The
/// original alpha and depth are preserved. Reuse one instance across surfaces and frames.
/// </summary>
public sealed class UiBloom
{
    public float Threshold { get; }
    public float Radius { get; }
    public float Strength { get; }

    public UiBloom(float threshold = .5f, float radius = 20f, float strength = .25f)
    {
        if (!(threshold is >= 0 and <= 1)) throw new ArgumentOutOfRangeException(nameof(threshold));
        if (!(radius is >= 1 and <= 512)) throw new ArgumentOutOfRangeException(nameof(radius));
        if (!(strength is >= 0 and <= 4)) throw new ArgumentOutOfRangeException(nameof(strength));
        (Threshold, Radius, Strength) = (threshold, radius, strength);
    }

    public void Apply(UiOffscreenSurface surface, bool parallel = true)
    {
        ArgumentNullException.ThrowIfNull(surface);
        if (Strength == 0 || Threshold == 1) return;
        int width = surface.Width, height = surface.Height;
        int step = Radius >= 8 ? 4 : Radius >= 4 ? 2 : 1;
        int w = (width + step - 1) / step, h = (height + step - 1) / step;
        int length = checked(w * h);
        var pool = ArrayPool<Vector3>.Shared;
        var light = pool.Rent(length);
        var temp = pool.Rent(length);
        try
        {
            // Give each thread enough pixels to be worth waking it.
            void Split(int count, int pixels, Action<int> action)
            {
                int parts = parallel && !OperatingSystem.IsBrowser() ? Math.Clamp(count * pixels >> 17, 1, count) : 1;
                if (parts == 1) Part(0);
                else Parallel.For(0, parts, Part);

                void Part(int part)
                {
                    int end = (int)((long)count * (part + 1) / parts);
                    for (int i = (int)((long)count * part / parts); i < end; i++) action(i);
                }
            }

            // The brightest channel decides how much of a pixel's light spreads.
            var gains = new float[256];
            int bright = 256;
            while (bright > 0 && UiSrgb.Decode((byte)(bright - 1)) is var peak && peak > Threshold)
                gains[--bright] = (peak - Threshold) / peak;
            if (bright > byte.MaxValue) return;
            // The pinned WASM compiler predates dotnet/runtime#140020.
            var cutoff = PackedSimd.IsSupported ? PackedSimd.Splat((byte)bright) : Vector128.Create((byte)bright);
            // Threshold first so a small, bright point under one sample still contributes.
            Split(h, step * width, y =>
                Collect(surface.Colors, width, y * step, Math.Min(height, (y + 1) * step), step, gains, cutoff, light.AsSpan(y * w, w)));

            // Three sliding boxes approximate a Gaussian.
            const int strip = 64;
            float sigma = Radius / step;
            int low = (int)(MathF.Sqrt(sigma * sigma + .25f) - .5f);
            int larger = (int)MathF.Round(3 * (sigma * sigma - low * (low + 1)) / (2 * (low + 1)));
            for (int pass = 0; pass < 3; pass++)
            {
                int r = low + (pass < larger ? 1 : 0);
                if (r == 0) continue;
                Split(h, w, y => BlurRow(light.AsSpan(y * w, w), temp.AsSpan(y * w, w), r));
                Split((w + strip - 1) / strip, strip * h, i => BlurColumns(temp, light, w, h, i * strip, Math.Min(w, (i + 1) * strip), r));
            }

            Split(h, step * width, y => Spread(light.AsSpan(y * w, w), light.AsSpan(Math.Min(y + 1, h - 1) * w, w), step, surface.Colors,
                width, y == 0 ? 0 : y * step + step / 2, y == h - 1 ? height : Math.Min(height, (y + 1) * step + step / 2)));
        }
        finally
        {
            pool.Return(light);
            pool.Return(temp);
        }
    }

    /// <summary>Average the light above the threshold in one row of cells.</summary>
    private static void Collect(ReadOnlySpan<UiColor> pixels, int width, int top, int bottom, int step, float[] gains, Vector128<byte> cutoff, Span<Vector3> light)
    {
        const int block = 16;
        light.Clear();
        for (int left = 0; left < width; left += block)
        {
            int right = Math.Min(left + block, width);
            // Most blocks have no bright pixel at all.
            if (right - left == block && !AnyBright(pixels, width, left, top, bottom, cutoff)) continue;
            for (int x = left; x < right; x += step)
            {
                var sum = Vector3.Zero;
                int end = Math.Min(x + step, right);
                for (int y = top; y < bottom; y++)
                    foreach (var pixel in pixels[(y * width + x)..(y * width + end)])
                    {
                        uint p = pixel.Rgba;
                        float gain = gains[Math.Max((byte)p, Math.Max((byte)(p >> 8), (byte)(p >> 16)))];
                        if (gain > 0) sum += UiSrgb.Decode(p) * (gain * ((p >> 24) / 255f));
                    }
                light[x / step] = sum / ((end - x) * (bottom - top));
            }
        }
    }

    private static bool AnyBright(ReadOnlySpan<UiColor> pixels, int width, int left, int top, int bottom, Vector128<byte> cutoff)
    {
        var peak = Vector128<byte>.Zero;
        for (int y = top; y < bottom; y++)
        {
            var line = MemoryMarshal.AsBytes(pixels.Slice(y * width + left, 16));
            peak = Vector128.Max(peak, Vector128.Max(
                Vector128.Max(Vector128.Create(line), Vector128.Create(line[16..])),
                Vector128.Max(Vector128.Create(line[32..]), Vector128.Create(line[48..]))));
        }
        return Vector128.GreaterThanOrEqualAny(peak & Vector128.Create(0xffffffu).AsByte(), cutoff);
    }

    private static void BlurRow(ReadOnlySpan<Vector3> row, Span<Vector3> result, int r)
    {
        int last = row.Length - 1;
        Vector3 sum = row[0] * (r + 1);
        for (int i = 1; i <= r; ++i) sum += row[Math.Min(i, last)];
        float gain = 1f / (2 * r + 1);
        for (int x = 0; x < row.Length; ++x)
        {
            result[x] = sum * gain;
            sum += row[Math.Min(last, x + r + 1)] - row[Math.Max(0, x - r)];
        }
    }

    /// <summary>The same downwards, for a strip of columns at once.</summary>
    private static void BlurColumns(Vector3[] source, Vector3[] result, int width, int height, int left, int right, int r)
    {
        ReadOnlySpan<float> Line(int y) =>
            MemoryMarshal.Cast<Vector3, float>(source.AsSpan(Math.Clamp(y, 0, height - 1) * width + left, right - left));
        // Whole vectors, the last one with unused lanes.
        int size = Vector<float>.Count, count = (right - left) * 3;
        Span<Vector<float>> sums = stackalloc Vector<float>[(count + size - 1) / size];
        for (int i = 0; i < sums.Length; i++)
        {
            sums[i] = Load(Line(0), i * size) * (r + 1);
            for (int k = 1; k <= r; ++k) sums[i] += Load(Line(k), i * size);
        }
        float gain = 1f / (2 * r + 1);
        for (int y = 0; y < height; ++y)
        {
            var below = Line(y + r + 1);
            var above = Line(y - r);
            var target = MemoryMarshal.Cast<Vector3, float>(result.AsSpan(y * width + left, right - left));
            for (int i = 0; i < sums.Length; i++)
            {
                var value = sums[i] * gain;
                if ((i + 1) * size <= count) value.CopyTo(target[(i * size)..]);
                else for (int k = i * size; k < count; k++) target[k] = value[k - i * size];
                sums[i] += Load(below, i * size) - Load(above, i * size);
            }
        }
    }

    private static Vector<float> Load(ReadOnlySpan<float> values, int start)
    {
        if (start + Vector<float>.Count <= values.Length) return new(values[start..]);
        Span<float> rest = stackalloc float[Vector<float>.Count];
        values[start..].CopyTo(rest);
        return new(rest);
    }

    /// <summary>Add light to the pixel rows between the centers of two rows of cells.</summary>
    private void Spread(ReadOnlySpan<Vector3> upper, ReadOnlySpan<Vector3> lower, int step, Span<UiColor> pixels, int width, int top, int bottom)
    {
        var buffer = ArrayPool<Vector3>.Shared.Rent(2 * width);
        try
        {
            var above = buffer.AsSpan(0, width);
            var below = buffer.AsSpan(width, width);
            for (int x = 0; x < width; x++)
            {
                float u = MathF.Max(0, (x + .5f) / step - .5f);
                int c = (int)u, d = Math.Min(c + 1, upper.Length - 1);
                above[x] = Vector3.Lerp(upper[c], upper[d], u - c);
                below[x] = Vector3.Lerp(lower[c], lower[d], u - c);
            }
            for (int y = top; y < bottom; y++)
            {
                float v = MathF.Max(0, (y + .5f) / step - .5f);
                v -= (int)v;
                var row = pixels.Slice(y * width, width);
                for (int x = 0; x < width; x++)
                {
                    var glow = Vector3.Lerp(above[x], below[x], v) * Strength;
                    uint p = row[x].Rgba;
                    if (MathF.Max(glow.X, MathF.Max(glow.Y, glow.Z)) < UiSrgb.Least || (p >> 24) == 0) continue;
                    row[x] = new UiColor(Add((byte)p, glow.X), Add((byte)(p >> 8), glow.Y),
                        Add((byte)(p >> 16), glow.Z), (byte)(p >> 24));
                }
            }
        }
        finally { ArrayPool<Vector3>.Shared.Return(buffer); }
    }

    private static byte Add(byte channel, float amount) => amount <= 0 ? channel :
        UiSrgb.Encode(UiSrgb.Decode(channel) + amount);
}
