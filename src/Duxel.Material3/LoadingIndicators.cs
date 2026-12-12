using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Overrides the ink and the sequence of at least two single-contour loading polygons.</summary>
[UiDslOptions]
public sealed record Material3LoadingIndicatorOptions(UiColor? Color = null, Material3SurfacePolygon[]? Polygons = null)
{
    [UiDslOptions] public string? AccessibleLabel { get; init; }
    [UiDslOptions] public bool ReducedMotion { get; init; }
}

/// <summary>Overrides the ink, container, and sequence of at least two single-contour loading polygons.</summary>
[UiDslOptions]
public sealed record Material3ContainedLoadingIndicatorOptions(UiColor? ContainerColor = null, UiColor? IndicatorColor = null,
    Material3SurfacePolygon? ContainerShape = null, Material3SurfacePolygon[]? Polygons = null)
{
    [UiDslOptions] public string? AccessibleLabel { get; init; }
    [UiDslOptions] public bool ReducedMotion { get; init; }
}

public static partial class Material
{
    private const float LoadingContainerSize = 48;

    public static UiWidget LoadingIndicator(bool reducedMotion = false)
        => new LoadingWidget<PlainLoading>(null, reducedMotion);

    public static UiWidget LoadingIndicator(Func<float> progress)
        => new LoadingWidget<PlainLoading>(progress ?? throw new ArgumentNullException(nameof(progress)), false);

    public static UiWidget ContainedLoadingIndicator(bool reducedMotion = false)
        => new LoadingWidget<ContainedLoading>(null, reducedMotion);

    public static UiWidget ContainedLoadingIndicator(Func<float> progress)
        => new LoadingWidget<ContainedLoading>(progress ?? throw new ArgumentNullException(nameof(progress)), false);

    public static UiWidget LoadingIndicator(Material3LoadingIndicatorOptions options, bool reducedMotion = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new LoadingWidget<PlainLoading>(null, reducedMotion || options.ReducedMotion,
            options.AccessibleLabel, options.Color, polygons: options.Polygons);
    }

    public static UiWidget LoadingIndicator(Func<float> progress, Material3LoadingIndicatorOptions options)
    {
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(options);
        return new LoadingWidget<PlainLoading>(progress, options.ReducedMotion,
            options.AccessibleLabel, options.Color, polygons: options.Polygons);
    }

    public static UiWidget ContainedLoadingIndicator(Material3ContainedLoadingIndicatorOptions options, bool reducedMotion = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new LoadingWidget<ContainedLoading>(null, reducedMotion || options.ReducedMotion,
            options.AccessibleLabel, options.IndicatorColor, options.ContainerColor, options.ContainerShape?.Outline, options.Polygons);
    }

    public static UiWidget ContainedLoadingIndicator(Func<float> progress, Material3ContainedLoadingIndicatorOptions options)
    {
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(options);
        return new LoadingWidget<ContainedLoading>(progress, options.ReducedMotion,
            options.AccessibleLabel, options.IndicatorColor, options.ContainerColor, options.ContainerShape?.Outline, options.Polygons);
    }

    private interface ILoadingStyle { static abstract bool Contained { get; } }
    private readonly struct PlainLoading : ILoadingStyle { public static bool Contained => false; }
    private readonly struct ContainedLoading : ILoadingStyle { public static bool Contained => true; }

    private readonly struct LoadingPresentation<TStyle> : IUiProgressPresentation where TStyle : ILoadingStyle
    {
        public static bool CanRetainMeasurement => true;
        public static UiVector2 Measure(UiControlContext context, UiVector2 requestedSize)
            => new(requestedSize.X > 0 ? requestedSize.X : LoadingContainerSize,
                requestedSize.Y > 0 ? requestedSize.Y : LoadingContainerSize);
        public static UiVector2 Measure(UiControlContext context, UiProgressValue value, UiVector2 requestedSize)
            => Measure(context, requestedSize);
        public static UiVector2 Arrange(UiControlContext context, UiVector2 naturalSize, UiVector2 allocatedSize) => allocatedSize;

        public static void Paint(UiControlContext context, UiProgressValue value, UiRect bounds)
            => PaintLoadingIndicator<TStyle>(context, value, bounds);
    }

    private sealed class LoadingWidget<TStyle> : UiProgress<LoadingPresentation<TStyle>> where TStyle : ILoadingStyle
    {
        private Func<float>? _progress;
        private readonly Action<UiControlContext, UiProgressValue, UiRect> _paint;
        private double? _animationStart;

