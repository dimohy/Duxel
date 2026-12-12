using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class LinearWavyGeometry
    {
        private const int LengthSamples = 16;
        private readonly float[] _lengths = new float[LengthSamples + 1];
        private float _shapeRatio = -1;

        internal void Paint(UiControlContext context, UiRect bounds, UiProgressValue value, Material3WavyProgressOptions options,
            WavyStrokes strokes, UiColor active, UiColor track, UiColor stop, float amplitude, double elapsed, double wavePeriods)
        {
            var width = bounds.Width;
            var height = bounds.Height;
            var stroke = MathF.Min(height, strokes.Active.Thickness);
            var trackWidth = MathF.Min(height, strokes.Track.Thickness);
            var cap = height > width ? Material3ProgressStrokeCap.Butt : strokes.Active.Cap;
            var trackCap = height > width ? Material3ProgressStrokeCap.Butt : strokes.Track.Cap;
            var inset = MathF.Min(width / 2, MathF.Max(CapWidth(stroke, cap), CapWidth(trackWidth, trackCap)));
            var rtl = context.RightToLeft || value.RightToLeft;
            var middle = bounds.Y + height / 2;
            var waveHeight = (height - stroke) / 2;
            var wavelength = MathF.Max(1, strokes.Wavelength);
            var phase = (float)(wavePeriods % 1);
            if (waveHeight > 0 && amplitude > 0)
                PrepareLengths(wavelength, waveHeight);
            var endOfTrack = width - inset;
            var (firstTail, firstHead, secondTail, secondHead) = value.Fraction is { } progress
                ? (0f, progress, 0f, 0f) : SampleLinearProgress(value.ReducedMotion ? .75 : elapsed);
            var gap = firstHead * width >= inset ? MathF.Min(firstHead * width - inset, options.GapSize) + 2 * inset : 0;
            PaintSegment(firstTail, firstHead);
            PaintSegment(secondTail, secondHead);
            PaintTrack(inset, endOfTrack);
            if (value.Fraction is { } fraction)
                PaintStop(fraction);

            float X(float logical) => bounds.X + (rtl ? width - logical : logical);

            void PaintSegment(float tail, float head)
            {
                if (head <= tail || head * width < inset)
                    return;
                var start = Math.Clamp(tail * width, inset, width - inset);
                var end = Math.Clamp(head * width, inset, width - inset);
                PaintTrack(MathF.Min(width - inset, end + gap), endOfTrack);
                endOfTrack = MathF.Max(inset, start - gap);

                if (end <= start)
                {
                    if (cap == Material3ProgressStrokeCap.Round && stroke <= width)
                        context.Circle(new(X(start), WavePoint(start).Y), stroke / 2, active);
                    return;
                }

                if (waveHeight <= 0 || amplitude <= 0)
                {
                    DrawHorizontal(start, end, stroke, cap, active);
                    return;
                }

                var segments = (int)Math.Clamp(Math.Ceiling((double)(end - start) * 16 / wavelength), 2, 1024);
                Span<UiVector2> points = stackalloc UiVector2[segments + 1];
                for (var i = 0; i <= segments; i++)
                    points[i] = WavePoint(float.Lerp(start, end, (float)i / segments));
                PaintWavyStroke(context, points, active, stroke, cap);
            }

            UiVector2 WavePoint(float logical)
            {
                if (waveHeight <= 0 || amplitude <= 0)
                    return new(X(logical), middle);
                var halfPeriod = (double)logical / wavelength * 2 + phase * 2;
                var cycle = Math.Floor(halfPeriod);
                var portion = (float)(halfPeriod - cycle);
                var parameter = InvertLength(portion);
                var y = 4 * parameter * (1 - parameter) * waveHeight * amplitude;
                if (cycle % 2 != 0)
                    y = -y;
                var x = logical + (parameter - portion) * wavelength / 2;
                return new(X(x), middle + y);
            }

            void PaintTrack(float start, float end) => DrawHorizontal(start, end, trackWidth, trackCap, track);

            void DrawHorizontal(float start, float end, float thickness, Material3ProgressStrokeCap ending, UiColor color)
            {
                if (end <= start || color.Rgba >> 24 == 0)
                    return;
                var left = MathF.Min(X(start), X(end));
                var padding = CapWidth(thickness, ending);
                context.Frame(new(left - padding, middle - thickness / 2, end - start + 2 * padding, thickness),
                    color, default, ending == Material3ProgressStrokeCap.Round ? padding : 0, 0);
            }

            void PaintStop(float fraction)
            {
                var size = MathF.Min(width, MathF.Min(trackWidth, options.StopSize));
                var trailing = size == trackWidth ? 0 : trackWidth / 4;
                var end = width - trailing;
                var start = MathF.Max(fraction * width + inset, end - size);
                if (start >= end)
                    return;
                size = end - start;
                context.Frame(new(MathF.Min(X(start), X(end)), middle - size / 2, size, size),
                    stop, default, trackCap == Material3ProgressStrokeCap.Round ? size / 2 : 0, 0);
            }
        }

        private void PrepareLengths(float wavelength, float height)
        {
            var ratio = height / (wavelength / 2);
            if (ratio == _shapeRatio)
                return;
            _shapeRatio = ratio;
            var length = 0f;
            var previous = 0f;
            for (var i = 1; i <= LengthSamples; i++)
            {
                var t = (float)i / LengthSamples;
                var y = 4 * t * (1 - t) * ratio;
                var delta = y - previous;
                length += MathF.Sqrt(delta * delta + 1f / (LengthSamples * LengthSamples));
                _lengths[i] = length;
                previous = y;
            }
            for (var i = 1; i <= LengthSamples; i++)
                _lengths[i] /= length;
        }

        private float InvertLength(float target)
        {
            var index = Array.BinarySearch(_lengths, target);
            if (index >= 0)
                return (float)index / LengthSamples;
            index = ~index;
            var start = _lengths[index - 1];
            var fraction = (target - start) / (_lengths[index] - start);
            return (index - 1 + fraction) / LengthSamples;
        }
    }

    private static float CapWidth(float thickness, Material3ProgressStrokeCap cap)
        => cap == Material3ProgressStrokeCap.Butt ? 0 : thickness / 2;
}
