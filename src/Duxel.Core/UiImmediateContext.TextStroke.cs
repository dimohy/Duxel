using System.Runtime.CompilerServices;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private readonly record struct TextStrokeKey(UiTextDrawStyle Style, float Width, float EffectScale, UiTextGeometricTransform? Geometry);
    private readonly record struct ParagraphStroke(TextStrokeKey Key, UiTextStrokeGeometry Geometry);
    private readonly record struct DirectStrokeKey(VectorTextCacheKey Text, TextStrokeKey Stroke);
    private readonly record struct DirectStroke(UiTextStrokeGeometry Geometry, float Baseline);

    private ConditionalWeakTable<PlatformTextParagraphRun, StrongBox<ParagraphStroke>>? _paragraphTextStrokes;
    private Dictionary<DirectStrokeKey, DirectStroke>? _directTextStrokes;

    private TextStrokeKey CreateTextStrokeKey(UiTextDrawStyle style, UiTextGeometricTransform? geometry)
        => new(style, style.StrokeWidth == 0 ? 1 / WidgetRasterScale : style.StrokeWidth!.Value * _contentScale,
            _contentScale, geometry);

    private void PaintDirectTextStroke(UiDrawListBuilder draw, string text, float fontSize, int sizeQuarter, float baseline,
        UiVector2 position, UiColor color, UiRect clip, UiTextDrawStyle style, UiTextGeometricTransform? geometry,
        UiTextBrushPaint? gradient, UiTextShadow? shadow)
    {
        var key = new DirectStrokeKey(CreateVectorTextCacheKey(text, fontSize, outlineOnly: true), CreateTextStrokeKey(style, geometry));
        var cache = _directTextStrokes ??= [];
        if (!cache.TryGetValue(key, out var stroke))
        {
            var outline = GetVectorTextMesh(text, sizeQuarter, fontSize, outlineOnly: true, compileOutlineCoverage: false);
            stroke = new(UiTextStrokeGeometry.Create(outline.Mesh, style, key.Stroke.Width, key.Stroke.EffectScale,
                geometry, transformGlyphPositions: true), outline.Baseline);
            if (cache.Count == DirectTextCacheMaxEntries)
                cache.Remove(cache.Keys.First());
            cache.Add(key, stroke);
        }
        position = position with { Y = position.Y + (baseline - stroke.Baseline) / _contentScale };
        PaintStrokeCoverage(draw, stroke.Geometry, position, color, clip, gradient, shadow);
    }

    private void PaintParagraphTextStroke(PlatformTextParagraphRun run, UiVector2 position, UiColor color, UiRect clip,
        UiTextDrawStyle style, UiTextBrushPaint? gradient, UiTextShadow? shadow)
    {
        var key = CreateTextStrokeKey(style, run.GeometricTransform);
        var cache = _paragraphTextStrokes ??= new();
        var entry = cache.GetOrCreateValue(run);
        if (entry.Value.Key != key)
        {
            if (_platformTextBackend is not IPlatformTextParagraphOutlineBackend backend)
                throw new NotSupportedException("The selected paragraph backend does not provide glyph outlines.");
            var outline = backend.CreateParagraphRunOutline(run);
            entry.Value = new(key, UiTextStrokeGeometry.Create(outline, style, key.Width, key.EffectScale,
                key.Geometry, transformGlyphPositions: false));
        }
        PaintStrokeCoverage(_builder, entry.Value.Geometry, position, color, clip, gradient, shadow);
    }

    private void PaintStrokeCoverage(UiDrawListBuilder draw, UiTextStrokeGeometry stroke, UiVector2 position,
        UiColor color, UiRect clip, UiTextBrushPaint? gradient, UiTextShadow? shadow)
    {
        if (stroke.Coverage.Scene is null)
            return;
        if (shadow is { IsVisible: true } visible)
        {
            var sigma = visible.ScaledSigma(_contentScale);
            var mask = stroke.GetShadowCoverage(sigma);
            var offset = new UiVector2(position.X + visible.Offset.X, position.Y + visible.Offset.Y);
            PaintVectorGlyphCoverage(draw, mask, offset, visible.Color, clip, _contentScale * WidgetRasterScale);
        }
        PaintVectorGlyphCoverage(draw, stroke.Coverage, position, color, clip, _contentScale * WidgetRasterScale, gradient);
    }
}
