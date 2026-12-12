using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Independently configures the active and track strokes of a wavy progress indicator.</summary>
[UiDslOptions]
public sealed record Material3ProgressStroke(float Thickness = 4, Material3ProgressStrokeCap Cap = Material3ProgressStrokeCap.Round);

/// <summary>Appearance, accessibility and timing of a wavy Material progress indicator.</summary>
[UiDslOptions]
public sealed record Material3WavyProgressOptions(UiColor? Color = null, UiColor? TrackColor = null,
    Material3ProgressStroke? Stroke = null, Material3ProgressStroke? TrackStroke = null, float GapSize = 4,
    float? Amplitude = null, float? Wavelength = null, float? WaveSpeed = null, bool ReducedMotion = false)
{
    [UiDslOptions] public string? AccessibleLabel { get; init; }
    [UiDslOptions] public bool AnimateChanges { get; init; }
    [UiDslOptions] public float StopSize { get; init; } = 4;
    [UiDslOptions] public UiColor? StopColor { get; init; }

    /// <summary>Chooses the amplitude fraction for each determinate value. The result is clamped to zero through one.</summary>
    public Func<float, float>? AmplitudeSelector { get; init; }
}

public static partial class Material
{
    private static readonly Material3ProgressStroke DefaultWaveStroke = new();
    private static readonly UiCubicBezier WaveAmplitudeDecrease = new(.3, 0, .8, .15);

    public static UiWidget LinearWavyProgressIndicator(Func<float> progress, bool reducedMotion = false)
        => LinearWavyProgressIndicator(progress, new Material3WavyProgressOptions(ReducedMotion: reducedMotion));

    public static UiWidget LinearWavyProgressIndicator(bool reducedMotion = false)
        => LinearWavyProgressIndicator(new Material3WavyProgressOptions(ReducedMotion: reducedMotion));