        internal LoadingWidget(Func<float>? progress, bool reducedMotion, string? label = null, UiColor? color = null,
            UiColor? containerColor = null, UiPolygon? containerShape = null, Material3SurfacePolygon[]? polygons = null) : base(null)
        {
            _progress = progress;
            var sequence = polygons is null ? null : new MaterialLoadingPolygonSequence(polygons, cyclic: progress is null);
            _paint = (context, value, bounds) =>
            {
                if (value.Fraction is null && !value.ReducedMotion && !context.Immediate.HostPrefersReducedMotion)
                {
                    _animationStart ??= context.TimeSeconds;
                    value = value with { IndeterminateElapsedSeconds = context.TimeSeconds - _animationStart.Value };
                }
                PaintLoadingIndicator<TStyle>(context, value, bounds, color, containerColor, containerShape, sequence);
            };
            ReducedMotion = reducedMotion;
            AccessibleName = label ?? (progress is null ? "Loading" : "Progress");
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var value = Source with { Value = _progress is { } read ? NormalizeProgress(read()) : null };
            ui.RenderProgress<LoadingPresentation<TStyle>>(value, Size, constrainLayout: true,
                accessibilityId: PrimaryControlId, paint: _paint);
        }

        protected override void OnDispose()
        {
            _progress = null;
            base.OnDispose();
        }
    }

    private static void PaintLoadingIndicator<TStyle>(UiControlContext context, UiProgressValue value, UiRect bounds,
        UiColor? color = null, UiColor? containerColor = null, UiPolygon? containerShape = null,
        MaterialLoadingPolygonSequence? sequence = null) where TStyle : ILoadingStyle
    {
        var forced = context.Theme.ForcedColors;
        var reducedMotion = value.ReducedMotion || context.Immediate.HostPrefersReducedMotion;
        using var shapeClip = containerShape is null ? default : context.PolygonClip(bounds, containerShape);
        var ink = TStyle.Contained
            ? PaintLoadingContainer(context, bounds, color, containerColor, containerShape is null)
            : forced?.Highlight ?? color ?? Material3Theme.Colors(context.Theme).Primary;
        PaintLoadingMark(context, bounds, ink, value.Fraction, value.IndeterminateElapsedSeconds, reducedMotion, sequence: sequence);
    }

    private static UiColor PaintLoadingContainer(UiControlContext context, UiRect bounds, UiColor? color = null,
        UiColor? fill = null, bool circular = true)
    {
        var theme = context.Theme;
        ref readonly var colors = ref Material3Theme.Colors(theme);
        var radius = MathF.Min(bounds.Width, bounds.Height) / 2;
        if (radius > 0)
            context.Frame(bounds, theme.ForcedColors?.Highlight ?? fill ?? colors.PrimaryContainer, default, circular ? radius : 0, 0);
        return theme.ForcedColors?.HighlightText ?? color ?? colors.OnPrimaryContainer;
    }

    private static readonly UiSpringCurve LoadingShapeSpring = new(.6, 200);

    private static void PaintLoadingMark(UiControlContext context, UiRect bounds, UiColor ink,
        float? fraction, double elapsed, bool reducedMotion, float overshoot = 0, MaterialLoadingPolygonSequence? sequence = null)
    {
        var size = MathF.Min(bounds.Width, bounds.Height);
        if (size <= 0)
            return;

        int index;
        float shapeAmount, rotation, scale;
        if (fraction is { } progress)
        {
            var pos = progress * (sequence?.Count ?? 1);
            index = Math.Min((int)pos, (sequence?.Count ?? 1) - 1);
            shapeAmount = pos - index;
            rotation = -(progress + overshoot) * MathF.PI;
            scale = MaterialLoadingGeometry.DeterminateScale;
        }
        else
        {
            if (!reducedMotion)
                context.RequestAnimation(bounds);
            (index, shapeAmount, rotation) = SampleLoadingMotion(reducedMotion ? 0 : elapsed,
                sequence?.Count ?? MaterialLoadingGeometry.Count);
            scale = MaterialLoadingGeometry.IndeterminateScale;
        }

        var center = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        using var clip = context.Clip(bounds);
        if (sequence is not null)
            sequence.Paint(context, center, index, shapeAmount, rotation, size, ink);
        else
            MaterialLoadingMorph.Paint(context, center, fraction.HasValue
                ? MaterialLoadingGeometry.Determinate : MaterialLoadingGeometry.Indeterminate(index),
                shapeAmount, rotation, size * scale, ink);
    }

    internal static (int Shape, float Amount, float Angle) SampleLoadingMotion(double time, int count)
    {
        const double morphInterval = .65;
        const double morphDuration = .297;
        const double globalTurnDuration = 4.666;
        var interval = Math.Floor(time / morphInterval);
        var local = time - interval * morphInterval;
        var amount = 0f;
        if (local >= morphDuration)
            interval++;
        else
            amount = (float)(1 + LoadingShapeSpring.Sample(-1, 0, local).Position);
        var shape = (int)(interval % count);
        var turns = (1 + interval % 4 + amount) / 4 + time % globalTurnDuration / globalTurnDuration;
        return (shape, amount, (float)(turns * Math.Tau));
    }
}
