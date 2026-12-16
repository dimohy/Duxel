using System.Buffers;

namespace Duxel.Core;

/// <summary>A glyph shadow. Offset and blur radius use logical units.</summary>
[UiDslOptions]
public readonly record struct UiTextShadow(UiColor Color, UiVector2 Offset = default, float BlurRadius = 0)
{
    public static UiTextShadow None => default;
    internal bool IsVisible => Color.Rgba >> 24 != 0;

    // Android Paint maps a positive radius to a Skia blur sigma.
    internal float ScaledSigma(float scale)
    {
        var radius = BlurRadius * scale;
        var sigma = radius == 0 ? 0 : radius * .57735027f + .5f;
        if (!float.IsFinite(sigma) || sigma > 512)
            throw new NotSupportedException("The scaled text shadow radius exceeds the glyph-mask renderer's limit.");
        return sigma;
    }

    internal void Validate()
    {
        if (!float.IsFinite(Offset.X) || !float.IsFinite(Offset.Y) || !float.IsFinite(BlurRadius) || BlurRadius < 0)
            throw new ArgumentOutOfRangeException(nameof(UiTextShadow));
    }
}

public sealed partial class UiImmediateContext
{
    // An animated label can draw just its glyph mask with a Gaussian filter.
    // Quantize in device pixels to share masks across frames and monitor scales.
    internal void PaintSoftLabel(string text, UiVector2 position, UiColor ink, float sigma, float scale = 1)
    {
        if (!IsPresentationPass || text.Length == 0 || ink.Rgba >> 24 == 0 || scale <= 0)
            return;
        var settings = GetEffectiveTextSettings(_textSettings, _lineHeight);
        // Animate the quad, never rasterize a new font for every scale.
        var pixels = sigma * _contentScale / scale;
        if (pixels < 2 || !ShouldUseDirectTextForText(text, settings))
        {
            if (scale == 1)
                PaintButtonText(text, position, ink);
            else
                PaintScaledText(text, position, new(scale, scale), ink);
            return;
        }
        float radius = (MathF.Round(pixels) - .5f) / (.57735027f * _contentScale);
        var key = CreateDirectTextCacheKey(text, ResolveDirectTextFontSize(settings)) with { ShortLived = true };
        PaintTextShadow(_builder, key, new(ink, BlurRadius: radius), position, CurrentClipRect, null, null, scale);
    }

    private void PaintTextShadow(UiDrawListBuilder drawList, in DirectTextCacheKey sourceKey, UiTextShadow shadow,
        UiVector2 position, UiRect clip, UiTextGeometricTransform? transform, UiVector2? runOrigin, float labelScale = 1)
    {
        var scale = labelScale / _contentScale;
        var sigma = shadow.ScaledSigma(_contentScale);
        var key = sourceKey with { ShadowSigma = sigma };
        if (!_directTextCache.TryGetValue(key, out var entry))
            entry = CreateTextShadowMask(sourceKey, key, sigma);
        if (entry.Width == 0 || entry.Height == 0)
            return;

        position = new(position.X + shadow.Offset.X, position.Y + shadow.Offset.Y);
        TrackLayerTextDependency(key);
        _capturingPaintGroup?.PendingTextKeys.Add(key);
        entry = UseParagraphRaster(key, entry);
        if (entry.TextureId is not { } texture)
            return;

        var logicalSize = new UiVector2(entry.Width * scale, entry.Height * scale);
        var uvStart = new UiVector2(entry.U0, entry.V0);
        var uvEnd = new UiVector2(entry.U1, entry.V1);
        var ascent = runOrigin ?? new UiVector2(0, entry.FontAscent);
        var rasterOffset = new UiVector2(entry.OriginX - entry.ParagraphOrigin.X, -entry.Baseline - entry.ParagraphOrigin.Y);
        if (transform is { } geometry)
        {
            var baseline = RasterTextOrigin(position.X + ascent.X * scale, position.Y + ascent.Y * scale, _textSettings.PixelSnap);
            var first = new UiVector2(rasterOffset.X * scale, rasterOffset.Y * scale);
            drawList.AddGeometricTextImage(texture, baseline, first, new(first.X + logicalSize.X, first.Y + logicalSize.Y),
                uvStart, uvEnd, shadow.Color, clip, geometry);
        }
        else
        {
            var start = RasterTextOrigin(position.X + (ascent.X + rasterOffset.X) * scale,
                position.Y + (ascent.Y + rasterOffset.Y) * scale, _textSettings.PixelSnap);
            drawList.AddTextImage(texture, start, new(start.X + logicalSize.X, start.Y + logicalSize.Y),
                uvStart, uvEnd, shadow.Color, clip);
        }
    }

