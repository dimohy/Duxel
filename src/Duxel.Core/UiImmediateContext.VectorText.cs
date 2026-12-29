namespace Duxel.Core;

internal sealed record UiProjectedGlyphDraw(UiGpuVectorScene Scene, UiVector2 Origin, float Scale, UiColor Color);

public sealed partial class UiImmediateContext
{
    internal bool UseProjectedGlyphText { get; set; }
    private enum ProjectedTextDetail { Detailed, Medium, Coarse }
    private readonly record struct VectorTextCacheKey(DirectTextCacheKey Text, float Tolerance, float IconAscent, bool OutlineOnly, bool UseProjectedLineMetrics);
    private readonly record struct VectorTextCacheEntry(PlatformTextMeshResult Mesh, (float Top, float Height)? Ink = null,
        UiVectorGlyphSource? Icon = null, UiVectorGlyphSource? Outline = null)
    {
        internal float Baseline => Mesh.Baseline;
    }
    private readonly Dictionary<VectorTextCacheKey, VectorTextCacheEntry> _vectorTextMeshes = [];
    private readonly Queue<VectorTextCacheKey> _vectorTextMeshOrder = [];
    private bool _fontIconVectorPaint;
    private IDisposable? _vectorTextParagraphBatch;
    private bool _textParagraphBatchScope;
    private UiRasterTextureCache<UiGpuVectorScene, UiVectorSceneTextureProvider>? _fontIconTextureCache;
    internal UiRasterTextureStatistics FontIconTextureStatistics => _fontIconTextureCache?.Statistics ?? default;
    private VectorTextCacheKey CreateVectorTextCacheKey(string text, float fontSize, ProjectedTextDetail detail = default, bool outlineOnly = false)
        => new(CreateDirectTextCacheKey(text, fontSize), _fontIconVectorPaint || outlineOnly ? .001f : ProjectedTextTolerance(detail) / WidgetRasterScale,
            _fontIconVectorPaint ? _controlTypographyMetrics.Ascent : 0, outlineOnly,
            !_fontIconVectorPaint && HasLayerCameraAboveScreenPortal());

    private static float ProjectedTextTolerance(ProjectedTextDetail detail) => detail switch
    {
        ProjectedTextDetail.Coarse => .25f,
        ProjectedTextDetail.Medium => .0625f,
        _ => .001f
    };

    private bool UsesProjectedGlyphScope(in UiLayerOptions options)
        => UseProjectedGlyphText && options.Opacity >= 1f
            && options.Scene3D is { WriteDepth: true, IsScreenSpacePresentation: false, WidgetTransform: null };

    private bool CanUseProjectedGlyphs(UiDrawListBuilder draw)
        => !_fontIconVectorPaint && _widgetTransformDepth == 0 && _capturingPaintGroup is null
            && _layerFrames.Count == 1 && ReferenceEquals(draw, _builder) && draw.CanAddProjectedGlyphs
            && _layerFrames.TryPeek(out var frame) && frame.Entry.ProjectedGlyphScope;

    private bool TryRenderProjectedGlyphs(UiDrawListBuilder draw, string text, int sizeQuarter, float fontSize,
        UiVector2 position, UiColor color, UiRect clip, UiTextSettings settings, out UiVector2 size)
    {
        size = default;
        if (color.Rgba >> 24 != 255 || !CanUseProjectedGlyphs(draw))
            return false;
        var entry = GetVectorTextMesh(text, sizeQuarter, fontSize, outlineOnly: true);
        size = MeasureVectorText(entry, settings);
        if (entry.Outline is not { Scene: { } scene } outline)
            return true;
        var scale = 1f / _contentScale;
        var bounds = outline.Bounds;
        var origin = new UiVector2(position.X + bounds.X * scale, position.Y + bounds.Y * scale);
        draw.AddProjectedGlyphs(new(scene, origin, scale, color),
            new(origin.X, origin.Y, bounds.Width * scale, bounds.Height * scale), clip);
        return true;
    }

    private ProjectedTextDetail SelectProjectedTextDetail(in UiLayerOptions options, ProjectedTextDetail previous)
    {
        if (_layerFrames.Count != 0 || _widgetTransformDepth != 0 || _capturingPaintGroup is not null
            || options.Scene3D is not { IsScreenSpacePresentation: false, WidgetTransform: null } scene)
            return ProjectedTextDetail.Detailed;

        var transform = scene.Transform;
        if (transform.M12 != 0f || transform.M21 != 0f || transform.M13 != 0f || transform.M23 != 0f
            || transform.M14 != 0f || transform.M24 != 0f || transform.M44 != 1f)
            return ProjectedTextDetail.Detailed;

        // Each reduced detail stays within a 1/16-pixel projection of its curve tolerance.
        // Separate narrowing and widening limits avoid rebuilding on a small zoom reversal.
        var scale = MathF.Max(MathF.Abs(transform.M11) * _displayFramebufferScale.X,
            MathF.Abs(transform.M22) * _displayFramebufferScale.Y) / _contentScale;
        if (scale > 0f && scale <= (previous == ProjectedTextDetail.Coarse ? .25f : .20f))
            return ProjectedTextDetail.Coarse;
        if (scale > 0f && scale <= (previous == ProjectedTextDetail.Detailed ? .80f : 1f))
            return ProjectedTextDetail.Medium;
        return ProjectedTextDetail.Detailed;
    }

