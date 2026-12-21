using static Duxel.Core.UiBlockTexture;
using System.Numerics;

namespace Duxel.Core;

/// <summary>Opaque base color, tangent-space normal XY and linear occlusion/roughness/metallic maps.</summary>
public sealed record UiBlockMaterial(UiBlockTexture BaseColor, UiBlockTexture Normal, UiBlockTexture Arm)
{
    /// <summary>When set, all four maps are linear RG pairs. BaseColor and Arm hold only their first two components.</summary>
    public UiBlockTexture? BlueMetallic { get; init; }
}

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

    /// <summary>
    /// Store all eight material components in four BC5 textures, without sharing endpoints across
    /// unrelated channels. This uses twice the payload of TranscodeAtLoad and no intermediate RGBA images.
    /// </summary>
    public UiBlockMaterial TranscodePairsAtLoad(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int width = _planes.Max(p => p.Width), height = _planes.Max(p => p.Height);
        const UiTextureFormat format = UiTextureFormat.Bc5Unorm;
        int length = format.ByteCount(width, height);
        var bytes = GC.AllocateUninitializedArray<byte>(checked(length * 4));
        UiBlockTexture Map(int index) => new(format, width, height, bytes.AsMemory(index * length, length));

        void BlockRow(int row)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Span<float> tile = stackalloc float[16 * 9], channel = stackalloc float[16];
            ReadOnlySpan<byte> components = [0, 1, 3, 4, 6, 7, 2, 8];
            int columns = (width + 3) / 4;
            for (int column = 0; column < columns; column++)
            {
                DecodeTile(4 * column, 4 * row, width, height, tile);
                int offset = 16 * (row * columns + column);
                for (int c = 0; c < components.Length; c++)
                {
                    int index = components[c];
                    for (int i = 0; i < 16; i++) channel[i] = tile[9 * i + index];
                    EncodeChannel(channel, bytes.AsSpan((c / 2) * length + offset + (c & 1) * 8, 8));
                }
            }
        }

        ProcessRows(width, height, cancellationToken, BlockRow);
        return new(Map(0), Map(1), Map(2)) { BlueMetallic = Map(3) };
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
