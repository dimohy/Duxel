using Duxel.Core;

namespace Duxel.Material3;

public enum Material3ProgressStrokeCap { Butt, Round, Square }

/// <summary>Appearance and motion options for a Material progress indicator.</summary>
[UiDslOptions]
public sealed record Material3ProgressOptions(UiColor? Color = null, UiColor? TrackColor = null, float GapSize = 4,
    Material3ProgressStrokeCap StrokeCap = Material3ProgressStrokeCap.Round, float Thickness = 4, bool ReducedMotion = false)
{
    [UiDslOptions] public string? AccessibleLabel { get; init; }
    [UiDslOptions] public bool AnimateChanges { get; init; }
    [UiDslOptions] public bool ShowStopIndicator { get; init; } = true;
    [UiDslOptions] public float StopSize { get; init; } = 4;
    [UiDslOptions] public UiColor? StopColor { get; init; }

    /// <summary>Replaces the determinate linear stop marker. Its rectangle follows the reading direction.</summary>
    public Action<UiControlContext, UiRect>? PaintStopIndicator { get; init; }
}

public static partial class Material
{
    private static readonly Material3ProgressOptions DefaultProgressOptions = new();

    public static UiWidget LinearProgressIndicator(Func<float> progress)
        => LinearProgressIndicator(progress, DefaultProgressOptions);

    public static UiWidget LinearProgressIndicator(bool reducedMotion = false)
        => LinearProgressIndicator(DefaultProgressOptions with { ReducedMotion = reducedMotion });

    public static UiWidget LinearProgressIndicator(Func<float> progress, Material3ProgressOptions options)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return new StandardProgress<LinearProgress>(progress, ValidateProgressOptions(options));
    }

    public static UiWidget LinearProgressIndicator(Material3ProgressOptions options)
        => new StandardProgress<LinearProgress>(null, ValidateProgressOptions(options));

    public static UiWidget CircularProgressIndicator(Func<float> progress)
        => CircularProgressIndicator(progress, DefaultProgressOptions);

    public static UiWidget CircularProgressIndicator(bool reducedMotion = false)
        => CircularProgressIndicator(DefaultProgressOptions with { ReducedMotion = reducedMotion });

    public static UiWidget CircularProgressIndicator(Func<float> progress, Material3ProgressOptions options)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return new StandardProgress<CircularProgress>(progress, ValidateProgressOptions(options));
    }

    public static UiWidget CircularProgressIndicator(Material3ProgressOptions options)
        => new StandardProgress<CircularProgress>(null, ValidateProgressOptions(options));

    private static Material3ProgressOptions ValidateProgressOptions(Material3ProgressOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!ValidSurfaceDimension(options.GapSize) || !ValidSurfaceDimension(options.StopSize) ||
            !ValidSurfaceDimension(options.Thickness) || options.Thickness == 0 || !Enum.IsDefined(options.StrokeCap))
            throw new ArgumentOutOfRangeException(nameof(options), "Progress stroke thickness must be positive and distances finite and nonnegative.");
        return options;
    }

    private static float NormalizeProgress(float value) => float.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);

    private interface IStandardProgressPresentation : IUiProgressPresentation
    {
        static abstract bool IsLinear { get; }
        static abstract void Paint(UiControlContext context, UiProgressValue value, UiRect bounds,
            Material3ProgressOptions options, double elapsed);
    }

    private sealed class StandardProgress<TPresentation> : UiControlWidget where TPresentation : IStandardProgressPresentation
    {
        private Func<float>? _progress;
        private readonly Material3ProgressOptions _options;
        private readonly UiVector2 _size;
        private readonly Action<UiControlContext, UiProgressValue, UiRect> _paint;
        private double? _visibleAt;
        private MaterialEffectsSpring _spring;

        internal StandardProgress(Func<float>? progress, Material3ProgressOptions options)
        {
            _progress = progress;
            _options = options;
            _size = TPresentation.IsLinear ? new(0, options.Thickness) : default;
            _paint = Paint;
            AccessibleName = options.AccessibleLabel ?? (progress is null ? "Loading" : "Progress");
        }

        protected override bool CanRetainMeasurement => true;
        protected override UiVector2 MeasureContent(UiControlContext context) => context.MeasureProgress<TPresentation>(_size);

        protected override void RenderControl(UiImmediateContext ui)
        {
            var reduced = _options.ReducedMotion || ui.HostPrefersReducedMotion;
            float? fraction = _progress is { } read ? NormalizeProgress(read()) : null;
            var value = new UiProgressValue(fraction, ReducedMotion: reduced);
            bool animating = false;
            var visual = value;
            if (_options.AnimateChanges && fraction is { } target)
            {
                var sample = _spring.Advance(ui.GetTime(), target, reduced, 1, 50, .001, .01);
                visual = value with { Value = Math.Clamp(sample, 0, 1) };
                animating = !_spring.Settled;
            }
            ui.RenderProgress<TPresentation>(visual, _size, animating, constrainLayout: true,
                accessibilityId: PrimaryControlId, semanticValue: value, paint: _paint,
                accessibilityVerticalPadding: TPresentation.IsLinear ? 10 : 0);
        }

        private void Paint(UiControlContext context, UiProgressValue value, UiRect bounds)
        {
            var now = context.TimeSeconds;
            if (_visibleAt is null || now < _visibleAt)
                _visibleAt = now;
            TPresentation.Paint(context, value, bounds, _options, now - _visibleAt.Value);
        }

        protected override void OnDispose()
        {
            _progress = null;
            base.OnDispose();
        }
    }

    private readonly struct LinearProgress : IStandardProgressPresentation
    {
        public static bool IsLinear => true;
        public static bool CanRetainMeasurement => true;
        public static UiVector2 Measure(UiControlContext context, UiVector2 size)
            => new(size.X > 0 ? size.X : 240, size.Y > 0 ? size.Y : 4);
        public static UiVector2 Measure(UiControlContext context, UiProgressValue value, UiVector2 size) => Measure(context, size);
        public static UiVector2 Arrange(UiControlContext context, UiVector2 naturalSize, UiVector2 allocatedSize) => allocatedSize;
        public static void Paint(UiControlContext context, UiProgressValue value, UiRect bounds)
            => Paint(context, value, bounds, DefaultProgressOptions, context.TimeSeconds);
        public static void Paint(UiControlContext context, UiProgressValue value, UiRect bounds,
            Material3ProgressOptions options, double elapsed)
            => PaintLinearProgress(context, value, bounds, options, elapsed);
    }

    private readonly struct CircularProgress : IStandardProgressPresentation
    {
        public static bool IsLinear => false;
        public static bool CanRetainMeasurement => true;
        public static UiVector2 Measure(UiControlContext context, UiVector2 size)
            => new(size.X > 0 ? size.X : 40, size.Y > 0 ? size.Y : 40);
        public static UiVector2 Measure(UiControlContext context, UiProgressValue value, UiVector2 size) => Measure(context, size);
        public static UiVector2 Arrange(UiControlContext context, UiVector2 naturalSize, UiVector2 allocatedSize) => allocatedSize;
        public static void Paint(UiControlContext context, UiProgressValue value, UiRect bounds)
            => Paint(context, value, bounds, DefaultProgressOptions, context.TimeSeconds);
        public static void Paint(UiControlContext context, UiProgressValue value, UiRect bounds,
            Material3ProgressOptions options, double elapsed)
            => PaintCircularProgress(context, value, bounds, options, elapsed);
    }
}
