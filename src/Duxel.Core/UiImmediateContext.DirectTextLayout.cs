namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal (int Entries, int Retained, int Limit) DirectTextCacheOccupancy
        => (_directTextCache.Count, _layerCacheStore?.RetainedTextKeys.Count ?? 0, DirectTextCacheMaxEntries);
    private static float ValidateDirectTextAdvance(float advance)
    {
        if (!float.IsFinite(advance) || advance < 0)
            throw new InvalidOperationException("The text backend returned a non-finite or negative logical advance.");
        return advance;
    }

    private void StoreDirectTextEntry(DirectTextCacheKey key, DirectTextCacheEntry entry, bool retainInContext = true)
    {
        if (retainInContext)
        {
            ref var cached = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(_directTextCache, key, out var exists);
            _directTextTrimTextureBytes += GetDedicatedTextTexturePayloadBytes(entry) - GetDedicatedTextTexturePayloadBytes(cached);
            NoteDirectTextDeadline(key, entry);
            cached = entry;
            if (!exists)
                _directTextCacheAllRetained = false;
        }
        _lastDirectTextCacheKey = key;
        _lastDirectTextCacheEntry = entry;
        _lastDirectTextCacheValid = true;
    }

    private bool TryRasterizeDirectText(in DirectTextCacheKey key, out PlatformTextRasterizeResult pixels)
    {
        var request = new PlatformTextRasterizeRequest(key.FontPath, key.SecondaryFontPath, key.Text, key.FontSize)
            { RightToLeft = key.RightToLeft, LetterSpacing = key.LetterSpacing };
        ShareParagraphFonts();
        if (key.InkCoverage != 0 && _textToneBackend is IPlatformControlInkBackend controls)
            return controls.TryRasterizeControl(request, key.RasterTone, key.InkCoverage, out pixels);
        return _textToneBackend is { } backend
            ? backend.TryRasterize(request, key.RasterTone, out pixels)
            : _platformTextBackend!.TryRasterize(request, out pixels);
    }

    private PlatformTextParagraphRaster RasterizeTextRun(IPlatformTextParagraphBackend backend, PlatformTextParagraphRun run, byte tone)
        => _textToneBackend?.RasterizeParagraphRun(run, tone) ?? backend.RasterizeParagraphRun(run);

    private DirectTextCacheEntry EnsureDirectTextPixels(DirectTextCacheKey key, DirectTextCacheEntry entry)
    {
        if (entry.HasRasterPixels)
            return entry;
        if (!TryRasterizeDirectText(key, out var pixels))
            throw new InvalidOperationException("The text backend could lay out visible text but could not rasterize it.");
        var transferred = false;
        try
        {
            var advance = ValidateDirectTextAdvance(pixels.Advance);
            if (entry.Width != pixels.Width || entry.Height != pixels.Height || entry.Baseline != pixels.Baseline || entry.OriginX != pixels.OriginX
                || entry.FontAscent != pixels.FontAscent || entry.Advance != advance || entry.LineBaselines != pixels.LineBaselines)
                throw new InvalidOperationException("The text backend returned different layout and raster metrics for the same request.");
            entry = entry with
            {
                PendingPixels = pixels.RgbaPixels,
                // Single lines may have an explicit pair of equal baselines
                // (FreeType) or no separate baseline metadata (Canvas).
                InkTrim = pixels.LineBaselines.First == pixels.LineBaselines.Last ? MeasureInkTrim(pixels) : default,
                PixelOwner = pixels.PixelOwner,
                HasRasterPixels = true
            };
            StoreDirectTextEntry(key, entry);
            transferred = true;
            return entry;
        }
        finally
        {
            if (!transferred)
                pixels.PixelOwner?.Dispose();
        }
    }
}
