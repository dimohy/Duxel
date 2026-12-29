using System.Buffers;
using System.Globalization;
using System.Text;

namespace Duxel.Core;

internal readonly record struct PlatformShapedGlyph(ushort Index, int X, int Y, float PhaseX, float PhaseY, float Advance);
internal sealed record PlatformShapedGlyphRun(int RasterSize, float Baseline, PlatformShapedGlyph[] Glyphs);
internal readonly record struct PlatformShapedGlyphMask(int X, int Y, int Width, int Height, byte[]? Pixels);

internal interface IPlatformShapedGlyphBackend
{
    PlatformShapedGlyphRun? ShapeGlyphs(string font, string? secondaryFont, string text, float fontSize);
    bool TryRasterizeGlyph(string font, int rasterSize, PlatformShapedGlyph glyph, out PlatformShapedGlyphMask mask);
}

[Flags]
public enum PlatformFontSimulation
{
    None = 0, Oblique = 1, Bold = 2, BoldOblique = Bold | Oblique
}

/// <summary>Registers immutable font resources accepted by this backend's layout, raster, metrics and mesh methods.</summary>
public interface IPlatformFontVariantBackend
{
    /// <summary>Returns a stable backend-owned resource key; unsupported simulations fail explicitly.</summary>
    string GetFontVariantResource(string fontResource, PlatformFontSimulation simulation);
}

/// <summary>Font decoration metrics in physical pixels, with positive positions above the baseline.</summary>
public readonly record struct PlatformFontLineMetrics(float Position, float Thickness);

/// <summary>Font-wide ink extents above and below the baseline in physical pixels.</summary>
public readonly record struct PlatformFontVerticalBounds(float Above, float Below)
{
    internal const uint OpenTypeTag = 0x68656164; // head in OpenType byte order

    internal static PlatformFontVerticalBounds? FromOpenTypeHead(ReadOnlySpan<byte> table, float fontSize)
    {
        if (table.Length < 44)
            return null;
        var units = System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(table[18..]);
        if (units == 0)
            return null;
        var min = System.Buffers.Binary.BinaryPrimitives.ReadInt16BigEndian(table[38..]);
        var max = System.Buffers.Binary.BinaryPrimitives.ReadInt16BigEndian(table[42..]);
        if (min > max)
            return null;
        var scale = fontSize / units;
        return new(MathF.Max(0, max * scale), MathF.Max(0, -min * scale));
    }
}

public readonly record struct PlatformFontMetrics(float Ascent, float Descent, float LineGap)
{
    public PlatformFontLineMetrics Underline { get; init; }
    public PlatformFontLineMetrics LineThrough { get; init; }
    public PlatformFontVerticalBounds? VerticalBounds { get; init; }
}
public interface IPlatformFontMetricsBackend
{
    bool TryGetFontMetrics(string fontPath, float fontSize, out PlatformFontMetrics metrics);
}

/// <summary>Exact raster bounds and advances without pixel storage. Advance is finite and nonnegative; zero is valid independently of ink bounds.</summary>
public readonly record struct PlatformTextLayoutResult(
    int Width, int Height, float Baseline, float FontAscent, float Advance)
{
    /// <summary>Optional first and last line baselines in physical pixels from the raster's top edge.</summary>
    public UiTextBaselines LineBaselines { get; init; }

    /// <summary>Horizontal pixel-canvas origin relative to the logical text origin.</summary>
    public float OriginX
    {
        get; init;
    }
}

/// <summary>Optional layout-only capability. Results must match TryRasterize for the same request.</summary>
public interface IPlatformTextLayoutBackend
{
    /// <summary>Changes when the same request can produce new metrics or pixels. Immutable backends use zero.</summary>
    ulong TextLayoutVersion
    {
        get;
    }
    bool TryLayout(in PlatformTextMeasureRequest request, out PlatformTextLayoutResult result);
}

public readonly record struct PlatformTextMeasureRequest(
    string FontPath,
    string? SecondaryFontPath,
    string Text,
    float FontSize
)
{
    /// <summary>Use right-to-left paragraph reading order when measuring the source text.</summary>
    public bool RightToLeft { get; init; }
    /// <summary>Additional spacing between shaped text clusters in physical font pixels.</summary>
    public float LetterSpacing { get; init; }
}

public readonly record struct PlatformTextMeasureResult(
    float Width,
    float Height,
    float Baseline
);

public readonly record struct PlatformTextRasterizeRequest(
    string FontPath,
    string? SecondaryFontPath,
    string Text,
    float FontSize
)
{
    /// <summary>Use right-to-left paragraph reading order when rasterizing the source text.</summary>
    public bool RightToLeft { get; init; }
    /// <summary>Additional spacing between shaped text clusters in physical font pixels.</summary>
    public float LetterSpacing { get; init; }
}

/// <summary>Raster coverage with a finite nonnegative logical Advance, including zero independently of ink bounds.</summary>
public readonly record struct PlatformTextRasterizeResult(
    int Width,
    int Height,
    ReadOnlyMemory<byte> RgbaPixels,
    float Baseline,
    float FontAscent,
    float Advance
)
{
    /// <summary>Optional first and last line baselines in physical pixels from the raster's top edge.</summary>
    public UiTextBaselines LineBaselines { get; init; }

    /// <summary>Optional exclusive pixel storage transferred to the caller. Dispose after use or transfer to a texture update.</summary>
    public IMemoryOwner<byte>? PixelOwner
    {
        get; init;
    }
    /// <summary>Horizontal pixel-canvas origin relative to the logical text origin.</summary>
    public float OriginX
    {
        get; init;
    }
}

