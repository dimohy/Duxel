using System.Buffers;
using Duxel.Core;

namespace Duxel.Material3;

internal static class MaterialLoadingMorph
{
    private const int CoordinatesPerCubic = 8;
    private const int CoordinatesPerPair = 2 * CoordinatesPerCubic;
    private const int MaxPiecesPerCubic = 16;

    internal static void Paint(UiControlContext context, UiVector2 center, ReadOnlySpan<float> geometry,
        float progress, float rotation, float size, UiColor color, bool checkRadial = false)
    {
        if (!context.IsPresentationPass)
            return;
        var capacity = geometry.Length / CoordinatesPerPair * MaxPiecesPerCubic;
        UiVector2[]? rented = null;
        Span<UiVector2> outline = capacity <= 1024
            ? stackalloc UiVector2[capacity] : (rented = ArrayPool<UiVector2>.Shared.Rent(capacity));
        try
        {
            outline = outline[..WriteContour(outline, geometry, progress, rotation, size, center)];
            if (!checkRadial || HasRadialCenter(outline, center))
                context.RadialPolygon(center, outline, color);
            else
                context.ConcavePolygon(outline, color);
        }
        finally
        {
            if (rented is not null)
                ArrayPool<UiVector2>.Shared.Return(rented);
        }
    }

    internal static int WriteContour(Span<UiVector2> outline, ReadOnlySpan<float> geometry, float progress,
        float rotation, float size, UiVector2 center)
    {
        var count = 0;
        var minX = float.PositiveInfinity;
        var minY = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var maxY = float.NegativeInfinity;
        Span<float> cubic = stackalloc float[CoordinatesPerCubic];
        var error = MathF.Min(.0006f, .05f / size);
        for (var pair = 0; pair < geometry.Length; pair += CoordinatesPerPair)
        {
            for (var coordinate = 0; coordinate < CoordinatesPerCubic; coordinate++)
            {
                var from = geometry[pair + coordinate];
                var to = geometry[pair + CoordinatesPerCubic + coordinate];
                cubic[coordinate] = from * (1 - progress) + to * progress;
            }

            for (var coordinate = 0; coordinate < CoordinatesPerCubic; coordinate += 2)
            {
                var x = cubic[coordinate];
                var y = cubic[coordinate + 1];
                minX = MathF.Min(minX, x);
                minY = MathF.Min(minY, y);
                maxX = MathF.Max(maxX, x);
                maxY = MathF.Max(maxY, y);
            }

            var pieces = SegmentCount(cubic, error);
            for (var segment = 0; segment < pieces; segment++)
            {
                var t = (float)segment / pieces;
                var u = 1 - t;
                var start = u * u * u;
                var first = 3 * t * u * u;
                var second = 3 * t * t * u;
                var end = t * t * t;
                var point = new UiVector2(cubic[0] * start + cubic[2] * first + cubic[4] * second + cubic[6] * end,
                    cubic[1] * start + cubic[3] * first + cubic[5] * second + cubic[7] * end);
                if (count == 0 || outline[count - 1] != point)
                    outline[count++] = point;
            }
        }
        if (count > 1 && outline[0] == outline[count - 1])
            count--;

        var (sin, cos) = MathF.SinCos(rotation);
        var offsetX = (minX + maxX) / 2;
        var offsetY = (minY + maxY) / 2;
        for (var i = 0; i < count; i++)
        {
            var x = outline[i].X - offsetX;
            var y = outline[i].Y - offsetY;
            outline[i] = new(center.X + (x * cos - y * sin) * size, center.Y + (x * sin + y * cos) * size);
        }
        return count;
    }

    private static bool HasRadialCenter(ReadOnlySpan<UiVector2> outline, UiVector2 center)
    {
        if (outline.IsEmpty)
            return true;
        var a = outline[^1];
        foreach (var b in outline)
        {
            if ((a.X - center.X) * (b.Y - center.Y) < (a.Y - center.Y) * (b.X - center.X))
                return false;
            a = b;
        }
        return true;
    }

    private static int SegmentCount(ReadOnlySpan<float> cubic, float error)
    {
        // The maximum second difference bounds deviation from each line segment.
        var bend = MathF.Max(MathF.Max(MathF.Abs(cubic[0] - 2 * cubic[2] + cubic[4]),
                MathF.Abs(cubic[2] - 2 * cubic[4] + cubic[6])),
            MathF.Max(MathF.Abs(cubic[1] - 2 * cubic[3] + cubic[5]),
                MathF.Abs(cubic[3] - 2 * cubic[5] + cubic[7])));
        var pieces = MathF.Ceiling(MathF.Sqrt(.75f * bend / error));
        return (int)Math.Clamp(pieces, 1, MaxPiecesPerCubic);
    }
}
