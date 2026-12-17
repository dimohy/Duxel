using Clipper2Lib;

namespace Duxel.Core;

/// <summary>Offline, grayscale coverage of shaped font outlines. Dilation happens in glyph space before
/// antialiasing, so adding a fractional stroke does not blur a second row of pixels.</summary>
public static class UiTextCoverage
{
    /// <summary>Build an A8 mask transfer for an sRGB compositor. A linear-light interpolation between
    /// the two specified gray levels is expressed as an equivalent alpha in display space. The table is
    /// reusable for all positions of the glyph. Apply text opacity after the transfer.</summary>
    public static byte[] CreateSrgbBlendTable(byte foreground, byte background)
    {
        var table = new byte[256];
        float a = UiSrgb.Decode(background), b = UiSrgb.Decode(foreground);
        for (int i = 0; i < table.Length; ++i)
        {
            if (foreground == background || i is 0 or 255)
            {
                table[i] = (byte)i;
                continue;
            }
            // Convert before rounding to 8 bits. Small contrasts otherwise produce large steps.
            float light = float.Lerp(a, b, i / 255f);
            float display = UiSrgb.DisplayChannel(light) * 255;
            table[i] = (byte)Math.Clamp(MathF.Round(255 * (display - background) / (foreground - background)), 0, 255);
        }
        return table;
    }

    /// <summary>Fill a tightly packed, top-down A8 mask. Origin is the text mesh's top-left origin
    /// in destination pixels. Request OutlineOnly on the vector backend. Positive expansion grows the ink.</summary>
    public static void Rasterize(in PlatformTextMeshResult mesh, UiVector2 origin, int width, int height,
        Span<byte> coverage, float expansion = 0)
    {
        if (width <= 0 || height <= 0 || (long)width * height != coverage.Length)
            throw new ArgumentException("Provide one coverage byte per pixel.", nameof(coverage));
        if (!float.IsFinite(origin.X) || !float.IsFinite(origin.Y))
            throw new ArgumentOutOfRangeException(nameof(origin));
        if (!float.IsFinite(expansion) || expansion < 0)
            throw new ArgumentOutOfRangeException(nameof(expansion));

        var shapes = new Dictionary<PlatformTextGlyphOutline, PathsD>();
        var deltas = new float[coverage.Length];
        foreach (var glyph in mesh.Glyphs.Span)
        {
            var outline = glyph.Outline;
            if (outline.Curves.IsEmpty)
                continue;
            if (!shapes.TryGetValue(outline, out var paths))
            {
                var contours = UiTextStrokeGeometry.FlattenContours(outline.Curves.Span);
                var rule = outline.EvenOdd ? FillRule.EvenOdd : FillRule.NonZero;
                // Normalize the winding before offsetting. Hollow counters must contract as the ink grows.
                paths = Clipper.Union(new PathsD(contours.Select(c => c.Points)), [], rule, precision: 4);
                if (expansion > 0)
                    paths = Clipper.InflatePaths(paths, expansion, JoinType.Round, EndType.Polygon, precision: 4,
                        arcTolerance: UiStrokePathGeometry.CurveTolerance);
                shapes.Add(outline, paths);
            }
            double dx = origin.X + glyph.Offset.X, dy = origin.Y + glyph.Offset.Y;
            if (!double.IsFinite(dx) || !double.IsFinite(dy))
                throw new ArgumentException("Expected a finite glyph offset.", nameof(mesh));
            foreach (var path in paths)
            {
                var prev = path[^1];
                foreach (var q in path)
                {
                    Edge(deltas, width, height, prev.x + dx, prev.y + dy, q.x + dx, q.y + dy);
                    prev = q;
                }
            }
        }
        for (int row = 0; row < coverage.Length; row += width)
        {
            float area = 0;
            for (int i = row; i < row + width; ++i)
            {
                area += deltas[i];
                coverage[i] = (byte)MathF.Round(255 * Math.Clamp(MathF.Abs(area), 0, 1));
            }
        }
    }

    // Integrate the signed area to the right of each edge, clipping it to individual pixel rows.
    // The prefix sum accounts for the fully covered spans in O(pixels + crossed cells).
    private static void Edge(float[] deltas, int width, int height, double x0, double y0, double x1, double y1)
    {
        if (y0 == y1) return;
        double sign = 1;
        if (y0 > y1)
        {
            (x0, x1) = (x1, x0);
            (y0, y1) = (y1, y0);
            sign = -1;
        }
        double slope = (x1 - x0) / (y1 - y0);
        int first = (int)Math.Clamp(y0, 0, height);
        int last = (int)Math.Clamp(Math.Ceiling(y1), 0, height);
        for (int y = first; y < last; ++y)
        {
            double top = Math.Max(y, y0), bottom = Math.Min(y + 1, y1);
            double a = x0 + slope * (top - y0), b = x0 + slope * (bottom - y0);
            if (a > b) (a, b) = (b, a);
            double size = (bottom - top) * sign;
            int left = (int)Math.Clamp(a, 0, width);
            int right = (int)Math.Clamp(Math.Ceiling(b), 0, width);
            double previous = 0;
            int row = y * width;
            for (int x = left; x < right; ++x)
            {
                double fraction;
                if (b - a < 1e-9)
                    fraction = Math.Clamp(x + 1 - a, 0, 1);
                else
                {
                    double lo = Math.Clamp(x, a, b);
                    double hi = Math.Clamp(x + 1, a, b);
                    fraction = ((lo - a) + (hi - lo) * (x + 1 - (lo + hi) * .5)) / (b - a);
                }
                deltas[row + x] += (float)((fraction - previous) * size);
                previous = fraction;
            }
            if (right < width) deltas[row + right] += (float)((1 - previous) * size);
        }
    }
}
