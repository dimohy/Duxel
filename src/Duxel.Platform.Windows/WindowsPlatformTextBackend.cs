using System.Text;
using System.Buffers;
using System.Globalization;
using Duxel.Core;

namespace Duxel.Platform.Windows;

/// <summary>Font textures encode coverage in RGB. Grayscale samples replicate alpha into every coverage channel.</summary>
public sealed partial class WindowsPlatformTextBackend : IPlatformTextBackend, IPlatformVectorTextBackend, IPlatformFontMetricsBackend, IPlatformTextLayoutBackend, IPlatformFontVariantBackend, IPlatformTextGeometryBackend, IPlatformTextParagraphBackend, IPlatformTextGlyphCoverageBackend
{
    public string GetFontVariantResource(string fontResource, PlatformFontSimulation simulation) =>
        WindowsDirectWriteGlyphRasterizer.GetFontVariantResource(fontResource, simulation);
    public bool TryGetFontMetrics(string fontPath, float fontSize, out PlatformFontMetrics metrics) =>
        WindowsDirectWriteGlyphRasterizer.TryGetFontMetrics(fontPath, fontSize, out metrics);
    public static readonly WindowsPlatformTextBackend Instance = new();

    // Below10 physical pixels, grid fitting can close subpixel counters such as the DND bar.
    // Rasterize at twice the resolution and use the existing downsampler; normal text is unchanged.
    private static int ResolveRasterFontSize(float fontSize) => Math.Clamp((int)MathF.Round(fontSize), 1, 512);

    private static int OversampleForSize(int size) => size < 10 ? 2 : 1;
    public ulong TextLayoutVersion => 0;

    public PlatformTextMeshResult CreateTextMesh(in PlatformTextMeshRequest request)
        => WindowsDirectWriteGlyphRasterizer.CreateTextMesh(request);

    public bool TryMeasure(in PlatformTextMeasureRequest request, out PlatformTextMeasureResult result)
    {
        result = default;
        if (!TryLayout(request, out var layout))
            return false;
        result = new PlatformTextMeasureResult(layout.Width, layout.Height, layout.Baseline);
        return true;
    }

    public bool TryLayout(in PlatformTextMeasureRequest request, out PlatformTextLayoutResult result)
    {
        result = default;
        if (!TryRasterizeInternal(request.FontPath, request.SecondaryFontPath, request.Text, request.FontSize, out var line,
            request.RightToLeft, request.LetterSpacing, rasterizePixels: false))
            return false;
        result = new(line.Width, line.Height, line.Baseline, line.FontAscent, line.Advance)
        {
            OriginX = line.OriginX,
            LineBaselines = line.LineBaselines
        };
        return true;
    }

    public bool TryRasterize(in PlatformTextRasterizeRequest request, out PlatformTextRasterizeResult result)
    {
        result = default;
        if (!TryRasterizeInternal(request.FontPath, request.SecondaryFontPath, request.Text, request.FontSize, out var rasterized,
            request.RightToLeft, request.LetterSpacing))
        {
            return false;
        }

        result = new PlatformTextRasterizeResult(
            rasterized.Width,
            rasterized.Height,
            rasterized.Pixels,
            rasterized.Baseline,
            rasterized.FontAscent,
            rasterized.Advance)
        {
            PixelOwner = rasterized.PixelOwner,
            OriginX = rasterized.OriginX,
            LineBaselines = rasterized.LineBaselines
        };
        return true;
    }

