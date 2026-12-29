using System.Buffers.Binary;
using Microsoft.Win32.SafeHandles;

namespace Duxel.Core;

// Keep small metric tables instead of retaining a copy of every font and every contour.
internal sealed class TrueTypeMetrics
{
	private readonly record struct Table(long Offset, int Length);
	internal readonly record struct Bounds(short XMin, short YMax, bool HasOutline);
	private readonly ushort _unitsPerEm;
	private readonly ushort _glyphCount;
	private readonly int _metricCount;
	private readonly byte[] _advances;
	private readonly bool _shortLocations;
	private readonly byte[] _locations;
	private readonly Table _outlines;
	private readonly byte[] _map;
	private readonly byte[]? _groups;
	private readonly int _segments;
	private readonly Dictionary<uint, short>? _kerning;
	internal bool HasKerning => _kerning is { Count: > 0 };
	internal short Ascender { get; }
	internal short Descent { get; }
	internal short LineGap { get; }

	internal TrueTypeMetrics(string path, bool includeSupplementary = false)
	{
		using var file = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
		long length = RandomAccess.GetLength(file);
		Span<byte> header = stackalloc byte[12];
		ReadExactly(file, header, 0);
		var records = new byte[U16(header, 4) * 16];
		ReadExactly(file, records, header.Length);
		var tables = new Dictionary<uint, Table>();
		for (int i = 0; i < records.Length; i += 16)
		{
			var start = U32(records, i + 8);
			var size = U32(records, i + 12);
			if (size > Array.MaxLength || start + (long)size > length)
				throw new InvalidDataException("Font table exceeds file length.");
			tables[U32(records, i)] = new(start, (int)size);
		}

		Table Find(ReadOnlySpan<byte> tag) => tables.TryGetValue(U32(tag, 0), out var table) ? table
			: throw new InvalidDataException($"Missing TrueType table '{System.Text.Encoding.ASCII.GetString(tag)}'.");

		byte[] Read(ReadOnlySpan<byte> tag, int? count = null)
		{
			var table = Find(tag);
			int size = count ?? table.Length;
			if (size > table.Length)
				throw new InvalidDataException("Truncated TrueType table.");
			var bytes = GC.AllocateUninitializedArray<byte>(size);
			ReadExactly(file, bytes, table.Offset);
			return bytes;
		}

		var head = Read("head"u8, 52);
		var hhea = Read("hhea"u8, 36);
		_unitsPerEm = U16(head, 18);
		Ascender = S16(hhea, 4);
		Descent = S16(hhea, 6);
		LineGap = S16(hhea, 8);
		_metricCount = U16(hhea, 34);
		_glyphCount = U16(Read("maxp"u8, 6), 4);
		if (_unitsPerEm == 0 || _metricCount == 0 || _metricCount > _glyphCount)
			throw new InvalidDataException("Invalid TrueType metric counts.");
		_advances = Read("hmtx"u8, 4 * _metricCount);
		_shortLocations = S16(head, 50) switch
		{
			0 => true, 1 => false,
			_ => throw new InvalidDataException("Invalid TrueType location format.")
		};
		_locations = Read("loca"u8, (_glyphCount + 1) * (_shortLocations ? 2 : 4));
		_outlines = Find("glyf"u8);
		var cmap = Read("cmap"u8);
		_map = CharacterMap(cmap);
		if (includeSupplementary) _groups = FullCharacterMap(cmap);
		_segments = U16(_map, 6) / 2;
		if (_segments == 0 || 16 + 8 * _segments > _map.Length)
			throw new InvalidDataException("Invalid format 4 segment count.");
		if (tables.ContainsKey(U32("kern"u8, 0)))
			_kerning = ReadKerning(Read("kern"u8));
	}

	internal float GetScaleForPixelHeight(float height) => height / _unitsPerEm;
	internal int GetAdvanceWidth(int index) => U16(_advances, 4 * Math.Min(index, _metricCount - 1));
	internal int GetKerning(int left, int right) =>
		_kerning?.GetValueOrDefault(((uint)left << 16) | (uint)right) ?? 0;

	private uint Location(int glyph) => _shortLocations
		? (uint)U16(_locations, glyph * 2) * 2
		: U32(_locations, glyph * 4);

	// Only retain the UCS-4 groups when a caller also needs non-BMP glyphs.
	private static byte[]? FullCharacterMap(ReadOnlySpan<byte> cmap)
	{
		int count = U16(cmap, 2);
		for (int i = 0; i < count; i++)
		{
			int record = 4 + i * 8;
			if ((U16(cmap, record), U16(cmap, record + 2)) is not ((3, 10) or (0, 4)))
				continue;
			int offset = checked((int)U32(cmap, record + 4));
			if (U16(cmap, offset) != 12) continue;
			int bytes = checked((int)U32(cmap, offset + 12) * 12);
			if ((long)bytes + 16 > U32(cmap, offset + 4))
				throw new InvalidDataException("Invalid format 12 group count.");
			return cmap.Slice(offset + 16, bytes).ToArray();
		}
		return null;
	}

