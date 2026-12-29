using System.Buffers.Binary;
using System.Text;
using Duxel.Core;

namespace Duxel.Browser;

internal sealed partial class BrowserText
{
    // System faces are available to Canvas only. The two Fluent icon faces,
    // however, are mounted in the app and contain simple TrueType outlines.
    // Keep the small metrics tables and let the normal vector cache own the curves.
    private readonly Dictionary<string, TrueTypeMetrics> _iconFonts = new(StringComparer.Ordinal);

    private bool TryFluentIcon(in PlatformTextMeshRequest request, out PlatformTextMeshResult mesh)
    {
        mesh = default;
        var path = request.FontPath;
        if (Path.GetFileName(path) is not (UiFluentRegularIconFont.FileName or UiFluentFilledIconFont.FileName)
            || !Rune.TryGetRuneAt(request.Text, 0, out var code) || code.Utf16SequenceLength != request.Text.Length)
            return false;

        if (!_iconFonts.TryGetValue(path, out var face))
            _iconFonts.Add(path, face = new(path, includeSupplementary: true));
        int index = face.GetGlyphIndex(code);
        if (index == 0) return false;
        var bytes = face.ReadGlyph(path, index);
        if (bytes.Length == 0 || BinaryPrimitives.ReadInt16BigEndian(bytes) <= 0) return false;

        var scale = face.GetScaleForPixelHeight(request.FontSize);
        var baseline = face.Ascender * scale;
        var curves = ReadIconCurves(bytes, scale, baseline);
        mesh = new(default, face.GetAdvanceWidth(index) * scale, baseline - face.Descent * scale, baseline)
        {
            Glyphs = new PlatformTextGlyphMesh[] { new(default, default, default) { Outline = new(curves) } }
        };
        return true;
    }

    // OpenType glyf, simple glyph. Coordinates are delta-coded separately
    // for each axis across all contours. Hint instructions are not executed.
    private static UiVectorCurve[] ReadIconCurves(ReadOnlySpan<byte> bytes, float scale, float baseline)
    {
        int contours = BinaryPrimitives.ReadUInt16BigEndian(bytes);
        var ends = bytes.Slice(10, contours * 2);
        int count = BinaryPrimitives.ReadUInt16BigEndian(ends[^2..]) + 1;
        int pos = 10 + ends.Length;
        pos += 2 + BinaryPrimitives.ReadUInt16BigEndian(bytes[pos..]);
        var flags = new byte[count];
        for (int i = 0; i < count;)
        {
            byte flag = bytes[pos++];
            int length = (flag & 8) != 0 ? 1 + bytes[pos++] : 1;
            flags.AsSpan(i, length).Fill(flag);
            i += length;
        }

        var points = new UiVector2[count];
        int x = 0, y = 0;
        for (int i = 0; i < count; i++)
        {
            x += Delta(bytes, ref pos, flags[i]);
            points[i] = new(x * scale, 0);
        }
        for (int i = 0; i < count; i++)
        {
            y += Delta(bytes, ref pos, flags[i] >> 1);
            points[i] = new(points[i].X, baseline - y * scale);
        }

        var curves = new List<UiVectorCurve>(count);
        int first = 0;
        for (int i = 0; i < contours; i++)
        {
            int last = BinaryPrimitives.ReadUInt16BigEndian(ends[(2 * i)..]);
            if (last < first || last >= count) throw new InvalidDataException("Invalid TrueType contour endpoint.");
            AddContour(first, last);
            first = last + 1;
        }
        return curves.ToArray();

        static int Delta(ReadOnlySpan<byte> data, ref int offset, int bits)
        {
            bool positiveOrSame = (bits & 16) != 0;
            if ((bits & 2) != 0) return positiveOrSame ? data[offset++] : -data[offset++];
            if (positiveOrSame) return 0;
            int value = BinaryPrimitives.ReadInt16BigEndian(data[offset..]);
            offset += 2;
            return value;
        }

        static UiVector2 Blend(UiVector2 a, UiVector2 b, float s) =>
            new(a.X + (b.X - a.X) * s, a.Y + (b.Y - a.Y) * s);

        bool OnCurve(int i) => (flags[i] & 1) != 0;

        void AddContour(int begin, int end)
        {
            // Two successive off-curve points imply an on-curve midpoint,
            // including the wrap between the last and first points.
            var start = OnCurve(begin) ? points[begin++] : OnCurve(end) ? points[end--]
                : Blend(points[end], points[begin], .5f);
            var current = start;
            for (int i = begin; i <= end; i++)
            {
                var p = points[i];
                if (OnCurve(i))
                {
                    if (p != current) curves.Add(UiVectorCurve.Line(current, p));
                    current = p;
                    continue;
                }
                var next = i == end ? start : OnCurve(i + 1) ? points[++i] : Blend(p, points[i + 1], .5f);
                // Elevate the quadratic segment to a cubic without flattening it.
                curves.Add(new(current, Blend(current, p, 2f / 3), Blend(next, p, 2f / 3), next));
                current = next;
            }
            if (current != start) curves.Add(UiVectorCurve.Line(current, start));
        }
    }
}
