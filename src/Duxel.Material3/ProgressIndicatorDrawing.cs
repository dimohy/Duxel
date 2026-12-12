using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static readonly UiCubicBezier LinearProgressEasing = new(.3, 0, .8, .15);
    private static readonly UiCubicBezier CircularProgressEasing = new(.2, 0, 0, 1);

    private static (float FirstTail, float FirstHead, float SecondTail, float SecondHead) SampleLinearProgress(double elapsed)
    {
        var phase = elapsed % 1.75;
        return (Sample(.25, 1), Sample(0, 1), Sample(.90, .85), Sample(.65, .85));

        float Sample(double delay, double duration)
            => (float)LinearProgressEasing.Evaluate(Math.Clamp((phase - delay) / duration, 0, 1));
    }

    private static (float Rotation, float Fraction) SampleCircularProgress(double elapsed)
    {
        var phase = elapsed % 6;
        var additionalRotation = Math.Floor(phase / 1.5) + Math.Min(1, phase % 1.5 / .3);
        var rotation = (float)((phase / 6 * 3 + additionalRotation / 4) * MathF.Tau);
        var fraction = phase < 3 ? float.Lerp(.10f, .87f, (float)(phase / 3))
            : float.Lerp(.87f, .10f, (float)CircularProgressEasing.Evaluate((phase - 3) / 3));
        return (rotation, fraction);
    }

    private static void PaintLinearProgress(UiControlContext context, UiProgressValue value, UiRect bounds,
        Material3ProgressOptions options, double elapsed)
    {
        var rtl = value.RightToLeft || context.RightToLeft;
        var cap = bounds.Height > bounds.Width ? Material3ProgressStrokeCap.Butt : options.StrokeCap;
        var halfCap = cap == Material3ProgressStrokeCap.Butt ? 0 : bounds.Height / 2;
        var gap = (float)Math.Min(1, (options.GapSize + (double)halfCap * 2) / bounds.Width);
        var (active, track) = StandardProgressColors(context, options, hasTrack: true);

        if (value.Fraction is { } fraction)
        {
            Draw(fraction + MathF.Min(fraction, gap), 1, track);
            Draw(0, fraction, active);
            if (options.ShowStopIndicator)
                PaintProgressStop(context, bounds, options, rtl, active);
            return;
        }

        if (!value.ReducedMotion)
            context.RequestAnimation(bounds);
        // AndroidX 1.5.0 animates two line segments on separate head and tail keyframes.
        var (firstTail, firstHead, secondTail, secondHead) = SampleLinearProgress(value.ReducedMotion ? .75 : elapsed);
        Draw(firstHead > 0 ? firstHead + gap : 0, 1, track);
        Draw(firstTail, firstHead, active);
        if (firstTail > gap)
            Draw(secondHead > 0 ? secondHead + gap : 0, firstTail < 1 ? firstTail - gap : 1, track);
        Draw(secondTail, secondHead, active);
        if (secondTail > gap)
            Draw(0, secondTail < 1 ? secondTail - gap : 1, track);

        void Draw(float start, float end, UiColor color)
        {
            if (end <= start || color.Rgba >> 24 == 0)
                return;
            var width = bounds.Width;
            var first = Math.Clamp((rtl ? 1 - end : start) * width, halfCap, width - halfCap) - halfCap;
            var last = Math.Clamp((rtl ? 1 - start : end) * width, halfCap, width - halfCap) + halfCap;
            var box = new UiRect(bounds.X + first, bounds.Y, last - first, bounds.Height);
            context.Frame(box, color, default, cap == Material3ProgressStrokeCap.Round ? halfCap : 0, 0);
        }
    }

    private static void PaintProgressStop(UiControlContext context, UiRect bounds, Material3ProgressOptions options,
        bool rtl, UiColor active)
    {
        var size = MathF.Min(options.StopSize, MathF.Min(bounds.Width, bounds.Height));
        var offset = MathF.Min(6, MathF.Min((bounds.Height - size) / 2, bounds.Width - size));
        var x = rtl ? bounds.X + offset : bounds.X + bounds.Width - size - offset;
        var y = bounds.Y + (bounds.Height - size) / 2;
        var marker = new UiRect(x, y, size, size);
        if (options.PaintStopIndicator is { } paint)
            paint(context, marker);
        else if (size > 0)
        {
            var color = context.Theme.ForcedColors.HasValue ? active : options.StopColor ?? active;
            context.Frame(marker, color, default, options.StrokeCap == Material3ProgressStrokeCap.Round ? size / 2 : 0, 0);
        }
    }

    private static void PaintCircularProgress(UiControlContext context, UiProgressValue value, UiRect bounds,
        Material3ProgressOptions options, double elapsed)
    {
        var diameter = MathF.Min(bounds.Width, bounds.Height);
        var outer = diameter / 2;
        var stroke = MathF.Min(options.Thickness, outer);
        var center = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var determinate = value.Fraction.HasValue;
        var (active, track) = StandardProgressColors(context, options, determinate || options.TrackColor.HasValue);
        float start, fraction;
        if (value.Fraction is { } known)
        {
            start = 0;
            fraction = known;
        }
        else
        {
            if (!value.ReducedMotion)
                context.RequestAnimation(bounds);
            var (rotation, sweepFraction) = SampleCircularProgress(value.ReducedMotion ? 0 : elapsed);
            start = MathF.PI / 2 + rotation;
            fraction = sweepFraction;
        }

        var sweep = fraction * MathF.Tau;
        var extendedGap = options.GapSize + (options.StrokeCap == Material3ProgressStrokeCap.Butt ? 0d : stroke);
        var gap = (float)Math.Min(sweep, 2 * extendedGap / diameter);
        PaintProgressArc(context, center, outer, stroke, start + sweep + gap, MathF.Tau - sweep - 2 * gap,
            track, options.StrokeCap);
        PaintProgressArc(context, center, outer, stroke, start, sweep, active, options.StrokeCap);
    }

    private static (UiColor Active, UiColor Track) StandardProgressColors(UiControlContext context,
        Material3ProgressOptions options, bool hasTrack)
    {
        var (active, track) = ProgressColors(context);
        var forced = context.Theme.ForcedColors.HasValue;
        return (forced ? active : options.Color ?? active, hasTrack ? forced ? track : options.TrackColor ?? track : default);
    }

    private static void PaintProgressArc(UiControlContext context, UiVector2 center, float outer, float stroke,
        float start, float sweep, UiColor color, Material3ProgressStrokeCap cap)
    {
        if (sweep <= 0 || stroke <= 0 || color.Rgba >> 24 == 0)
            return;
        var radius = outer - stroke / 2;
        var closed = sweep >= MathF.Tau;
        if (stroke >= 1 && outer > stroke + .5f)
            context.AnnularSector(center, outer + .5f, stroke, start, sweep, color, color);
        else
        {
            var count = Math.Clamp((int)MathF.Ceiling(sweep * MathF.Sqrt(radius * 24)), 3, 256);
            Span<UiVector2> points = stackalloc UiVector2[closed ? count : count + 1];
            for (var index = 0; index < points.Length; index++)
            {
                var angle = start + sweep * index / count;
                points[index] = new(center.X + MathF.Sin(angle) * radius, center.Y - MathF.Cos(angle) * radius);
            }
            context.Polyline(points, color, stroke, closed);
        }

        if (closed || cap == Material3ProgressStrokeCap.Butt)
            return;
        PaintCap(start, -1);
        PaintCap(start + sweep, 1);

        void PaintCap(float angle, int direction)
        {
            var (sine, cosine) = MathF.SinCos(angle);
            var tangent = new UiVector2(cosine * direction, sine * direction);
            var endpoint = new UiVector2(center.X + sine * radius, center.Y - cosine * radius);
            PaintProgressCap(context, endpoint, tangent, stroke, color, cap);
        }
    }

    private static void PaintProgressCap(UiControlContext context, UiVector2 endpoint, UiVector2 tangent, float stroke,
        UiColor color, Material3ProgressStrokeCap cap)
    {
        var radial = new UiVector2(tangent.Y, -tangent.X);
        var half = stroke / 2;
        UiVector2 Offset(float radialAmount, float forward) =>
            new(endpoint.X + radial.X * radialAmount + tangent.X * forward,
                endpoint.Y + radial.Y * radialAmount + tangent.Y * forward);
        var ui = context.Immediate;
        var list = ui.GetWindowDrawList();
        var clip = context.ClipRect;
        void Triangle(UiVector2 first, UiVector2 second, UiVector2 third)
            => list.AddTriangleFilled(first, second, third, color, ui.WhiteTextureId, clip);

        var previous = Offset(half, 0);
        if (cap == Material3ProgressStrokeCap.Square)
        {
            var outerCorner = Offset(half, half);
            var innerCorner = Offset(-half, half);
            Triangle(previous, outerCorner, innerCorner);
            Triangle(previous, innerCorner, Offset(-half, 0));
            return;
        }
        var segments = Math.Clamp((int)MathF.Ceiling(MathF.Sqrt(half * 24) * MathF.PI), 8, 40);
        for (var index = 1; index <= segments; index++)
        {
            var (forward, edge) = MathF.SinCos(MathF.PI * index / segments);
            var next = Offset(edge * half, forward * half);
            Triangle(endpoint, previous, next);
            previous = next;
        }
    }
}
