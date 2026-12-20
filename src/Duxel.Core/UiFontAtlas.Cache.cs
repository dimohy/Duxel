using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Duxel.Core;

public static partial class UiFontAtlasBuilder
{
	// Content, not the installation path or the current culture, defines a face.
	// The OS file stamp is only a shortcut within a process. It never reaches disk.
	private readonly record struct FileStamp(long Length, DateTime Modified, DateTime Created);
	private readonly record struct FontIdentity(FileStamp Stamp, string Hash);
	private readonly record struct AtlasSource(string FontPath, string Hash, string Face, float Scale, List<int> Codepoints);
	private readonly record struct AtlasRequest(string Key, int Width, int Height, AtlasSource[] Sources);
	private static readonly Dictionary<string, FontIdentity> FontIdentities = new(
		OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
	private static readonly Queue<string> FontIdentityOrder = new();

	private static string GetFontHash(string path)
	{
		var info = new FileInfo(path);
		var stamp = new FileStamp(info.Length, info.LastWriteTimeUtc, info.CreationTimeUtc);
		lock (CacheLock)
		{
			if (FontIdentities.TryGetValue(path, out var identity) && identity.Stamp == stamp)
				return identity.Hash;
		}

		using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
			bufferSize: 65536, FileOptions.SequentialScan);
		var hash = Convert.ToHexString(SHA256.HashData(file));
		lock (CacheLock)
		{
			if (!FontIdentities.ContainsKey(path))
				FontIdentityOrder.Enqueue(path);
			FontIdentities[path] = new(stamp, hash);
			TrimCache(FontIdentities, FontIdentityOrder, MaxFontCacheEntries);
		}
		return hash;
	}

