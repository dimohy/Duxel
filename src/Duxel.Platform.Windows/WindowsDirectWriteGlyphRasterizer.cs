using System.Buffers;
using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

internal sealed partial class WindowsDirectWriteGlyphRasterizer : IPlatformGlyphBitmapRasterizer
{
    public static readonly WindowsDirectWriteGlyphRasterizer Instance = new();

    private const int DWriteFactoryTypeShared = 0;
    private const int DWriteRenderingModeNatural = 4;
    private const int DWriteRenderingModeNaturalSymmetric = 5;
    private const int DWriteMeasuringModeNatural = 0;
    private const int DWriteTextureAliased1x1 = 0;
    private const int DWriteTextureClearType3x1 = 1;
    private const int DWriteGridFitModeDisabled = 1;
    private const int DWriteGridFitModeEnabled = 2;
    private const int DWriteTextAntialiasModeGrayscale = 1;
    private const int DWriteTextAntialiasModeClearType = 0;
    private const float NaturalSymmetricMinEmSize = 16f;
    private const int MaxStackTextRunGlyphs = 128;

    private static readonly Guid IdWriteFactoryGuid = new("B859EE5A-D838-4B5B-A2E8-1ADC7D93DB48");
    private static readonly Guid IdWriteFactory2Guid = new("0439FC60-CA44-4994-8DEE-3A9AF7B732EC");
    private static readonly object Sync = new();
    private static readonly object DiagnosticsSync = new();
    private static readonly Dictionary<string, nint> FontFaceCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, (string Source, uint Simulations)> FontVariants = new(StringComparer.OrdinalIgnoreCase);

