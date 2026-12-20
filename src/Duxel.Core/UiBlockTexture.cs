using System.Buffers.Binary;
using System.Numerics;

namespace Duxel.Core;

/// <summary>One pre-encoded 2D texture level. No decompression or pixel copy is performed.</summary>
public readonly partial record struct UiBlockTexture(UiTextureFormat Format, int Width, int Height, ReadOnlyMemory<byte> Blocks)
{
    /// <summary>Read an opaque BC1, linear BC5, or opaque/premultiplied BC7 DDS. Arrays and cube maps are not supported.</summary>
    public static UiBlockTexture ReadDds(ReadOnlyMemory<byte> file, int mip = 0)
    {
        uint Field(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(file.Span.Slice(offset, 4));
        ArgumentOutOfRangeException.ThrowIfNegative(mip);
        if (file.Length < 128 || Field(0) != 0x20534444 || Field(4) != 124 || Field(76) != 32
            || (Field(80) & 4) == 0 || Field(12) is 0 or > 16384 || Field(16) is 0 or > 16384)
            throw new InvalidDataException("Invalid compressed DDS header or dimensions.");
        if ((Field(112) & 0x20fe00) != 0 || Field(24) > 1)
            throw new NotSupportedException("Expected a single 2D image.");
        int width = (int)Field(16), height = (int)Field(12);
        uint levels = Math.Max(1u, Field(28));
        if (levels > 1 + BitOperations.Log2((uint)Math.Max(width, height)))
            throw new InvalidDataException("Invalid DDS mip count.");
        if (mip >= levels) throw new ArgumentOutOfRangeException(nameof(mip));
        int offset = 128;
        UiTextureFormat format;
        if (Field(84) == 0x30315844) // DX10
        {
            if (file.Length < 148) throw new InvalidDataException("Truncated DX10 header.");
            if (Field(132) != 3 || (Field(136) & 4) != 0 || Field(140) != 1)
                throw new NotSupportedException("Expected one DX10 2D image.");
            uint alpha = Field(144) & 7;
            if (alpha is not (0 or 3) && !(alpha == 2 && Field(128) is 98 or 99))
                throw new NotSupportedException("Expected opaque BC1/BC5 or opaque/premultiplied BC7.");
            offset += 20;
            format = Field(128) switch
            {
                71 => UiTextureFormat.Bc1RgbUnorm,
                72 => UiTextureFormat.Bc1RgbSrgb,
                83 => UiTextureFormat.Bc5Unorm,
                98 => UiTextureFormat.Bc7Unorm,
                99 => UiTextureFormat.Bc7Srgb,
                _ => throw new NotSupportedException("Unsupported DXGI texture format.")
            };
        }
        else
        {
            format = Field(84) switch
            {
                0x31545844 when (Field(80) & 1) == 0 => UiTextureFormat.Bc1RgbUnorm, // DXT1
                0x32495441 or 0x55354342 => UiTextureFormat.Bc5Unorm, // ATI2 or BC5U
                _ => throw new NotSupportedException("Unsupported DDS FourCC or alpha mode.")
            };
        }

        UiBlockTexture selected = default;
        for (int i = 0; i < levels; i++)
        {
            int size = format.ByteCount(width, height);
            if (size > file.Length - offset) throw new InvalidDataException("Truncated DDS texture.");
            if (i == mip) selected = new(format, width, height, file.Slice(offset, size));
            offset += size;
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }
        return selected;
    }

    /// <summary>Use immutable storage until the submitted frame finishes consuming the update.</summary>
    public UiTextureUpdate CreateTextureUpdate(UiTextureId id)
    {
        var update = new UiTextureUpdate(UiTextureUpdateKind.Create, id, Format, Width, Height, Blocks) { IsColorImage = true };
        UiTextureLayout.ValidateBlockUpdate(update);
        return update;
    }
}
