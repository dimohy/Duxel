using Clipper2Lib;
using static Duxel.Core.UiStrokePathGeometry;

namespace Duxel.Core;

internal sealed class UiStrokeStampGeometry(UiStrokePathStamp stamp)
{
    private const int MaximumPlacedVertices = 1_000_000;
    private readonly PathsD _shape = ReadShape(stamp);

    private static PathsD ReadShape(UiStrokePathStamp stamp)
    {
        var outline = stamp.Shape;
        var paths = new PathsD();
        var vertices = outline.Vertices;
        for (var index = 0; index < vertices.Length;)
        {
            var end = outline.HasMultipleContours ? outline.ContourEnd(index) : vertices.Length;
            var path = new PathD(end - index);
            for (; index < end; index++)
            {
                var point = vertices[index];
                path.Add(new(((double)point.X - stamp.OriginX) * stamp.Width, ((double)point.Y - stamp.OriginY) * stamp.Height));
            }
            paths.Add(path);
        }
        // Normalize winding once so overlapping stamps join while holes within each stamp remain holes.
        return Clipper.Union(paths, [], FillRule.EvenOdd, precision: 4);
    }

    internal List<Contour> Place(List<Contour> paths, float scale = 1)
    {
        var placed = new List<Contour>();
        if (_shape.Count == 0)
            return placed;
        var verticesPerStamp = _shape.Sum(path => path.Count);
        var usedVertices = 0;
        var advance = (double)stamp.Advance * scale;
        var first = ((-(double)stamp.Phase % stamp.Advance + stamp.Advance) % stamp.Advance) * scale;
        foreach (var contour in paths)
        {
            var measure = new ContourMeasure(contour);
            if ((measure.Length - first) / advance > (MaximumPlacedVertices - usedVertices) / verticesPerStamp)
                throw new InvalidOperationException("The stamp effect exceeds the path vertex limit.");
            for (var distance = first; distance < measure.Length; distance += advance)
            {
                var sample = measure.At(distance);
                foreach (var shape in _shape)
                {
                    var transformed = Transform(shape, measure, distance, sample, scale);
                    usedVertices += transformed.Count;
                    if (usedVertices > MaximumPlacedVertices)
                        throw new InvalidOperationException("The stamp effect exceeds the path vertex limit.");
                    placed.Add(new(transformed, true));
                }
            }
        }
        return placed;
    }

    private PathD Transform(PathD shape, ContourMeasure measure, double distance, Sample sample, float scale)
    {
        var transformed = new PathD(shape.Count);
        if (stamp.Style == UiStrokeStampStyle.Morph)
        {
            var start = shape[0];
            transformed.Add(Morph(start));
            for (var i = 1; i <= shape.Count; i++)
            {
                var end = shape[i % shape.Count];
                AddQuadratic(transformed, transformed[^1], Morph(Interpolate(start, end, .5)), Morph(end));
                start = end;
            }
            return transformed;
        }
        foreach (var point in shape)
            transformed.Add(stamp.Style == UiStrokeStampStyle.Rotate ? sample.Transform(point.x * scale, point.y * scale)
                : new(sample.Position.x + point.x * scale, sample.Position.y + point.y * scale));
        return transformed;

        PointD Morph(PointD point) => measure.At(distance + point.x * scale).Transform(0, point.y * scale);
    }

    private readonly record struct Sample(PointD Position, double TangentX, double TangentY)
    {
        internal PointD Transform(double along, double normal) =>
            new(Position.x + along * TangentX - normal * TangentY, Position.y + along * TangentY + normal * TangentX);
    }

    private sealed class ContourMeasure
    {
        private readonly PathD _points;
        private readonly double[] _distances;

        internal ContourMeasure(Contour contour)
        {
            _points = new PathD(contour.Points.Count + 1);
            foreach (var point in contour.Points)
                AddPoint(_points, point);
            if (contour.Closed && _points.Count > 1)
                AddPoint(_points, _points[0]);
            _distances = new double[_points.Count];
            for (var index = 1; index < _points.Count; index++)
                _distances[index] = _distances[index - 1] + Distance(_points[index - 1], _points[index]);
        }

        internal double Length => _distances.Length == 0 ? 0 : _distances[^1];

        internal Sample At(double distance)
        {
            distance = Math.Clamp(distance, 0, Length);
            var found = Array.BinarySearch(_distances, distance);
            var end = Math.Clamp(found < 0 ? ~found : found + 1, 1, _points.Count - 1);
            var start = _points[end - 1];
            var finish = _points[end];
            var length = _distances[end] - _distances[end - 1];
            return new(Interpolate(start, finish, (distance - _distances[end - 1]) / length),
                (finish.x - start.x) / length, (finish.y - start.y) / length);
        }
    }
}