    private ProjectedTextDetail TrackProjectedText(UiDrawListBuilder draw)
    {
        if (_fontIconVectorPaint || _widgetTransformDepth != 0 || _capturingPaintGroup is not null
            || _layerFrames.Count != 1 || !ReferenceEquals(draw, _builder)
            || !_layerFrames.TryPeek(out var frame) || frame.Options.Scene3D is null)
            return ProjectedTextDetail.Detailed;

        frame.Entry.UsesProjectedText = true;
        return frame.Entry.ProjectedTextDetail;
    }
    private UiVectorGlyphSource PrepareIconCoverage(in PlatformTextMeshResult mesh)
        => UiVectorGlyphSource.Create(mesh, 1, new(0, _controlTypographyMetrics.Ascent - mesh.Baseline));

    private bool IsVectorTextLayer(UiTextMotion? motion = null)
    {
        // A sliding surface moves the already painted pixels as a unit. Keep the
        // same text metrics and atlas entries during the slide and at rest.
        if (_fontIconVectorPaint || _widgetVectorMeasurementDepth > 0
            || _widgetTransformDepth > _widgetScreenTransformDepth
                && _widgetToScreen is not { M11: 1, M12: 0, M21: 0, M22: 1 })
            return true;
        return ResolveTextMotion(motion) is UiTextMotion.Animated
            || HasLayerCameraAboveScreenPortal();
    }

    private UiTextMotion? ResolveTextMotion(UiTextMotion? motion = null)
        => _paragraphTextMotion ?? motion ?? _controlTextMotion ?? TextDefaults.TextMotion ?? _theme.DefaultTextMotion;

    internal bool UsesHintedParagraphAdvances => _platformTextBackend is IPlatformTextParagraphBackend
        && ResolveTextMotion() is UiTextMotion.Static && !IsVectorTextLayer();

    private bool HasLayerCameraAboveScreenPortal() => _cameraLayerDepth > _screenPortalLayerDepth;

    private VectorTextCacheEntry GetVectorTextMesh(string text, int sizeQuarter, float fontSize, ProjectedTextDetail detail = default,
        bool outlineOnly = false, bool compileOutlineCoverage = true)
    {
        var key = CreateVectorTextCacheKey(text, fontSize, detail, outlineOnly);
        var tolerance = key.Tolerance;
        if (_vectorTextMeshes.TryGetValue(key, out var cached))
        {
            if (_fontIconVectorPaint && cached.Icon is null)
                _vectorTextMeshes[key] = cached = cached with
                {
                    Icon = PrepareIconCoverage(cached.Mesh)
                };
            if (outlineOnly && compileOutlineCoverage && cached.Outline is null)
                _vectorTextMeshes[key] = cached = cached with { Outline = UiVectorGlyphSource.Create(cached.Mesh, 1) };
            return cached;
        }
        if (_platformTextBackend is not IPlatformVectorTextBackend backend)
            throw new NotSupportedException("The selected text backend does not provide vector glyphs required by this drawing scope.");
        // Start only on a cache miss. Retained scenes can render without a font batch.
        ShareParagraphFonts();
        var mesh = backend.CreateTextMesh(new(_directTextPrimaryFontPath!, _directTextSecondaryFontPath, text, fontSize, tolerance)
        {
            OutlineOnly = outlineOnly,
            UseProjectedLineMetrics = key.UseProjectedLineMetrics,
            IsFontIcon = _fontIconVectorPaint,
            RightToLeft = key.Text.RightToLeft,
            LetterSpacing = key.Text.LetterSpacing,
        });
        if (mesh.TriangleVertices.Length % 3 != 0 || (!mesh.Glyphs.IsEmpty && !mesh.TriangleVertices.IsEmpty))
            throw new InvalidOperationException("Vector text must contain complete triangles.");
        if (_vectorTextMeshes.Count == DirectTextCacheMaxEntries)
            _vectorTextMeshes.Remove(_vectorTextMeshOrder.Dequeue());
        var entry = new VectorTextCacheEntry(mesh,
            Icon: _fontIconVectorPaint ? PrepareIconCoverage(mesh) : null,
            Outline: outlineOnly && compileOutlineCoverage ? UiVectorGlyphSource.Create(mesh, 1) : null);
        _vectorTextMeshes.Add(key, entry);
        _vectorTextMeshOrder.Enqueue(key);
        return entry;
    }

    // Only composition has a matching end on the same thread. Text measured outside
    // a frame keeps the per-paragraph font lifetime.
    internal void BeginTextParagraphBatchScope() => _textParagraphBatchScope = true;

    private void ShareParagraphFonts()
    {
        if (_textParagraphBatchScope)
            _vectorTextParagraphBatch ??= (_platformTextBackend as IPlatformTextParagraphBatchBackend)?.BeginParagraphBatch();
    }

