using Duxel.Core;

namespace Duxel.Browser;

internal sealed partial class BrowserText
{
    // The web platform exposes shaped coverage, including system emoji, without disclosing system
    // font files. Turn that coverage into local mesh coordinates for transformed layers.
    private static int MeshScale(float size, int length) => size <= 64 && length <= 160 ? 3 : 1;

    public PlatformTextMeshResult CreateTextMesh(in PlatformTextMeshRequest request)
    {
        if (request.IsFontIcon && TryFluentIcon(request, out var icon)) return icon;
        var scale = MeshScale(request.FontSize, request.Text.Length);
        TryRasterize(new(request.FontPath, request.SecondaryFontPath, request.Text, request.FontSize * scale)
            { RightToLeft = request.RightToLeft, LetterSpacing = request.LetterSpacing * scale }, out var r);
        return Trace(r.RgbaPixels.Span, r.Width, r.Height, new(r.OriginX, 0), r.Advance, r.Baseline, scale, request.OutlineOnly);
    }

    public PlatformTextMeshResult CreateParagraphRunOutline(PlatformTextParagraphRun run)
        => ParagraphMesh(run, true);

    public PlatformTextMeshResult CreateParagraphRunMesh(PlatformTextParagraphRun run, float flatteningTolerance = .001f)
        => ParagraphMesh(run, false);

    private PlatformTextMeshResult ParagraphMesh(PlatformTextParagraphRun run, bool outlineOnly)
    {
        var scale = outlineOnly ? MeshScale(run.FontSize, run.Glyphs.Length) : 1;
        var r = RasterizeParagraphRun(run, 7, scale);
        return Trace(r.RgbaPixels.Span, r.Width, r.Height, r.Origin, r.Width, run.Origin.Y * scale, scale, outlineOnly);
    }

    private static PlatformTextMeshResult Trace(ReadOnlySpan<byte> pixels, int w, int h, UiVector2 offset,
        float advance, float baseline, int scale, bool outlineOnly)
    {
        var points = new List<UiVector2>();
        var triangles = new List<uint>();
        var outline = new GlyphMask(pixels, w, h).Outline(offset, scale);
        for (int y = 0; !outlineOnly && y < h; ++y)
        {
            int x = 0;
            while (x < w)
            {
                if (pixels[(y * w + x) * 4 + 3] < 96) { x++; continue; }
                int start = x++;
                while (x < w && pixels[(y * w + x) * 4 + 3] >= 96) x++;
                float left = (offset.X + start) / scale, right = (offset.X + x) / scale;
                float top = (offset.Y + y) / scale, bottom = (offset.Y + y + 1) / scale;
                UiVector2 a = new(left, top), b = new(right, top), c = new(right, bottom), d = new(left, bottom);
                uint n = (uint)points.Count;
                points.AddRange([a, b, c, d]);
                triangles.AddRange([n, n + 1, n + 2, n, n + 2, n + 3]);
            }
        }
        return new(default, advance / scale, (float)h / scale, baseline / scale)
        {
            Glyphs = new PlatformTextGlyphMesh[] { new(points.ToArray(), triangles.ToArray(), default)
                { Outline = new(outline) } }
        };
    }

    // Follow the half-coverage contour through pixel centers (marching
    // squares). Scanline rectangles still work for the fill, but stroking
    // their shared edges would paint the entire interior of each letter.
    private readonly ref struct GlyphMask(ReadOnlySpan<byte> rgba, int width, int height)
    {
        private readonly ReadOnlySpan<byte> _rgba = rgba;

        private int Alpha(int x, int y) => (uint)x < (uint)width && (uint)y < (uint)height
            ? _rgba[(y * width + x) * 4 + 3] : 0;

        internal UiVectorCurve[] Outline(UiVector2 origin, int scale)
        {
            // Every closed contour, including the inside of a counter, crosses
            // at least one horizontal edge from ink to background.
            var visited = new HashSet<int>();
            var lines = new List<UiVectorCurve>();
            for (int row = 0; row < height; ++row)
            for (int col = 0; col < width; ++col)
            {
                if (Alpha(col, row) < 128 || Alpha(col + 1, row) >= 128 || visited.Contains(row * width + col))
                    continue;
                int x = col, y = row, edge = 0;
                UiVector2 start = default, previous = default;
                bool first = true;
                do
                {
                    if (edge == 0) visited.Add(y * width + x);
                    int nw = Alpha(x, y), ne = Alpha(x + 1, y), se = Alpha(x + 1, y + 1), sw = Alpha(x, y + 1);
                    // Rotate the cell so that the incoming edge always starts
                    // inside. Interpolate across it, even at the bitmap border.
                    var (a, b, c, d) = edge switch
                    {
                        0 => (nw, ne, se, sw),
                        1 => (ne, se, sw, nw),
                        2 => (se, sw, nw, ne),
                        _ => (sw, nw, ne, se)
                    };
                    const float level = 127.5f;
                    float t = (a - level) / (a - b);
                    var (dx, dy) = edge switch
                    {
                        0 => (t, 0f),
                        1 => (1f, t),
                        2 => (1f - t, 1f),
                        _ => (0f, 1f - t)
                    };
                    var point = new UiVector2((origin.X + x + .5f + dx) / scale, (origin.Y + y + .5f + dy) / scale);
                    if (first) start = point;
                    else lines.Add(UiVectorCurve.Line(previous, point));
                    first = false;
                    previous = point;

                    // In a diagonal saddle, only connect the ink if it wins
                    // at the bilinear saddle point. Either route stays closed.
                    bool bridge = c >= 128 && (a - level) * (c - level) > (b - level) * (d - level);
                    if (d < 128 && !bridge) edge = (edge + 1) & 3;
                    else if (c >= 128) edge = (edge + 3) & 3;
                    switch (edge)
                    {
                        case 0: ++y; break;
                        case 1: --x; break;
                        case 2: --y; break;
                        case 3: ++x; break;
                    }
                }
                while (x != col || y != row || edge != 0);
                lines.Add(UiVectorCurve.Line(previous, start));
            }
            return lines.ToArray();
        }
    }
}
