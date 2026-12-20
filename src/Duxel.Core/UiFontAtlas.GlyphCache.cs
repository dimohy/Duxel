using System.Security.Cryptography;

namespace Duxel.Core;

public static partial class UiFontAtlasBuilder
{
	// A page covers 256 adjacent codepoints, but stores only the requested glyphs.
	// Placement relative to other faces is applied later when packing the atlas.
	private const int MaxPageBytes = 16 * 1024 * 1024;

	private static PreparedGlyphEntry[] PrepareGlyphs(string? directory, bool persist, AtlasSource source, List<int> points,
		TrueTypeMetrics font, int size, int oversample, float renderScale, float pixelScale, IPlatformGlyphBitmapRasterizer rasterizer)
	{
		var entries = new PreparedGlyphEntry[points.Count];
		var missing = new List<int>();
		List<(int Start, int Count)>? updates = null;
		int diskHits = 0;
		for (int start = 0, end; start < points.Count; start = end)
		{
			var page = points[start] >> 8;
			Dictionary<int, PreparedGlyphEntry>? stored = null;
			var before = missing.Count;
			for (end = start; end < points.Count && (points[end] >> 8) == page; end++)
			{
				var code = points[end];
				var key = new GlyphCacheKey(source.Face, code);
				if (TryGetCachedBitmap(key, out entries[end]))
					continue;

				if (directory is not null)
				{
					stored ??= ReadGlyphPage(directory, source.Face, page);
					if (stored.TryGetValue(code, out entries[end]))
					{
						diskHits++;
						StoreCachedBitmap(key, entries[end]);
						continue;
					}
				}
				missing.Add(end);
			}
			if (persist && directory is not null && missing.Count != before)
				(updates ??= []).Add((start, end - start));
		}

		using var file = missing.Count > 0 ? File.OpenHandle(source.FontPath, FileMode.Open,
			FileAccess.Read, FileShare.Read | FileShare.Delete) : null;
		if (file is not null && rasterizer is IAtlasFontBinding binding)
			rasterizer = binding.Bind(source.Hash);

		void Populate(int location)
		{
			int index = missing[location];
			var code = points[index];
			int glyphIndex = font.GetGlyphIndex((char)code);
			var glyph = font.ReadBounds(file!, glyphIndex);
			var advance = font.GetAdvanceWidth(glyphIndex) * pixelScale;
			float offsetX = glyph.XMin * pixelScale;
			float offsetY = -glyph.YMax * pixelScale;
			if (code == ' ' || !glyph.HasOutline)
			{
				entries[index] = new(code, advance, code == ' ' ? 0 : offsetX, code == ' ' ? 0 : offsetY, default, false);
			}
			else
			{
				if (!rasterizer.TryRasterize(source.FontPath, code, glyphIndex, size, oversample,
					source.Scale, renderScale, out var result))
					throw new InvalidOperationException($"Failed to rasterize glyph U+{code:X4} for font '{source.FontPath}'.");

				if (result.HasPlacementMetrics)
				{
					offsetX = result.OffsetX;
					offsetY = result.OffsetY;
					if (result.Advance > 0f)
						advance = result.Advance;
				}
				var bitmap = new GlyphBitmap(result.Width, result.Height, result.Alpha, result.Rgb);
				entries[index] = new(code, advance, offsetX, offsetY, bitmap, true);
			}
		}

		if (missing.Count > 1 && IsFontRasterParallelEnabled())
			Parallel.For(0, missing.Count, Populate);
		else
			for (var i = 0; i < missing.Count; i++)
				Populate(i);

		if (file is not null && GetFontHash(source.FontPath) != source.Hash)
			throw new IOException("The font changed while its atlas was being built.");
		// Publish only after the whole batch and the source revision are verified.
		foreach (var index in missing)
			StoreCachedBitmap(new(source.Face, entries[index].Codepoint), entries[index]);
		if (updates is not null)
			MergeGlyphPages(directory!, source.Face, entries, updates);

		if (DiagnosticsLog is not null && points.Count > 0)
			EmitDiagnostics($"FontGlyphCache[Reuse] Memory={points.Count - missing.Count - diskHits} Disk={diskHits} New={missing.Count}");
		return entries;
	}

	private static string PageKey(string face, int page)
	{
		Span<byte> input = stackalloc byte[33];
		Convert.FromHexString(face).CopyTo(input);
		input[32] = checked((byte)page);
		return Convert.ToHexString(SHA256.HashData(input));
	}