    internal void EndVectorTextParagraphBatch()
    {
        _textParagraphBatchScope = false;
        var batch = _vectorTextParagraphBatch;
        _vectorTextParagraphBatch = null;
        batch?.Dispose();
    }

    private (float Top, float Height, float Baseline, float Advance) GetVectorTextInk(string text, float fontSize)
    {
        var entry = GetVectorTextMesh(text, (int)MathF.Round(fontSize * 4), fontSize);
        if (entry.Ink is not { } ink)
        {
            ink = MeasureVectorTextInk(entry.Mesh);
            _vectorTextMeshes[CreateVectorTextCacheKey(text, fontSize)] = entry with { Ink = ink };
        }
        return (ink.Top, ink.Height, entry.Mesh.Baseline, entry.Mesh.Width);
    }

    private static (float Top, float Height) MeasureVectorTextInk(in PlatformTextMeshResult mesh)
    {
        var top = float.PositiveInfinity;
        var bottom = float.NegativeInfinity;
        foreach (var point in mesh.TriangleVertices.Span)
        {
            top = MathF.Min(top, point.Y);
            bottom = MathF.Max(bottom, point.Y);
        }
        foreach (var glyph in mesh.Glyphs.Span)
            foreach (var point in glyph.Vertices.Span)
            {
                top = MathF.Min(top, point.Y + glyph.Offset.Y);
                bottom = MathF.Max(bottom, point.Y + glyph.Offset.Y);
            }
        return float.IsFinite(top) ? (top, bottom - top) : (0, 0);
    }

    private UiVector2 MeasureVectorText(in VectorTextCacheEntry entry, UiTextSettings settings)
        => new(entry.Mesh.Width / _contentScale, MathF.Max(entry.Mesh.Height / _contentScale, _lineHeight * settings.LineHeightScale));

    private void RenderVectorText(UiDrawListBuilder draw, in VectorTextCacheEntry entry,
        UiVector2 position, UiColor color, UiRect clip, UiTextGeometricTransform? geometry = null,
        bool transformPositions = false)
    {
        var mesh = entry.Mesh;
        if (_fontIconVectorPaint)
        {
            if (!IsPresentationPass)
                return;
            var icon = entry.Icon ?? throw new InvalidOperationException("Font icon paint requires prepared vector coverage.");
            PaintVectorGlyphCoverage(draw, icon, position, color, clip, _contentScale * WidgetRasterScale);
            return;
        }
        var scale = 1f / _contentScale;
        var baseline = entry.Baseline;
        UiVector2 TransformPosition(UiVector2 native)
        {
            if (!transformPositions || geometry is null)
                return native;
            var offset = geometry.Apply(new(native.X, native.Y - baseline));
            return offset with { Y = native.Y };
        }
        UiVector2 Place(UiVector2 native)
        {
            var point = TransformPosition(native);
            return new(position.X + point.X * scale, position.Y + point.Y * scale);
        }

        if (!mesh.Glyphs.IsEmpty)
        {
            foreach (var glyph in mesh.Glyphs.Span)
                draw.AppendVectorGlyph(glyph.Vertices.Span, glyph.Indices.Span,
                    TransformPosition(glyph.Offset), position, scale, color, _whiteTexture, clip, geometry);
            return;
        }
        var points = mesh.TriangleVertices.Span;
        for (var i = 0; i < points.Length; i += 3)
        {
            var a = Place(points[i]);
            var b = Place(points[i + 1]);
            var c = Place(points[i + 2]);
            draw.AddTriangleFilled(a, b, c, color, _whiteTexture, clip);
        }
    }
    private void RenderVectorText(UiDrawListBuilder draw, in PlatformTextMeshResult mesh,
        UiVector2 position, UiColor color, UiRect clip, UiTextGeometricTransform? geometry = null)
        => RenderVectorText(draw, new VectorTextCacheEntry(mesh), position, color, clip, geometry);

    private void PaintVectorGlyphCoverage(UiDrawListBuilder draw, UiVectorGlyphSource source,
        UiVector2 position, UiColor color, UiRect clip, float resolution, UiTextBrushPaint? gradient = null)
    {
        if (source.Scene is not { } scene)
            return;
        var bounds = source.Bounds;
        var start = new UiVector2(position.X + bounds.X / _contentScale, position.Y + bounds.Y / _contentScale);
        var target = new UiRect(start.X, start.Y, bounds.Width / _contentScale, bounds.Height / _contentScale);
        var visible = IntersectRect(target, clip);
        if (visible.Width <= 0 || visible.Height <= 0)
            return;
        var viewport = UiRasterTextureViewport.Create(target, visible, resolution);
        var cache = _fontIconTextureCache ??= new(this, DirectTextCacheMaxEntries);
        var texture = cache.Use(scene, viewport.Width, viewport.Height, viewport.Camera);
        draw.AddTextImage(texture, start, new(start.X + target.Width, start.Y + target.Height),
            viewport.UvMinimum, viewport.UvMaximum, color, clip, gradient);
    }
}
