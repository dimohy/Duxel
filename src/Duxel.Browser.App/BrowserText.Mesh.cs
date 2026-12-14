using Duxel.Core;

namespace Duxel.Browser;

internal sealed partial class BrowserText
{
    // The web platform exposes shaped coverage, including system emoji, without disclosing system
    // font files. Turn that coverage into local mesh coordinates for transformed layers.
    public PlatformTextMeshResult CreateTextMesh(in PlatformTextMeshRequest request)
    {
        var scale = request.FontSize <= 64 && request.Text.Length <= 160 ? 3 : 1;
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
        var r = RasterizeParagraphRun(run);
        return Trace(r.RgbaPixels.Span, r.Width, r.Height, r.Origin, r.Width, run.Origin.Y, 1, outlineOnly);
    }

    private static PlatformTextMeshResult Trace(ReadOnlySpan<byte> pixels, int w, int h, UiVector2 offset,
        float advance, float baseline, int scale, bool outlineOnly)
    {
        var points = new List<UiVector2>();
        var triangles = new List<uint>();
        var outline = new List<UiVectorCurve>();
        for (int y = 0; y < h; ++y)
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
                outline.Add(UiVectorCurve.Line(a, b));
                outline.Add(UiVectorCurve.Line(b, c));
                outline.Add(UiVectorCurve.Line(c, d));
                outline.Add(UiVectorCurve.Line(d, a));
                if (outlineOnly) continue;
                uint n = (uint)points.Count;
                points.AddRange([a, b, c, d]);
                triangles.AddRange([n, n + 1, n + 2, n, n + 2, n + 3]);
            }
        }
        return new(default, advance / scale, (float)h / scale, baseline / scale)
        {
            Glyphs = new PlatformTextGlyphMesh[] { new(points.ToArray(), triangles.ToArray(), default)
                { Outline = new(outline.ToArray()) } }
        };
    }
}
