using static Duxel.Core.UiBlockTexture;
using System.Numerics;

namespace Duxel.Core;

/// <summary>Opaque base color, tangent-space normal XY and linear occlusion/roughness/metallic maps.</summary>
public sealed record UiBlockMaterial(UiBlockTexture BaseColor, UiBlockTexture Normal, UiBlockTexture Arm);

public sealed partial class UiTsncTextureSet
{
    /// <summary>
    /// Decode and compress one 4 × 4 tile at a time. Trades a lossy load-time conversion for
    /// fixed-function BC sampling and avoids allocating full-resolution RGBA images.
    /// </summary>
    public UiBlockMaterial TranscodeAtLoad(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int width = _planes.Max(p => p.Width), height = _planes.Max(p => p.Height);
        var bytes = GC.AllocateUninitializedArray<byte>(UiTextureFormat.Bc1RgbUnorm.ByteCount(width, height) * 4);
        EncodeBlocks(width, height, bytes, cancellationToken);
        return BlockMaps(width, height, bytes);
    }

    private static UiBlockMaterial BlockMaps(int width, int height, Memory<byte> bytes)
    {
        const UiTextureFormat rgb = UiTextureFormat.Bc1RgbUnorm;
        int length = bytes.Length / 4;
        return new(new(rgb, width, height, bytes[..length]),
            new(UiTextureFormat.Bc5Unorm, width, height, bytes.Slice(length, length * 2)),
            new(rgb, width, height, bytes[^length..]));
    }

    private void EncodeBlocks(int width, int height, byte[] bytes, CancellationToken cancellationToken)
    {
        int columns = (width + 3) / 4;
        int length = bytes.Length / 4;

        void BlockRow(int row)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Span<float> tile = stackalloc float[16 * 9];
            Span<Vector3> baseRgb = stackalloc Vector3[16], properties = stackalloc Vector3[16];
            Span<float> nx = stackalloc float[16], ny = stackalloc float[16];
            for (int column = 0; column < columns; column++)
            {
                DecodeTile(4 * column, 4 * row, width, height, tile);
                for (int i = 0; i < 16; i++)
                {
                    var output = tile[(9 * i)..];
                    baseRgb[i] = new(output);
                    nx[i] = output[3];
                    ny[i] = output[4];
                    properties[i] = new(output[6..]);
                }
                int offset = 8 * (row * columns + column);
                EncodeRgb(baseRgb, bytes.AsSpan(offset, 8));
                EncodeChannel(nx, bytes.AsSpan(length + 2 * offset, 8));
                EncodeChannel(ny, bytes.AsSpan(length + 2 * offset + 8, 8));
                EncodeRgb(properties, bytes.AsSpan(3 * length + offset, 8));
            }
        }

        ProcessRows(width, height, cancellationToken, BlockRow);
    }
}
