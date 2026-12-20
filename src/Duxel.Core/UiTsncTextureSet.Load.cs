using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using static Duxel.Core.UiBlockTexture;

namespace Duxel.Core;

public sealed partial class UiTsncTextureSet
{
    /// <summary>
    /// Decode once for devices without BC or for workloads limited by shader cost.
    /// Use a lower mip on memory-constrained devices. Call outside the render loop.
    /// </summary>
    public UiDecodedMaterial DecodeAtLoad(bool baseColorOnly = false, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int width = _planes.Max(p => p.Width), height = _planes.Max(p => p.Height);
        int length = UiTextureFormat.Rgba8Unorm.ByteCount(width, height);
        var color = GC.AllocateUninitializedArray<byte>(length);
        var normal = baseColorOnly ? null : GC.AllocateUninitializedArray<byte>(length);
        var arm = baseColorOnly ? null : GC.AllocateUninitializedArray<byte>(length);

        void BlockRow(int row)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Span<float> tile = stackalloc float[16 * 9];
            for (int left = 0; left < width; left += 4)
            {
                DecodeTile(left, row * 4, width, height, tile);
                for (int dy = 0; dy < 4 && row * 4 + dy < height; dy++)
                for (int dx = 0; dx < 4 && left + dx < width; dx++)
                {
                    int pixel = ((row * 4 + dy) * width + left + dx) * 4;
                    var rgb = tile[((4 * dy + dx) * 9)..];
                    WriteRgb(color, pixel, rgb);
                    if (normal == null) continue;
                    WriteRgb(normal, pixel, rgb[3..]);
                    WriteRgb(arm!, pixel, rgb[6..]);
                }
            }
        }

        ProcessRows(width, height, cancellationToken, BlockRow);
        return new(new(width, height, color), normal == null ? null : new(width, height, normal),
            arm == null ? null : new(width, height, arm));
    }

    // A typical bundle has two full and two half-resolution surfaces. Reuse the
    // BC1 palette of each full block and the 4 × 4 filter footprint of each half-size block.
    private void DecodeTile(int x, int y, int width, int height, Span<float> tile)
    {
        Span<Vector3> latent = stackalloc Vector3[16 * 4];
        Span<Vector3> samples = stackalloc Vector3[16];
        for (int k = 0; k < 4; k++)
        {
            ref readonly var p = ref _planes[k];
            if (p.Width == width && p.Height == height && x + 4 <= width && y + 4 <= height)
            {
                var data = p.Blocks.Span.Slice((y / 4 * ((width + 3) / 4) + x / 4) * 8, 8);
                int a = BinaryPrimitives.ReadUInt16LittleEndian(data), b = BinaryPrimitives.ReadUInt16LittleEndian(data[2..]);
                samples[0] = Rgb565(a);
                samples[1] = Rgb565(b);
                samples[2] = a > b ? (2 * samples[0] + samples[1]) / 3 : (samples[0] + samples[1]) / 2;
                samples[3] = a > b ? (samples[0] + 2 * samples[1]) / 3 : Vector3.Zero;
                uint indices = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
                for (int i = 0; i < 16; i++, indices >>= 2)
                    latent[4 * i + k] = samples[(int)(indices & 3)];
            }
            else if (p.Width * 2 == width && p.Height * 2 == height && x + 4 <= width && y + 4 <= height)
            {
                for (int i = 0; i < 16; i++)
                    samples[i] = Texel(p, Math.Clamp(x / 2 + i % 4 - 1, 0, p.Width - 1),
                        Math.Clamp(y / 2 + i / 4 - 1, 0, p.Height - 1));
                for (int i = 0; i < 16; i++)
                {
                    int index = ((i % 4 + 1) / 2) + 4 * ((i / 4 + 1) / 2);
                    float u = (i & 1) == 0 ? .75f : .25f, v = (i & 4) == 0 ? .75f : .25f;
                    latent[4 * i + k] = Vector3.Lerp(Vector3.Lerp(samples[index], samples[index + 1], u),
                        Vector3.Lerp(samples[index + 4], samples[index + 5], u), v);
                }
            }
            else
            {
                for (int i = 0; i < 16; i++)
                    latent[4 * i + k] = Sample(p, (Math.Min(width - 1, x + i % 4) + .5f) / width,
                        (Math.Min(height - 1, y + i / 4) + .5f) / height);
            }
        }
        var input = MemoryMarshal.Cast<Vector3, float>(latent);
        for (int i = 0; i < 16; i++) Decoder.Decode(input.Slice(12 * i, 12), tile.Slice(9 * i, 9));
    }

    private static void WriteRgb(byte[] bytes, int pixel, ReadOnlySpan<float> rgb)
    {
        bytes[pixel] = (byte)(rgb[0] * 255 + .5f);
        bytes[pixel + 1] = (byte)(rgb[1] * 255 + .5f);
        bytes[pixel + 2] = (byte)(rgb[2] * 255 + .5f);
        bytes[pixel + 3] = 255;
    }

    private static Vector3 Sample(in UiBlockTexture p, float u, float v)
    {
        float x = Math.Clamp(u * p.Width - .5f, 0, p.Width - 1);
        float y = Math.Clamp(v * p.Height - .5f, 0, p.Height - 1);
        int left = (int)x, top = (int)y;
        Vector3 a = Texel(p, left, top);
        if (x == left && y == top) return a;
        int right = Math.Min(p.Width - 1, left + 1), bottom = Math.Min(p.Height - 1, top + 1);
        return Vector3.Lerp(Vector3.Lerp(a, Texel(p, right, top), x - left),
            Vector3.Lerp(Texel(p, left, bottom), Texel(p, right, bottom), x - left), y - top);
    }

    private static Vector3 Texel(in UiBlockTexture p, int x, int y)
    {
        int block = (y / 4 * ((p.Width + 3) / 4) + x / 4) * 8;
        var data = p.Blocks.Span.Slice(block, 8);
        int a = BinaryPrimitives.ReadUInt16LittleEndian(data), b = BinaryPrimitives.ReadUInt16LittleEndian(data[2..]);
        // BC1 RGB uses opaque black for the fourth entry of a three-color block.
        int index = (data[4 + (y & 3)] >> ((x & 3) * 2)) & 3;
        return index switch
        {
            0 => Rgb565(a),
            1 => Rgb565(b),
            2 => a > b ? (2 * Rgb565(a) + Rgb565(b)) / 3 : (Rgb565(a) + Rgb565(b)) / 2,
            _ => a > b ? (Rgb565(a) + 2 * Rgb565(b)) / 3 : Vector3.Zero
        };
    }
}

/// <summary>RGBA8 results of decoding a TSNC material before rendering.</summary>
public sealed class UiDecodedMaterial
{
    public UiImageData BaseColor { get; }
    public UiImageData? Normal { get; }
    public UiImageData? Arm { get; }

    internal UiDecodedMaterial(UiImageData color, UiImageData? normal, UiImageData? arm)
        => (BaseColor, Normal, Arm) = (color, normal, arm);
}
