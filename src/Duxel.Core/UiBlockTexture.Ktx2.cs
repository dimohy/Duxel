using System.Buffers.Binary;
using System.Numerics;

namespace Duxel.Core;

public readonly partial record struct UiBlockTexture
{
    /// <summary>Borrow a GPU-ready KTX 2 level. The caller owns the bytes. Transcode Basis assets before use.</summary>
    public static UiBlockTexture ReadKtx2(ReadOnlyMemory<byte> file, int mip = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(mip);
        var level = ParseKtx2(file.Span, file.Length, mip, default, 0, 0);
        return new(level.Format, level.Width, level.Height, file.Slice((int)level.Offset, level.Bytes));
    }

    /// <summary>
    /// Read only the smallest level that covers the requested physical size, or the base level for magnification.
    /// The stream must be seekable and positioned at the KTX 2 identifier. It stays open after the selected payload.
    /// </summary>
    public static UiBlockTexture ReadKtx2(Stream file, UiTextureFeatures features,
        int pixelWidth, int pixelHeight, out int mip)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelHeight);
        if (!file.CanRead || !file.CanSeek)
            throw new ArgumentException("KTX 2 level selection needs a readable, seekable stream.", nameof(file));
        long start = file.Position;
        long length = file.Length - start;
        if (length < HeaderBytes) throw new InvalidDataException("Truncated KTX 2 header.");
        Span<byte> header = stackalloc byte[HeaderBytes + 15 * LevelBytes + DescriptorBytes];
        file.ReadExactly(header[..HeaderBytes]);
        int levels = LevelCount(header);
        int size = HeaderBytes + levels * LevelBytes + DescriptorBytes;
        if (length < size) throw new InvalidDataException("Truncated KTX 2 index.");
        file.ReadExactly(header[HeaderBytes..size]);
        var level = ParseKtx2(header[..size], length, -1, features, pixelWidth, pixelHeight);
        file.Position = start + level.Offset;
        byte[] blocks = GC.AllocateUninitializedArray<byte>(level.Bytes);
        file.ReadExactly(blocks);
        mip = level.Mip;
        return new(level.Format, level.Width, level.Height, blocks);
    }

    private const int HeaderBytes = 80, LevelBytes = 24, DescriptorBytes = 28;
    private readonly record struct KtxLevel(UiTextureFormat Format, int Mip, int Width, int Height, long Offset, int Bytes);

    private static uint U32(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt32LittleEndian(data[at..]);
    private static ulong U64(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt64LittleEndian(data[at..]);

    private static int LevelCount(ReadOnlySpan<byte> header)
    {
        ReadOnlySpan<byte> identifier = [0xab, 0x4b, 0x54, 0x58, 0x20, 0x32, 0x30, 0xbb, 13, 10, 26, 10];
        if (header.Length < HeaderBytes || !header[..12].SequenceEqual(identifier))
            throw new InvalidDataException("Expected a KTX 2 texture.");
        if (U32(header, 12) == 0 || U32(header, 44) != 0)
            throw new NotSupportedException("Supply a transcoded, GPU-ready KTX 2 variant without supercompression.");
        if (U32(header, 16) != 1 || U32(header, 28) != 0 || U32(header, 32) != 0 || U32(header, 36) != 1)
            throw new NotSupportedException("Expected one block-compressed 2D texture.");
        uint width = U32(header, 20), height = U32(header, 24), levels = U32(header, 40);
        if (width is 0 or > 16384 || height is 0 or > 16384 || levels == 0
            || levels > 1 + BitOperations.Log2(Math.Max(width, height)))
            throw new InvalidDataException("Invalid KTX 2 dimensions or mip count.");
        return (int)levels;
    }

    private static KtxLevel ParseKtx2(ReadOnlySpan<byte> header, long length, int mip, UiTextureFeatures features,
        int pixelWidth, int pixelHeight)
    {
        int levels = LevelCount(header);
        if (mip >= levels) throw new ArgumentOutOfRangeException(nameof(mip));
        var format = U32(header, 12) switch
        {
            131 => UiTextureFormat.Bc1RgbUnorm,
            132 => UiTextureFormat.Bc1RgbSrgb,
            141 => UiTextureFormat.Bc5Unorm,
            145 => UiTextureFormat.Bc7Unorm,
            146 => UiTextureFormat.Bc7Srgb,
            147 => UiTextureFormat.Etc2RgbUnorm,
            148 => UiTextureFormat.Etc2RgbSrgb,
            151 => UiTextureFormat.Etc2RgbaUnorm,
            152 => UiTextureFormat.Etc2RgbaSrgb,
            155 => UiTextureFormat.EacRg11Unorm,
            157 => UiTextureFormat.Astc4x4Unorm,
            158 => UiTextureFormat.Astc4x4Srgb,
            _ => throw new NotSupportedException("Unsupported KTX 2 block format.")
        };
        if (mip < 0 && !features.Supports(format))
            throw new NotSupportedException($"The selected renderer cannot sample {format}.");
        int dfd = HeaderBytes + levels * LevelBytes;
        uint descriptorSize = U32(header, 52), keyOffset = U32(header, 56), keySize = U32(header, 60);
        long end = dfd + (long)descriptorSize;
        int block = format.BlockBytes();
        if (header.Length < dfd + DescriptorBytes || U32(header, 48) != dfd
            || descriptorSize < 44 || ((descriptorSize | keySize) & 3) != 0
            || U32(header, dfd) != descriptorSize || U32(header, dfd + 16) != 0x0303
            || U64(header, dfd + 20) != (ulong)block || keyOffset != (keySize == 0 ? 0 : end)
            || U64(header, 64) != 0 || U64(header, 72) != 0)
            throw new InvalidDataException("Invalid KTX 2 descriptor or metadata bounds.");
        end += keySize;
        int width = (int)U32(header, 20), height = (int)U32(header, 24);
        KtxLevel selected = default;
        // File order is smallest first, index order is largest first. Check even unselected levels.
        for (int i = levels - 1; i >= 0; --i)
        {
            int w = Math.Max(1, width >> i), h = Math.Max(1, height >> i);
            int entry = HeaderBytes + i * LevelBytes, bytes = format.ByteCount(w, h);
            long offset = (end + block - 1) & -(long)block;
            if (offset > length - bytes || U64(header, entry) != (ulong)offset
                || U64(header, entry + 8) != (ulong)bytes || U64(header, entry + 16) != (ulong)bytes)
                throw new InvalidDataException("Invalid KTX 2 level range or block count.");
            end = offset + bytes;
            if (i == mip || (mip < 0 && selected.Bytes == 0
                && (i == 0 || (w >= pixelWidth && h >= pixelHeight))
                && features.Supports(format, w, h)))
                selected = new(format, i, w, h, offset, bytes);
        }
        if (selected.Bytes == 0) throw new NotSupportedException("No suitable block-aligned KTX 2 level.");
        return selected;
    }
}
