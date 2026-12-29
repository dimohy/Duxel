namespace Duxel.Core;

/// <summary>A value-type font scope selected by a compiled control presentation.</summary>
public readonly struct UiControlTypographyScope : IDisposable
{
    private readonly UiImmediateContext? _ui;
    private readonly UiControlFontEnvironment _font;
    private readonly float _size, _height, _letterSpacing;
    private readonly PlatformFontMetrics _metrics;
    private readonly UiTextMotion? _motion;
    private readonly UiTextShadow? _shadow;
    private readonly UiTextDrawStyle? _drawStyle;
    private readonly UiTextBrush? _brush;
    public float LineHeight
    {
        get;
    }
    internal UiControlTypographyScope(float height)
    {
        LineHeight = height;
    }
    internal UiControlTypographyScope(UiImmediateContext ui, UiControlFontEnvironment font, float size, float height,
        float letterSpacing, PlatformFontMetrics metrics, float lineHeight, UiTextMotion? motion, UiTextShadow? shadow,
        UiTextDrawStyle? drawStyle, UiTextBrush? brush)
    {
        _ui = ui;
        _font = font;
        _size = size;
        _height = height;
        _letterSpacing = letterSpacing;
        _metrics = metrics;
        _motion = motion;
        _shadow = shadow;
        _drawStyle = drawStyle;
        _brush = brush;
        LineHeight = lineHeight;
    }
    public void Dispose() => _ui?.RestoreControlTypography(_font, _size, _height, _letterSpacing, _metrics, _motion, _shadow, _drawStyle, _brush);
}

public sealed partial class UiImmediateContext
{
    private float _controlTypographyHeight;
    private float _controlLetterSpacing;
    private PlatformFontMetrics _controlTypographyMetrics;
    private UiTextMotion? _controlTextMotion;
    private UiTextShadow? _controlTextShadow;
    private UiTextDrawStyle? _controlTextDrawStyle;
    private UiTextBrush? _controlTextBrush;
    private UiTextMotion? _paragraphTextMotion;

    internal ParagraphTextMotionScope BeginParagraphTextMotion(UiTextMotion? motion)
    {
        if (!motion.HasValue)
            return default;
        var scope = new ParagraphTextMotionScope(this, _paragraphTextMotion);
        _paragraphTextMotion = motion;
        return scope;
    }

    internal readonly struct ParagraphTextMotionScope(UiImmediateContext? owner, UiTextMotion? previous) : IDisposable
    {
        public void Dispose()
        {
            if (owner is not null)
                owner._paragraphTextMotion = previous;
        }
    }
    private struct ControlMetricEntry
    {
        internal string? Font; internal float Size; internal long Generation; internal PlatformFontMetrics Metrics;
    }
    [System.Runtime.CompilerServices.InlineArray(4)]
    private struct ControlMetricSlots
    {
        private ControlMetricEntry _element0;
    }
    private ControlMetricSlots _controlMetricSlots;
    private int _controlMetricLast, _controlMetricNext;
    internal int ControlTypographyRetainedCharacters
    {
        get
        {
            var count = 0;
            for (var i = 0; i < 4; i++)
                count += _controlMetricSlots[i].Font?.Length ?? 0;
            return count;
        }
    }
    internal void ReleaseControlTypographyResources()
    {
        _controlMetricSlots = default;
        _controlMetricLast = _controlMetricNext = 0;
        _controlTypographyHeight = 0;
        _controlLetterSpacing = 0;
        _controlTypographyMetrics = default;
        _controlTextMotion = null;
        _controlTextShadow = null;
        _controlTextDrawStyle = null;
        _controlTextBrush = null;
        _directTextStrokes = null;
        _paragraphTextStrokes = null;
    }
    private bool TryGetControlFontMetrics(string font, float size, out PlatformFontMetrics metrics)
    {
        ref var last = ref _controlMetricSlots[_controlMetricLast];
        if (last.Generation == _directTextBackendGeneration && last.Size == size && string.Equals(last.Font, font, StringComparison.Ordinal))
        {
            metrics = last.Metrics;
            return true;
        }
        for (var i = 0; i < 4; i++)
        {
            ref var entry = ref _controlMetricSlots[i];
            if (entry.Generation == _directTextBackendGeneration && entry.Size == size && string.Equals(entry.Font, font, StringComparison.Ordinal))
            {
                _controlMetricLast = i;
                metrics = entry.Metrics;
                return true;
            }
        }
        metrics = default;
        return false;
    }

