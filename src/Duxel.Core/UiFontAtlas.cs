using System.Runtime.CompilerServices;

namespace Duxel.Core;

public readonly record struct UiGlyphInfo(
	float AdvanceX,
	float OffsetX,
	float OffsetY,
	float Width,
	float Height,
	UiRect UvRect
);

public readonly record struct UiFontRange(int Start, int End);

public readonly record struct UiFontSource(string FontPath, IReadOnlyList<int> Codepoints, int Priority = 0, float Scale = 1f);

public sealed class UiFontAtlas
{
	public int Width { get; }
	public int Height { get; }
	public UiTextureFormat Format { get; }
	public byte[] Pixels { get; }
	public IReadOnlyDictionary<int, UiGlyphInfo> Glyphs { get; }
	public IReadOnlyDictionary<uint, float> Kerning { get; }
	public float Ascent { get; }
	public float Descent { get; }
	public float LineGap { get; }
	public float LineHeight => Ascent - Descent + LineGap;
	public int FallbackCodepoint { get; }

	private int _lastGlyphCodepoint;
	private UiGlyphInfo _lastGlyph;
	private bool _lastGlyphValid;
	private uint _lastKerningKey;
	private float _lastKerningValue;
	private bool _lastKerningValid;
	private const int KerningCacheSlots = 8;
	private readonly uint[] _kerningCacheKeys = new uint[KerningCacheSlots];
	private readonly float[] _kerningCacheValues = new float[KerningCacheSlots];
	private readonly bool[] _kerningCacheValid = new bool[KerningCacheSlots];
	private int _kerningCacheWriteIndex;

	// Fast ASCII glyph cache (0-127)
	private const int AsciiCacheSize = 128;
	private readonly UiGlyphInfo[] _asciiGlyphs = new UiGlyphInfo[AsciiCacheSize];
	private readonly bool[] _asciiGlyphValid = new bool[AsciiCacheSize];

	public UiFontAtlas(int width, int height, UiTextureFormat format, byte[] pixels)
		: this(width, height, format, pixels, new Dictionary<int, UiGlyphInfo>(), new Dictionary<uint, float>(), 0, 0, 0, -1)
	{
	}

	public UiFontAtlas(
		int width,
		int height,
		UiTextureFormat format,
		byte[] pixels,
		IReadOnlyDictionary<int, UiGlyphInfo> glyphs,
		IReadOnlyDictionary<uint, float> kerning,
		float ascent,
		float descent,
		float lineGap,
		int fallbackCodepoint
	)
	{
		Width = width;
		Height = height;
		Format = format;
		Pixels = pixels;
		Glyphs = glyphs;
		Kerning = kerning;
		Ascent = ascent;
		Descent = descent;
		LineGap = lineGap;
		FallbackCodepoint = fallbackCodepoint;

		// Pre-populate ASCII glyph cache
		for (int i = 0; i < AsciiCacheSize; i++)
		{
			if (glyphs.TryGetValue(i, out var g))
			{
				_asciiGlyphs[i] = g;
				_asciiGlyphValid[i] = true;
			}
		}
	}

	public bool TryGetGlyph(char c, out UiGlyphInfo glyph) => TryGetGlyph((int)c, out glyph);