	private static Dictionary<int, PreparedGlyphEntry> ReadGlyphPage(string directory, string face, int page)
	{
		var key = PageKey(face, page);
		try
		{
			using var reader = ReadEntry(Path.Combine(directory, "glyphs", key + ".bin"), key, GlyphMagic, MaxPageBytes, 0, out _, out _);
			if (reader is null)
				return [];

			var count = reader.ReadInt32();
			if ((uint)count > 256)
				throw new InvalidDataException("Invalid glyph page size.");
			var result = new Dictionary<int, PreparedGlyphEntry>(count);
			for (var i = 0; i < count; i++)
			{
				int code = reader.ReadInt32();
				float advance = reader.ReadSingle();
				float x = reader.ReadSingle();
				float y = reader.ReadSingle();
				var channels = reader.ReadByte();
				if (code >> 8 != page || result.ContainsKey(code) || channels is not (0 or 1 or 4))
					throw new InvalidDataException("Invalid glyph page entry.");

				GlyphBitmap bitmap = default;
				if (channels != 0)
				{
					var width = reader.ReadInt32();
					var height = reader.ReadInt32();
					long pixels = (long)width * height;
					if (width < 0 || height < 0 || pixels > Remaining(reader) / channels)
						throw new InvalidDataException("Invalid bitmap dimensions.");
					bitmap = new(width, height, reader.ReadBytes((int)pixels),
						channels == 4 ? reader.ReadBytes((int)pixels * 3) : null);
				}
				result.Add(code, new(code, advance, x, y, bitmap, channels != 0));
			}
			if (Remaining(reader) != 0)
				throw new InvalidDataException("Unexpected trailing glyph data.");
			return result;
		}
		catch (Exception error) when (error is InvalidDataException || DuxelRuntimeCache.IsUnavailable(error))
		{
			EmitDiagnostics($"FontGlyphCache[ReadUnavailable] {error.Message}");
			return [];
		}
	}

	private static void MergeGlyphPages(string directory, string face, PreparedGlyphEntry[] entries,
		List<(int Start, int Count)> updates)
	{
		try
		{
			var glyphs = Path.Combine(directory, "glyphs");
			Directory.CreateDirectory(glyphs);
			// Serialize only producers for this face. Readers never wait for writers.
			// A competing/cancelled writer cannot leave a partial page at the final path.
			using var lease = new FileStream(Path.Combine(glyphs, face + ".lock"), FileMode.OpenOrCreate,
				FileAccess.Write, FileShare.None);
			foreach (var (start, count) in updates)
			{
				int page = entries[start].Codepoint >> 8;
				var combined = ReadGlyphPage(directory, face, page);
				foreach (var entry in entries.AsSpan(start, count))
					combined[entry.Codepoint] = entry;
				var key = PageKey(face, page);
				WriteGlyphPage(Path.Combine(glyphs, key + ".bin"), key, combined);
			}
		}
		catch (Exception error) when (DuxelRuntimeCache.IsUnavailable(error))
		{
			EmitDiagnostics($"FontGlyphCache[PersistenceUnavailable] {error.Message}");
		}
	}

	private static void WriteGlyphPage(string path, string key, Dictionary<int, PreparedGlyphEntry> entries)
	{
		long size = HeaderSize + sizeof(int) + ChecksumSize + entries.Count * (4 * sizeof(int) + 1);
		foreach (var glyph in entries.Values)
		{
			if (glyph.HasBitmap)
				size += 2 * sizeof(int) + glyph.Bitmap.PixelCount * (glyph.Bitmap.HasRgb ? 4L : 1L);
		}
		if (size > MaxPageBytes)
		{
			EmitDiagnostics("FontGlyphCache[PageTooLarge]");
			return;
		}
		using var bytes = new MemoryStream((int)size);
		bytes.Position = HeaderSize;
		using var writer = new BinaryWriter(bytes);
		writer.Write(entries.Count);
		foreach (var (code, glyph) in entries)
		{
			writer.Write(code);
			writer.Write(glyph.Advance);
			writer.Write(glyph.OffsetX);
			writer.Write(glyph.OffsetY);
			if (!glyph.HasBitmap)
			{
				writer.Write((byte)0);
				continue;
			}

			var bitmap = glyph.Bitmap;
			int pixels = bitmap.PixelCount;
			bool rgb = bitmap.HasRgb;
			writer.Write(rgb ? (byte)4 : (byte)1);
			writer.Write(bitmap.Width);
			writer.Write(bitmap.Height);
			writer.Write(bitmap.Alpha, 0, pixels);
			if (rgb)
				writer.Write(bitmap.Rgb!, 0, pixels * 3);
		}
		WriteEntry(path, key, GlyphMagic, bytes, "FontGlyphCache");
	}
}
