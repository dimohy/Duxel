using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Hashing;
using System.Runtime.InteropServices;

namespace Duxel.Core;

public enum UiTsncMode
{
    /// <summary>Precompute BC1/BC5/BC1 for inexpensive sampling. Adds a lossy compression step.</summary>
    Blocks,
    /// <summary>Run the small decoder per fragment to minimize resident texture memory.</summary>
    Inline,
    /// <summary>Expand to ordinary RGBA8 at load time. No extra block compression.</summary>
    Decoded
}

/// <summary>CPU-side asset ready to upload. Can be produced on a worker without accessing the UI.</summary>
public sealed class UiPreparedMaterial
{
    private readonly UiTsncTextureSet? _inline;
    private readonly UiBlockMaterial? _blocks;
    private readonly UiDecodedMaterial? _decoded;

    public UiTsncMode Mode { get; }
    public bool CacheHit { get; }

    internal UiPreparedMaterial(UiTsncTextureSet source) => (_inline, Mode) = (source, UiTsncMode.Inline);
    internal UiPreparedMaterial(UiDecodedMaterial decoded) => (_decoded, Mode) = (decoded, UiTsncMode.Decoded);
    internal UiPreparedMaterial(UiBlockMaterial blocks, bool hit) => (_blocks, Mode, CacheHit) = (blocks, UiTsncMode.Blocks, hit);

    /// <summary>Compress opaque linear RGB, normal XY and linear ARM maps for supported devices.
    /// The portable path borrows the original arrays. Keep them immutable until upload completes.</summary>
    public static UiPreparedMaterial FromMaps(UiTextureFeatures features, UiImageData baseColor,
        UiImageData normal, UiImageData arm, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        static void Validate(UiImageData image)
        {
            if (image.RgbaPixels == null || image.RgbaPixels.Length != UiTextureFormat.Rgba8Unorm.ByteCount(image.Width, image.Height))
                throw new ArgumentException("Provide complete RGBA8 maps.");
        }
        Validate(baseColor);
        Validate(normal);
        Validate(arm);
        bool Fits(UiImageData image) => features.Supports(UiTextureFormat.Bc1RgbUnorm, image.Width, image.Height);
        if (!features.MaterialMaps || !Fits(baseColor) || !Fits(normal) || !Fits(arm))
            return new(new UiDecodedMaterial(baseColor, features.MaterialMaps ? normal : null, features.MaterialMaps ? arm : null));
        return new(new UiBlockMaterial(
            UiBlockTexture.Encode(baseColor, UiTextureFormat.Bc1RgbUnorm, cancellationToken),
            UiBlockTexture.Encode(normal, UiTextureFormat.Bc5Unorm, cancellationToken),
            UiBlockTexture.Encode(arm, UiTextureFormat.Bc1RgbUnorm, cancellationToken)), false);
    }

    /// <summary>Call once on a presentation pass of a renderer with the requested features.</summary>
    public UiMeshMaterial Upload(UiImmediateContext ui)
    {
        if (_blocks != null) return UiMeshMaterial.UploadBlocks(ui, _blocks);
        if (_decoded != null) return UiMeshMaterial.UploadDecoded(ui, _decoded);
        return UiMeshMaterial.UploadInline(ui, _inline!);
    }
}

public sealed partial class UiTsncTextureSet
{
    /// <summary>True if all four latent surfaces can be sampled at their original sizes.</summary>
    public bool SupportsInline(UiTextureFeatures features)
    {
        if (!features.Tsnc) return false;
        foreach (var plane in Planes)
            if (!features.Supports(plane.Format, plane.Width, plane.Height)) return false;
        return true;
    }

    /// <summary>
    /// Prepare for the selected renderer. Without BC, decode at load time. Without mapped meshes,
    /// decode only the base color. Optional caching stores the converted blocks in Duxel's shared cache.
    /// </summary>
    public UiPreparedMaterial Prepare(UiTextureFeatures features, UiTsncMode mode = UiTsncMode.Blocks,
        bool useDiskCache = false, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (mode is not (UiTsncMode.Blocks or UiTsncMode.Inline or UiTsncMode.Decoded))
            throw new ArgumentOutOfRangeException(nameof(mode));
        if (mode == UiTsncMode.Decoded || !features.Tsnc
            || (mode == UiTsncMode.Inline ? !SupportsInline(features)
                : !features.Supports(UiTextureFormat.Bc1RgbUnorm, _planes.Max(p => p.Width), _planes.Max(p => p.Height))))
            return new(DecodeAtLoad(!features.MaterialMaps, cancellationToken));
        if (mode == UiTsncMode.Inline) return new(this);
        if (!useDiskCache || OperatingSystem.IsBrowser() || DuxelRuntimeCache.GetDirectory() is not { } directory)
            return new(TranscodeAtLoad(cancellationToken), false);

        // Do not trust an authoring hash, path, or timestamp as proof of content.
        // The key covers the selected mip, its dimensions and the actual decoder.
        var hash = new XxHash128();
        hash.Append(MemoryMarshal.AsBytes(Decoder.Weights.AsSpan()));
        hash.Append([(byte)Decoder.Activation, (byte)Decoder.Width]);
        Span<byte> dimensions = stackalloc byte[8];
        foreach (var plane in _planes)
        {
            BinaryPrimitives.WriteInt32LittleEndian(dimensions, plane.Width);
            BinaryPrimitives.WriteInt32LittleEndian(dimensions[4..], plane.Height);
            hash.Append(dimensions);
            hash.Append(plane.Blocks.Span);
        }

        Span<byte> header = stackalloc byte[24];
        hash.GetCurrentHash(header[..16]);
        string path = Path.Combine(directory, "Tsnc", "v1", Convert.ToHexString(header[..16]) + ".bin");
        int width = _planes.Max(p => p.Width), height = _planes.Max(p => p.Height);
        int size = 4 * UiTextureFormat.Bc1RgbUnorm.ByteCount(width, height);
        byte[]? bytes = null;
        if (File.Exists(path))
        {
            try
            {
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
                    bufferSize: 4096, FileOptions.SequentialScan);
                Span<byte> stored = stackalloc byte[24];
                if (file.Length == size + stored.Length)
                {
                    file.ReadExactly(stored);
                    if (stored[..16].SequenceEqual(header[..16]))
                    {
                        bytes = GC.AllocateUninitializedArray<byte>(size);
                        file.ReadExactly(bytes);
                        cancellationToken.ThrowIfCancellationRequested();
                        if (XxHash3.HashToUInt64(bytes) == BinaryPrimitives.ReadUInt64LittleEndian(stored[16..]))
                            return new(BlockMaps(width, height, bytes), true);
                    }
                }
                Trace.WriteLine("Tsnc[InvalidEntry] Rebuilding compressed material.");
            }
            catch (Exception error) when (DuxelRuntimeCache.IsUnavailable(error))
            {
                Trace.WriteLine($"Tsnc[ReadUnavailable] {error.Message}");
            }
        }

        bytes ??= GC.AllocateUninitializedArray<byte>(size);
        EncodeBlocks(width, height, bytes, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        BinaryPrimitives.WriteUInt64LittleEndian(header[16..], XxHash3.HashToUInt64(bytes));
        DuxelRuntimeCache.TryWrite(path, header, "Tsnc", static message => Trace.WriteLine(message), tail: bytes);
        return new(BlockMaps(width, height, bytes), false);
    }
}