    internal static string GetFontVariantResource(string resource, PlatformFontSimulation simulation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resource);
        if (simulation == PlatformFontSimulation.None)
            return resource;
        if ((simulation & ~PlatformFontSimulation.BoldOblique) != 0)
            throw new ArgumentOutOfRangeException(nameof(simulation));
        lock (Sync)
        {
            var simulations = (simulation & PlatformFontSimulation.Bold) != 0 ? 1u : 0;
            if ((simulation & PlatformFontSimulation.Oblique) != 0)
                simulations |= 2u;
            var source = resource;
            if (FontVariants.TryGetValue(resource, out var existing))
            {
                source = existing.Source;
                simulations |= existing.Simulations;
            }
            var key = source + (simulations switch
            {
                1 => "|duxel-font:bold",
                2 => "|duxel-font:oblique",
                _ => "|duxel-font:bold-oblique"
            });
            if (!FontVariants.ContainsKey(key))
                FontVariants.Add(key, (source, simulations));
            if (!TryGetFontFace(key, out _))
            {
                FontVariants.Remove(key);
                throw new InvalidOperationException("The requested font variant could not be created: " + source);
            }
            return key;
        }
    }
    private static readonly Dictionary<string, (DWriteFontMetrics Metrics, PlatformFontVerticalBounds? Bounds)> FontMetricsCache =
        new(StringComparer.OrdinalIgnoreCase);

    internal static bool TryGetFontMetrics(string fontPath, float fontSize, out PlatformFontMetrics metrics)
    {
        lock (Sync)
        {
            metrics = default;
            if (!float.IsFinite(fontSize) || fontSize <= 0)
                return false;
            if (!FontMetricsCache.TryGetValue(fontPath, out var data))
            {
                if (!TryGetFontFace(fontPath, out var face) || face == 0)
                    return false;
                GetMethod<GetFontMetricsDelegate>(face, 8)(face, out var fontMetrics);
                if (fontMetrics.DesignUnitsPerEm == 0)
                    return false;
                data = (fontMetrics, ReadFontVerticalBounds(face, fontMetrics.DesignUnitsPerEm));
                if (FontMetricsCache.Count < 64 && fontPath.Length <= 2048)
                    FontMetricsCache.Add(fontPath, data);
            }
            var design = data.Metrics;
            var scale = fontSize / design.DesignUnitsPerEm;
            metrics = new(design.Ascent * scale, design.Descent * scale, design.LineGap * scale)
            {
                Underline = new(design.UnderlinePosition * scale, design.UnderlineThickness * scale),
                LineThrough = new(design.StrikethroughPosition * scale, design.StrikethroughThickness * scale),
                VerticalBounds = data.Bounds is { } bounds ? new(bounds.Above * scale, bounds.Below * scale) : null
            };
            return true;
        }
    }

    private static unsafe PlatformFontVerticalBounds? ReadFontVerticalBounds(nint face, ushort unitsPerEm)
    {
        // DirectWrite accepts a little-endian tag; OpenType table fields are big-endian.
        var tag = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(PlatformFontVerticalBounds.OpenTypeTag);
        if (GetMethod<TryGetFontTableDelegate>(face, 12)(face, tag, out var table, out var size, out var context, out var exists) < 0 || !exists)
            return null;
        try
        {
            return table != 0 && size >= 44
                ? PlatformFontVerticalBounds.FromOpenTypeHead(new((void*)table, 44), unitsPerEm)
                : null;
        }
        finally
        {
            GetMethod<ReleaseFontTableDelegate>(face, 13)(face, context);
        }
    }

    private static nint _factory;
    private static bool _factorySupportsAdvancedGlyphAnalysis;

    public string CacheKeyTag => "dwrite";

    public bool HasGlyph(string fontPath, int codepoint)
        => TryResolveGlyphIndex(fontPath, codepoint, out _);

    public bool TryGetCodepointAdvance(string fontPath, int codepoint, int fontSize, float sourceScale, out float advance)
    {
        advance = 0f;
        if (!TryResolveGlyphIndex(fontPath, codepoint, out var glyphIndex)
            || glyphIndex <= 0
            || !TryGetFontFace(fontPath, out var fontFace)
            || fontFace == 0)
        {
            return false;
        }

        var emSize = MathF.Max(1f, fontSize * sourceScale);
        return TryGetGlyphAdvance(fontFace, (ushort)glyphIndex, emSize, out advance);
    }

    public bool TryRasterizeCodepoint(
        string fontPath,
        int codepoint,
        int fontSize,
        int oversample,
        float sourceScale,
        float renderScale,
        out GlyphRasterizationResult result)
    {
        result = default;
        if (!TryResolveGlyphIndex(fontPath, codepoint, out var glyphIndex))
        {
            return false;
        }

        return TryRasterize(fontPath, codepoint, glyphIndex, fontSize, oversample, sourceScale, renderScale, out result);
    }

    private static nint _textAnalyzer;
    private static unsafe nint GetTextAnalyzer()
    {
        if (_textAnalyzer == 0)
        {
            nint analyzer = 0;
            var methods = *(void***)_factory;
            Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, nint*, int>)methods[21])(_factory, &analyzer));
            _textAnalyzer = analyzer;
        }
        return _textAnalyzer;
    }

    public unsafe bool TryRasterizeTextRun(
        string fontPath, string text, int fontSize, int oversample, float sourceScale, float renderScale,
        out TextRunRasterizationResult result, bool rasterizePixels = true,
        Duxel.Interop.Windows.DirectWriteLongTextShaper.RasterRun? paragraphRun = null)
    {
        lock (Sync)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(fontPath) || string.IsNullOrEmpty(text) || fontSize <= 0)
                return false;
            if (!TryGetFontFace(fontPath, out var fontFace) || fontFace == 0)
                return false;
            var oversampleFactor = Math.Max(1, oversample);
            var logicalEmSize = MathF.Max(1f, fontSize * sourceScale);
            var rasterizedEmSize = logicalEmSize * oversampleFactor;
            var shaped = paragraphRun?.Glyphs ?? Duxel.Interop.Windows.DirectWriteTextShaper.Shape(_factory, GetTextAnalyzer(), fontFace, text, rasterizedEmSize);
            GetMethod<GetFontMetricsDelegate>(fontFace, 8)(fontFace, out var metrics);
            var baseline = metrics.Ascent * logicalEmSize / metrics.DesignUnitsPerEm;
            if (shaped.Length == 0)
            {
                result = new(0, 0, [], 0, 0, 0, baseline);
                return true;
            }
            var indices = new ushort[shaped.Length];
            var advances = new float[shaped.Length];
            var offsets = new UiVector2[shaped.Length];
            var advanceSum = 0f;
            for (var index = 0; index < shaped.Length; index++)
            {
                var glyph = shaped[index];
                indices[index] = glyph.Index;
                advances[index] = glyph.Advance;
                offsets[index] = new(glyph.OffsetX, -glyph.OffsetY);
                advanceSum += glyph.Advance;
            }
            advanceSum /= oversampleFactor;
            nint analysis = 0;
            fixed (ushort* glyphIndices = indices)
            fixed (float* glyphAdvances = advances)
            fixed (UiVector2* glyphOffsets = offsets)
            {
                var run = new DWriteGlyphRun
                {
                    FontFace = fontFace,
                    FontEmSize = rasterizedEmSize,
                    GlyphCount = (uint)shaped.Length,
                    GlyphIndices = (nint)glyphIndices,
                    GlyphAdvances = (nint)glyphAdvances,
                    GlyphOffsets = (nint)glyphOffsets,
                    IsSideways = false,
                    BidiLevel = paragraphRun?.BidiLevel ?? 0
                };
                try
                {
                    Marshal.ThrowExceptionForHR(CreateGlyphRunAnalysis(ref run, rasterizedEmSize, out analysis,
                        paragraphRun?.OriginX ?? 0, paragraphRun?.OriginY ?? 0));
                    if (!TryExtractAlphaTexture(analysis, out var alpha, out var rgb, out var width, out var height,
                        out var offsetX, out var offsetY, rasterizePixels))
                    {
                        result = new(0, 0, [], 0, 0, advanceSum, baseline);
                        return true;
                    }
                    if (oversampleFactor > 1)
                    {
                        if (rasterizePixels)
                            alpha = Downsample(alpha, width, height, oversampleFactor, out width, out height);
                        else
                        {
                            width = Math.Max(1, (width + oversampleFactor - 1) / oversampleFactor);
                            height = Math.Max(1, (height + oversampleFactor - 1) / oversampleFactor);
                        }
                        rgb = null;
                        offsetX = (int)MathF.Floor((float)offsetX / oversampleFactor);
                        offsetY = (int)MathF.Floor((float)offsetY / oversampleFactor);
                    }
                    result = new(width, height, alpha, offsetX, offsetY, advanceSum, baseline, rgb);
                    return true;
                }
                finally { if (analysis != 0) Release(analysis); }
            }
        }
    }

    public bool TryRasterize(
        string fontPath,
        int codepoint,
        int glyphIndex,
        int fontSize,
        int oversample,
        float sourceScale,
        float renderScale,
        out GlyphRasterizationResult result)
    {
        lock (Sync)
        {
            result = default;
            Log($"TryRasterize begin cp=U+{codepoint:X4} glyphIndex={glyphIndex} size={fontSize} oversample={oversample} scale={sourceScale:0.###}");
            if (!System.Text.Rune.IsValid(codepoint))
            {
                Log($"TryRasterize skip invalid-codepoint cp=U+{codepoint:X4}");
                return false;
            }

            if (!TryGetFontFace(fontPath, out var fontFace))
            {
                Log($"TryRasterize fail font-face cp=U+{codepoint:X4} path={fontPath}");
                return false;
            }

            if (glyphIndex <= 0 || glyphIndex > ushort.MaxValue)
            {
                Log($"TryRasterize skip invalid-glyph-index cp=U+{codepoint:X4} glyphIndex={glyphIndex}");
                return false;
            }

            var glyphIndices = new[] { (ushort)glyphIndex };
            var glyphIndicesHandle = GCHandle.Alloc(glyphIndices, GCHandleType.Pinned);
            nint glyphRunAnalysis = 0;

            try
            {
                var oversampleFactor = Math.Max(1, oversample);
                var logicalEmSize = MathF.Max(1f, fontSize * sourceScale);
                var rasterizedEmSize = MathF.Max(1f, logicalEmSize * oversampleFactor);

                var glyphRun = new DWriteGlyphRun
                {
                    FontFace = fontFace,
                    FontEmSize = rasterizedEmSize,
                    GlyphCount = 1,
                    GlyphIndices = glyphIndicesHandle.AddrOfPinnedObject(),
                    GlyphAdvances = 0,
                    GlyphOffsets = 0,
                    IsSideways = false,
                    BidiLevel = 0,
                };

                var hr = CreateGlyphRunAnalysis(ref glyphRun, rasterizedEmSize, out glyphRunAnalysis);
                if (hr < 0 || glyphRunAnalysis == 0)
                {
                    Log($"TryRasterize fail create-analysis cp=U+{codepoint:X4} hr=0x{hr:X8}");
                    return false;
                }

                var getBounds = GetMethod<GetAlphaTextureBoundsDelegate>(glyphRunAnalysis, 3);
                var createAlphaTexture = GetMethod<CreateAlphaTextureDelegate>(glyphRunAnalysis, 4);

                static byte ConvertClearTypeToAlpha(byte r, byte g, byte b)
                    => (byte)((r + g + b) / 3);

                bool TryRasterizeWithTextureType(int textureType, out byte[] alpha, out byte[]? rgb, out int width, out int height, out int offsetX, out int offsetY)
                {
                    alpha = Array.Empty<byte>();
                    rgb = null;
                    width = 0;
                    height = 0;
                    offsetX = 0;
                    offsetY = 0;

                    var textureHr = getBounds(glyphRunAnalysis, textureType, out var bounds);
                    if (textureHr < 0)
                    {
                        Log($"TryRasterize texture-bounds fail cp=U+{codepoint:X4} texType={textureType} hr=0x{textureHr:X8}");
                        return false;
                    }

                    width = Math.Max(0, bounds.Right - bounds.Left);
                    height = Math.Max(0, bounds.Bottom - bounds.Top);
                    offsetX = bounds.Left;
                    offsetY = bounds.Top;
                    if (width == 0 || height == 0)
                    {
                        Log($"TryRasterize texture-bounds empty cp=U+{codepoint:X4} texType={textureType} bounds=({bounds.Left},{bounds.Top},{bounds.Right},{bounds.Bottom})");
                        return false;
                    }

                    if (textureType == DWriteTextureAliased1x1)
                    {
                        alpha = new byte[width * height];
                        var alphaHandle = GCHandle.Alloc(alpha, GCHandleType.Pinned);
                        try
                        {
                            textureHr = createAlphaTexture(
                                glyphRunAnalysis,
                                textureType,
                                ref bounds,
                                alphaHandle.AddrOfPinnedObject(),
                                (uint)alpha.Length);
                        }
                        finally
                        {
                            alphaHandle.Free();
                        }

                        if (textureHr < 0)
                        {
                            Log($"TryRasterize texture-alpha fail cp=U+{codepoint:X4} texType={textureType} hr=0x{textureHr:X8} size={alpha.Length}");
                            return false;
                        }

                        var hasCoverage = false;
                        for (var i = 0; i < alpha.Length; i++)
                        {
                            hasCoverage |= alpha[i] != 0;
                        }

                        return hasCoverage;
                    }

                    if (textureType != DWriteTextureClearType3x1)
                    {
                        Log($"TryRasterize unsupported texture type cp=U+{codepoint:X4} texType={textureType}");
                        return false;
                    }

                    var clearTypeBuffer = new byte[width * height * 3];
                    var clearTypeHandle = GCHandle.Alloc(clearTypeBuffer, GCHandleType.Pinned);
                    try
                    {
                        textureHr = createAlphaTexture(
                            glyphRunAnalysis,
                            textureType,
                            ref bounds,
                            clearTypeHandle.AddrOfPinnedObject(),
                            (uint)clearTypeBuffer.Length);
                    }
                    finally
                    {
                        clearTypeHandle.Free();
                    }

                    if (textureHr < 0)
                    {
                        Log($"TryRasterize texture-alpha fail cp=U+{codepoint:X4} texType={textureType} hr=0x{textureHr:X8} size={clearTypeBuffer.Length}");
                        return false;
                    }

                    var pixelCount = width * height;
                    alpha = new byte[pixelCount];
                    rgb = clearTypeBuffer;
                    var hasClearTypeCoverage = false;
                    for (var i = 0; i < pixelCount; i++)
                    {
                        var sourceIndex = i * 3;
                        var value = ConvertClearTypeToAlpha(
                            clearTypeBuffer[sourceIndex],
                            clearTypeBuffer[sourceIndex + 1],
                            clearTypeBuffer[sourceIndex + 2]);
                        alpha[i] = value;
                        hasClearTypeCoverage |= value != 0;
                    }

                    return hasClearTypeCoverage;
                }

                if (!TryRasterizeWithTextureType(DWriteTextureClearType3x1, out var alpha, out var rgb, out var width, out var height, out var offsetX, out var offsetY)
                    && !TryRasterizeWithTextureType(DWriteTextureAliased1x1, out alpha, out rgb, out width, out height, out offsetX, out offsetY))
                {
                    Log($"TryRasterize fail no-coverage cp=U+{codepoint:X4} (ClearType/Aliased failed)");
                    return false;
                }

                if (oversampleFactor > 1)
                {
                    var srcWidth = width;
                    var srcHeight = height;
                    alpha = Downsample(alpha, srcWidth, srcHeight, oversampleFactor, out width, out height);
                    if (rgb is not null)
                    {
                        rgb = DownsampleRgb(rgb, srcWidth, srcHeight, oversampleFactor, out _, out _);
                    }

                    offsetX = (int)MathF.Floor(offsetX / (float)oversampleFactor);
                    offsetY = (int)MathF.Floor(offsetY / (float)oversampleFactor);
                }

                result = new GlyphRasterizationResult(
                    width,
                    height,
                    alpha,
                    HasPlacementMetrics: true,
                    OffsetX: offsetX,
                    OffsetY: offsetY,
                    Advance: TryGetGlyphAdvance(fontFace, (ushort)glyphIndex, logicalEmSize, out var advance)
                        ? advance
                        : width,
                    Rgb: rgb
                );
                Log($"TryRasterize success cp=U+{codepoint:X4} glyphIndex={glyphIndex} width={width} height={height} texType={DWriteTextureClearType3x1}");
                return true;
            }
            finally
            {
                glyphIndicesHandle.Free();
                if (glyphRunAnalysis != 0)
                {
                    Release(glyphRunAnalysis);
                }
            }
        }
    }

    private static byte[] Downsample(byte[] source, int sourceWidth, int sourceHeight, int oversample, out int targetWidth, out int targetHeight)
    {
        targetWidth = Math.Max(1, (sourceWidth + oversample - 1) / oversample);
        targetHeight = Math.Max(1, (sourceHeight + oversample - 1) / oversample);
        var output = new byte[targetWidth * targetHeight];

        for (var y = 0; y < targetHeight; y++)
        {
            for (var x = 0; x < targetWidth; x++)
            {
                var sum = 0;
                var count = 0;
                var startX = x * oversample;
                var startY = y * oversample;
                for (var oy = 0; oy < oversample; oy++)
                {
                    var sy = startY + oy;
                    if (sy >= sourceHeight)
                    {
                        break;
                    }

                    for (var ox = 0; ox < oversample; ox++)
                    {
                        var sx = startX + ox;
                        if (sx >= sourceWidth)
                        {
                            break;
                        }

                        sum += source[(sy * sourceWidth) + sx];
                        count++;
                    }
                }

                output[(y * targetWidth) + x] = count == 0 ? (byte)0 : (byte)(sum / count);
            }
        }

        return output;
    }

    private static byte[] DownsampleRgb(byte[] source, int sourceWidth, int sourceHeight, int oversample, out int targetWidth, out int targetHeight)
    {
        targetWidth = Math.Max(1, (sourceWidth + oversample - 1) / oversample);
        targetHeight = Math.Max(1, (sourceHeight + oversample - 1) / oversample);
        var output = new byte[targetWidth * targetHeight * 3];

        for (var y = 0; y < targetHeight; y++)
        {
            for (var x = 0; x < targetWidth; x++)
            {
                var sumR = 0;
                var sumG = 0;
                var sumB = 0;
                var count = 0;
                var startX = x * oversample;
                var startY = y * oversample;
                for (var oy = 0; oy < oversample; oy++)
                {
                    var sy = startY + oy;
                    if (sy >= sourceHeight)
                    {
                        break;
                    }

                    for (var ox = 0; ox < oversample; ox++)
                    {
                        var sx = startX + ox;
                        if (sx >= sourceWidth)
                        {
                            break;
                        }

                        var srcIndex = ((sy * sourceWidth) + sx) * 3;
                        sumR += source[srcIndex];
                        sumG += source[srcIndex + 1];
                        sumB += source[srcIndex + 2];
                        count++;
                    }
                }

                var dstIndex = ((y * targetWidth) + x) * 3;
                if (count is 0)
                {
                    output[dstIndex] = 0;
                    output[dstIndex + 1] = 0;
                    output[dstIndex + 2] = 0;
                }
                else
                {
                    output[dstIndex] = (byte)(sumR / count);
                    output[dstIndex + 1] = (byte)(sumG / count);
                    output[dstIndex + 2] = (byte)(sumB / count);
                }
            }
        }

        return output;
    }

    private static bool TryGetFontFace(string fontPath, out nint fontFace)
    {
        fontFace = 0;

        lock (Sync)
        {
            if (FontFaceCache.TryGetValue(fontPath, out fontFace) && fontFace != 0)
            {
                return true;
            }
            var resourceKey = fontPath;
            var simulations = 0u;
            if (FontVariants.TryGetValue(resourceKey, out var variant))
            {
                fontPath = variant.Source;
                simulations = variant.Simulations;
            }

            if (_factory == 0 && !TryCreateFactory(out _factory))
            {
                Log("TryGetFontFace fail create-factory");
                return false;
            }

            var createFontFileReference = GetMethod<CreateFontFileReferenceDelegate>(_factory, 7);
            var hr = createFontFileReference(_factory, fontPath, 0, out var fontFile);
            if (hr < 0 || fontFile == 0)
            {
                Log($"TryGetFontFace fail file-ref path={fontPath} hr=0x{hr:X8}");
                return false;
            }

            try
            {
                var analyze = GetMethod<AnalyzeFontFileDelegate>(fontFile, 5);
                hr = analyze(fontFile, out var isSupported, out _, out var fontFaceType, out var numberOfFaces);
                if (hr < 0 || !isSupported || numberOfFaces == 0)
                {
                    Log($"TryGetFontFace fail analyze-file path={fontPath} hr=0x{hr:X8} supported={isSupported} faces={numberOfFaces}");
                    return false;
                }

                var createFontFace = GetMethod<CreateFontFaceDelegate>(_factory, 9);
                var files = new[] { fontFile };
                var filesHandle = GCHandle.Alloc(files, GCHandleType.Pinned);
                try
                {
                    hr = createFontFace(
                        _factory,
                        fontFaceType,
                        1,
                        filesHandle.AddrOfPinnedObject(),
                        0,
                        simulations,
                        out fontFace);
                    if (hr < 0 || fontFace == 0)
                    {
                        Log($"TryGetFontFace fail create-face path={fontPath} hr=0x{hr:X8}");
                        return false;
                    }
                }
                finally
                {
                    filesHandle.Free();
                }
            }
            finally
            {
                Release(fontFile);
            }

            FontFaceCache[resourceKey] = fontFace;
            return true;
        }
    }

    private static bool TryResolveGlyphIndex(string fontPath, int codepoint, out int glyphIndex)
    {
        glyphIndex = 0;
        if (!System.Text.Rune.IsValid(codepoint))
        {
            return false;
        }

        if (!TryGetFontFace(fontPath, out var fontFace) || fontFace == 0)
        {
            return false;
        }

        if (!TryResolveGlyphIndexFromFace(fontFace, codepoint, out var glyphIndex16))
        {
            return false;
        }

        glyphIndex = glyphIndex16;
        return true;
    }

    private static unsafe bool TryResolveGlyphIndexFromFace(nint fontFace, int codepoint, out ushort glyphIndex)
    {
        glyphIndex = 0;
        if (!System.Text.Rune.IsValid(codepoint) || fontFace == 0)
        {
            return false;
        }

        var codepointValue = (uint)codepoint;
        ushort resolvedGlyphIndex = 0;
        var getGlyphIndices = GetMethod<GetGlyphIndicesDelegate>(fontFace, 11);
        var hr = getGlyphIndices(fontFace, (nint)(&codepointValue), 1u, (nint)(&resolvedGlyphIndex));
        if (hr < 0 || resolvedGlyphIndex == 0)
        {
            var diagnosticsLogPath = Environment.GetEnvironmentVariable("DUXEL_DWRITE_DIAG_LOG");
            if (!string.IsNullOrWhiteSpace(diagnosticsLogPath))
            {
                var message = hr < 0
                    ? $"TryResolveGlyphIndex fail cp=U+{codepoint:X4} hr=0x{hr:X8}"
                    : $"TryResolveGlyphIndex fail cp=U+{codepoint:X4} glyphIndex=0";
                WriteDiagnosticsLog(diagnosticsLogPath, message);
            }
            return false;
        }

        glyphIndex = resolvedGlyphIndex;
        return true;
    }

    private static bool TryExtractAlphaTexture(nint glyphRunAnalysis, out byte[] alpha, out int width, out int height, out int offsetX, out int offsetY)
        => TryExtractAlphaTexture(glyphRunAnalysis, out alpha, out _, out width, out height, out offsetX, out offsetY);

    private static bool TryExtractAlphaTexture(nint glyphRunAnalysis, out byte[] alpha, out byte[]? rgb, out int width, out int height, out int offsetX, out int offsetY, bool rasterizePixels = true)
    {
        alpha = Array.Empty<byte>();
        rgb = null;
        width = 0;
        height = 0;
        offsetX = 0;
        offsetY = 0;

        var getBounds = GetMethod<GetAlphaTextureBoundsDelegate>(glyphRunAnalysis, 3);
        var createAlphaTexture = GetMethod<CreateAlphaTextureDelegate>(glyphRunAnalysis, 4);
        byte[]? capturedClearTypeBuffer = null;

        static byte ConvertClearTypeToAlpha(byte r, byte g, byte b)
            => (byte)((r + g + b) / 3);

        bool TryRasterizeWithTextureType(int textureType, out byte[] alphaPixels, out int texWidth, out int texHeight, out int texOffsetX, out int texOffsetY)
        {
            alphaPixels = Array.Empty<byte>();
            texWidth = 0;
            texHeight = 0;
            texOffsetX = 0;
            texOffsetY = 0;

            var textureHr = getBounds(glyphRunAnalysis, textureType, out var bounds);
            if (textureHr < 0)
            {
                Log($"TryExtractAlphaTexture getBounds fail texType={textureType} hr=0x{textureHr:X8}");
                return false;
            }

            texWidth = Math.Max(0, bounds.Right - bounds.Left);
            texHeight = Math.Max(0, bounds.Bottom - bounds.Top);
            texOffsetX = bounds.Left;
            texOffsetY = bounds.Top;
            if (texWidth == 0 || texHeight == 0)
            {
                Log($"TryExtractAlphaTexture empty texType={textureType} bounds=({bounds.Left},{bounds.Top},{bounds.Right},{bounds.Bottom})");
                return false;
            }

            if (!rasterizePixels)
                return true;

            if (textureType == DWriteTextureAliased1x1)
            {
                alphaPixels = new byte[texWidth * texHeight];
                var alphaHandle = GCHandle.Alloc(alphaPixels, GCHandleType.Pinned);
                try
                {
                    textureHr = createAlphaTexture(
                        glyphRunAnalysis,
                        textureType,
                        ref bounds,
                        alphaHandle.AddrOfPinnedObject(),
                        (uint)alphaPixels.Length);
                }
                finally
                {
                    alphaHandle.Free();
                }

                if (textureHr < 0)
                {
                    Log($"TryExtractAlphaTexture create fail texType={textureType} hr=0x{textureHr:X8} buffer={alphaPixels.Length} bounds=({bounds.Left},{bounds.Top},{bounds.Right},{bounds.Bottom})");
                    return false;
                }

                for (var i = 0; i < alphaPixels.Length; i++)
                {
                    if (alphaPixels[i] != 0)
                    {
                        return true;
                    }
                }

                return false;
            }

            if (textureType != DWriteTextureClearType3x1)
            {
                return false;
            }

            var clearTypeAlpha = new byte[texWidth * texHeight * 3];
            var clearTypeHandle = GCHandle.Alloc(clearTypeAlpha, GCHandleType.Pinned);
            try
            {
                textureHr = createAlphaTexture(
                    glyphRunAnalysis,
                    textureType,
                    ref bounds,
                    clearTypeHandle.AddrOfPinnedObject(),
                    (uint)clearTypeAlpha.Length);
            }
            finally
            {
                clearTypeHandle.Free();
            }

            if (textureHr < 0)
            {
                Log($"TryExtractAlphaTexture create fail texType={textureType} hr=0x{textureHr:X8} buffer={clearTypeAlpha.Length} bounds=({bounds.Left},{bounds.Top},{bounds.Right},{bounds.Bottom})");
                return false;
            }

            alphaPixels = new byte[texWidth * texHeight];
            var hasCoverage = false;
            for (var i = 0; i < alphaPixels.Length; i++)
            {
                var sourceIndex = i * 3;
                var value = ConvertClearTypeToAlpha(
                    clearTypeAlpha[sourceIndex],
                    clearTypeAlpha[sourceIndex + 1],
                    clearTypeAlpha[sourceIndex + 2]);
                alphaPixels[i] = value;
                hasCoverage |= value != 0;
            }

            if (hasCoverage)
            {
                capturedClearTypeBuffer = clearTypeAlpha;
            }

            return hasCoverage;
        }

        if (!TryRasterizeWithTextureType(DWriteTextureClearType3x1, out alpha, out width, out height, out offsetX, out offsetY))
        {
            if (!TryRasterizeWithTextureType(DWriteTextureAliased1x1, out alpha, out width, out height, out offsetX, out offsetY))
            {
                return false;
            }
        }

        rgb = capturedClearTypeBuffer;
        return true;
    }

    private static bool TryCreateFactory(out nint factory)
    {
        factory = 0;
        var advancedIid = IdWriteFactory2Guid;
        var hr = DWriteCreateFactory(DWriteFactoryTypeShared, ref advancedIid, out factory);
        if (hr >= 0 && factory != 0)
        {
            _factorySupportsAdvancedGlyphAnalysis = true;
            Log($"TryCreateFactory factory2 hr=0x{hr:X8} factory=0x{factory.ToInt64():X}");
            return true;
        }

        var iid = IdWriteFactoryGuid;
        hr = DWriteCreateFactory(DWriteFactoryTypeShared, ref iid, out factory);
        _factorySupportsAdvancedGlyphAnalysis = false;
        Log($"TryCreateFactory factory hr=0x{hr:X8} factory=0x{factory.ToInt64():X}");
        return hr >= 0 && factory != 0;
    }

    private static (int RenderingMode, int MeasuringMode) SelectRasterizationModes(float emSize)
    {
        if (emSize >= NaturalSymmetricMinEmSize)
        {
            return (DWriteRenderingModeNaturalSymmetric, DWriteMeasuringModeNatural);
        }

        return (DWriteRenderingModeNatural, DWriteMeasuringModeNatural);
    }

    private static int SelectGridFitMode(float emSize)
        => emSize >= NaturalSymmetricMinEmSize
            ? DWriteGridFitModeDisabled
            : DWriteGridFitModeEnabled;

    private static int CreateGlyphRunAnalysis(ref DWriteGlyphRun glyphRun, float emSize, out nint glyphRunAnalysis,
        float originX = 0, float originY = 0)
    {
        var (renderingMode, measuringMode) = SelectRasterizationModes(emSize);
        if (_factorySupportsAdvancedGlyphAnalysis)
        {
            var createGlyphRunAnalysis2 = GetMethod<CreateGlyphRunAnalysis2Delegate>(_factory, 30);
            return createGlyphRunAnalysis2(
                _factory,
                ref glyphRun,
                0,
                renderingMode,
                measuringMode,
                SelectGridFitMode(emSize),
                DWriteTextAntialiasModeClearType,
                originX,
                originY,
                out glyphRunAnalysis);
        }

        var createGlyphRunAnalysis1 = GetMethod<CreateGlyphRunAnalysisDelegate>(_factory, 23);
        return createGlyphRunAnalysis1(
            _factory,
            ref glyphRun,
            1f,
            0,
            renderingMode,
            measuringMode,
            originX,
            originY,
            out glyphRunAnalysis);
    }

    private static unsafe bool TryGetGlyphAdvance(nint fontFace, ushort glyphIndex, float emSize, out float advance)
    {
        advance = 0f;
        if (fontFace == 0 || glyphIndex == 0 || emSize <= 0f)
        {
            return false;
        }

        var getFontMetrics = GetMethod<GetFontMetricsDelegate>(fontFace, 8);
        getFontMetrics(fontFace, out var fontMetrics);
        if (fontMetrics.DesignUnitsPerEm == 0)
        {
            return false;
        }

        var glyphIndexValue = glyphIndex;
        DWriteGlyphMetrics glyphMetrics = default;
        var getDesignGlyphMetrics = GetMethod<GetDesignGlyphMetricsDelegate>(fontFace, 10);
        var hr = getDesignGlyphMetrics(
            fontFace,
            (nint)(&glyphIndexValue),
            1u,
            (nint)(&glyphMetrics),
            false);
        if (hr < 0)
        {
            return false;
        }

        advance = (glyphMetrics.AdvanceWidth * emSize) / fontMetrics.DesignUnitsPerEm;
        return advance > 0f;
    }

    private static void Log(string message)
    {
        var diagnosticsLogPath = Environment.GetEnvironmentVariable("DUXEL_DWRITE_DIAG_LOG");
        if (string.IsNullOrWhiteSpace(diagnosticsLogPath))
        {
            return;
        }

        WriteDiagnosticsLog(diagnosticsLogPath, message);
    }

    private static void WriteDiagnosticsLog(string diagnosticsLogPath, string message)
    {
        try
        {
            var line = $"{DateTime.UtcNow:O} [DWriteGlyph] {message}";
            lock (DiagnosticsSync)
            {
                var directory = Path.GetDirectoryName(diagnosticsLogPath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.AppendAllText(diagnosticsLogPath, line + Environment.NewLine);
            }
        }
        catch
        {
        }
    }

    private static void Release(nint comPtr)
    {
        if (comPtr == 0)
        {
            return;
        }

        var release = GetMethod<ReleaseDelegate>(comPtr, 2);
        _ = release(comPtr);
    }

    private static TDelegate GetMethod<TDelegate>(nint comPtr, int slot)
        where TDelegate : Delegate
    {
        var vtable = Marshal.ReadIntPtr(comPtr);
        var fn = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer<TDelegate>(fn);
    }

    [DllImport("dwrite.dll", EntryPoint = "DWriteCreateFactory", ExactSpelling = true)]
    private static extern int DWriteCreateFactory(int factoryType, ref Guid iid, out nint factory);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateFontFileReferenceDelegate(nint self, [MarshalAs(UnmanagedType.LPWStr)] string filePath, nint lastWriteTime, out nint fontFile);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateFontFaceDelegate(nint self, int fontFaceType, uint numberOfFiles, nint fontFiles, uint faceIndex, uint fontFaceSimulationFlags, out nint fontFace);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetGlyphIndicesDelegate(nint self, nint codePoints, uint codePointCount, nint glyphIndices);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void GetFontMetricsDelegate(nint self, out DWriteFontMetrics fontMetrics);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int TryGetFontTableDelegate(nint self, uint tag, out nint table, out uint size, out nint context,
        [MarshalAs(UnmanagedType.Bool)] out bool exists);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate void ReleaseFontTableDelegate(nint self, nint context);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDesignGlyphMetricsDelegate(nint self, nint glyphIndices, uint glyphCount, nint glyphMetrics, [MarshalAs(UnmanagedType.Bool)] bool isSideways);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int AnalyzeFontFileDelegate(nint self, [MarshalAs(UnmanagedType.Bool)] out bool isSupportedFontType, out int fontFileType, out int fontFaceType, out uint numberOfFaces);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateGlyphRunAnalysisDelegate(
        nint self,
        ref DWriteGlyphRun glyphRun,
        float pixelsPerDip,
        nint transform,
        int renderingMode,
        int measuringMode,
        float baselineOriginX,
        float baselineOriginY,
        out nint glyphRunAnalysis);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateGlyphRunAnalysis2Delegate(
        nint self,
        ref DWriteGlyphRun glyphRun,
        nint transform,
        int renderingMode,
        int measuringMode,
        int gridFitMode,
        int antialiasMode,
        float baselineOriginX,
        float baselineOriginY,
        out nint glyphRunAnalysis);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetAlphaTextureBoundsDelegate(nint self, int textureType, out DWriteRect textureBounds);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateAlphaTextureDelegate(nint self, int textureType, ref DWriteRect textureBounds, nint alphaTexture, uint bufferSize);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint ReleaseDelegate(nint self);

    [StructLayout(LayoutKind.Sequential)]
    private struct DWriteGlyphRun
    {
        public nint FontFace;
        public float FontEmSize;
        public uint GlyphCount;
        public nint GlyphIndices;
        public nint GlyphAdvances;
        public nint GlyphOffsets;
        [MarshalAs(UnmanagedType.Bool)]
        public bool IsSideways;
        public uint BidiLevel;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DWriteRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DWriteFontMetrics
    {
        public ushort DesignUnitsPerEm;
        public ushort Ascent;
        public ushort Descent;
        public short LineGap;
        public ushort CapHeight;
        public ushort XHeight;
        public short UnderlinePosition;
        public ushort UnderlineThickness;
        public short StrikethroughPosition;
        public ushort StrikethroughThickness;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DWriteGlyphMetrics
    {
        public int LeftSideBearing;
        public uint AdvanceWidth;
        public int RightSideBearing;
        public int TopSideBearing;
        public uint AdvanceHeight;
        public int BottomSideBearing;
        public int VerticalOriginY;
    }

    public readonly record struct TextRunRasterizationResult(
        int Width,
        int Height,
        byte[] Alpha,
        int OffsetX,
        int OffsetY,
        float Advance,
        float Baseline,
        byte[]? Rgb = null);
}