    private static bool TryRasterizeInternal(string fontPath, string? secondaryFontPath, string text, float fontSize,
        out RasterizedLine line, bool rightToLeft, float letterSpacing, bool rasterizePixels = true)
    {
        line = default;
        if (string.IsNullOrWhiteSpace(fontPath) || string.IsNullOrEmpty(text) || fontSize <= 0f)
        {
            return false;
        }

        text = text.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\t", "    ", StringComparison.Ordinal);

        if (text.IndexOf('\n') >= 0)
        {
            var lines = text.Split('\n');
            var lineRasters = new List<RasterizedLine>(lines.Length);
            try
            {
                var maxWidth = 0;
                var maxAdvance = 0f;
                var lineAdvance = Math.Max(1, (int)MathF.Ceiling(fontSize));

                for (var i = 0; i < lines.Length; i++)
                {
                    var segment = lines[i];
                    if (segment.Length == 0)
                    {
                        lineRasters.Add(new RasterizedLine(0, 0, ReadOnlyMemory<byte>.Empty, lineAdvance, 0f, 0f));
                        continue;
                    }

                    if (!TryRasterizeInternal(fontPath, secondaryFontPath, segment, fontSize, out var segmentRaster,
                        rightToLeft, letterSpacing, rasterizePixels))
                    {
                        return false;
                    }

                    lineRasters.Add(segmentRaster);
                    maxAdvance = MathF.Max(maxAdvance, segmentRaster.Advance);
                    if (segmentRaster.Width > maxWidth)
                    {
                        maxWidth = segmentRaster.Width;
                    }
                }

                var multilineWidth = Math.Max(1, maxWidth);
                var multilineHeight = Math.Max(1, lineAdvance * lines.Length);
                var logicalAdvance = letterSpacing == 0 ? multilineWidth : maxAdvance;
                var firstLine = lineRasters[0];
                var lineBaselines = new UiTextBaselines(firstLine.Baseline, (lines.Length - 1) * (float)lineAdvance + lineRasters[^1].Baseline);
                if (!rasterizePixels)
                {
                    line = new(multilineWidth, multilineHeight, ReadOnlyMemory<byte>.Empty, lineAdvance,
                        firstLine.FontAscent, logicalAdvance) { LineBaselines = lineBaselines };
                    return true;
                }
                var pixelOwner = new PooledRasterPixels(checked(multilineWidth * multilineHeight * 4));
                var transferred = false;
                try
                {
                    var multilinePixels = pixelOwner.Memory.Span;

                    for (var lineIndex = 0; lineIndex < lineRasters.Count; lineIndex++)
                    {
                        var segmentRaster = lineRasters[lineIndex];
                        if (segmentRaster.Width <= 0 || segmentRaster.Height <= 0)
                        {
                            continue;
                        }

                        var yBase = lineIndex * lineAdvance;
                        var segmentPixels = segmentRaster.Pixels.Span;
                        for (var y = 0; y < segmentRaster.Height; y++)
                        {
                            var destY = yBase + y;
                            if ((uint)destY >= (uint)multilineHeight)
                            {
                                break;
                            }

                            for (var x = 0; x < segmentRaster.Width; x++)
                            {
                                if ((uint)x >= (uint)multilineWidth)
                                {
                                    break;
                                }

                                var srcIndex = (y * segmentRaster.Width + x) * 4;
                                var alpha = segmentPixels[srcIndex + 3];
                                if (alpha == 0)
                                {
                                    continue;
                                }

                                var dstIndex = (destY * multilineWidth + x) * 4;
                                multilinePixels[dstIndex + 0] = segmentPixels[srcIndex + 0];
                                multilinePixels[dstIndex + 1] = segmentPixels[srcIndex + 1];
                                multilinePixels[dstIndex + 2] = segmentPixels[srcIndex + 2];
                                multilinePixels[dstIndex + 3] = alpha;
                            }
                        }
                    }

                    line = new RasterizedLine(multilineWidth, multilineHeight, pixelOwner.Memory, lineAdvance, firstLine.FontAscent, logicalAdvance)
                    {
                        PixelOwner = pixelOwner,
                        LineBaselines = lineBaselines
                    };
                    transferred = true;
                    return true;
                }
                finally
                {
                    if (!transferred)
                        pixelOwner.Dispose();
                }
            }
            finally
            {
                foreach (var segment in lineRasters)
                    segment.PixelOwner?.Dispose();
            }
        }

        return TryRasterizeContextualLine(fontPath, secondaryFontPath, text, ResolveRasterFontSize(fontSize), out line,
            rightToLeft, letterSpacing, rasterizePixels);
    }

    private readonly record struct ContextualLineKey(string Primary, string? Secondary, string Text, int Size, bool RightToLeft,
        float LetterSpacing);
    private readonly record struct ContextualLine(
        ContextualLineKey Key, string Text, string FirstFont, WindowsDirectWriteGlyphRasterizer.ContextualParagraph Paragraph);

    [ThreadStatic]
    private static ContextualLine? _lastMeasuredLine;