	internal int GetGlyphIndex(System.Text.Rune scalar)
	{
		if (scalar.IsBmp) return GetGlyphIndex((char)scalar.Value);
		if (_groups is not { } groups) return 0;
		int first = 0, last = groups.Length / 12;
		uint code = (uint)scalar.Value;
		while (first < last)
		{
			int mid = (first + last) >> 1;
			int pos = mid * 12;
			uint start = U32(groups, pos);
			if (code < start) last = mid;
			else if (code > U32(groups, pos + 4)) first = mid + 1;
			else
			{
				long index = U32(groups, pos + 8) + (long)code - start;
				return index < _glyphCount ? (int)index : 0;
			}
		}
		return 0;
	}

	internal byte[] ReadGlyph(string path, int glyph)
	{
		var (offset, length) = GlyphLocation(glyph);
		var data = new byte[length];
		using var file = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
		ReadExactly(file, data, offset);
		return data;
	}

	private (long Offset, int Length) GlyphLocation(int glyph)
	{
		if ((uint)glyph >= _glyphCount) throw new ArgumentOutOfRangeException(nameof(glyph));
		uint start = Location(glyph);
		uint end = Location(glyph + 1);
		if (end > _outlines.Length || (end != start && (long)end - start < 10))
			throw new InvalidDataException("Invalid TrueType glyph location.");
		return (_outlines.Offset + start, (int)(end - start));
	}

	internal Bounds ReadBounds(SafeFileHandle file, int glyph)
	{
		var (offset, length) = GlyphLocation(glyph);
		if (length == 0) return default;
		// Both simple and composite glyphs start with the same ten-byte header.
		Span<byte> header = stackalloc byte[10];
		ReadExactly(file, header, offset);
		return new(S16(header, 2), S16(header, 8), S16(header, 0) != 0);
	}

	private static byte[] CharacterMap(ReadOnlySpan<byte> cmap)
	{
		int offset = -1, best = int.MaxValue;
		var count = U16(cmap, 2);
		for (int i = 0; i < count; i++)
		{
			int record = 4 + i * 8;
			int priority = (U16(cmap, record), U16(cmap, record + 2)) switch
			{
				(3, 1) => 0, (0, 3) => 1, (0, 4) => 2, (0, 0) => 3, (3, 0) => 4,
				_ => int.MaxValue
			};
			if (priority >= best)
				continue;
			int address = checked((int)U32(cmap, record + 4));
			if (U16(cmap, address) == 4)
				(offset, best) = (address, priority);
		}
		if (offset < 0)
			throw new InvalidDataException("The font has no supported format 4 character map.");
		return cmap.Slice(offset, U16(cmap, offset + 2)).ToArray();
	}

	internal int GetGlyphIndex(char code)
	{
		// Format 4 end codes are sorted. Locate the first segment ending at or past code.
		int first = 0, last = _segments;
		while (first < last)
		{
			int middle = (first + last) >> 1;
			if (U16(_map, 14 + middle * 2) < code)
				first = middle + 1;
			else
				last = middle;
		}
		if (first == _segments)
			return 0;

		int starts = 16 + _segments * 2 + first * 2;
		int start = U16(_map, starts);
		if (code < start)
			return 0;
		int delta = S16(_map, starts + _segments * 2);
		int rangePosition = starts + _segments * 4;
		int range = U16(_map, rangePosition);
		int glyph = code;
		if (range != 0)
		{
			glyph = U16(_map, rangePosition + range + 2 * (code - start));
			if (glyph == 0)
				return 0;
		}
		glyph = (glyph + delta) & 0xFFFF;
		return glyph < _glyphCount ? glyph : 0;
	}

	private static Dictionary<uint, short>? ReadKerning(ReadOnlySpan<byte> data)
	{
		if (U16(data, 0) != 0)
			return null;

		var pairs = new Dictionary<uint, short>();
		int tables = U16(data, 2);
		int start = 4;
		for (int i = 0; i < tables; i++)
		{
			int length = U16(data, start + 2);
			if ((U16(data, start + 4) >> 8) == 0)
			{
				int count = U16(data, start + 6);
				for (int j = 0, position = start + 14; j < count; j++, position += 6)
					pairs[U32(data, position)] = S16(data, position + 4);
			}
			start += length;
		}
		return pairs;
	}

	private static void ReadExactly(SafeFileHandle file, Span<byte> data, long offset)
	{
		while (!data.IsEmpty)
		{
			int count = RandomAccess.Read(file, data, offset);
			if (count == 0)
				throw new EndOfStreamException("Truncated font file.");
			data = data[count..];
			offset += count;
		}
	}

	private static ushort U16(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadUInt16BigEndian(bytes[offset..]);
	private static short S16(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadInt16BigEndian(bytes[offset..]);
	private static uint U32(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadUInt32BigEndian(bytes[offset..]);
}