    internal UiControlTypographyScope BeginControlTypography<TTypeface, TMetrics>(bool hasText, float scale = 1)
        where TTypeface : IUiTypographyTypeface where TMetrics : IUiTypographyMetrics
    {
        // An absent override and an empty style both inherit every setting.
        // Only synthesize a new style when the requested face lacks a weight.
        var overrides = TMetrics.ThemeOverride(_theme);
        if (overrides is { HasFontFaceOptions: true, Weight: null } requested)
            overrides = requested with { Weight = TTypeface.Weight };
        ref readonly var style = ref Nullable.GetValueRefOrDefaultRef(in overrides);
        return BeginControlTypographyCore(style.FontSize ?? TMetrics.FontSize, style.LineHeight ?? TMetrics.LineHeight,
            style.LetterSpacing ?? TMetrics.LetterSpacing, hasText, scale, SelectTypographyFace<TTypeface>(style.Weight), in style);
    }

    private static Func<UiTypographyFonts, UiTypographyFontPaths> SelectTypographyFace<TTypeface>(UiTextWeight? weight)
        where TTypeface : IUiTypographyTypeface
        => weight switch
        {
            UiTextWeight.Regular => UiRegularTypeface.Select,
            UiTextWeight.Semibold => UiSemiboldTypeface.Select,
            UiTextWeight.Bold => UiBoldTypeface.Select,
            UiTextWeight.Medium => UiMediumTypeface.Select,
            _ => TTypeface.Select
        };

    internal UiControlTypographyScope BeginControlTypography<TTypeface>(float size, float lineHeight, float letterSpacing)
        where TTypeface : IUiTypographyTypeface
        => BeginControlTypographyCore(size, lineHeight, letterSpacing, true, 1, TTypeface.Select);

    private UiControlTypographyScope BeginEditorSpanTypography(UiTextDefaults style)
    {
        var screenScale = _textSettings.Scale * _contentScale;
        var active = new UiTypographyFontPaths(_directTextPrimaryFontPath!, _directTextSecondaryFontPath);
        return BeginControlTypographyCore(style.FontSize ?? _pushedFontSize / screenScale,
            style.LineHeight ?? ControlTypographyLineHeight / _textSettings.Scale,
            style.LetterSpacing ?? _controlLetterSpacing / screenScale, true, 1,
            style.Weight switch
            {
                UiTextWeight.Regular => UiRegularTypeface.Select,
                UiTextWeight.Semibold => UiSemiboldTypeface.Select,
                UiTextWeight.Bold => UiBoldTypeface.Select,
                UiTextWeight.Medium => UiMediumTypeface.Select,
                _ => _ => active
            }, style with
            {
                Brush = style.ResolveBrush(_controlTextBrush) ?? UiTextBrush.None,
                Shadow = style.Shadow ?? _controlTextShadow,
                DrawStyle = style.DrawStyle ?? _controlTextDrawStyle,
            });
    }

    internal bool HasControlTypography => _directTextEnabled && _platformTextBackend is IPlatformFontMetricsBackend && _typographyFonts is not null;

