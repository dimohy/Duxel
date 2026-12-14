namespace Duxel.Core;

public readonly record struct GlyphRasterizationResult(
    int Width,
    int Height,
    byte[] Alpha,
    bool HasPlacementMetrics = false,
    float OffsetX = 0f,
    float OffsetY = 0f,
    float Advance = 0f,
    byte[]? Rgb = null
);

internal readonly record struct GlyphBitmap(int Width, int Height, byte[] Alpha, byte[]? Rgb = null)
{
    internal int PixelCount => checked(Width * Height);
    internal bool HasRgb => Rgb is not null && Rgb.Length >= PixelCount * 3L;
}

// Native handles that can outlive a file replacement must follow the same
// content identity as the atlas. Bind once per face, outside the glyph loop.
internal interface IAtlasFontBinding
{
    IPlatformGlyphBitmapRasterizer Bind(string contentHash);
}

public interface IPlatformGlyphBitmapRasterizer
{
    /// <summary>
    /// Identifies compatible output across processes. Change this tag when the
    /// rasterizer or its settings can change pixels or metrics for identical font bytes.
    /// </summary>
    string CacheKeyTag { get; }

    bool TryRasterize(
        string fontPath,
        int codepoint,
        int glyphIndex,
        int fontSize,
        int oversample,
        float sourceScale,
        float renderScale,
        out GlyphRasterizationResult result
    );
}
