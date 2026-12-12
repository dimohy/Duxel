using Duxel.Core;

internal static class DirectTextLineBaselineChecks
{
    internal static void Run<TBackend>(TBackend backend, string font, Action<bool, string> check)
        where TBackend : IPlatformTextBackend, IPlatformTextLayoutBackend, IPlatformVectorTextBackend
    {
        const string text = "H\r\nH\n\nH";
        const float fontSize = 20;
        var layoutOk = backend.TryLayout(new(font, null, text, fontSize), out var layout);
        var rasterOk = backend.TryRasterize(new(font, null, text, fontSize), out var pixels);
        using var pixelOwner = pixels.PixelOwner;
        check(layoutOk && rasterOk && layout.LineBaselines == pixels.LineBaselines &&
            pixels.LineBaselines.First.HasValue && pixels.LineBaselines.Last > pixels.LineBaselines.First,
            $"Direct text layout and raster share line baselines ({pixels.LineBaselines})");

        var inkTops = new List<int>();
        var previousRowHasInk = false;
        var rgba = pixels.RgbaPixels.Span;
        for (var y = 0; y < pixels.Height; y++)
        {
            var rowHasInk = false;
            for (var x = 0; x < pixels.Width; x++)
                rowHasInk |= rgba[(y * pixels.Width + x) * 4 + 3] >= 128;
            if (rowHasInk && !previousRowHasInk)
                inkTops.Add(y);
            previousRowHasInk = rowHasInk;
        }
        var baselineGap = pixels.LineBaselines.Last - pixels.LineBaselines.First;
        check(inkTops.Count == 3 && MathF.Abs(inkTops[^1] - inkTops[0] - baselineGap.GetValueOrDefault()) <= 1,
            $"Raster line baselines track the ink across CRLF and a blank line ({baselineGap}; {string.Join(", ", inkTops)})");

        foreach (var projected in new[] { false, true })
        {
            var mesh = backend.CreateTextMesh(new(font, null, text, fontSize, .001f)
            {
                OutlineOnly = projected,
                UseProjectedLineMetrics = projected
            });
            var glyphs = mesh.Glyphs.Span;
            check(glyphs.Length == 3 && mesh.LineBaselines.First == glyphs[0].Offset.Y &&
                mesh.LineBaselines.Last == glyphs[^1].Offset.Y &&
                glyphs[^1].Offset.Y - glyphs[1].Offset.Y > glyphs[1].Offset.Y - glyphs[0].Offset.Y,
                $"Vector line baselines match the first and last shaped glyph positions (projected={projected}, {mesh.LineBaselines})");
        }
    }
}
