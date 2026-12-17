using System.Buffers;
using System.Numerics;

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
        try
        {
            bool threaded = parallel && !OperatingSystem.IsBrowser() && Environment.ProcessorCount > 1 &&
                width * height >= 65536;
            void Rows(int count, Action<int> action)
            {
                if (threaded) Parallel.For(0, count, action);
                else for (int i = 0; i < count; ++i) action(i);
            }

            // Threshold first so a small, bright point under one sample still contributes.
            Rows(h, y =>
            {
                var pixels = surface.Colors;
                for (int x = 0; x < w; x++)
                {
                    var sum = Vector3.Zero;
                    int x1 = Math.Min(width, (x + 1) * step), y1 = Math.Min(height, (y + 1) * step);
                    for (int j = y * step; j < y1; j++)
                    for (int i = x * step; i < x1; i++)
                    {
                        uint p = pixels[j * width + i].Rgba;
                        var rgb = UiSrgb.Decode(p);
                        float peak = MathF.Max(rgb.X, MathF.Max(rgb.Y, rgb.Z));
                        if (peak > Threshold) sum += rgb * ((peak - Threshold) / peak * ((p >> 24) / 255f));
                    }
                    light[y * w + x] = sum / ((x1 - x * step) * (y1 - y * step));
                }
            });

            // Three sliding boxes approximate a Gaussian. Transpose on each pass for contiguous reads.
            var temp = pool.Rent(length);
            try
            {
                float sigma = Radius / step;
                int low = (int)(MathF.Sqrt(sigma * sigma + .25f) - .5f);
                int larger = (int)MathF.Round(3 * (sigma * sigma - low * (low + 1)) / (2 * (low + 1)));
                for (int pass = 0; pass < 3; pass++)
                {
                    int r = low + (pass < larger ? 1 : 0);
                    if (r == 0) continue;
                    Rows(h, y => BlurRow(light, temp, w, h, y, r));
                    Rows(w, x => BlurRow(temp, light, h, w, x, r));
                }
            }
            finally { pool.Return(temp); }

            Rows(height, y =>
            {
                float v = MathF.Max(0, (y + .5f) / step - .5f);
                int a = (int)v * w, b = Math.Min(a + w, length - w);
                var row = surface.Colors.Slice(y * width, width);
                for (int x = 0; x < width; x++)
                {
                    uint p = row[x].Rgba;
                    if ((p >> 24) == 0) continue;
                    float u = MathF.Max(0, (x + .5f) / step - .5f);
                    int c = (int)u, d = Math.Min(c + 1, w - 1);
                    var glow = Vector3.Lerp(Vector3.Lerp(light[a + c], light[a + d], u - c),
                        Vector3.Lerp(light[b + c], light[b + d], u - c), v - (int)v) * Strength;
                    row[x] = new UiColor(Add((byte)p, glow.X), Add((byte)(p >> 8), glow.Y),
                        Add((byte)(p >> 16), glow.Z), (byte)(p >> 24));
                }
            });
        }
        finally { pool.Return(light); }
    }

    private static byte Add(byte channel, float amount) => amount <= 0 ? channel :
        UiSrgb.Encode(UiSrgb.Decode(channel) + amount);

    private static void BlurRow(Vector3[] source, Vector3[] transposed, int width, int height, int y, int r)
    {
        var row = source.AsSpan(y * width, width);
        Vector3 sum = row[0] * (r + 1);
        for (int i = 1; i <= r; ++i) sum += row[Math.Min(i, width - 1)];
        float gain = 1f / (2 * r + 1);
        for (int x = 0; x < width; ++x)
        {
            transposed[x * height + y] = sum * gain;
            sum += row[Math.Min(width - 1, x + r + 1)] - row[Math.Max(0, x - r)];
        }
    }
}
