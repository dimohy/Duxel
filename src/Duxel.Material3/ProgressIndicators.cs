using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget LinearProgressIndicator(Func<float> progress)
        => Progress<LinearProgress>(progress);

    public static UiWidget LinearProgressIndicator(bool reducedMotion = false)
        => new UiProgress<LinearProgress>(null) { ReducedMotion = reducedMotion, AccessibleName = "Loading" };

    public static UiWidget CircularProgressIndicator(Func<float> progress)
        => Progress<CircularProgress>(progress);

    public static UiWidget CircularProgressIndicator(bool reducedMotion = false)
        => new UiProgress<CircularProgress>(null) { ReducedMotion = reducedMotion, AccessibleName = "Loading" };

    private static UiWidget Progress<TPresentation>(Func<float> progress, bool reducedMotion = false) where TPresentation : IUiProgressPresentation
    {
        ArgumentNullException.ThrowIfNull(progress);
        return new UiProgress<Func<UiProgressValue>, UiGetterProgressSource, TPresentation>(() => new(progress(), ReducedMotion: reducedMotion))
        {
            AccessibleName = "Progress",
        };
    }

    private readonly struct LinearProgress : IUiProgressPresentation
    {
        public static bool CanRetainMeasurement => true;

        public static UiVector2 Measure(UiControlContext context, UiVector2 requestedSize)
        {
            var width = context.LayoutConstraints.MaxWidth;
            return new(requestedSize.X > 0 ? requestedSize.X : float.IsFinite(width) ? width : 240,
                requestedSize.Y > 0 ? requestedSize.Y : 4);
        }

        public static UiVector2 Measure(UiControlContext context, UiProgressValue value, UiVector2 requestedSize)
            => Measure(context, requestedSize);

        public static UiVector2 Arrange(UiControlContext context, UiVector2 naturalSize, UiVector2 allocatedSize)
            => allocatedSize;

        public static void Paint(UiControlContext context, UiProgressValue value, UiRect bounds)
        {
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var active = theme.ForcedColors?.Highlight ?? colors.Primary;
            var track = theme.ForcedColors?.CanvasText ?? colors.SecondaryContainer ?? colors.SurfaceContainer;
            var line = bounds with { Y = bounds.Y + MathF.Max(0, (bounds.Height - 4) / 2), Height = MathF.Min(4, bounds.Height) };
            var rtl = value.RightToLeft || context.RightToLeft;
            UiRect Part(float start, float end) => line with
            {
                X = rtl ? line.X + line.Width * (1 - end) : line.X + line.Width * start,
                Width = line.Width * MathF.Max(0, end - start),
            };
            if (value.Fraction is { } fraction)
            {
                var gap = fraction > 0 && line.Width > 0 ? 4 / line.Width : 0;
                if (fraction < 1)
                {
                    context.Frame(Part(MathF.Min(1, fraction + gap), 1), track, default, 2, 0);
                    if (line.Width >= 4)
                        context.Circle(new(rtl ? line.X + 2 : line.X + line.Width - 2, line.Y + line.Height / 2), 1.5f, active);
                }
                if (fraction > 0)
                    context.Frame(Part(0, fraction), active, default, 2, 0);
                return;
            }

            context.Frame(line, track, default, 2, 0);
            if (!value.ReducedMotion)
                context.RequestAnimation(bounds);
            var phase = value.ReducedMotion ? .54f : (float)(context.TimeSeconds % 1.8 / 1.8);
            var head = Math.Clamp(phase * 1.55f, 0, 1);
            var tail = Math.Clamp((phase - .23f) * 1.36f, 0, 1);
            context.Frame(Part(tail, head), active, default, 2, 0);
        }
    }

    private readonly struct CircularProgress : IUiProgressPresentation
    {
        public static bool CanRetainMeasurement => true;

        public static UiVector2 Measure(UiControlContext context, UiVector2 requestedSize)
            => new(requestedSize.X > 0 ? requestedSize.X : 48, requestedSize.Y > 0 ? requestedSize.Y : 48);

        public static UiVector2 Measure(UiControlContext context, UiProgressValue value, UiVector2 requestedSize)
            => Measure(context, requestedSize);

        public static UiVector2 Arrange(UiControlContext context, UiVector2 naturalSize, UiVector2 allocatedSize)
            => allocatedSize;

        public static void Paint(UiControlContext context, UiProgressValue value, UiRect bounds)
        {
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var active = theme.ForcedColors?.Highlight ?? colors.Primary;
            var track = theme.ForcedColors?.CanvasText ?? colors.SecondaryContainer ?? colors.SurfaceContainer;
            var radius = MathF.Min(bounds.Width, bounds.Height) / 2;
            if (radius < 5)
                return;
            var center = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            const float stroke = 4;
            var direction = value.RightToLeft || context.RightToLeft ? -1 : 1;
            var gap = stroke / radius;
            float start, sweep;
            if (value.Fraction is { } fraction)
            {
                start = 0;
                sweep = fraction * MathF.Tau;
            }
            else
            {
                if (!value.ReducedMotion)
                    context.RequestAnimation(bounds);
                var time = value.ReducedMotion ? 0 : context.TimeSeconds;
                start = (float)(time % 1.5 / 1.5) * MathF.Tau;
                sweep = (0.27f + .13f * MathF.Sin((float)(time % 1.1 / 1.1) * MathF.Tau)) * MathF.Tau;
            }

            var trackSweep = sweep == 0 ? MathF.Tau : MathF.Max(0, MathF.Tau - sweep - 2 * gap);
            if (trackSweep > 0)
                context.AnnularSector(center, radius, stroke, (start + sweep + gap) * direction, trackSweep * direction, track, track);
            if (sweep <= 0)
                return;
            context.AnnularSector(center, radius, stroke, start * direction, sweep * direction, active, active);
            if (sweep < MathF.Tau)
            {
                var capRadius = radius - (stroke + 1) / 2;
                PaintCap(start * direction);
                PaintCap((start + sweep) * direction);
                void PaintCap(float angle) => context.Circle(new(center.X + MathF.Sin(angle) * capRadius,
                    center.Y - MathF.Cos(angle) * capRadius), stroke / 2, active);
            }
        }
    }
}
