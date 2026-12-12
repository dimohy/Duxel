using System.Buffers;

namespace Duxel.Core;

internal sealed partial class UiShadowRasterSource
{
    private void RasterizePenumbra(UiShadowLayer layer, Span<float> mask, Span<float> scratch)
    {
        var pool = ArrayPool<float>.Shared;
        var outer = pool.Rent(mask.Length);
        var row = pool.Rent(Width);
        var locations = ArrayPool<int>.Shared.Rent(Width);
        var boundaries = ArrayPool<double>.Shared.Rent(Width + 1);
        try
        {
            DistanceToMask(mask, scratch, outer, row, locations, boundaries, inside: true);
            var inner = scratch[..mask.Length];
            DistanceToMask(mask, inner, inner, row, locations, boundaries, inside: false);
            var opacity = (layer.Color.Rgba >> 24) / 255f * layer.Opacity;
            for (var i = 0; i < mask.Length; i++)
            {
                var coverage = mask[i];
                // Partial pixel coverage locates the edge below the resolution of the distance grid.
                var distance = coverage <= 0 ? MathF.Sqrt(outer[i]) - .5f
                    : coverage >= 1 ? .5f - MathF.Sqrt(inner[i]) : .5f - coverage;
                mask[i] = (float)UiAndroidElevationShadow.PenumbraCoverage(distance / _resolution, layer) * opacity;
            }
        }
        finally
        {
            pool.Return(outer);
            pool.Return(row);
            ArrayPool<int>.Shared.Return(locations);
            ArrayPool<double>.Shared.Return(boundaries);
        }
    }

    // A vertical nearest-site pass followed by the lower envelope of horizontal parabolas
    // gives squared Euclidean distances in linear time, independent of polygon vertex count.
    private void DistanceToMask(ReadOnlySpan<float> mask, Span<float> vertical, Span<float> result,
        Span<float> row, Span<int> locations, Span<double> boundaries, bool inside)
    {
        for (var x = 0; x < Width; x++)
        {
            var last = int.MinValue;
            for (var y = 0; y < Height; y++)
            {
                var index = y * Width + x;
                if ((mask[index] >= .5f) == inside)
                    last = y;
                vertical[index] = last == int.MinValue ? float.PositiveInfinity : Squared(y - last);
            }
            last = int.MaxValue;
            for (var y = Height - 1; y >= 0; y--)
            {
                var index = y * Width + x;
                if ((mask[index] >= .5f) == inside)
                    last = y;
                if (last != int.MaxValue)
                    vertical[index] = MathF.Min(vertical[index], Squared(last - y));
            }
        }
        for (var y = 0; y < Height; y++)
        {
            var start = y * Width;
            vertical.Slice(start, Width).CopyTo(row);
            var last = -1;
            for (var x = 0; x < Width; x++)
            {
                if (float.IsPositiveInfinity(row[x]))
                    continue;
                var cut = double.NegativeInfinity;
                while (last >= 0)
                {
                    var previous = locations[last];
                    cut = ((double)row[x] - row[previous] + ((double)x + previous) * (x - previous)) / (2 * (x - previous));
                    if (cut > boundaries[last])
                        break;
                    last--;
                }
                boundaries[++last] = last == 0 ? double.NegativeInfinity : cut;
                locations[last] = x;
            }
            var destination = result.Slice(start, Width);
            if (last < 0)
            {
                destination.Fill(float.PositiveInfinity);
                continue;
            }
            boundaries[last + 1] = double.PositiveInfinity;
            var nearest = 0;
            for (var x = 0; x < Width; x++)
            {
                while (boundaries[nearest + 1] < x)
                    nearest++;
                var site = locations[nearest];
                destination[x] = Squared(x - site) + row[site];
            }
        }
    }

    private static float Squared(int value) => value * (float)value;
}
