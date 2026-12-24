using System.Numerics;

namespace Duxel.Core;

/// <summary>Conversions between straight sRGB and linear light. Values are bounded to the display gamut.</summary>
public static class UiSrgb
{
    private static readonly float[] Linear = Enumerable.Range(0, 256)
        .Select(i => i <= 10 ? i / (255f * 12.92f) : MathF.Pow((i / 255f + .055f) / 1.055f, 2.4f)).ToArray();

    // Table precision also preserves every original byte through a zero-gain round trip.
    private const int Scale = 32768;
    private static readonly byte[] Srgb = Enumerable.Range(0, Scale + 1).Select(i =>
    {
        float x = i / (float)Scale;
        return (byte)MathF.Round(255 * DisplayChannel(x));
    }).ToArray();

    /// <summary>Less light than this never changes a byte that it is added to.</summary>
    internal static readonly float Least = Enumerable.Range(1, Scale).Where(i => Srgb[i] > Srgb[i - 1])
        .Min(i => (i - .5f) / Scale - Linear[Srgb[i - 1]]) * .99f;

    internal static float DisplayChannel(float x) =>
        x <= .0031308f ? 12.92f * x : 1.055f * MathF.Pow(x, 1f / 2.4f) - .055f;

    public static Vector3 ToLinear(Vector3 srgb) => new(FromUnit(srgb.X), FromUnit(srgb.Y), FromUnit(srgb.Z));

    public static Vector3 ToDisplay(Vector3 linear) =>
        new Vector3(Encode(linear.X), Encode(linear.Y), Encode(linear.Z)) / 255f;

    private static float FromUnit(float channel)
    {
        float index = (channel > 0 ? Math.Min(channel, 1) : 0) * 255;
        int i = (int)index;
        return i >= 255 ? 1 : Linear[i] + (index - i) * (Linear[i + 1] - Linear[i]);
    }

    internal static float Decode(byte channel) => Linear[channel];
    internal static byte Encode(float channel) => Srgb[(int)((channel > 0 ? Math.Min(channel, 1) : 0) * Scale + .5f)];
    internal static Vector3 Decode(uint p) => new(Linear[(byte)p], Linear[(byte)(p >> 8)], Linear[(byte)(p >> 16)]);
}

public sealed partial class UiOffscreenSurface
{
    /// <summary>Resolve an integer supersampled image in linear light. Input and output use straight
    /// sRGB and linear alpha. Keep the nearest covered sample's depth and discard invisible RGB.</summary>
    public void Resolve(UiOffscreenSurface source, bool parallel = true)
    {
        ArgumentNullException.ThrowIfNull(source);
        int scale = source.Width / Width;
        if (scale is < 2 or > 8 || source.Width % Width != 0 || source.Height % Height != 0 ||
            source.Height / Height != scale)
            throw new ArgumentException("Use the same integer scale from 2 to 8 on both axes.", nameof(source));

        int samples = scale * scale;
        void Row(int y)
        {
            var pixels = source.Colors;
            var depths = source.Depth;
            int first = y * source.Width * scale;
            var row = Colors.Slice(y * Width, Width);
            var distances = Depth.Slice(y * Width, Width);
            for (int x = 0; x < Width; x++, first += scale)
            {
                Vector3 total = default;
                int coverage = 0;
                float nearest = 1;
                for (int dy = 0; dy < scale; ++dy)
                for (int dx = 0; dx < scale; ++dx)
                {
                    int index = first + dy * source.Width + dx;
                    uint p = pixels[index].Rgba;
                    int alpha = (byte)(p >> 24);
                    if (alpha == 0) continue;
                    total += UiSrgb.Decode(p) * alpha;
                    coverage += alpha;
                    nearest = Math.Min(nearest, depths[index]);
                }
                distances[x] = nearest;
                if (coverage == 0)
                {
                    row[x] = default;
                    continue;
                }
                total /= coverage;
                row[x] = new(UiSrgb.Encode(total.X), UiSrgb.Encode(total.Y), UiSrgb.Encode(total.Z),
                    (byte)((coverage + samples / 2) / samples));
            }
        }

        if (parallel && !OperatingSystem.IsBrowser() && Environment.ProcessorCount > 1 && Width * Height >= 65536)
            Parallel.For(0, Height, Row);
        else
            for (int y = 0; y < Height; y++) Row(y);
    }
}