    private DirectTextCacheEntry CreateTextShadowMask(in DirectTextCacheKey sourceKey, in DirectTextCacheKey key, float sigma)
    {
        if (_directTextCache.TryGetValue(sourceKey, out var source) &&
            (!source.PendingPixels.IsEmpty || source.HasRasterPixels && (source.Width == 0 || source.Height == 0)))
            return StoreTextShadowMask(key, source, sigma);

        if (sourceKey.ParagraphRun is { } run && _platformTextBackend is IPlatformTextParagraphBackend paragraphBackend)
        {
            var raster = paragraphBackend.RasterizeParagraphRun(run);
            using var pixels = raster.PixelOwner;
            source = new(null, raster.Width, raster.Height, 0, -raster.Origin.Y, 0, _state.FrameCount, raster.RgbaPixels,
                OriginX: raster.Origin.X, ParagraphOrigin: run.Origin);
            return StoreTextShadowMask(key, source, sigma);
        }
        var request = new PlatformTextRasterizeRequest(sourceKey.FontPath, sourceKey.SecondaryFontPath,
            sourceKey.Text, sourceKey.FontSize) { RightToLeft = sourceKey.RightToLeft, LetterSpacing = sourceKey.LetterSpacing };
        if (!_platformTextBackend!.TryRasterize(request, out var direct))
            throw new NotSupportedException("A text shadow requires a raster mask from the active text backend.");
        using var owner = direct.PixelOwner;
        source = new(null, direct.Width, direct.Height, 0, direct.Baseline, direct.FontAscent, _state.FrameCount,
            direct.RgbaPixels, OriginX: direct.OriginX);
        return StoreTextShadowMask(key, source, sigma);
    }

    private DirectTextCacheEntry StoreTextShadowMask(in DirectTextCacheKey key, in DirectTextCacheEntry source, float sigma)
    {
        if (source.Width == 0 || source.Height == 0)
        {
            var empty = new DirectTextCacheEntry(null, 0, 0, 0, 0, 0, _state.FrameCount, default);
            StoreDirectTextEntry(key, empty);
            return empty;
        }

        var pixels = UiTextShadowMask.Create(source.PendingPixels.Span, source.Width, source.Height, sigma);
        var entry = new DirectTextCacheEntry(null, pixels.Width, pixels.Height, 0, source.Baseline + pixels.Padding,
            source.FontAscent, _state.FrameCount, pixels.Rgba, OriginX: source.OriginX - pixels.Padding,
            ParagraphOrigin: source.ParagraphOrigin);
        StoreDirectTextEntry(key, entry);
        return entry;
    }
}

internal static class UiTextShadowMask
{
    internal static (int Width, int Height, int Padding, byte[] Rgba) Create(ReadOnlySpan<byte> rgba,
        int width, int height, float sigma)
    {
        if (!float.IsFinite(sigma) || sigma < 0 || sigma > 512)
            throw new NotSupportedException("The scaled text shadow radius exceeds the glyph-mask renderer's limit.");
        if (rgba.Length != checked(width * height * 4))
            throw new InvalidOperationException("The text backend returned an invalid glyph mask.");

        // Three separable box passes approximate a Gaussian. Each uses a rolling sum,
        // so it visits each pixel once per axis, regardless of radius.
        const int passes = 3;
        var lowerWidth = (int)MathF.Floor(MathF.Sqrt(12 * sigma * sigma / passes + 1));
        if (lowerWidth % 2 == 0)
            lowerWidth--;
        var lowerPasses = Math.Clamp((int)MathF.Round((12 * sigma * sigma - passes * lowerWidth * lowerWidth
            - 4 * passes * lowerWidth - 3 * passes) / (-4 * lowerWidth - 4)), 0, passes);
        var lowerRadius = (lowerWidth - 1) / 2;
        var padding = passes * lowerRadius + passes - lowerPasses;
        var outputWidth = checked(width + 2 * padding);
        var outputHeight = checked(height + 2 * padding);
        if ((long)outputWidth * outputHeight > 16 * 1024 * 1024)
            throw new NotSupportedException("The text shadow mask exceeds the glyph-mask renderer's size limit.");
        var count = checked(outputWidth * outputHeight);
        var output = new byte[checked(count * 4)];
        var values = ArrayPool<float>.Shared.Rent(count);
        var scratch = ArrayPool<float>.Shared.Rent(count);
        try
        {
            values.AsSpan(0, count).Clear();
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    values[(y + padding) * outputWidth + x + padding] = rgba[(y * width + x) * 4 + 3];
            for (var pass = 0; pass < passes; pass++)
            {
                var radius = pass < lowerPasses ? lowerRadius : lowerRadius + 1;
                if (radius == 0)
                    continue;
                Blur(values, scratch, outputWidth, outputHeight, radius, vertical: false);
                Blur(scratch, values, outputWidth, outputHeight, radius, vertical: true);
            }
            for (var i = 0; i < count; i++)
            {
                var coverage = (byte)Math.Clamp((int)MathF.Round(values[i]), 0, 255);
                output.AsSpan(i * 4, 4).Fill(coverage);
            }
        }
        finally
        {
            ArrayPool<float>.Shared.Return(values);
            ArrayPool<float>.Shared.Return(scratch);
        }
        return (outputWidth, outputHeight, padding, output);
    }

    private static void Blur(float[] source, float[] result, int width, int height, int radius, bool vertical)
    {
        var length = vertical ? height : width;
        var lines = vertical ? width : height;
        var stride = vertical ? width : 1;
        var step = vertical ? 1 : width;
        var inverse = 1f / (radius * 2 + 1);
        for (var line = 0; line < lines; line++)
        {
            var start = line * step;
            var sum = 0f;
            for (var index = 0; index < Math.Min(radius, length); index++)
                sum += source[start + index * stride];
            for (var index = 0; index < length; index++)
            {
                var next = index + radius;
                if (next < length)
                    sum += source[start + next * stride];
                result[start + index * stride] = sum * inverse;
                var previous = index - radius;
                if (previous >= 0)
                    sum -= source[start + previous * stride];
            }
        }
    }
}
