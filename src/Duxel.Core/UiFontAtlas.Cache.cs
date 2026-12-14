using System.Buffers.Binary;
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
		int height, int padding, int oversample, bool includeKerning, string rasterizer)
	{
		using var bytes = new MemoryStream();
		using var writer = new BinaryWriter(bytes);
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
	private const uint AtlasMagic = 0x36415844; // DXA6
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

	private static BinaryReader? ReadEntry(string path, string key, uint magic, long maxBytes, int textureSize, out byte[] pixels)
	{
		pixels = [];
		if (!File.Exists(path))
			return null;

		using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
			bufferSize: 4096, FileOptions.SequentialScan);
		Span<byte> header = stackalloc byte[HeaderSize];
		stream.ReadExactly(header);
		if (BinaryPrimitives.ReadUInt32LittleEndian(header) != magic
			|| !header.Slice(sizeof(uint), 32).SequenceEqual(Convert.FromHexString(key)))
			throw new InvalidDataException("Cache version or key mismatch.");

		var used = BinaryPrimitives.ReadInt32LittleEndian(header[^sizeof(int)..]);
		var length = stream.Length - used;
		if ((uint)used > textureSize || length < HeaderSize + ChecksumSize || length > maxBytes || length > Array.MaxLength)
			throw new InvalidDataException("Unexpected cache length.");
		var data = GC.AllocateUninitializedArray<byte>((int)length);
		header.CopyTo(data);
		stream.ReadExactly(data.AsSpan(HeaderSize));
		pixels = new byte[textureSize];
		stream.ReadExactly(pixels.AsSpan(0, used));
		var payload = data.AsSpan(0, data.Length - ChecksumSize);
		if (Checksum(payload, pixels.AsSpan(0, used)) != BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(payload.Length)))
			throw new InvalidDataException("Cache checksum mismatch.");

		return new BinaryReader(new MemoryStream(data, HeaderSize, payload.Length - HeaderSize, writable: false));
	}

	private static void WriteAtlas(string directory, string key, UiFontAtlas atlas)
	{
		// Most of a default 1024 x 1024 atlas is transparent. Store the populated
		// prefix and reconstruct the tail with the freshly allocated zeroed array.
		int used = atlas.Pixels.AsSpan().LastIndexOfAnyExcept((byte)0) + 1;
		long length = HeaderSize + 6 * sizeof(int)
			+ atlas.Glyphs.Count * (long)GlyphRecordSize + atlas.Kerning.Count * 8L + ChecksumSize;
		if (length > Array.MaxLength)
			return;
		using var bytes = new MemoryStream((int)length);
		bytes.Position = HeaderSize;
		using var writer = new BinaryWriter(bytes);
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
		if (WriteEntry(Path.Combine(directory, key + ".bin"), key, AtlasMagic, bytes, "FontAtlasCache", atlas.Pixels.AsSpan(0, used)))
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
				128 + maxGlyphs * GlyphRecordSize + maxPairs * 8, (int)pixelCount * 4, out var pixels);
			if (reader is null)
				return false;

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

			atlas = new UiFontAtlas(request.Width, request.Height, UiTextureFormat.Rgba8Unorm,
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
