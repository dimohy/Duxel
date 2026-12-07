using Duxel.Core;

internal static class TextLetterSpacingChecks
{
    internal static void Run<TBackend>(TBackend backend, string latin, string korean, Action<bool, string> check)
        where TBackend : IPlatformTextBackend, IPlatformTextLayoutBackend, IPlatformVectorTextBackend
    {
        const string text = "AV e\u0301 한글 AV";
        var measure = new PlatformTextMeasureRequest(latin, korean, text, 24);
        var rasterize = new PlatformTextRasterizeRequest(latin, korean, text, 24);
        var outline = new PlatformTextMeshRequest(latin, korean, text, 24) { OutlineOnly = true };
        var hasDefault = backend.TryLayout(measure, out var normal);
        var hasLoose = backend.TryLayout(measure with { LetterSpacing = 2 }, out var loose);
        var hasTight = backend.TryLayout(measure with { LetterSpacing = -.2f }, out var tight);
        check(hasDefault && hasLoose && hasTight && loose.Advance > normal.Advance && tight.Advance < normal.Advance,
            "Native positive and negative letter spacing change the mixed Hangul and Latin logical advance");
        check(backend.TryLayout(measure, out var repeated) && repeated == normal,
            "A native measurement at another letter spacing does not replace the untracked layout");

        // Measure a different value immediately before paint to exercise the native request cache.
        var hasRaster = backend.TryRasterize(rasterize with { LetterSpacing = 2 }, out var spacedPixels);
        using var spacedOwner = spacedPixels.PixelOwner;
        var hasNormalRaster = backend.TryRasterize(rasterize, out var normalPixels);
        using var normalOwner = normalPixels.PixelOwner;
        check(hasRaster && hasNormalRaster && spacedPixels.Advance == loose.Advance && spacedPixels.Width == loose.Width &&
            spacedPixels.Height == loose.Height && spacedPixels.OriginX == loose.OriginX &&
            !spacedPixels.RgbaPixels.Span.SequenceEqual(normalPixels.RgbaPixels.Span),
            "Tracked layout and raster metrics match exactly and the raster contains different coverage");

        var normalMesh = backend.CreateTextMesh(outline);
        var spacedMesh = backend.CreateTextMesh(outline with { LetterSpacing = 2 });
        var normalGlyphs = normalMesh.Glyphs.Span;
        var spacedGlyphs = spacedMesh.Glyphs.Span;
        check(normalGlyphs.Length > 1 && normalGlyphs.Length == spacedGlyphs.Length &&
            spacedMesh.Width > normalMesh.Width && MathF.Abs(spacedMesh.Width - loose.Advance) < 1f &&
            spacedGlyphs[^1].Offset.X > normalGlyphs[^1].Offset.X,
            "Native vector glyph placement uses the tracked advance and preserves the shaped mixed-language glyphs");

        var rtlMeasure = measure with { RightToLeft = true, LetterSpacing = 2 };
        var hasRtl = backend.TryLayout(rtlMeasure, out var rtlLayout);
        var hasRtlPixels = backend.TryRasterize(rasterize with { RightToLeft = true, LetterSpacing = 2 }, out var rtlPixels);
        using var rtlOwner = rtlPixels.PixelOwner;
        check(hasRtl && hasRtlPixels && rtlLayout.Advance == rtlPixels.Advance && rtlPixels.Advance > normal.Advance,
            "Native tracked measurement and paint share right-to-left run geometry");
    }
}