	public bool TryGetGlyph(int codepoint, out UiGlyphInfo glyph)
	{
		if (_lastGlyphValid && _lastGlyphCodepoint == codepoint)
		{
			glyph = _lastGlyph;
			return true;
		}

		if (Glyphs.TryGetValue(codepoint, out glyph))
		{
			_lastGlyphCodepoint = codepoint;
			_lastGlyph = glyph;
			_lastGlyphValid = true;
			return true;
		}

		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool GetGlyphOrFallback(int codepoint, out UiGlyphInfo glyph)
	{
		// Fast path: ASCII range — direct array lookup, no hashing
		if ((uint)codepoint < AsciiCacheSize)
		{
			if (_asciiGlyphValid[codepoint])
			{
				glyph = _asciiGlyphs[codepoint];
				return true;
			}
			glyph = default;
			return false;
		}

		return GetGlyphOrFallbackSlow(codepoint, out glyph);
	}

	private bool GetGlyphOrFallbackSlow(int codepoint, out UiGlyphInfo glyph)
	{
		if (_lastGlyphValid && _lastGlyphCodepoint == codepoint)
		{
			glyph = _lastGlyph;
			return true;
		}

		if (Glyphs.TryGetValue(codepoint, out glyph))
		{
			_lastGlyphCodepoint = codepoint;
			_lastGlyph = glyph;
			_lastGlyphValid = true;
			return true;
		}

		return false;
	}

	public float GetKerning(int left, int right)
	{
		var key = ((uint)left << 16) | (uint)right;
		if (_lastKerningValid && _lastKerningKey == key)
		{
			return _lastKerningValue;
		}

		for (var i = 0; i < KerningCacheSlots; i++)
		{
			if (_kerningCacheValid[i] && _kerningCacheKeys[i] == key)
			{
				var cached = _kerningCacheValues[i];
				_lastKerningKey = key;
				_lastKerningValue = cached;
				_lastKerningValid = true;
				return cached;
			}
		}

		if (Kerning.TryGetValue(key, out var value))
		{
			_lastKerningKey = key;
			_lastKerningValue = value;
			_lastKerningValid = true;
			StoreKerningCache(key, value);
			return value;
		}

		_lastKerningKey = key;
		_lastKerningValue = 0f;
		_lastKerningValid = true;
		StoreKerningCache(key, 0f);
		return 0f;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void StoreKerningCache(uint key, float value)
	{
		var slot = _kerningCacheWriteIndex;
		_kerningCacheKeys[slot] = key;
		_kerningCacheValues[slot] = value;
		_kerningCacheValid[slot] = true;
		_kerningCacheWriteIndex = (slot + 1) % KerningCacheSlots;
	}

	public UiTextureUpdate CreateTextureUpdate(UiTextureId textureId, UiTextureUpdateKind kind = UiTextureUpdateKind.Create) =>
		new(kind, textureId, Format, Width, Height, Pixels);

	public UiVector2 GetWhitePixelUv()
	{
		if (Width <= 0 || Height <= 0)
		{
			throw new InvalidOperationException("Font atlas size must be positive.");
		}

		return new UiVector2(0.5f / Width, 0.5f / Height);
	}
}

public static partial class UiFontAtlasBuilder
{
	public static Action<string>? DiagnosticsLog { get; set; }

	private static readonly object CacheLock = new();
	private static readonly Dictionary<string, UiFontAtlas> AtlasCache = new();
	private static readonly Dictionary<string, TrueTypeMetrics> FontCache = new(StringComparer.Ordinal);
	private static readonly Dictionary<GlyphCacheKey, PreparedGlyphEntry> GlyphBitmapCache = new();
	private static readonly Queue<string> AtlasCacheOrder = new();
	private static readonly Queue<string> FontCacheOrder = new();
	private static readonly Queue<GlyphCacheKey> GlyphCacheOrder = new();
	private const int MaxAtlasCacheEntries = 8;
	private const int MaxFontCacheEntries = 32;
	private const int MaxGlyphCacheEntries = 4096;
	private const int MaxKerningGlyphs = 384;
	private static Func<IPlatformGlyphBitmapRasterizer?>? PlatformGlyphRasterizerFactory;

	private readonly record struct GlyphCacheKey(string Face, int Codepoint);
	private readonly record struct PreparedGlyphEntry(int Codepoint, float Advance, float OffsetX, float OffsetY, GlyphBitmap Bitmap, bool HasBitmap);

	private static void EmitDiagnostics(string message)
	{
		try
		{
			DiagnosticsLog?.Invoke(message);
		}
		catch
		{
		}
	}

	public static void ConfigurePlatformGlyphRasterizerFactory(Func<IPlatformGlyphBitmapRasterizer?>? factory)
	{
		PlatformGlyphRasterizerFactory = factory;
	}

	public static bool TryCreateFromTtfMergedCached(
		IReadOnlyList<UiFontSource> sources,
		int fontSize,
		int atlasWidth,
		int atlasHeight,
		int padding,
		int oversample,
		out UiFontAtlas atlas
	)
	{
		if (sources.Count == 0)
		{
			atlas = null!;
			return false;
		}

		try
		{
			var request = PrepareRequest(sources, fontSize, atlasWidth, atlasHeight, padding, oversample,
				includeKerning: true, ResolveGlyphRasterizer().CacheKeyTag);
			return TryGetAtlas(request, GetCacheDirectory(), out atlas);
		}
		catch (Exception error) when (DuxelRuntimeCache.IsUnavailable(error))
		{
			EmitDiagnostics($"FontAtlasCache[SourceUnavailable] {error.Message}");
			atlas = null!;
			return false;
		}
	}

	public static bool TryCreateFromTtfCached(
		string fontPath,
		IReadOnlyList<int> codepoints,
		int fontSize,
		int atlasWidth,
		int atlasHeight,
		int padding,
		int oversample,
		out UiFontAtlas atlas
	)
	{
		if (string.IsNullOrWhiteSpace(fontPath) || codepoints.Count == 0)
		{
			atlas = null!;
			return false;
		}

		var source = new UiFontSource(fontPath, codepoints, 0, 1f);
		return TryCreateFromTtfMergedCached([source], fontSize, atlasWidth, atlasHeight, padding, oversample, out atlas);
	}

	public static void ClearCache()
	{
		lock (CacheLock)
		{
			AtlasCache.Clear();
			FontCache.Clear();
			FontIdentities.Clear();
			FontIdentityOrder.Clear();
			GlyphBitmapCache.Clear();
			AtlasCacheOrder.Clear();
			FontCacheOrder.Clear();
			GlyphCacheOrder.Clear();
		}
	}

	private static TrueTypeMetrics GetCachedFont(in AtlasSource source)
	{
		lock (CacheLock)
		{
			if (FontCache.TryGetValue(source.Hash, out var cached))
				return cached;
		}

		var font = new TrueTypeMetrics(source.FontPath);
		if (GetFontHash(source.FontPath) != source.Hash)
			throw new IOException("The font changed while its metrics were being read.");
		lock (CacheLock)
		{
			if (FontCache.TryAdd(source.Hash, font))
			{
				FontCacheOrder.Enqueue(source.Hash);
				TrimCache(FontCache, FontCacheOrder, MaxFontCacheEntries);
			}
			return font;
		}
	}

	private static bool TryGetCachedBitmap(GlyphCacheKey key, out PreparedGlyphEntry glyph)
	{
		lock (CacheLock)
		{
			return GlyphBitmapCache.TryGetValue(key, out glyph);
		}
	}

	private static void StoreCachedBitmap(GlyphCacheKey key, PreparedGlyphEntry glyph)
	{
		lock (CacheLock)
		{
			if (!GlyphBitmapCache.ContainsKey(key))
			{
				GlyphCacheOrder.Enqueue(key);
			}
			GlyphBitmapCache[key] = glyph;
			TrimCache(GlyphBitmapCache, GlyphCacheOrder, MaxGlyphCacheEntries);
		}
	}

	private static void StoreAtlasCache(string cacheKey, UiFontAtlas atlas)
	{
		lock (CacheLock)
		{
			if (!AtlasCache.ContainsKey(cacheKey))
			{
				AtlasCacheOrder.Enqueue(cacheKey);
			}
			AtlasCache[cacheKey] = atlas;
			TrimCache(AtlasCache, AtlasCacheOrder, MaxAtlasCacheEntries);
		}
	}

	private static void TrimCache<TKey, TValue>(Dictionary<TKey, TValue> cache, Queue<TKey> order, int maxEntries)
		where TKey : notnull
	{
		while (cache.Count > maxEntries && order.Count > 0)
		{
			var key = order.Dequeue();
			cache.Remove(key);
		}
	}

	private static bool IsDiskCacheEnabled()
	{
		var raw = Environment.GetEnvironmentVariable("DUXEL_FONT_DISK_CACHE");
		if (string.IsNullOrWhiteSpace(raw))
		{
			return true;
		}

		raw = raw.Trim();
		if (raw == "0")
		{
			return false;
		}

		if (raw == "1")
		{
			return true;
		}

		if (bool.TryParse(raw, out var parsed))
		{
			return parsed;
		}

		return true;
	}

	public static bool InvalidateCacheForSources(IReadOnlyList<UiFontSource> sources, int fontSize, int atlasWidth, int atlasHeight, int padding, int oversample)
	{
		if (sources.Count == 0)
		{
			return false;
		}

		var request = PrepareRequest(sources, fontSize, atlasWidth, atlasHeight, padding, oversample,
			includeKerning: true, ResolveGlyphRasterizer().CacheKeyTag);
		lock (CacheLock)
		{
			return AtlasCache.Remove(request.Key);
		}
	}

	public static UiFontAtlas CreateFromTtf(
		string fontPath,
		int fontSize = 18,
		int atlasWidth = 512,
		int atlasHeight = 512,
		int padding = 1,
		int oversample = 2
	)
	{
		var ranges = new[] { new UiFontRange(32, 126) };
		return CreateFromTtf(fontPath, ranges, fontSize, atlasWidth, atlasHeight, padding, oversample);
	}

	public static UiFontAtlas CreateFromTtf(
		string fontPath,
		IReadOnlyList<UiFontRange> ranges,
		int fontSize = 18,
		int atlasWidth = 512,
		int atlasHeight = 512,
		int padding = 1,
		int oversample = 2
	)
	{
		if (string.IsNullOrWhiteSpace(fontPath))
		{
			throw new InvalidOperationException("Font path must be provided.");
		}

		if (ranges.Count == 0)
		{
			throw new InvalidOperationException("At least one font range must be provided.");
		}

		var codepoints = new List<int>();
		foreach (var range in ranges)
		{
			var start = Math.Max(0, range.Start);
			var end = Math.Max(start, range.End);
			if (end > char.MaxValue)
			{
				throw new InvalidOperationException("Font ranges beyond U+FFFF are not supported yet.");
			}
			for (var c = start; c <= end; c++)
			{
				codepoints.Add(c);
			}
		}

		return CreateFromTtf(fontPath, codepoints, fontSize, atlasWidth, atlasHeight, padding, oversample);
	}

	public static UiFontAtlas CreateFromTtf(
		string fontPath,
		IReadOnlyList<int> codepoints,
		int fontSize = 18,
		int atlasWidth = 512,
		int atlasHeight = 512,
		int padding = 1,
		int oversample = 2,
		bool includeKerning = true
	)
	{
		return CreateFromTtfMerged(
			new[] { new UiFontSource(fontPath, codepoints) },
			fontSize,
			atlasWidth,
			atlasHeight,
			padding,
			oversample,
			includeKerning
		);
	}

	public static UiFontAtlas CreateFromTtfMerged(
		IReadOnlyList<UiFontSource> sources,
		int fontSize = 18,
		int atlasWidth = 512,
		int atlasHeight = 512,
		int padding = 1,
		int oversample = 2,
		bool includeKerning = true
	) => CreateFromTtfMerged(sources, fontSize, atlasWidth, atlasHeight, padding, oversample, includeKerning, persist: true);

	internal static UiFontAtlas CreateFromTtfMerged(
		IReadOnlyList<UiFontSource> sources, int fontSize, int atlasWidth, int atlasHeight,
		int padding, int oversample, bool includeKerning, bool persist, bool allowMissing = false, bool compactHeight = false)
	{
		if (sources.Count == 0)
		{
			throw new InvalidOperationException("At least one font source must be provided.");
		}

		if (oversample < 1)
		{
			throw new InvalidOperationException("Oversample must be >= 1.");
		}

		ArgumentOutOfRangeException.ThrowIfNegative(padding);
		var glyphRasterizer = ResolveGlyphRasterizer();
		var request = PrepareRequest(sources, fontSize, atlasWidth, atlasHeight, padding, oversample,
			includeKerning, glyphRasterizer.CacheKeyTag, compactHeight);
		var orderedSources = request.Sources;
		var directory = GetCacheDirectory();
		if (TryGetAtlas(request, directory, out var cached))
			return cached;

		EmitDiagnostics("FontAtlasCache[MissBuild]");
		var primary = GetCachedFont(orderedSources[0]);
		var primaryScale = primary.GetScaleForPixelHeight((int)MathF.Max(1f, fontSize * orderedSources[0].Scale));
		var ascent = primary.Ascender * primaryScale;
		var descent = primary.Descent * primaryScale;
		var lineGap = primary.LineGap * primaryScale;

		if (atlasWidth <= 0 || atlasHeight <= 0)
			throw new InvalidOperationException("Font atlas size must be positive.");
		// Scalar glyphs need only alpha. Promote once on the first subpixel glyph,
		// including earlier sources in a merged atlas.
		byte[]? pixels = null;
		var storageHeight = compactHeight ? 0 : atlasHeight;
		var format = UiTextureFormat.R8GlyphAlpha;
		var glyphs = new Dictionary<int, UiGlyphInfo>(orderedSources[0].Codepoints.Count);
		var kerning = new Dictionary<uint, float>();
		var x = padding;
		var y = padding;
		var rowHeight = 0;
		var unavailable = 0;

		for (var sourceIndex = 0; sourceIndex < orderedSources.Length; sourceIndex++)
		{
			var source = orderedSources[sourceIndex];
			var font = sourceIndex == 0 ? primary : GetCachedFont(source);
			var renderScale = font.GetScaleForPixelHeight((int)MathF.Max(1f, fontSize * source.Scale * oversample));
			var pixelScale = font.GetScaleForPixelHeight((int)MathF.Max(1f, fontSize * source.Scale));
			var baselineDelta = font.Ascender * pixelScale - ascent;
			// PrepareRequest owns these lists. Preserve source priority without a second
			// codepoint map, and keep unavailable input out of the native rasterizer.
			var pendingCodepoints = source.Codepoints;
			if (sourceIndex != 0)
				pendingCodepoints.RemoveAll(glyphs.ContainsKey);
			if (allowMissing)
				unavailable += pendingCodepoints.RemoveAll(code => font.GetGlyphIndex((char)code) == 0);

			var prepared = PrepareGlyphs(directory, persist, source, pendingCodepoints, font, fontSize,
				oversample, renderScale, pixelScale, glyphRasterizer);

			for (var i = 0; i < prepared.Length; i++)
			{
				var entry = prepared[i];
				var offsetY = entry.Codepoint == ' ' ? 0f : entry.OffsetY + baselineDelta;
				if (!entry.HasBitmap)
				{
					glyphs[entry.Codepoint] = new UiGlyphInfo(entry.Advance, entry.OffsetX, offsetY, 0, 0, new UiRect(0, 0, 0, 0));
					continue;
				}

				var bitmap = entry.Bitmap;
				var glyphWidth = bitmap.Width + padding;
				var glyphHeight = bitmap.Height + padding;

				if (x + glyphWidth > atlasWidth)
				{
					x = padding;
					y += rowHeight + padding;
					rowHeight = 0;
				}

				if (x + glyphWidth > atlasWidth || y + glyphHeight > atlasHeight)
				{
					throw new InvalidOperationException("Font atlas size is insufficient for glyph set.");
				}

				// App atlases grow by whole powers of two. A guard row prevents linear
				// sampling from clamping to the last glyph. Explicit builder sizes stay exact.
				int required = Math.Min(atlasHeight, y + bitmap.Height + 1);
				if (storageHeight < required)
				{
					storageHeight = CompactHeight(atlasHeight, required);
					if (pixels != null) Array.Resize(ref pixels, format.ByteCount(atlasWidth, storageHeight));
				}
				if (pixels is null)
				{
					if (bitmap.HasRgb) format = UiTextureFormat.Rgba8Unorm;
					pixels = new byte[format.ByteCount(atlasWidth, storageHeight)];
					pixels.AsSpan(0, format.BlockBytes()).Fill(255);
				}
				else if (format == UiTextureFormat.R8GlyphAlpha && bitmap.HasRgb)
				{
					pixels = UiTextureLayout.ExpandGlyphAlpha(pixels);
					format = UiTextureFormat.Rgba8Unorm;
				}
				if (format == UiTextureFormat.R8GlyphAlpha)
				{
					for (int row = 0; row < bitmap.Height; row++)
						bitmap.Alpha.AsSpan(row * bitmap.Width, bitmap.Width).CopyTo(pixels.AsSpan((y + row) * atlasWidth + x));
					// A transparent first texel at zero padding leaves the reserved white pixel untouched.
					if (x == 0 && y == 0 && pixels[0] == 0) pixels[0] = 255;
				}
				else
					BlitAlpha(pixels, atlasWidth, storageHeight, x, y, bitmap);

				var uv = new UiRect(
					x / (float)atlasWidth,
					y / (float)atlasHeight,
					bitmap.Width / (float)atlasWidth,
					bitmap.Height / (float)atlasHeight
				);
				glyphs[entry.Codepoint] = new UiGlyphInfo(entry.Advance, entry.OffsetX, offsetY, bitmap.Width, bitmap.Height, uv);

				x += glyphWidth + padding;
				rowHeight = Math.Max(rowHeight, glyphHeight);
			}
		}

		if (includeKerning && primary.HasKerning)
		{
			var kerningList = SelectKerningSubset(orderedSources[0].Codepoints);
			var indices = kerningList.ConvertAll(cp => primary.GetGlyphIndex((char)cp));
			for (var i = 0; i < kerningList.Count; i++)
			{
				var left = kerningList[i];
				for (var j = 0; j < kerningList.Count; j++)
				{
					var right = kerningList[j];
					var kern = primary.GetKerning(indices[i], indices[j]);
					if (kern == 0)
					{
						continue;
					}
					var key = ((uint)left << 16) | (uint)right;
					kerning[key] = kern * primaryScale;
				}
			}
		}

		var fallback = ResolveFallbackCodepoint(glyphs);
		if (pixels is null)
		{
			if (storageHeight == 0) storageHeight = CompactHeight(atlasHeight, 1);
			pixels = new byte[format.ByteCount(atlasWidth, storageHeight)];
			pixels[0] = 255;
		}
		if (storageHeight != atlasHeight)
		{
			float scale = atlasHeight / storageHeight;
			foreach (var (code, glyph) in glyphs)
			{
				var uv = glyph.UvRect;
				glyphs[code] = glyph with { UvRect = new(uv.X, uv.Y * scale, uv.Width, uv.Height * scale) };
			}
		}
		var atlas = new UiFontAtlas(atlasWidth, storageHeight, format, pixels, glyphs, kerning, ascent, descent, lineGap, fallback);
		if (unavailable != 0)
		{
			// Do not publish a partial result for an explicit request for the same set.
			EmitDiagnostics($"FontAtlas[UnavailableGlyphs] Count={unavailable}");
			return atlas;
		}
		StoreAtlasCache(request.Key, atlas);
		if (persist && directory is not null)
			WriteAtlas(directory, request.Key, atlas);
		return atlas;
	}

	private static int CompactHeight(int height, int required)
	{
		while (height % 2 == 0 && height / 2 >= required) height /= 2;
		return height;
	}

	private static IPlatformGlyphBitmapRasterizer ResolveGlyphRasterizer() =>
		PlatformGlyphRasterizerFactory?.Invoke() ?? throw new InvalidOperationException(
			"A platform glyph rasterizer must be configured before building a font atlas.");

	private static bool IsFontRasterParallelEnabled()
	{
		var raw = Environment.GetEnvironmentVariable("DUXEL_FONT_RASTER_PARALLEL");
		if (string.IsNullOrWhiteSpace(raw))
		{
			return true;
		}

		raw = raw.Trim();
		if (raw == "0")
		{
			return false;
		}

		if (raw == "1")
		{
			return true;
		}

		if (bool.TryParse(raw, out var parsed))
		{
			return parsed;
		}

		return true;
	}

	private static List<int> SelectKerningSubset(IReadOnlyList<int> list)
	{
		if (list.Count <= MaxKerningGlyphs)
		{
			return new List<int>(list);
		}

		var selected = new List<int>(MaxKerningGlyphs);
		for (var i = 0; i < list.Count && selected.Count < MaxKerningGlyphs; i++)
		{
			var cp = list[i];
			if (cp <= 0x7E)
			{
				selected.Add(cp);
			}
		}

		for (var i = 0; i < list.Count && selected.Count < MaxKerningGlyphs; i++)
		{
			var cp = list[i];
			if (cp >= 0xAC00 && cp <= 0xD7A3)
			{
				selected.Add(cp);
			}
		}

		for (var i = 0; i < list.Count && selected.Count < MaxKerningGlyphs; i++)
		{
			selected.Add(list[i]);
		}

		return selected;
	}

	private static List<int> NormalizeCodepoints(IReadOnlyList<int> codepoints)
	{
		var sorted = new List<int>(codepoints);
		sorted.Sort();
		int unique = 0;
		for (int i = 0; i < sorted.Count; i++)
		{
			if (unique == 0 || sorted[i] != sorted[unique - 1])
				sorted[unique++] = sorted[i];
		}
		sorted.RemoveRange(unique, sorted.Count - unique);
		return sorted;
	}

	public static UiFontAtlas CreateBuiltInAscii5x7(
		int scale = 2,
		int padding = 1,
		int columns = 16
	)
	{
		const int glyphWidth = 5;
		const int glyphHeight = 7;
		const int firstChar = 32;
		const int lastChar = 126;
		var glyphCount = lastChar - firstChar + 1;

		var cellWidth = (glyphWidth * scale) + (padding * 2);
		var cellHeight = (glyphHeight * scale) + (padding * 2);
		var rows = (int)Math.Ceiling(glyphCount / (double)columns);
		var atlasWidth = cellWidth * columns;
		var atlasHeight = cellHeight * rows;

		var pixels = new byte[checked(atlasWidth * atlasHeight)];
		var glyphs = new Dictionary<int, UiGlyphInfo>(glyphCount);
		var kerning = new Dictionary<uint, float>();
		var glyphPixelWidth = glyphWidth * scale;
		var glyphPixelHeight = glyphHeight * scale;

		for (var i = 0; i < glyphCount; i++)
		{
			var codepoint = firstChar + i;
			var col = i % columns;
			var row = i / columns;
			var baseX = (col * cellWidth) + padding;
			var baseY = (row * cellHeight) + padding;

			var pattern = GetGlyphPattern((char)codepoint);
			DrawPattern(pixels, atlasWidth, atlasHeight, baseX, baseY, scale, pattern);

			var uv = new UiRect(
				baseX / (float)atlasWidth,
				baseY / (float)atlasHeight,
				glyphPixelWidth / (float)atlasWidth,
				glyphPixelHeight / (float)atlasHeight
			);
			var offsetY = -glyphPixelHeight;
			var advance = glyphPixelWidth + padding;
			glyphs[codepoint] = new UiGlyphInfo(advance, 0, offsetY, glyphPixelWidth, glyphPixelHeight, uv);
		}

		var fallback = ResolveFallbackCodepoint(glyphs);
		return new UiFontAtlas(atlasWidth, atlasHeight, UiTextureFormat.R8CoverageUnorm, pixels, glyphs, kerning, glyphPixelHeight, 0, padding, fallback);
	}

	private static int ResolveFallbackCodepoint(IReadOnlyDictionary<int, UiGlyphInfo> glyphs)
	{
		if (glyphs.ContainsKey('?'))
		{
			return '?';
		}
		if (glyphs.ContainsKey(' '))
		{
			return ' ';
		}
		foreach (var key in glyphs.Keys)
		{
			return key;
		}
		return -1;
	}

	private static void DrawPattern(byte[] pixels, int width, int height, int x, int y, int scale, byte[] pattern)
	{
		for (var row = 0; row < pattern.Length; row++)
		{
			var bits = pattern[row];
			for (var col = 0; col < 5; col++)
			{
				if (((bits >> (4 - col)) & 0x1) == 0)
				{
					continue;
				}

				var startX = x + (col * scale);
				var startY = y + (row * scale);

				for (var sy = 0; sy < scale; sy++)
				{
					for (var sx = 0; sx < scale; sx++)
					{
						var px = startX + sx;
						var py = startY + sy;
						if ((uint)px >= (uint)width || (uint)py >= (uint)height)
						{
							continue;
						}

						pixels[py * width + px] = 255;
					}
				}
			}
		}
	}

	private static byte[] GetGlyphPattern(char c)
	{
		if (c == ' ')
		{
			return EmptyGlyph;
		}

		if (Glyphs.TryGetValue(c, out var glyph))
		{
			return glyph;
		}

		if (Glyphs.TryGetValue(char.ToUpperInvariant(c), out glyph))
		{
			return glyph;
		}

		return UnknownGlyph;
	}

	private static readonly byte[] EmptyGlyph = [
		0b00000,
		0b00000,
		0b00000,
		0b00000,
		0b00000,
		0b00000,
		0b00000
	];

	private static readonly byte[] UnknownGlyph = [
		0b11111,
		0b10001,
		0b10101,
		0b10101,
		0b10101,
		0b10001,
		0b11111
	];

	private static readonly Dictionary<char, byte[]> Glyphs = new()
	{
		['0'] = [0b01110, 0b10001, 0b10011, 0b10101, 0b11001, 0b10001, 0b01110],
		['1'] = [0b00100, 0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
		['2'] = [0b01110, 0b10001, 0b00001, 0b00110, 0b01000, 0b10000, 0b11111],
		['3'] = [0b11110, 0b00001, 0b00001, 0b01110, 0b00001, 0b00001, 0b11110],
		['4'] = [0b00010, 0b00110, 0b01010, 0b10010, 0b11111, 0b00010, 0b00010],
		['5'] = [0b11111, 0b10000, 0b11110, 0b00001, 0b00001, 0b10001, 0b01110],
		['6'] = [0b00110, 0b01000, 0b10000, 0b11110, 0b10001, 0b10001, 0b01110],
		['7'] = [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b01000, 0b01000],
		['8'] = [0b01110, 0b10001, 0b10001, 0b01110, 0b10001, 0b10001, 0b01110],
		['9'] = [0b01110, 0b10001, 0b10001, 0b01111, 0b00001, 0b00010, 0b01100],
		['A'] = [0b01110, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
		['B'] = [0b11110, 0b10001, 0b10001, 0b11110, 0b10001, 0b10001, 0b11110],
		['C'] = [0b01110, 0b10001, 0b10000, 0b10000, 0b10000, 0b10001, 0b01110],
		['D'] = [0b11100, 0b10010, 0b10001, 0b10001, 0b10001, 0b10010, 0b11100],
		['E'] = [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b11111],
		['F'] = [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b10000],
		['G'] = [0b01110, 0b10001, 0b10000, 0b10111, 0b10001, 0b10001, 0b01110],
		['H'] = [0b10001, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
		['I'] = [0b01110, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
		['J'] = [0b00111, 0b00010, 0b00010, 0b00010, 0b10010, 0b10010, 0b01100],
		['K'] = [0b10001, 0b10010, 0b10100, 0b11000, 0b10100, 0b10010, 0b10001],
		['L'] = [0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b11111],
		['M'] = [0b10001, 0b11011, 0b10101, 0b10001, 0b10001, 0b10001, 0b10001],
		['N'] = [0b10001, 0b11001, 0b10101, 0b10011, 0b10001, 0b10001, 0b10001],
		['O'] = [0b01110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
		['P'] = [0b11110, 0b10001, 0b10001, 0b11110, 0b10000, 0b10000, 0b10000],
		['Q'] = [0b01110, 0b10001, 0b10001, 0b10001, 0b10101, 0b10010, 0b01101],
		['R'] = [0b11110, 0b10001, 0b10001, 0b11110, 0b10100, 0b10010, 0b10001],
		['S'] = [0b01111, 0b10000, 0b10000, 0b01110, 0b00001, 0b00001, 0b11110],
		['T'] = [0b11111, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100],
		['U'] = [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
		['V'] = [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01010, 0b00100],
		['W'] = [0b10001, 0b10001, 0b10001, 0b10101, 0b10101, 0b10101, 0b01010],
		['X'] = [0b10001, 0b10001, 0b01010, 0b00100, 0b01010, 0b10001, 0b10001],
		['Y'] = [0b10001, 0b10001, 0b01010, 0b00100, 0b00100, 0b00100, 0b00100],
		['Z'] = [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b10000, 0b11111],
		['a'] = [0b00000, 0b00000, 0b01110, 0b00001, 0b01111, 0b10001, 0b01111],
		['b'] = [0b10000, 0b10000, 0b11110, 0b10001, 0b10001, 0b10001, 0b11110],
		['c'] = [0b00000, 0b00000, 0b01110, 0b10001, 0b10000, 0b10001, 0b01110],
		['d'] = [0b00001, 0b00001, 0b01111, 0b10001, 0b10001, 0b10001, 0b01111],
		['e'] = [0b00000, 0b00000, 0b01110, 0b10001, 0b11111, 0b10000, 0b01110],
		['f'] = [0b00110, 0b01001, 0b01000, 0b11100, 0b01000, 0b01000, 0b01000],
		['g'] = [0b00000, 0b00000, 0b01111, 0b10001, 0b10001, 0b01111, 0b00001],
		['h'] = [0b10000, 0b10000, 0b11110, 0b10001, 0b10001, 0b10001, 0b10001],
		['i'] = [0b00100, 0b00000, 0b01100, 0b00100, 0b00100, 0b00100, 0b01110],
		['j'] = [0b00010, 0b00000, 0b00110, 0b00010, 0b00010, 0b10010, 0b01100],
		['k'] = [0b10000, 0b10000, 0b10010, 0b10100, 0b11000, 0b10100, 0b10010],
		['l'] = [0b11000, 0b01000, 0b01000, 0b01000, 0b01000, 0b01000, 0b11100],
		['m'] = [0b00000, 0b00000, 0b11010, 0b10101, 0b10101, 0b10101, 0b10101],
		['n'] = [0b00000, 0b00000, 0b11110, 0b10001, 0b10001, 0b10001, 0b10001],
		['o'] = [0b00000, 0b00000, 0b01110, 0b10001, 0b10001, 0b10001, 0b01110],
		['p'] = [0b00000, 0b00000, 0b11110, 0b10001, 0b10001, 0b11110, 0b10000],
		['q'] = [0b00000, 0b00000, 0b01111, 0b10001, 0b10001, 0b01111, 0b00001],
		['r'] = [0b00000, 0b00000, 0b10110, 0b11001, 0b10000, 0b10000, 0b10000],
		['s'] = [0b00000, 0b00000, 0b01111, 0b10000, 0b01110, 0b00001, 0b11110],
		['t'] = [0b01000, 0b01000, 0b11100, 0b01000, 0b01000, 0b01001, 0b00110],
		['u'] = [0b00000, 0b00000, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
		['v'] = [0b00000, 0b00000, 0b10001, 0b10001, 0b10001, 0b01010, 0b00100],
		['w'] = [0b00000, 0b00000, 0b10001, 0b10001, 0b10101, 0b10101, 0b01010],
		['x'] = [0b00000, 0b00000, 0b10001, 0b01010, 0b00100, 0b01010, 0b10001],
		['y'] = [0b00000, 0b00000, 0b10001, 0b10001, 0b10001, 0b01111, 0b00001],
		['z'] = [0b00000, 0b00000, 0b11111, 0b00010, 0b00100, 0b01000, 0b11111],
	};

	private static void BlitAlpha(byte[] pixels, int width, int height, int x, int y, GlyphBitmap bitmap)
	{
		var hasRgb = bitmap.HasRgb;

		for (var row = 0; row < bitmap.Height; row++)
		{
			for (var col = 0; col < bitmap.Width; col++)
			{
				var pixelIndex = (row * bitmap.Width) + col;
				var alpha = bitmap.Alpha[pixelIndex];

				if (hasRgb)
				{
					var rgbIndex = pixelIndex * 3;
					var r = bitmap.Rgb![rgbIndex];
					var g = bitmap.Rgb[rgbIndex + 1];
					var b = bitmap.Rgb[rgbIndex + 2];
					if (r == 0 && g == 0 && b == 0)
					{
						continue;
					}

					var px = x + col;
					var py = y + row;
					if ((uint)px >= (uint)width || (uint)py >= (uint)height)
					{
						continue;
					}

					var index = (py * width + px) * 4;
					pixels[index + 0] = r;
					pixels[index + 1] = g;
					pixels[index + 2] = b;
					pixels[index + 3] = Math.Max(r, Math.Max(g, b));
				}
				else
				{
					if (alpha == 0)
					{
						continue;
					}

					var px = x + col;
					var py = y + row;
					if ((uint)px >= (uint)width || (uint)py >= (uint)height)
					{
						continue;
					}

					var index = (py * width + px) * 4;
					pixels[index + 0] = 255;
					pixels[index + 1] = 255;
					pixels[index + 2] = 255;
					pixels[index + 3] = alpha;
				}
			}
		}
	}
}