    private UiControlTypographyScope BeginControlTypographyCore(float size, float lineHeight, float letterSpacing, bool hasText, float scale,
        Func<UiTypographyFonts, UiTypographyFontPaths> selectFace, in UiTextDefaults faceStyle = default)
    {
        var height = lineHeight * _textSettings.Scale * scale;
        var physicalSize = size * _textSettings.Scale * _contentScale * scale;
        var physicalSpacing = letterSpacing * _textSettings.Scale * _contentScale * scale;
        var motion = ResolveTextMotion(faceStyle.TextMotion);
        var vector = IsVectorTextLayer(motion);
        if (!float.IsFinite(height) || height <= 0 || !float.IsFinite(physicalSize) || physicalSize <= 0
            || !float.IsFinite(physicalSpacing) || !vector && physicalSize > 512)
            throw new NotSupportedException("Control typography size is unsupported.");
        if (!hasText)
            return new(height);
        if (!_directTextEnabled || _platformTextBackend is not IPlatformFontMetricsBackend backend)
            throw new NotSupportedException("Fluent control text requires DirectText and a font-metrics backend.");
        var fonts = faceStyle.FontFamily ?? _typographyFonts
            ?? throw new InvalidOperationException("Typography font faces have not been configured.");
        var paths = faceStyle.HasFontFaceOptions
            ? fonts.SelectFontFace(faceStyle, _platformTextBackend as IPlatformFontVariantBackend) : selectFace(fonts);
        var metricSize = vector ? physicalSize : MathF.Max(1, MathF.Round(physicalSize));
        PlatformFontMetrics metrics;
        if (TryGetControlFontMetrics(paths.Primary, metricSize, out var cached))
            metrics = cached;
        else
        {
            if (!backend.TryGetFontMetrics(paths.Primary, metricSize, out metrics))
                throw new InvalidOperationException("Control font metrics are unavailable.");
            if (paths.Primary.Length <= 1024)
            {
                _controlMetricSlots[_controlMetricNext] = new()
                {
                    Font = paths.Primary,
                    Size = metricSize,
                    Generation = _directTextBackendGeneration,
                    Metrics = metrics
                };
                _controlMetricLast = _controlMetricNext;
                _controlMetricNext = (_controlMetricNext + 1) & 3;
            }
        }
        // Resolve inherited paint before taking the snapshot. Keep the large value
        // scope out of each branch of the nullable style/forced-color selection.
        var shadow = faceStyle.Shadow ?? TextDefaults.Shadow;
        var drawStyle = faceStyle.DrawStyle ?? TextDefaults.DrawStyle;
        var brush = _theme.ForcedColors is not null ? null : faceStyle.ResolveBrush(TextDefaults.Brush);
        var scope = new UiControlTypographyScope(this, ControlFontEnvironment, _pushedFontSize,
            _controlTypographyHeight, _controlLetterSpacing, _controlTypographyMetrics, height, _controlTextMotion,
            _controlTextShadow, _controlTextDrawStyle, _controlTextBrush);
        RestoreControlFonts(new(fonts, paths.Primary, paths.Secondary));
        _pushedFontSize = physicalSize;
        _controlTypographyHeight = height;
        _controlLetterSpacing = physicalSpacing;
        _controlTypographyMetrics = metrics;
        _controlTextMotion = motion;
        _controlTextShadow = shadow;
        _controlTextDrawStyle = drawStyle;
        _controlTextBrush = brush;
        return scope;
    }
    internal void RestoreControlTypography(UiControlFontEnvironment font, float size, float height,
        float letterSpacing, PlatformFontMetrics metrics, UiTextMotion? motion, UiTextShadow? shadow, UiTextDrawStyle? drawStyle,
        UiTextBrush? brush)
    {
        RestoreControlFonts(font);
        _pushedFontSize = size;
        _controlTypographyHeight = height;
        _controlLetterSpacing = letterSpacing;
        _controlTypographyMetrics = metrics;
        _controlTextMotion = motion;
        _controlTextShadow = shadow;
        _controlTextDrawStyle = drawStyle;
        _controlTextBrush = brush;
    }

    internal void PaintTypographyButtonText(string text, UiRect bounds, UiVector2 textSize, UiColor color, float horizontalOffset = 0, float inkGain = 1)
    {
        if (text.Length == 0)
            return;
        if (_controlTypographyHeight <= 0)
            throw new InvalidOperationException("The compiled presentation must enter its typography scope before painting text.");
        var clip = IntersectRect(ResolveItemClipRect(), bounds);
        if (clip.Width <= 0 || clip.Height <= 0)
            return;
        var leading = (_controlTypographyHeight - (_controlTypographyMetrics.Ascent + _controlTypographyMetrics.Descent) / _contentScale) / 2;
        var position = new UiVector2(bounds.X + (bounds.Width - textSize.X) / 2 + horizontalOffset, bounds.Y + (bounds.Height - _controlTypographyHeight) / 2 + leading);
        PaintControlTypographyRun(text, position, color, clip, centered: true, inkGain: inkGain);
    }
    private void PaintControlTypographyRun(string text, UiVector2 position, UiColor color, UiRect clip,
        UiTextGeometricTransform? geometry = null, bool centered = false, float inkGain = 1)
    {
        if (!IsPresentationPass)
            return;
        if (IsVectorTextLayer())
        {
            var mesh = GetVectorTextMesh(text, (int)MathF.Round(_pushedFontSize * 4), _pushedFontSize);
            position = position with
            {
                Y = position.Y + (_controlTypographyMetrics.Ascent - mesh.Baseline) / _contentScale
            };
        }
        else
        {
            if (!TryGetOrCreateDirectText(text, _pushedFontSize, out var entry))
                throw new InvalidOperationException("Control glyph data is unavailable.");
            position = position with
            {
                Y = position.Y + (_controlTypographyMetrics.Ascent - entry.FontAscent) / _contentScale
            };
        }
        if (!TryRenderDirectText(_builder, text, position, color, clip, _textSettings, out _, geometry,
            _controlTextShadow, _controlTextDrawStyle, _controlTextBrush, centered, inkGain))
            throw new InvalidOperationException("Control text rendering failed.");
    }
}
