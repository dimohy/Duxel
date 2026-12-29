namespace Duxel.Core;

public readonly partial struct UiControlContext
{
    internal float ControlTextY(string text, float centerY) => _ui.ControlTextY(text, centerY);

    internal float IndicatorLabelY(string text, float centerY, UiColor color) => _ui.IndicatorLabelY(text, centerY, color);

    internal void TypographyIndicatorText(string text, UiRect bounds, UiVector2 textSize, UiColor color) =>
        _ui.PaintTypographyIndicatorText(text, bounds, textSize, color);

    internal float IndicatorBlockY(in UiControlTextBlock block, float indicatorCenter, float naturalY, UiColor? snapInk = null) =>
        _ui.AlignIndicatorBlockY(block, indicatorCenter, naturalY, snapInk);
}

public sealed partial class UiImmediateContext
{
    // Indicator labels align visible glyph ink; line metrics still determine measurement and flow.
    internal void PaintTypographyIndicatorText(string text, UiRect bounds, UiVector2 textSize, UiColor color)
    {
        if (!IsPresentationPass || text.Length == 0)
            return;
        if (_controlTypographyHeight <= 0)
            throw new InvalidOperationException("Indicator text requires its typography scope.");
        var clip = ResolveItemClipRect();
        if (clip.Width <= 0 || clip.Height <= 0)
            return;
        var ink = IndicatorTextInk(text);
        var position = new UiVector2(bounds.X + (bounds.Width - textSize.X) / 2,
            ink.CenteredOrigin(bounds.Y + bounds.Height / 2));
        if (!TryRenderDirectText(_builder, text, position, color, clip, _textSettings, out _))
            throw new InvalidOperationException("Indicator text rendering failed.");
    }

    internal float AlignIndicatorBlockY(in UiControlTextBlock block, float centerY, float naturalY, UiColor? snapInk)
    {
        if (!IsPresentationPass || block.LineCount == 0 || block.GetLine(0).Text.Length == 0)
            return naturalY;
        var text = block.GetLine(0).Text;
        var leading = (_controlTypographyHeight - (_controlTypographyMetrics.Ascent + _controlTypographyMetrics.Descent) / _contentScale) / 2;
        if (snapInk is { } color && _textSettings.PixelSnap && !IsVectorTextLayer())
        {
            var plain = _controlTextShadow is null && _controlTextBrush is null && _controlTextDrawStyle is null;
            return SnappedIndicatorY(text, centerY, _pushedFontSize, color, plain, _controlTypographyMetrics.Ascent) - leading;
        }
        var ink = IndicatorTextInk(text);
        return ink.CenteredOrigin(centerY) - (_controlTypographyMetrics.Ascent - ink.BaselineOrigin) / _contentScale - leading;
    }

    // A switch label can use either a typography block or the normal text path.
    // Share the visible, snapped bounds without changing the line box or the hit target.
    internal float IndicatorLabelY(string text, float centerY, UiColor color)
    {
        if (!IsPresentationPass || text.Length == 0)
            return centerY;
        var settings = GetEffectiveTextSettings(_textSettings, _lineHeight);
        if (settings.PixelSnap && !IsVectorTextLayer() && ShouldUseDirectTextForText(text, settings))
            return SnappedIndicatorY(text, centerY, ResolveDirectTextFontSize(settings), color, plain: true);
        return ControlTextY(text, centerY);
    }

    private float SnappedIndicatorY(string text, float centerY, float fontSize, UiColor color, bool plain, float? ascent = null)
    {
        var key = DirectTextPaintKey(text, fontSize, color, plain);
        if (!TryGetOrCreateDirectText(key, out var entry))
            throw new InvalidOperationException("Indicator glyph metrics are unavailable.");
        entry = EnsureDirectTextPixels(key, entry);
        var (top, bottom) = entry.InkTrim;
        int height = entry.Height - top - bottom;
        // Snap the center before subtracting whole pixels. For odd-height
        // ink, pick the closer of the two half-pixel centers instead.
        float center = centerY * _contentScale;
        float ideal = center - height * .5f;
        float y = (height & 1) == 0 ? MathF.Round(center) - height / 2 : MathF.Round(ideal);
        // At exactly half a pixel either row centers the strong strokes. Choose
        // the one that leaves the fainter edge of the mask closer to the center.
        if (ascent is null && MathF.Abs(y - ideal) == .5f && top != bottom)
            y = top > bottom ? MathF.Ceiling(ideal) : MathF.Floor(ideal);
        return (y - top + entry.Baseline - (ascent ?? entry.FontAscent)) / _contentScale;
    }