    private static bool TryRasterizeContextualLine(string primary, string? secondary, string text, int size,
        out RasterizedLine line, bool rightToLeft, float letterSpacing, bool rasterizePixels)
    {
        line = default;
        var key = new ContextualLineKey(primary, secondary, text, size, rightToLeft, letterSpacing);
        var oversample = OversampleForSize(size);
        ContextualLine shaped;
        if (_lastMeasuredLine is { } measured && measured.Key == key)
        {
            shaped = measured;
        }
        else
        {
            var runs = BuildFontRuns(primary, secondary, text);
            if (runs.Count == 0)
                return false;
            var selectedText = runs.Count == 1 ? runs[0].Text : string.Concat(runs.Select(run => run.Text));
            var layout = WindowsDirectWriteGlyphRasterizer.ShapeContextualParagraph(primary, secondary,
                selectedText, size * oversample, selectedFontRuns: runs, rightToLeft: rightToLeft, letterSpacing: letterSpacing * oversample);
            shaped = new(key, selectedText, runs[0].FontPath, layout);
        }

        // Measurement and drawing share immutable managed positions. Font faces are
        // acquired by the rasterizer, so the entry cannot keep a native face alive.
        _lastMeasuredLine = !rasterizePixels && text.Length <= 256 ? shaped : null;
        text = shaped.Text;
        var paragraph = shaped.Paragraph;
        var advance = paragraph.Advance / oversample;
        var runsToDraw = new List<WindowsDirectWriteGlyphRasterizer.TextRunRasterizationResult>(paragraph.Runs.Length);
        try
        {
            float minX = 0, maxX = advance, minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            foreach (var run in paragraph.Runs)
            {
                if (!WindowsDirectWriteGlyphRasterizer.Instance.TryRasterizeTextRun(
                        run.FontPath, text, size, oversample, sourceScale: 1f, renderScale: 1f, out var result, rasterizePixels,
                        run.Raster with { OriginY = run.Raster.OriginY + paragraph.Baseline }))
                    return false;
                if (result.Width == 0 || result.Height == 0)
                    continue;

                runsToDraw.Add(result);
                minX = MathF.Min(minX, result.OffsetX);
                maxX = MathF.Max(maxX, result.OffsetX + (float)result.Width);
                minY = MathF.Min(minY, result.OffsetY);
                maxY = MathF.Max(maxY, result.OffsetY + (float)result.Height);
            }

            if (runsToDraw.Count == 0)
            {
                if (!WindowsDirectWriteGlyphRasterizer.TryGetFontMetrics(shaped.FirstFont, size, out var metrics))
                    return false;
                line = new(0, 0, ReadOnlyMemory<byte>.Empty, 0, metrics.Ascent, advance);
                return true;
            }

            var width = Math.Max(1, (int)MathF.Ceiling(maxX - minX));
            var height = Math.Max(1, (int)MathF.Ceiling(maxY - minY));
            var baseline = paragraph.Baseline / oversample - minY;
            line = new(width, height, ReadOnlyMemory<byte>.Empty, baseline, runsToDraw[0].Baseline, advance) { OriginX = minX };
            if (!rasterizePixels)
                return true;

            var owner = new PooledRasterPixels(checked(width * height * 4));
            try
            {
                var pixels = owner.Memory.Span;
                foreach (var run in runsToDraw)
                {
                    int x = (int)MathF.Floor(run.OffsetX - minX);
                    int y = (int)MathF.Floor(run.OffsetY - minY);
                    var alpha = run.Coverage.Alpha.Span;
                    var rgb = run.Coverage.Rgb.Span;
                    for (int row = 0; row < run.Height; row++)
                    {
                        var destination = ((y + row) * width + x) * 4;
                        for (int column = 0; column < run.Width; column++, destination += 4)
                        {
                            var index = row * run.Width + column;
                            var a = alpha[index];
                            if (a == 0)
                                continue;
                            if (rgb.IsEmpty)
                            {
                                pixels.Slice(destination, 4).Fill(a);
                                continue;
                            }
                            var source = index * 3;
                            pixels[destination] = rgb[source];
                            pixels[destination + 1] = rgb[source + 1];
                            pixels[destination + 2] = rgb[source + 2];
                            pixels[destination + 3] = a;
                        }
                    }
                }

                line = line with { Pixels = owner.Memory, PixelOwner = owner };
                return true;
            }
            finally
            {
                if (line.PixelOwner is null)
                    owner.Dispose();
            }
        }
        finally
        {
            foreach (var run in runsToDraw)
                run.Coverage.Dispose();
        }
    }

