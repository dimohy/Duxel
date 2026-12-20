using System.Buffers.Binary;
using System.Numerics;

namespace Duxel.Core;

public readonly partial record struct UiBlockTexture
{
    /// <summary>
    /// Encode opaque RGB to BC1 or the first two channels to BC5. The sRGB option tags
    /// already-encoded RGB bytes. Use outside the frame loop. BC7 requires an offline encoder.
    /// </summary>
    public static UiBlockTexture Encode(UiImageData image, UiTextureFormat format, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (format is not (UiTextureFormat.Bc1RgbUnorm or UiTextureFormat.Bc1RgbSrgb or UiTextureFormat.Bc5Unorm))
            throw new NotSupportedException("The CPU encoder supports BC1 RGB and BC5 UNORM.");
        var (width, height, pixels) = image;
        if (pixels == null || pixels.Length != UiTextureFormat.Rgba8Unorm.ByteCount(width, height))
            throw new ArgumentException("Provide a tightly packed RGBA8 image.", nameof(image));
        bool rg = format == UiTextureFormat.Bc5Unorm;
        if (!rg)
        {
            for (int i = 3; i < pixels.Length; i += 4)
                if (pixels[i] != 255)
                    throw new ArgumentException("BC1 RGB requires opaque pixels.", nameof(image));
        }
        var bytes = GC.AllocateUninitializedArray<byte>(format.ByteCount(width, height));
        int columns = (width + 3) / 4;
        void BlockRow(int row)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Span<Vector3> rgb = stackalloc Vector3[16];
            Span<float> red = stackalloc float[16], green = stackalloc float[16];
            for (int column = 0; column < columns; column++)
            {
                for (int i = 0; i < 16; i++)
                {
                    int x = Math.Min(4 * column + i % 4, width - 1);
                    int y = Math.Min(4 * row + i / 4, height - 1);
                    int p = (y * width + x) * 4;
                    if (rg)
                    {
                        red[i] = pixels[p] / 255f;
                        green[i] = pixels[p + 1] / 255f;
                    }
                    else rgb[i] = new Vector3(pixels[p], pixels[p + 1], pixels[p + 2]) / 255;
                }
                int offset = (row * columns + column) * format.BlockBytes();
                if (rg)
                {
                    EncodeChannel(red, bytes.AsSpan(offset, 8));
                    EncodeChannel(green, bytes.AsSpan(offset + 8, 8));
                }
                else EncodeRgb(rgb, bytes.AsSpan(offset, 8));
            }
        }
        ProcessRows(width, height, cancellationToken, BlockRow);
        return new(format, width, height, bytes);
    }

    internal static void ProcessRows(int width, int height, CancellationToken token, Action<int> process)
    {
        int rows = (height + 3) / 4;
        if (OperatingSystem.IsBrowser() || width * height < 65536)
        {
            for (int y = 0; y < rows; y++) process(y);
        }
        else
        {
            Parallel.For(0, rows, new ParallelOptions { CancellationToken = token }, process);
        }
    }

    internal static Vector3 Rgb565(int n)
    {
        int r = n >> 11, g = n >> 5 & 63, b = n & 31;
        return new Vector3((r << 3) | (r >> 2), (g << 2) | (g >> 4), (b << 3) | (b >> 2)) / 255;
    }

    // BC5 consists of two independent BC4 blocks. Use all eight interpolants.
    internal static void EncodeChannel(ReadOnlySpan<float> samples, Span<byte> block)
    {
        float low = 1, high = 0;
        foreach (float value in samples)
        {
            low = Math.Min(low, value);
            high = Math.Max(high, value);
        }
        int a = (int)(high * 255 + .5f), b = (int)(low * 255 + .5f);
        ulong bits = (uint)(a | (b << 8));
        if (a > b)
        {
            float scale = 7f / (a - b);
            for (int i = 0; i < 16; i++)
            {
                int rank = Math.Clamp((int)((a - samples[i] * 255) * scale + .5f), 0, 7);
                int index = rank switch { 0 => 0, 7 => 1, _ => rank + 1 };
                bits |= (ulong)index << (16 + 3 * i);
            }
        }
        BinaryPrimitives.WriteUInt64LittleEndian(block, bits);
    }

    // Fit BC1 endpoints along the dominant color axis. A second, least-squares
    // fit uses the actual 565 palette assignments and is kept only if it improves the error.
    internal static void EncodeRgb(ReadOnlySpan<Vector3> samples, Span<byte> block)
    {
        Vector3 mean = default;
        foreach (var p in samples) mean += p;
        mean *= 1f / 16;
        Vector3 cx = default, cy = default, cz = default;
        foreach (var p in samples)
        {
            var d = p - mean;
            cx += d.X * d;
            cy += d.Y * d;
            cz += d.Z * d;
        }
        var axis = cx.X >= cy.Y && cx.X >= cz.Z ? cx : cy.Y >= cz.Z ? cy : cz;
        axis = cx * axis.X + cy * axis.Y + cz * axis.Z;
        float lo = float.MaxValue, hi = float.MinValue;
        Vector3 start = mean, end = mean;
        foreach (var p in samples)
        {
            float distance = Vector3.Dot(p - mean, axis);
            if (distance < lo) { lo = distance; start = p; }
            if (distance > hi) { hi = distance; end = p; }
        }

        float bestError = float.MaxValue;
        ulong best = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            int a = Pack(start), b = Pack(end);
            if (a < b) (a, b) = (b, a);
            ulong bits = (uint)(a | (b << 16));
            if (a == b)
            {
                if (pass == 0) best = bits;
                break;
            }
            Vector3 first = Rgb565(a), last = Rgb565(b);
            Vector3 step = (last - first) / 3;
            Vector3 projection = step / step.LengthSquared();
            float error = 0;
            int aa = 0, ab = 0, bb = 0;
            Vector3 av = default, bv = default;
            for (int i = 0; i < 16; i++)
            {
                int k = Math.Clamp((int)(Vector3.Dot(samples[i] - first, projection) + .5f), 0, 3);
                int index = k switch { 0 => 0, 3 => 1, _ => k + 1 };
                bits |= (ulong)index << (32 + 2 * i);
                error += Vector3.DistanceSquared(samples[i], first + step * k);
                if (pass != 0) continue;
                int j = 3 - k;
                aa += j * j;
                ab += j * k;
                bb += k * k;
                av += j * samples[i];
                bv += k * samples[i];
            }
            if (error < bestError) { bestError = error; best = bits; }
            int det = aa * bb - ab * ab;
            if (det == 0) break;
            start = (bb * av - ab * bv) * (3f / det);
            end = (aa * bv - ab * av) * (3f / det);
        }
        BinaryPrimitives.WriteUInt64LittleEndian(block, best);

        static int Pack(Vector3 p)
        {
            p = Vector3.Clamp(p, Vector3.Zero, Vector3.One);
            return ((int)(p.X * 31 + .5f) << 11) | ((int)(p.Y * 63 + .5f) << 5) | (int)(p.Z * 31 + .5f);
        }
    }
}