	private static AtlasRequest PrepareRequest(IReadOnlyList<UiFontSource> sources, int fontSize, int width,
		int height, int padding, int oversample, bool includeKerning, string rasterizer, bool compactHeight = false)
	{
		using var bytes = new MemoryStream();
		using var writer = new BinaryWriter(bytes);
		writer.Write(AtlasMagic);
		writer.Write(compactHeight);
		writer.Write(width);
		writer.Write(height);
		writer.Write(padding);
		writer.Write(includeKerning);
		writer.Write(sources.Count);

		var inputs = new AtlasSource[sources.Count];
		var index = 0;
		// For tied priorities the caller's first source must still win.
		foreach (var source in sources.OrderBy(static s => s.Priority))
		{
			if (string.IsNullOrWhiteSpace(source.FontPath))
				throw new InvalidOperationException("Font path must be provided.");

			var path = Path.GetFullPath(source.FontPath);
			var hash = GetFontHash(path);
			using var faceBytes = new MemoryStream();
			using var faceWriter = new BinaryWriter(faceBytes);
			faceWriter.Write(hash);
			faceWriter.Write(rasterizer);
			faceWriter.Write(fontSize);
			faceWriter.Write(oversample);
			faceWriter.Write(source.Scale);
			var face = Digest(faceBytes);
			var points = NormalizeCodepoints(source.Codepoints);
			if (points.Count != 0 && (points[0] < 0 || points[^1] > char.MaxValue))
				throw new InvalidOperationException("Codepoints beyond U+FFFF are not supported yet.");
			inputs[index++] = new(path, hash, face, source.Scale, points);
			writer.Write(face);
			writer.Write(source.Priority);
			writer.Write(points.Count);
			writer.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(points)));
		}
		return new(Digest(bytes), width, height, inputs);
	}

	private static string Digest(MemoryStream bytes) =>
		Convert.ToHexString(SHA256.HashData(bytes.GetBuffer().AsSpan(0, (int)bytes.Length)));

	private static string? GetCacheDirectory()
	{
		if (!IsDiskCacheEnabled())
			return null;

		if (DuxelRuntimeCache.GetDirectory() is { } root)
			return Path.Combine(root, "FontAtlasCache", "v6");

		EmitDiagnostics("FontAtlasCache[UnavailablePath]");
		return null;
	}

	private static bool TryGetAtlas(in AtlasRequest request, string? directory, out UiFontAtlas atlas)
	{
		lock (CacheLock)
		{
			if (AtlasCache.TryGetValue(request.Key, out atlas!))
			{
				EmitDiagnostics("FontAtlasCache[MemoryHit]");
				return true;
			}
		}

		if (directory is null || !TryReadAtlas(directory, request, out atlas))
			return false;

		StoreAtlasCache(request.Key, atlas);
		EmitDiagnostics("FontAtlasCache[DiskHit]");
		return true;
	}

	// Both file types use a versioned header, the requested key and a checksum.
	// Reject a torn file or a valid entry copied to the wrong key before parsing counts.
	private const uint AtlasMagic = 0x38415844; // DXA8
	private const uint AlphaAtlasMagic = 0x38535844; // DXS8
	private const uint SparseAtlasMagic = 0x38505844; // DXP8
	private const uint GlyphMagic = 0x36475844; // DXG6
	private const int HeaderSize = sizeof(uint) + 32 + sizeof(int);
	private const int ChecksumSize = sizeof(ulong);
	private const int GlyphRecordSize = 10 * sizeof(int);

	// The pixel block is last so we can read straight into the final texture buffer
	// and write it without copying several megabytes into a metadata stream.
	private static ulong Checksum(ReadOnlySpan<byte> data, ReadOnlySpan<byte> pixels)
	{
		if (pixels.IsEmpty)
			return XxHash3.HashToUInt64(data);
		var hash = new XxHash3();
		hash.Append(data);
		hash.Append(pixels);
		return hash.GetCurrentHashAsUInt64();
	}

	private static bool WriteEntry(string path, string key, uint magic, MemoryStream bytes, string category,
		ReadOnlySpan<byte> pixels = default)
	{
		var length = checked((int)bytes.Length);
		bytes.SetLength(length + ChecksumSize);
		var buffer = bytes.GetBuffer().AsSpan(0, length + ChecksumSize);
		BinaryPrimitives.WriteUInt32LittleEndian(buffer, magic);
		Convert.FromHexString(key).CopyTo(buffer[sizeof(uint)..]);
		BinaryPrimitives.WriteInt32LittleEndian(buffer[(HeaderSize - sizeof(int))..], pixels.Length);
		var checksum = Checksum(buffer[..length], pixels);
		BinaryPrimitives.WriteUInt64LittleEndian(buffer[length..], checksum);
		return DuxelRuntimeCache.TryWrite(path, buffer, category, EmitDiagnostics, tail: pixels);
	}

	private static BinaryReader? ReadEntry(string path, string key, uint magic, long maxBytes, int textureSize, out byte[] pixels, out bool alphaOnly, int maxHeight = 0)
	{
		pixels = [];
		alphaOnly = false;
		if (!File.Exists(path))
			return null;

		using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
			bufferSize: 4096, FileOptions.SequentialScan);
		Span<byte> header = stackalloc byte[HeaderSize];
		stream.ReadExactly(header);
		var storedMagic = BinaryPrimitives.ReadUInt32LittleEndian(header);
		alphaOnly = magic == AtlasMagic && storedMagic == AlphaAtlasMagic;
		if (alphaOnly) textureSize /= 4;
		bool sparse = magic == AtlasMagic && storedMagic == SparseAtlasMagic;
		if (sparse) maxBytes += MaskBytes(textureSize / 4) + sizeof(int);
		if ((!alphaOnly && !sparse && storedMagic != magic)
			|| !header.Slice(sizeof(uint), 32).SequenceEqual(Convert.FromHexString(key)))
			throw new InvalidDataException("Cache version or key mismatch.");

		var used = BinaryPrimitives.ReadInt32LittleEndian(header[^sizeof(int)..]);
		var length = stream.Length - used;
		if ((uint)used > textureSize || length < HeaderSize + ChecksumSize || length > maxBytes || length > Array.MaxLength)
			throw new InvalidDataException("Unexpected cache length.");
		var data = GC.AllocateUninitializedArray<byte>((int)length);
		header.CopyTo(data);
		stream.ReadExactly(data.AsSpan(HeaderSize));
		if (maxHeight > 0)
		{
			if (length < HeaderSize + sizeof(int) + ChecksumSize)
				throw new InvalidDataException("Missing atlas height.");
			int height = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(HeaderSize));
			if (height <= 0 || height > maxHeight || CompactHeight(maxHeight, height) != height)
				throw new InvalidDataException("Invalid atlas height.");
			textureSize = textureSize / maxHeight * height;
			if (used > textureSize) throw new InvalidDataException("Atlas data exceeds its height.");
		}
		pixels = new byte[textureSize];
		stream.ReadExactly(pixels.AsSpan(0, used));
		var payload = data.AsSpan(0, data.Length - ChecksumSize);
		if (Checksum(payload, pixels.AsSpan(0, used)) != BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(payload.Length)))
			throw new InvalidDataException("Cache checksum mismatch.");

		if (sparse)
		{
			// The mask table ends the checksummed metadata. Expand the dense prefix
			// backwards inside the final pixel array, with no second bitmap on reads.
			int count = BinaryPrimitives.ReadInt32LittleEndian(payload[^sizeof(int)..]);
			if (count <= 0 || count > MaskBytes(textureSize / 4)
				|| count > payload.Length - HeaderSize - 2 * sizeof(int) || ((count | used) & 3) != 0)
				throw new InvalidDataException("Invalid atlas mask length.");
			payload = payload[..^sizeof(int)];
			ExpandAtlas(MemoryMarshal.Cast<byte, uint>(pixels.AsSpan()), used / 4, payload[^count..]);
			payload = payload[..^count];
		}
		return new BinaryReader(new MemoryStream(data, HeaderSize, payload.Length - HeaderSize, writable: false));
	}

	private static int MaskBytes(int pixelCount) => ((pixelCount + 31) / 32) * sizeof(uint);

	private static void ExpandAtlas(Span<uint> pixels, int remaining, ReadOnlySpan<byte> masks)
	{
		for (int offset = masks.Length - sizeof(uint); offset >= 0; offset -= sizeof(uint))
		{
			uint mask = BinaryPrimitives.ReadUInt32LittleEndian(masks[offset..]);
			while (mask != 0)
			{
				int bit = BitOperations.Log2(mask);
				int index = offset * 8 + bit;
				if (--remaining < 0 || index < remaining || index >= pixels.Length)
					throw new InvalidDataException("Invalid atlas mask.");
				uint value = pixels[remaining];
				pixels[remaining] = 0;
				pixels[index] = value;
				mask ^= 1u << bit;
			}
		}
		if (remaining != 0) throw new InvalidDataException("Unused atlas pixels.");
	}

	// Preserve all four bytes, including mixed grayscale and subpixel glyphs.
	// A mask bit marks each nonzero texel. Dense atlases keep their raw prefix.
	private static void PackAtlas(ReadOnlySpan<uint> pixels, Span<uint> packed, BinaryWriter writer)
	{
		int count = 0;
		for (int i = 0; i < pixels.Length; i += 32)
		{
			uint mask = 0;
			int end = Math.Min(pixels.Length, i + 32);
			for (int j = i; j < end; j++)
			{
				uint value = pixels[j];
				if (value == 0) continue;
				mask |= 1u << (j - i);
				packed[count++] = value;
			}
			writer.Write(mask);
		}
		writer.Write(MaskBytes(pixels.Length));
	}

	/// <summary>
	/// Compare the original pixel buffer with the lossless pixel payload of a TrueType atlas
	/// cache entry, including its mask if present. Excludes font metrics and file headers.
	/// Scans the pixels. Query once when the atlas changes, outside the hot draw path.
	/// </summary>
	public static (int PixelBytes, int CachedPixelBytes) MeasureCachePixels(UiFontAtlas atlas)
	{
		ArgumentNullException.ThrowIfNull(atlas);
		var (used, retained) = AtlasLayout(atlas);
		return (atlas.Pixels.Length, retained == used ? used : retained + MaskBytes(used / 4) + sizeof(int));
	}

	private static (int Used, int Retained) AtlasLayout(UiFontAtlas atlas)
	{
		int used = atlas.Pixels.AsSpan().LastIndexOfAnyExcept((byte)0) + 1;
		if (atlas.Format == UiTextureFormat.Rgba8Unorm && used >= 128 && (used & 3) == 0)
		{
			var pixels = MemoryMarshal.Cast<byte, uint>(atlas.Pixels.AsSpan(0, used));
			int retained = used - pixels.Count(0u) * 4;
			if (retained + (long)MaskBytes(pixels.Length) + sizeof(int) < used * 7L / 8)
				return (used, retained);
		}
		return (used, used);
	}

	private static void WriteAtlas(string directory, string key, UiFontAtlas atlas)
	{
		// Most of a default 1024 x 1024 atlas is transparent. Store the populated
		// prefix and reconstruct the tail with the freshly allocated zeroed array.
		var (used, retained) = AtlasLayout(atlas);
		long length = HeaderSize + 7 * sizeof(int)
			+ atlas.Glyphs.Count * (long)GlyphRecordSize + atlas.Kerning.Count * 8L + ChecksumSize;
		if (length > Array.MaxLength)
			return;
		using var bytes = new MemoryStream((int)length);
		bytes.Position = HeaderSize;
		using var writer = new BinaryWriter(bytes);
		writer.Write(atlas.Height);
		writer.Write(atlas.Ascent);
		writer.Write(atlas.Descent);
		writer.Write(atlas.LineGap);
		writer.Write(atlas.FallbackCodepoint);
		writer.Write(atlas.Glyphs.Count);
		foreach (var (code, glyph) in atlas.Glyphs)
		{
			writer.Write(code);
			writer.Write(glyph.AdvanceX);
			writer.Write(glyph.OffsetX);
			writer.Write(glyph.OffsetY);
			writer.Write(glyph.Width);
			writer.Write(glyph.Height);
			writer.Write(glyph.UvRect.X);
			writer.Write(glyph.UvRect.Y);
			writer.Write(glyph.UvRect.Width);
			writer.Write(glyph.UvRect.Height);
		}
		writer.Write(atlas.Kerning.Count);
		foreach (var (pair, value) in atlas.Kerning)
		{
			writer.Write(pair);
			writer.Write(value);
		}
		var path = Path.Combine(directory, key + ".bin");
		var prefix = atlas.Pixels.AsSpan(0, used);
		bool alpha = atlas.Format == UiTextureFormat.R8GlyphAlpha;
		if (retained < used)
		{
			var buffer = ArrayPool<byte>.Shared.Rent(retained);
			try
			{
				var packed = buffer.AsSpan(0, retained);
				PackAtlas(MemoryMarshal.Cast<byte, uint>(prefix), MemoryMarshal.Cast<byte, uint>(packed), writer);
				if (WriteEntry(path, key, SparseAtlasMagic, bytes, "FontAtlasCache", packed))
					EmitDiagnostics("FontAtlasCache[Saved]");
			}
			finally { ArrayPool<byte>.Shared.Return(buffer); }
			return;
		}
		if (WriteEntry(path, key, alpha ? AlphaAtlasMagic : AtlasMagic, bytes, "FontAtlasCache", prefix))
			EmitDiagnostics("FontAtlasCache[Saved]");
	}

	private static bool TryReadAtlas(string directory, in AtlasRequest request, out UiFontAtlas atlas)
	{
		atlas = null!;
		var pixelCount = (long)request.Width * request.Height;
		if (request.Width <= 0 || request.Height <= 0 || pixelCount > Array.MaxLength / 4)
			return false;
		var maxGlyphs = (int)Math.Min(65536L, request.Sources.Sum(static s => (long)s.Codepoints.Count));
		var maxPairs = (long)Math.Min(maxGlyphs, MaxKerningGlyphs) * Math.Min(maxGlyphs, MaxKerningGlyphs);
		try
		{
			using var reader = ReadEntry(Path.Combine(directory, request.Key + ".bin"), request.Key, AtlasMagic,
				128 + maxGlyphs * GlyphRecordSize + maxPairs * 8, (int)pixelCount * 4, out var pixels, out var alphaOnly, request.Height);
			if (reader is null)
				return false;

			var height = reader.ReadInt32();
			var ascent = reader.ReadSingle();
			var descent = reader.ReadSingle();
			var lineGap = reader.ReadSingle();
			var fallback = reader.ReadInt32();
			var count = reader.ReadInt32();
			if ((uint)count > maxGlyphs || count * GlyphRecordSize > Remaining(reader))
				throw new InvalidDataException("Invalid glyph count.");
			var glyphs = new Dictionary<int, UiGlyphInfo>(count);
			for (int i = 0; i < count; i++)
			{
				var code = reader.ReadInt32();
				var glyph = new UiGlyphInfo(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(),
					reader.ReadSingle(), reader.ReadSingle(),
					new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
				if ((uint)code > char.MaxValue || !glyphs.TryAdd(code, glyph))
					throw new InvalidDataException("Invalid glyph entry.");
			}

			int pairs = reader.ReadInt32();
			if ((uint)pairs > maxPairs || pairs * 8L != Remaining(reader) || fallback != ResolveFallbackCodepoint(glyphs))
				throw new InvalidDataException("Invalid kerning table or fallback.");
			var kerning = new Dictionary<uint, float>(pairs);
			for (int i = 0; i < pairs; i++)
				if (!kerning.TryAdd(reader.ReadUInt32(), reader.ReadSingle()))
					throw new InvalidDataException("Duplicate kerning entry.");

			atlas = new UiFontAtlas(request.Width, height, alphaOnly ? UiTextureFormat.R8GlyphAlpha : UiTextureFormat.Rgba8Unorm,
				pixels, glyphs, kerning, ascent, descent, lineGap, fallback);
			return true;
		}
		catch (Exception error) when (error is InvalidDataException || DuxelRuntimeCache.IsUnavailable(error))
		{
			EmitDiagnostics($"FontAtlasCache[ReadUnavailable] {error.Message}");
			return false;
		}
	}

	private static long Remaining(BinaryReader reader) => reader.BaseStream.Length - reader.BaseStream.Position;
}
