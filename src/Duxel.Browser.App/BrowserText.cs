using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using Duxel.Core;

namespace Duxel.Browser;

// Canvas uses the same browser font selection and shaping for metrics and paint. Return logical
// advance separately from the ink bounds so that spaces and italic overhangs survive round trips.
internal sealed partial class BrowserText : IPlatformTextBackend, IPlatformTextLayoutBackend,
    IPlatformFontMetricsBackend, IPlatformTextGeometryBackend, IPlatformTextParagraphBackend,
    IPlatformFontVariantBackend, IPlatformVectorTextBackend, IPlatformTextParagraphOutlineBackend
{
    public ulong TextLayoutVersion => 0;

    [JSImport("text.metrics", "duxel")]
    private static partial double[] Metrics(string font, double size, string text, double spacing, bool rtl);

    [JSImport("text.coverage", "duxel")]
    private static partial byte[] Coverage(string font, double size, string text, double spacing, bool rtl,
        int width, int height, double baseline, double offset);

    [JSImport("text.advances", "duxel")]
    private static partial double[] Advances(string font, double size, string text, double spacing, bool rtl);

    public string GetFontVariantResource(string fontResource, PlatformFontSimulation simulation)
        => fontResource + (simulation.HasFlag(PlatformFontSimulation.Bold) ? ":700" : "")
            + (simulation.HasFlag(PlatformFontSimulation.Oblique) ? ":italic" : "");

    public bool TryGetFontMetrics(string fontPath, float fontSize, out PlatformFontMetrics metrics)
    {
        var m = Metrics(fontPath, fontSize, "Hg", 0, false);
        var stroke = Math.Max(1, fontSize / 16);
        metrics = new((float)m[3], (float)m[6], 0)
        {
            Underline = new(-fontSize * .12f, stroke), LineThrough = new(fontSize * .3f, stroke),
            VerticalBounds = new((float)m[3], (float)m[6])
        };
        return true;
    }

    public bool TryLayout(in PlatformTextMeasureRequest request, out PlatformTextLayoutResult result)
    {
        var m = Metrics(request.FontPath, request.FontSize, request.Text, request.LetterSpacing, request.RightToLeft);
        result = new((int)m[0], (int)m[1], (float)m[2], (float)m[3], (float)m[4]) { OriginX = (float)m[5] };
        return true;
    }

    public bool TryMeasure(in PlatformTextMeasureRequest request, out PlatformTextMeasureResult result)
    {
        TryLayout(request, out var layout);
        result = new(layout.Advance, layout.Height, layout.Baseline);
        return true;
    }

    public bool TryRasterize(in PlatformTextRasterizeRequest request, out PlatformTextRasterizeResult result)
    {
        TryLayout(new(request.FontPath, request.SecondaryFontPath, request.Text, request.FontSize)
            { RightToLeft = request.RightToLeft, LetterSpacing = request.LetterSpacing }, out var layout);
        var rgba = Coverage(request.FontPath, request.FontSize, request.Text, request.LetterSpacing, request.RightToLeft,
            layout.Width, layout.Height, layout.Baseline, -layout.OriginX);
        result = new(layout.Width, layout.Height, rgba, layout.Baseline, layout.FontAscent, layout.Advance)
            { OriginX = layout.OriginX };
        return true;
    }

    public PlatformTextLineGeometry CreateLineGeometry(in PlatformTextMeasureRequest request, bool vectorMetrics)
    {
        var advances = Advances(request.FontPath, request.FontSize, request.Text, request.LetterSpacing, request.RightToLeft);
        return Geometry(request.Text, advances, request.RightToLeft);
    }

    private static PlatformTextLineGeometry Geometry(string text, ReadOnlySpan<double> widths, bool rtl)
    {
        var offsets = new float[text.Length + 1];
        var starts = StringInfo.ParseCombiningCharacters(text);
        var characters = new PlatformTextCharacterGeometry[starts.Length];
        for (int i = 0; i < text.Length; ++i)
            offsets[i + 1] = offsets[i] + (float)widths[i];
        var width = offsets[^1];
        if (rtl)
            for (int i = 0; i < offsets.Length; ++i) offsets[i] = width - offsets[i];
        for (int i = 0; i < starts.Length; ++i)
        {
            var start = starts[i];
            var end = i + 1 == starts.Length ? text.Length : starts[i + 1];
            characters[i] = new(start, end - start, Math.Min(offsets[start], offsets[end]),
                Math.Abs(offsets[end] - offsets[start]), rtl ? 1u : 0);
        }
        return new(width, offsets, characters);
    }

    public PlatformTextParagraphRaster RasterizeParagraphRun(PlatformTextParagraphRun run)
    {
        var text = new StringBuilder();
        var glyphs = run.Glyphs.Span;
        foreach (var glyph in glyphs) text.Append(new Rune((int)glyph.Index));
        var rtl = (run.BidiLevel & 1) != 0;
        var source = text.ToString();
        TryRasterize(new(run.FontPath, null, source, run.FontSize) { RightToLeft = rtl }, out var result);
        var left = run.Origin.X - (rtl ? result.Advance : 0);
        return new(result.Width, result.Height, result.RgbaPixels, new(left + result.OriginX, run.Origin.Y - result.Baseline));
    }
}