    public static UiWidget LinearWavyProgressIndicator(Func<float> progress, Material3WavyProgressOptions options)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return CreateWavyProgress(progress, options, linear: true);
    }

    public static UiWidget LinearWavyProgressIndicator(Material3WavyProgressOptions options)
        => CreateWavyProgress(null, options, linear: true);

    public static UiWidget CircularWavyProgressIndicator(Func<float> progress, bool reducedMotion = false)
        => CircularWavyProgressIndicator(progress, new Material3WavyProgressOptions(ReducedMotion: reducedMotion));

    public static UiWidget CircularWavyProgressIndicator(bool reducedMotion = false)
        => CircularWavyProgressIndicator(new Material3WavyProgressOptions(ReducedMotion: reducedMotion));

    public static UiWidget CircularWavyProgressIndicator(Func<float> progress, Material3WavyProgressOptions options)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return CreateWavyProgress(progress, options, linear: false);
    }

    public static UiWidget CircularWavyProgressIndicator(Material3WavyProgressOptions options)
        => CreateWavyProgress(null, options, linear: false);

    private static UiWidget CreateWavyProgress(Func<float>? progress, Material3WavyProgressOptions options, bool linear)
    {
        ArgumentNullException.ThrowIfNull(options);
        var stroke = options.Stroke ?? DefaultWaveStroke;
        var track = options.TrackStroke ?? DefaultWaveStroke;
        var wavelength = options.Wavelength ?? (linear ? progress is null ? 20 : 40 : 15);
        var speed = options.WaveSpeed ?? wavelength;
        if (!Valid(stroke) || !Valid(track) || !ValidSurfaceDimension(options.GapSize) ||
            !ValidSurfaceDimension(options.StopSize) || !float.IsFinite(wavelength) || wavelength <= 0 ||
            !ValidSurfaceDimension(speed) || options.Amplitude is { } amplitude && !float.IsFinite(amplitude))
            throw new ArgumentOutOfRangeException(nameof(options), "Wavy progress requires finite dimensions and positive stroke thickness and wavelength.");
        return new WavyProgress(progress, options, new(stroke, track, linear ? MathF.Max(1, wavelength) : wavelength, speed), linear);

        static bool Valid(Material3ProgressStroke stroke)
            => ValidSurfaceDimension(stroke.Thickness) && stroke.Thickness > 0 && Enum.IsDefined(stroke.Cap);
    }

    private static (UiColor Active, UiColor Track) ProgressColors(UiControlContext context)
    {
        var theme = context.Theme;
        var palette = Material3Theme.Colors(theme);
        return (theme.ForcedColors?.Highlight ?? palette.Primary,
            theme.ForcedColors?.CanvasText ?? palette.SecondaryContainer ?? palette.SurfaceContainer);
    }

    private readonly record struct WavyStrokes(Material3ProgressStroke Active, Material3ProgressStroke Track,
        float Wavelength, float Speed);

    private sealed class WavyProgress : UiControlWidget
    {
        private Func<float>? _progress;
        private readonly Material3WavyProgressOptions _options;
        private readonly WavyStrokes _strokes;
        private readonly bool _linear;
        private readonly UiVector2 _size;
        private readonly Action<UiControlContext, UiProgressValue, UiRect> _paint;
        private LinearWavyGeometry? _line;
        private CircularWavyGeometry? _circle;
        private UiFloatTransition _progressMotion;
        private UiFloatTransition _amplitudeMotion;
        private float? _lastAmplitude;
        private UiCubicBezier _amplitudeCurve = CircularProgressEasing;
        private double? _visibleSince;
        private double? _lastMotionTime;
        private double _wavePeriods;

        internal WavyProgress(Func<float>? progress, Material3WavyProgressOptions options, WavyStrokes strokes, bool linear)
        {
            _progress = progress;
            _options = options;
            _strokes = strokes;
            _linear = linear;
            _size = linear ? new(240, 10) : new(48, 48);
            _paint = Paint;
            AccessibleName = options.AccessibleLabel ?? (progress is null ? "Loading" : "Progress");
        }

        protected override bool CanRetainMeasurement => true;
        protected override UiVector2 MeasureContent(UiControlContext context)
            // Both supplied dimensions are explicit. This presentation is only used for layout.
            => context.MeasureProgress<LinearProgress>(_size);

        protected override void RenderControl(UiImmediateContext ui)
        {
            var reduced = _options.ReducedMotion || ui.HostPrefersReducedMotion;
            var now = ui.GetTime();
            float? fraction = _progress is { } read ? NormalizeProgress(read()) : null;
            var value = new UiProgressValue(fraction, ReducedMotion: reduced);
            var visual = value;
            var animating = false;
            if (_options.AnimateChanges && fraction is { } target)
            {
                var frame = _progressMotion.Update(target, now, new(.5, UiAnimationEasing.Linear, reduced));
                visual = value with { Value = frame.Value };
                animating = frame.Running;
            }

            ui.RenderProgress<LinearProgress>(visual, _size, animating, constrainLayout: true,
                accessibilityId: PrimaryControlId, semanticValue: value, paint: _paint,
                accessibilityVerticalPadding: _linear ? 10 : 0);
        }

        private void Paint(UiControlContext context, UiProgressValue value, UiRect bounds)
        {
            if (!context.IsPresentationPass)
                return;

            var time = context.TimeSeconds;
            _visibleSince ??= time;
            var target = _options.Amplitude ?? (value.Fraction is { } fraction
                ? _options.AmplitudeSelector?.Invoke(fraction) ?? (fraction is <= .10f or >= .95f ? 0 : 1)
                : 1);
            target = NormalizeProgress(target);
            if (_lastAmplitude != target)
            {
                _amplitudeCurve = _lastAmplitude > target ? WaveAmplitudeDecrease : CircularProgressEasing;
                _lastAmplitude = target;
            }
            var amplitude = _amplitudeMotion.Update(target, time, new(.5, ReducedMotion: value.ReducedMotion)
            {
                Curve = _amplitudeCurve
            });
            var moving = amplitude.Value > 0 && _strokes.Speed > 0;
            if (moving && !value.ReducedMotion && _lastMotionTime is { } previous)
                _wavePeriods += (time - previous) * _strokes.Speed / _strokes.Wavelength;
            _lastMotionTime = moving && !value.ReducedMotion ? time : null;

            if (!value.ReducedMotion && (moving || amplitude.Running || value.Fraction is null))
                context.RequestAnimation(bounds);

            var defaults = ProgressColors(context);
            var force = context.Theme.ForcedColors.HasValue;
            var active = force ? defaults.Active : _options.Color ?? defaults.Active;
            var track = force ? defaults.Track : _options.TrackColor ?? defaults.Track;
            var stop = force ? active : _options.StopColor ?? active;
            var elapsed = value.ReducedMotion ? 0 : time - _visibleSince.Value;
            var phase = value.ReducedMotion ? 0 : _wavePeriods;
            if (_linear)
                (_line ??= new()).Paint(context, bounds, value, _options, _strokes, active, track, stop,
                    amplitude.Value, elapsed, phase);
            else
                (_circle ??= new()).Paint(context, bounds, value, _options, _strokes, active, track,
                    amplitude.Value, elapsed, phase);
        }

        protected override void OnDispose()
        {
            _progress = null;
            _line = null;
            _circle = null;
            base.OnDispose();
        }
    }

    private static void PaintWavyStroke(UiControlContext context, ReadOnlySpan<UiVector2> points, UiColor color,
        float stroke, Material3ProgressStrokeCap cap, bool closed = false)
    {
        if (points.Length < 2 || color.Rgba >> 24 == 0)
            return;
        context.Polyline(points, color, stroke, closed);
        if (closed || cap == Material3ProgressStrokeCap.Butt)
            return;
        PaintStrokeEnd(points[0], points[1]);
        PaintStrokeEnd(points[^1], points[^2]);

        void PaintStrokeEnd(UiVector2 end, UiVector2 adjacent)
        {
            var dx = end.X - adjacent.X;
            var dy = end.Y - adjacent.Y;
            var length = MathF.Sqrt(dx * dx + dy * dy);
            if (length > 0)
                PaintProgressCap(context, end, new(dx / length, dy / length), stroke, color, cap);
        }
    }
}