    internal static List<FontRun> BuildFontRuns(string primaryFontPath, string? secondaryFontPath, string text)
    {
        var runs = new List<FontRun>();
        var builder = new StringBuilder(text.Length);
        Span<char> utf16 = stackalloc char[2];
        string? currentFontPath = null;

        foreach (var rune in text.EnumerateRunes())
        {
            // Unicode17 PropList Variation_Selector values remain in the preceding font span for native shaping.
            var category = Rune.GetUnicodeCategory(rune);
            // Keep a space in its preceding face when available. An unsupported space
            // needs an explicit font range, just like any other missing glyph.
            if (UsesPrecedingFont(rune, category)
                || Rune.IsWhiteSpace(rune) && (category != UnicodeCategory.SpaceSeparator
                    || WindowsDirectWriteGlyphRasterizer.Instance.HasGlyph(currentFontPath ?? primaryFontPath, rune.Value)))
            {
                currentFontPath ??= primaryFontPath;
                builder.Append(utf16[..rune.EncodeToUtf16(utf16)]);
                continue;
            }

            if (!TryResolveFontPathForRune(primaryFontPath, secondaryFontPath, rune.Value, out var selectedFontPath))
                throw new NotSupportedException($"No selected font contains U+{rune.Value:X4}.");

            if (!string.Equals(currentFontPath, selectedFontPath, StringComparison.Ordinal))
            {
                if (builder.Length > 0 && !string.IsNullOrEmpty(currentFontPath))
                {
                    runs.Add(new FontRun(currentFontPath, builder.ToString()));
                    builder.Clear();
                }

                currentFontPath = selectedFontPath;
            }

            builder.Append(utf16[..rune.EncodeToUtf16(utf16)]);
        }

        if (builder.Length > 0 && !string.IsNullOrEmpty(currentFontPath))
        {
            runs.Add(new FontRun(currentFontPath, builder.ToString()));
        }

        return runs;
    }

    private static bool UsesPrecedingFont(Rune rune, UnicodeCategory category)
        => rune.Value < 0x20 || category == UnicodeCategory.Format
            || rune.Value is >= 0x180B and <= 0x180D or 0x180F or >= 0xFE00 and <= 0xFE0F or >= 0xE0100 and <= 0xE01EF;

    bool IPlatformTextGlyphCoverageBackend.ContainsGlyph(string fontPath, string? secondaryFontPath, float fontSize, Rune glyph)
        => TryResolveFontPathForRune(fontPath, secondaryFontPath, glyph.Value, out _);

    string IPlatformTextGlyphCoverageBackend.MaskMissingGlyphs(in PlatformTextMeasureRequest request, char preferredMask)
    {
        var primary = request.FontPath;
        var secondary = request.SecondaryFontPath;
        return PlatformTextGlyphCoverage.MaskMissingGlyphs(request.Text, preferredMask, rune =>
        {
            var category = Rune.GetUnicodeCategory(rune);
            return UsesPrecedingFont(rune, category) || Rune.IsWhiteSpace(rune) && category != UnicodeCategory.SpaceSeparator
                || TryResolveFontPathForRune(primary, secondary, rune.Value, out _);
        });
    }

    private static bool TryResolveFontPathForRune(string primaryFontPath, string? secondaryFontPath, int codepoint, out string selectedFontPath)
    {
        if (WindowsDirectWriteGlyphRasterizer.Instance.HasGlyph(primaryFontPath, codepoint))
        {
            selectedFontPath = primaryFontPath;
            return true;
        }

        if (!string.IsNullOrWhiteSpace(secondaryFontPath)
            && WindowsDirectWriteGlyphRasterizer.Instance.HasGlyph(secondaryFontPath, codepoint))
        {
            selectedFontPath = secondaryFontPath;
            return true;
        }

        selectedFontPath = string.Empty;
        return false;
    }

    internal readonly record struct FontRun(string FontPath, string Text);
    private readonly record struct RasterizedLine(int Width, int Height, ReadOnlyMemory<byte> Pixels, float Baseline, float FontAscent, float Advance)
    {
        internal UiTextBaselines LineBaselines { get; init; }

        internal float OriginX
        {
            get; init;
        }
        internal IMemoryOwner<byte>? PixelOwner
        {
            get; init;
        }
    }
}
