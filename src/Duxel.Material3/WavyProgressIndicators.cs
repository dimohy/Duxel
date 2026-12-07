using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget LinearWavyProgressIndicator(Func<float> progress, bool reducedMotion = false)
        => Progress<LinearWavyProgress>(progress, reducedMotion);

    public static UiWidget LinearWavyProgressIndicator(bool reducedMotion = false)
        => new UiProgress<LinearWavyProgress>(null) { ReducedMotion = reducedMotion, AccessibleName = "Loading" };

    public static UiWidget CircularWavyProgressIndicator(Func<float> progress, bool reducedMotion = false)
        => Progress<CircularWavyProgress>(progress, reducedMotion);

    public static UiWidget CircularWavyProgressIndicator(bool reducedMotion = false)
        => new UiProgress<CircularWavyProgress>(null) { ReducedMotion = reducedMotion, AccessibleName = "Loading" };

    private static float WaveAmplitude(float? progress) => progress is <= .1f or >= .95f ? 0 : 1;

    private static float WaveTime(UiControlContext context, UiProgressValue value, UiRect bounds, bool moving)
    {
        if (value.ReducedMotion || !moving)
            return 0;
        context.RequestAnimation(bounds);
        return (float)(context.TimeSeconds % 12);
    }

    private static (UiColor Active, UiColor Track) ProgressColors(UiControlContext context)
    {
        var theme = context.Theme;
        var palette = Material3Theme.Colors(theme);
        return (theme.ForcedColors?.Highlight ?? palette.Primary,
            theme.ForcedColors?.CanvasText ?? palette.SecondaryContainer ?? palette.SurfaceContainer);
    }

    private readonly struct LinearWavyProgress : IUiProgressPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiVector2 Measure(UiControlContext context, UiVector2 requestedSize)
            => LinearProgress.Measure(context, requestedSize with { Y = requestedSize.Y > 0 ? requestedSize.Y : 10 });
        public static UiVector2 Measure(UiControlContext context, UiProgressValue value, UiVector2 requestedSize)
            => Measure(context, requestedSize);
        public static UiVector2 Arrange(UiControlContext context, UiVector2 naturalSize, UiVector2 allocatedSize) => allocatedSize;

        public static void Paint(UiControlContext context, UiProgressValue value, UiRect bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;
            var (active, track) = ProgressColors(context);
            var thickness = MathF.Min(4, bounds.Height);
            var middle = bounds.Y + bounds.Height / 2;
            var amplitude = MathF.Min(3, (bounds.Height - thickness) / 2) * WaveAmplitude(value.Fraction);
            var time = WaveTime(context, value, bounds, amplitude > 0 || value.Fraction is null);
            var phase = value.ReducedMotion ? .54f : time % 2 / 2;
            var trail = value.Fraction.HasValue ? 0 : Math.Clamp((phase - .24f) * 1.4f, 0, 1);
            var lead = value.Fraction ?? Math.Clamp(phase * 1.55f, 0, 1);
            var rtl = value.RightToLeft || context.RightToLeft;
            var radius = thickness / 2;
            var width = MathF.Max(0, bounds.Width - thickness);
            float X(float fraction) => bounds.X + radius + (rtl ? 1 - fraction : fraction) * width;
            void Track(float start, float end)
            {
                if (start > end)
                    return;
                var first = X(start);
                var last = X(end);
                context.Frame(new(MathF.Min(first, last) - radius, middle - radius, MathF.Abs(last - first) + thickness, thickness),
                    track, default, radius, 0);
            }
            if (lead <= trail || width <= 0)
            {
                Track(0, 1);
                return;
            }
            var gap = (4 + thickness) / width;
            Track(0, trail - gap);
            Track(lead + gap, 1);
            if (value.Fraction is < 1)
                context.Circle(new(X(1), middle), radius, active);

            var wavelength = value.Fraction.HasValue ? 40 : 20;
            var segments = Math.Max(1, (int)MathF.Min(256, MathF.Ceiling((lead - trail) * width / (wavelength / 12f))));
            Span<UiVector2> points = stackalloc UiVector2[segments + 1];
            for (var index = 0; index <= segments; index++)
            {
                var fraction = trail + (lead - trail) * index / segments;
                var offset = MathF.Sin((fraction * width / wavelength - time) * MathF.Tau) * amplitude;
                points[index] = new(X(fraction), middle + offset);
            }
            using var clip = context.Clip(bounds);
            context.Polyline(points, active, thickness);
            context.Circle(points[0], radius, active);
            context.Circle(points[^1], radius, active);
        }
    }

    private readonly struct CircularWavyProgress : IUiProgressPresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiVector2 Measure(UiControlContext context, UiVector2 requestedSize) => CircularProgress.Measure(context, requestedSize);
        public static UiVector2 Measure(UiControlContext context, UiProgressValue value, UiVector2 requestedSize)
            => Measure(context, requestedSize);
        public static UiVector2 Arrange(UiControlContext context, UiVector2 naturalSize, UiVector2 allocatedSize) => allocatedSize;

        public static void Paint(UiControlContext context, UiProgressValue value, UiRect bounds)
        {
            var radius = MathF.Min(bounds.Width, bounds.Height) / 2 - 4;
            if (radius <= 2)
                return;
            var (active, track) = ProgressColors(context);
            var center = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            var amplitude = 1.6f * WaveAmplitude(value.Fraction);
            var time = WaveTime(context, value, bounds, amplitude > 0 || value.Fraction is null);
            const float thickness = 4;
            var start = value.Fraction.HasValue ? 0 : time % 1.5f / 1.5f * MathF.Tau;
            var sweep = value.Fraction is { } fraction ? fraction * MathF.Tau :
                (.28f + .12f * MathF.Sin(time * MathF.Tau)) * MathF.Tau;
            var sign = value.RightToLeft || context.RightToLeft ? -1 : 1;
            var gap = 8 / radius;
            var remainder = sweep <= 0 ? MathF.Tau : MathF.Tau - sweep - 2 * gap;
            using var clip = context.Clip(bounds);
            if (remainder > 0)
                context.AnnularSector(center, radius + thickness / 2, thickness, (start + sweep + gap) * sign, remainder * sign, track, track);
            if (sweep <= 0)
                return;

            var waves = MathF.Max(1, MathF.Round(radius * MathF.Tau / 15));
            var segmentCount = Math.Max(2, (int)MathF.Min(192, MathF.Ceiling(waves * 12 * sweep / MathF.Tau)));
            var closed = sweep >= MathF.Tau;
            Span<UiVector2> points = stackalloc UiVector2[segmentCount + (closed ? 0 : 1)];
            for (var index = 0; index < points.Length; index++)
            {
                var angle = start + sweep * index / segmentCount;
                var distance = radius + MathF.Sin(angle * waves - time * MathF.Tau) * amplitude;
                var (sin, cos) = MathF.SinCos(angle * sign);
                points[index] = new(center.X + sin * distance, center.Y - cos * distance);
            }
            context.Polyline(points, active, thickness, closed);
            if (!closed)
            {
                context.Circle(points[0], thickness / 2, active);
                context.Circle(points[^1], thickness / 2, active);
            }
        }
    }
}