    // Raster masks can include font padding and faint antialiasing fringes.
    // WebKit can leave a quarter-coverage fringe (alpha 64) on a single edge.
    // Ignore that fringe before rounding the visible center to device pixels.
    // Cache the two insets before the pooled bitmap goes to the GPU.
    private static (int Top, int Bottom) MeasureInkTrim(in PlatformTextRasterizeResult raster)
    {
        if (raster.Width == 0 || raster.Height == 0) return default;
        int stride = raster.Width * 4;
        var pixels = raster.RgbaPixels.Span;
        int top = 0, end = raster.Height;
        while (top < end && !HasInk(pixels.Slice(top * stride, stride))) top++;
        if (top == end) return default;
        while (end > top && !HasInk(pixels.Slice((end - 1) * stride, stride))) end--;
        return (top, raster.Height - end);

        static bool HasInk(ReadOnlySpan<byte> row)
        {
            for (int i = 3; i < row.Length; i += 4)
                if (row[i] > 64) return true;
            return false;
        }
    }

    // Advance and vertical ink bounds use logical units. Only the typography
    // block needs the native baseline origin, in the font's physical pixels.
    private readonly record struct TextInk(float Advance, float Top, float Height, float BaselineOrigin)
    {
        public float CenteredOrigin(float centerY) => centerY - Height * .5f - Top;
    }

    private TextInk IndicatorTextInk(string text) =>
        DirectTextInk(text, _pushedFontSize) ?? throw new InvalidOperationException("Indicator glyph metrics are unavailable.");

    // Single-line controls center the visible ink. The measured line box still
    // determines layout, hit testing and the caret, even for empty labels.
    internal float ControlTextY(string text, float centerY) =>
        IsPresentationPass && !string.IsNullOrEmpty(text) ? MeasureAlignedInk(text, measureAdvance: false).CenteredOrigin(centerY) : centerY;

    private TextInk MeasureAlignedInk(string text, bool measureAdvance = true)
    {
        var settings = GetEffectiveTextSettings(_textSettings, _lineHeight);
        // A vertical-only lookup is in addition to normal measurement and paint.
        // It must not report missing glyphs a second time.
        if (!measureAdvance)
            settings = settings with { MissingGlyphObserver = null };
        if (ShouldUseDirectTextForText(text, settings) && DirectTextInk(text, ResolveDirectTextFontSize(settings)) is { } ink)
            return ink;

        // Mirror the atlas renderer's baseline, line spacing and pixel snapping.
        // Empty glyphs contribute to the advance but not to the vertical bounds.
        var size = measureAdvance ? MeasureAtlasText(text, settings, _lineHeight) : default;
        float Snap(float value) => settings.PixelSnap ? MathF.Round(value) : value;
        float baseline = settings.UseBaseline ? Snap(_fontAtlas.Ascent * settings.Scale) : 0;
        float line = Snap(_lineHeight * settings.LineHeightScale * settings.Scale);
        float top = float.PositiveInfinity, bottom = float.NegativeInfinity;
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value == '\n')
            {
                baseline += line;
                continue;
            }
            if (!_fontAtlas.TryGetGlyph(rune.Value, out var glyph) || glyph.Width <= 0 || glyph.Height <= 0)
                continue;
            float y = baseline + Snap(glyph.OffsetY * settings.Scale);
            top = MathF.Min(top, y);
            bottom = MathF.Max(bottom, Snap(y + glyph.Height * settings.Scale));
        }
        return float.IsFinite(top) ? new(size.X, top, bottom - top, 0) : new(size.X, 0, measureAdvance ? size.Y : line, 0);
    }

    private TextInk? DirectTextInk(string text, float fontSize)
    {
        if (IsVectorTextLayer())
        {
            var ink = GetVectorTextInk(text, fontSize);
            return new(ink.Advance / _contentScale, ink.Top / _contentScale, ink.Height / _contentScale, ink.Baseline);
        }
        if (!TryGetOrCreateDirectText(text, fontSize, out var entry))
            return null;
        return new(entry.Advance / _contentScale, (entry.FontAscent - entry.Baseline) / _contentScale,
            entry.Height / _contentScale, entry.FontAscent);
    }
}
