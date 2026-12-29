using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Text;
using Duxel.Core;

namespace Duxel.Browser;

// Canvas uses the same browser font selection and shaping for metrics and paint. Return logical
// advance separately from the ink bounds so that spaces and italic overhangs survive round trips.
internal sealed partial class BrowserText : IPlatformTextBackend, IPlatformTextLayoutBackend,
    IPlatformFontMetricsBackend, IPlatformTextGeometryBackend, IPlatformTextParagraphBackend,
    IPlatformFontVariantBackend, IPlatformVectorTextBackend, IPlatformTextParagraphOutlineBackend, IPlatformTextToneBackend
{
    // Cross the WASM boundary only on misses. Keep long documents out of this
    // cache and include shaping options and size in the key.
    private readonly Dictionary<(string, float), PlatformFontMetrics> _fontMetrics = [];
    private readonly Dictionary<PlatformTextMeasureRequest, PlatformTextLayoutResult> _layouts = [];
    public ulong TextLayoutVersion { get; private set; }

    public void FontsChanged()
    {
        _fontMetrics.Clear();
        _layouts.Clear();
        TextLayoutVersion++;
    }

    [JSImport("text.metrics", "duxel")]
    private static partial double[] Metrics(string font, double size, string text, double spacing, bool rtl);

    [JSImport("text.coverage", "duxel")]
    private static partial byte[] Coverage(string font, double size, string text, double spacing, bool rtl,
        int width, int height, double baseline, double offset, int tone);

    [JSImport("text.advances", "duxel")]
    private static partial double[] Advances(string font, double size, string text, double spacing, bool rtl, bool hinted);

    public string GetFontVariantResource(string fontResource, PlatformFontSimulation simulation)
        => fontResource + (simulation.HasFlag(PlatformFontSimulation.Bold) ? ":700" : "")
            + (simulation.HasFlag(PlatformFontSimulation.Oblique) ? ":italic" : "");

    public bool TryGetFontMetrics(string fontPath, float fontSize, out PlatformFontMetrics metrics)
    {
        var key = (fontPath, fontSize);
        if (_fontMetrics.TryGetValue(key, out metrics)) return true;
        var m = Metrics(fontPath, fontSize, "Hg", 0, false);
        var stroke = Math.Max(1, fontSize / 16);
        metrics = new((float)m[3], (float)m[6], 0)
        {
            Underline = new(-fontSize * .12f, stroke), LineThrough = new(fontSize * .3f, stroke),
            VerticalBounds = new((float)m[3], (float)m[6])
        };
        if (_fontMetrics.Count >= 128) _fontMetrics.Clear();
        _fontMetrics.Add(key, metrics);
        return true;
    }

    public bool TryLayout(in PlatformTextMeasureRequest request, out PlatformTextLayoutResult result)
    {
        bool cache = request.Text.Length <= 128;
        if (cache && _layouts.TryGetValue(request, out result)) return true;
        var m = Metrics(request.FontPath, request.FontSize, request.Text, request.LetterSpacing, request.RightToLeft);
        result = new((int)m[0], (int)m[1], (float)m[2], (float)m[3], (float)m[4]) { OriginX = (float)m[5] };
        if (cache)
        {
            if (_layouts.Count >= 2048) _layouts.Clear();
            _layouts.Add(request, result);
        }
        return true;
    }

    public bool TryMeasure(in PlatformTextMeasureRequest request, out PlatformTextMeasureResult result)
    {
        TryLayout(request, out var layout);
        result = new(layout.Advance, layout.Height, layout.Baseline);
        return true;
    }

    public byte GetRasterTone(UiColor foreground)
    {
        // Match Skia's eight grayscale mask buckets. Quantize each channel before
        // computing luminance so saturated colors pick the same mask as Canvas.
        static int Expand(uint channel)
        {
            int high = (int)(channel >> 5) & 7;
            return (high << 5) | (high << 2) | (high >> 1);
        }
        var rgb = foreground.Rgba;
        return (byte)((54 * Expand(rgb) + 183 * Expand(rgb >> 8) + 19 * Expand(rgb >> 16)) >> 13);
    }

    public bool TryRasterize(in PlatformTextRasterizeRequest request, out PlatformTextRasterizeResult result)
        => TryRasterize(request, 7, out result);

    public bool TryRasterize(in PlatformTextRasterizeRequest request, byte tone, out PlatformTextRasterizeResult result)
    {
        TryLayout(new(request.FontPath, request.SecondaryFontPath, request.Text, request.FontSize)
            { RightToLeft = request.RightToLeft, LetterSpacing = request.LetterSpacing }, out var layout);
        var rgba = Coverage(request.FontPath, request.FontSize, request.Text, request.LetterSpacing, request.RightToLeft,
            layout.Width, layout.Height, layout.Baseline, -layout.OriginX, tone);
        result = new(layout.Width, layout.Height, rgba, layout.Baseline, layout.FontAscent, layout.Advance)
            { OriginX = layout.OriginX };
        return true;
    }

    public PlatformTextLineGeometry CreateLineGeometry(in PlatformTextMeasureRequest request, bool vectorMetrics)
    {
        var advances = Advances(request.FontPath, request.FontSize, request.Text, request.LetterSpacing, request.RightToLeft, false);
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
        => RasterizeParagraphRun(run, 7);

    public PlatformTextParagraphRaster RasterizeParagraphRun(PlatformTextParagraphRun run, byte tone)
        => RasterizeParagraphRun(run, tone, 1);

    private PlatformTextParagraphRaster RasterizeParagraphRun(PlatformTextParagraphRun run, byte tone, int scale)
    {
        var text = new StringBuilder();
        var glyphs = run.Glyphs.Span;
        float advance = 0;
        int clusters = 0;
        foreach (var glyph in glyphs)
        {
            text.Append(new Rune((int)glyph.Index));
            advance += glyph.Advance;
            if (glyph.Advance > 0) clusters++;
        }
        var rtl = (run.BidiLevel & 1) != 0;
        var source = text.ToString();
        var size = run.FontSize * scale;
        // Canvas shapes the complete run, including ligatures. Match its
        // tracking to the laid-out advance without stretching the glyphs.
        TryLayout(new(run.FontPath, null, source, size) { RightToLeft = rtl }, out var natural);
        var gap = advance * scale - natural.Advance;
        var spacing = clusters > 0 && MathF.Abs(gap) > 1f / 64 ? gap / clusters : 0;
        TryRasterize(new(run.FontPath, null, source, size) { RightToLeft = rtl, LetterSpacing = spacing }, tone, out var result);
        var left = run.Origin.X * scale - (rtl ? result.Advance : 0);
        return new(result.Width, result.Height, result.RgbaPixels, new(left + result.OriginX, run.Origin.Y * scale - result.Baseline));
    }
}