public interface IPlatformTextBackend
{
    bool TryMeasure(in PlatformTextMeasureRequest request, out PlatformTextMeasureResult result);

    bool TryRasterize(in PlatformTextRasterizeRequest request, out PlatformTextRasterizeResult result);
}

// Some rasterizers bake foreground-dependent antialiasing into the mask.
// Only the mask depends on the tone. Shaping, metrics and opacity do not.
internal interface IPlatformTextToneBackend
{
    byte GetRasterTone(UiColor foreground);
    // Some system fonts resolve a centered title at a fractional origin
    // before placing the completed bitmap on the pixel grid. The variant
    // changes coverage only, never line metrics or hit-test geometry.
    byte GetRasterVariant(UiColor foreground, float offsetX) => GetRasterTone(foreground);
    bool TryRasterize(in PlatformTextRasterizeRequest request, byte tone, out PlatformTextRasterizeResult result);
    PlatformTextParagraphRaster RasterizeParagraphRun(PlatformTextParagraphRun run, byte tone);
}

// A control label may be composited into an 8-bit alpha mask by the
// platform before blending against the destination. Variable paint effects
// and document text continue to use the color-independent raster cache.
// Coverage 255 is normal. A material can boost partially covered glyphs
// while preserving the same foreground and geometry.
internal interface IPlatformControlInkBackend : IPlatformTextToneBackend
{
    bool TryRasterizeControl(in PlatformTextRasterizeRequest request, byte tone, ushort coverage,
        out PlatformTextRasterizeResult result);
}

// Raw LCD samples stay color-independent in the atlas. A renderer can specialize
// the blend for the active platform once, without invalidating any glyphs.
internal readonly record struct PlatformTextBlendSettings(
    float Gamma, System.Numerics.Vector4 GammaRatios, float EnhancedContrast, float SubpixelLevel, bool Bgr);

internal interface IPlatformTextBlendBackend
{
    PlatformTextBlendSettings GetTextBlendSettings();
}

/// <summary>Check glyph availability in the selected fonts before preparing text for a long offline render.</summary>
public interface IPlatformTextGlyphCoverageBackend
{
    bool ContainsGlyph(string fontPath, string? secondaryFontPath, float fontSize, Rune glyph);
    string MaskMissingGlyphs(in PlatformTextMeasureRequest request, char preferredMask);
}

internal static class PlatformTextGlyphCoverage
{
    internal static string MaskMissingGlyphs(string text, char preferredMask, Func<Rune, bool> supports)
    {
        char[]? output = null;
        char mask = default;
        for (var start = 0; start < text.Length;)
        {
            var length = StringInfo.GetNextTextElementLength(text.AsSpan(start));
            foreach (var rune in text.AsSpan(start, length).EnumerateRunes())
            {
                if (supports(rune))
                    continue;
                if (output is null)
                {
                    mask = supports(new Rune(preferredMask)) ? preferredMask
                        : supports(new Rune('\u2022')) ? '\u2022'
                        : supports(new Rune('*')) ? '*'
                        : throw new NotSupportedException("The selected fonts cannot display a password mask.");
                    output = text.ToCharArray();
                }
                // Geometry and editing continue to use the original UTF-16 offsets.
                output.AsSpan(start, length).Fill(mask);
                break;
            }
            start += length;
        }
        return output is null ? text : new string(output);
    }
}

public readonly record struct PlatformTextMeshRequest(
    string FontPath, string? SecondaryFontPath, string Text, float FontSize,
    float FlatteningTolerance = 0.001f)
{
    /// <summary>Use right-to-left paragraph reading order when shaping glyph outlines.</summary>
    public bool RightToLeft { get; init; }
    /// <summary>Additional spacing between shaped text clusters in physical font pixels.</summary>
    public float LetterSpacing { get; init; }

    /// <summary>Request shaped glyphs and native contours without allocating triangle geometry.</summary>
    public bool OutlineOnly { get; init; }

    internal bool UseProjectedLineMetrics { get; init; }
    internal bool IsFontIcon { get; init; }
}

// Triangle positions are relative to the top-left text origin, in font pixels.
public readonly record struct PlatformTextMeshResult(
    ReadOnlyMemory<UiVector2> TriangleVertices, float Width, float Height, float Baseline)
{
    /// <summary>Optional first and last line baselines in font pixels from the mesh's text origin.</summary>
    public UiTextBaselines LineBaselines { get; init; }

    public ReadOnlyMemory<PlatformTextGlyphMesh> Glyphs
    {
        get; init;
    }
}

// Glyph buffers are immutable and may be shared by several text layouts.
public readonly record struct PlatformTextGlyphMesh(
    ReadOnlyMemory<UiVector2> Vertices, ReadOnlyMemory<uint> Indices, UiVector2 Offset)
{
    /// <summary>Optional retained native curves, independent of the triangle flattening tolerance.</summary>
    public PlatformTextGlyphOutline Outline
    {
        get; init;
    }
}

public readonly record struct UiVectorCurve(UiVector2 Start, UiVector2 Control1, UiVector2 Control2, UiVector2 End, bool IsCubic = true)
{
    public static UiVectorCurve Line(UiVector2 start, UiVector2 end) => new(start, start, end, end, false);
}

/// <summary>Immutable-by-contract native contours; providers must close every contour.</summary>
public readonly record struct PlatformTextGlyphOutline(ReadOnlyMemory<UiVectorCurve> Curves, bool EvenOdd = false);

public interface IPlatformVectorTextBackend
{
    PlatformTextMeshResult CreateTextMesh(in PlatformTextMeshRequest request);
}
