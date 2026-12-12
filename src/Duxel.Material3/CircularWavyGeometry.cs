using System.Numerics;
using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class CircularWavyGeometry
    {
        private float[]? _morph;
        private UiVector2[] _outline = [];
        private UiVector2[] _draw = [];
        private double[] _lengths = [];
        private int _waveCount, _pointCount;
        private float _diameter, _amplitude = -1, _initialAngle;

        internal void Paint(UiControlContext context, UiRect bounds, UiProgressValue value, Material3WavyProgressOptions options,
            WavyStrokes strokes, UiColor active, UiColor track, float amplitude, double elapsed, double wavePeriods)
        {
            var outer = MathF.Min(bounds.Width, bounds.Height) / 2;
            var stroke = MathF.Min(outer, strokes.Active.Thickness);
            var trackWidth = MathF.Min(outer, strokes.Track.Thickness);
            var radius = outer - MathF.Max(stroke, trackWidth) / 2;
            var center = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            var (rotation, fraction) = value.Fraction is { } progress
                ? (0f, progress) : SampleCircularProgress(elapsed);
            var circumference = Math.Tau * radius;
            var drawWave = amplitude > 0 && fraction > 0 && active.Rgba >> 24 != 0;
            if (drawWave)
                UpdateProfile(radius * 2, amplitude, (int)Math.Clamp(Math.Round(circumference / strokes.Wavelength), 5, 128));

            var progressLength = drawWave ? _lengths[_pointCount] : circumference;
            var activeLength = progressLength * fraction;
            var inset = MathF.Max(CapWidth(stroke, strokes.Active.Cap), CapWidth(trackWidth, strokes.Track.Cap));
            var spacing = Math.Min(activeLength, options.GapSize) + 2 * Math.Min(activeLength, inset);
            var gap = (float)(spacing / radius);
            var sweep = fraction * MathF.Tau;
            PaintProgressArc(context, center, radius + trackWidth / 2, trackWidth, rotation + sweep + gap,
                MathF.Tau - sweep - 2 * gap, track, strokes.Track.Cap);

            if (drawWave)
            {
                var phase = wavePeriods / _waveCount % 1;
                var count = WriteSegment(progressLength * phase, activeLength, center, rotation - _initialAngle - (float)(phase * Math.Tau),
                    closed: fraction == 1);
                PaintWavyStroke(context, _draw.AsSpan(0, count), active, stroke, strokes.Active.Cap, fraction == 1);
            }
            else
                PaintProgressArc(context, center, radius + stroke / 2, stroke, rotation, sweep, active, strokes.Active.Cap);
        }

        private void UpdateProfile(float diameter, float amplitude, int waves)
        {
            if (_waveCount != waves)
            {
                _morph = MaterialLoadingPolygonSequence.MatchOutlines(CreateCircle(waves), CreateStar(waves));
                EnsureCapacity(_morph.Length);
                _waveCount = waves;
                _amplitude = -1;
            }
            if (_diameter == diameter && _amplitude == amplitude)
                return;
            _diameter = diameter;
            _amplitude = amplitude;
            _pointCount = MaterialLoadingMorph.WriteContour(_outline, _morph!, amplitude, 0, diameter, default);
            _initialAngle = MathF.Atan2(_outline[0].X, -_outline[0].Y);
            _lengths[0] = 0;
            for (var i = 0; i < _pointCount; i++)
            {
                var first = _outline[i];
                var next = _outline[(i + 1) % _pointCount];
                var dx = (double)next.X - first.X;
                var dy = (double)next.Y - first.Y;
                _lengths[i + 1] = _lengths[i] + Math.Sqrt(dx * dx + dy * dy);
            }
        }

        private void EnsureCapacity(int contourSize)
        {
            if (_outline.Length >= contourSize)
                return;
            _outline = new UiVector2[contourSize];
            _draw = new UiVector2[contourSize + 2];
            _lengths = new double[contourSize + 1];
        }

        private int WriteSegment(double start, double extent, UiVector2 center, float rotation, bool closed)
        {
            var total = _lengths[_pointCount];
            var (sin, cos) = MathF.SinCos(rotation);
            var count = 0;
            Add(PointAt(start, out var vertex));
            var end = start + extent;
            var lap = 0d;
            while (_lengths[vertex + 1] + lap < end)
            {
                vertex++;
                if (vertex == _pointCount)
                {
                    vertex = 0;
                    lap += total;
                }
                Add(_outline[vertex]);
            }
            if (!closed)
                Add(PointAt(end % total, out _));
            return count;

            void Add(UiVector2 point) => _draw[count++] =
                new(center.X + point.X * cos - point.Y * sin, center.Y + point.X * sin + point.Y * cos);
        }

        private UiVector2 PointAt(double distance, out int index)
        {
            index = Array.BinarySearch(_lengths, 0, _pointCount, distance);
            if (index >= 0)
                return _outline[index];
            index = ~index - 1;
            var first = _outline[index];
            var next = _outline[(index + 1) % _pointCount];
            var amount = (float)((distance - _lengths[index]) / (_lengths[index + 1] - _lengths[index]));
            return new(float.Lerp(first.X, next.X, amount), float.Lerp(first.Y, next.Y, amount));
        }

        private static MaterialLoadingOutline CreateCircle(int waves)
        {
            var curves = new MaterialOutlineCurve[waves];
            var corners = new MaterialLoadingOutline.Corner[waves];
            var step = MathF.Tau / waves;
            var handle = 4f / 3 * MathF.Tan(step / 4);
            for (var i = 0; i < waves; i++)
            {
                var (ys, xs) = MathF.SinCos(step * i);
                var (ye, xe) = MathF.SinCos(step * ((i + 1) % waves));
                var first = new Vector2(xs, ys);
                var next = new Vector2(xe, ye);
                curves[i] = new(first, first + new Vector2(-ys, xs) * handle, next - new Vector2(-ye, xe) * handle, next);
                corners[i] = new(i, first, Convex: true, AtJoin: true);
            }
            return new(curves, corners, isPath: true);
        }

        private static MaterialLoadingOutline CreateStar(int waves)
        {
            var count = waves * 2;
            Span<UiVector2> vertices = stackalloc UiVector2[count];
            var rounding = new Material3PolygonCorner[count];
            for (var i = 0; i < count; i++)
            {
                var (sin, cos) = MathF.SinCos(MathF.Tau * i / count);
                var outside = i % 2 == 0;
                var radius = outside ? 1f : .75f;
                vertices[i] = new(radius * cos, radius * sin);
                rounding[i] = outside ? new(.35f, .4f) : new(.5f);
            }
            return MaterialLoadingOutline.Create(vertices, new(PerVertex: rounding));
        }
    }
}
