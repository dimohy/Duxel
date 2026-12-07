using System.Buffers;

namespace Duxel.Core;

internal sealed partial class UiShadowRasterSource
{
    private UiSvgRaster RasterizeContour()
    {
        var count = checked(Width * Height);
        var pool = ArrayPool<float>.Shared;
        var body = pool.Rent(count);
        var first = pool.Rent(count);
        var second = _options.Second.Visible ? pool.Rent(count) : null;
        var scratch = pool.Rent(count);
        try
        {
            RasterizeOutline(default, body.AsSpan(0, count));
            RasterizeLayer(_options.First, first.AsSpan(0, count), scratch);
            if (second is not null)
                RasterizeLayer(_options.Second, second.AsSpan(0, count), scratch);

            var pixels = new byte[checked(count * 4)];
            for (var index = 0; index < count; index++)
            {
                var front = first[index];
                var rear = (second?[index] ?? 0) * (1 - front);
                var coverage = front + rear;
                var alpha = (byte)Math.Clamp(MathF.Round(coverage * (1 - body[index]) * 255), 0, 255);
                if (alpha == 0)
                    continue;
                var offset = index * 4;
                for (var channel = 0; channel < 3; channel++)
                {
                    var one = (_options.First.Color.Rgba >> (channel * 8)) & 255;
                    var two = (_options.Second.Color.Rgba >> (channel * 8)) & 255;
                    pixels[offset + channel] = (byte)Math.Clamp(MathF.Round((one * front + two * rear) / coverage), 0, 255);
                }
                pixels[offset + 3] = alpha;
            }
            return new(Width, Height, pixels);
        }
        finally
        {
            pool.Return(body);
            pool.Return(first);
            if (second is not null)
                pool.Return(second);
            pool.Return(scratch);
        }
    }

    private void RasterizeOutline(UiVector2 offset, Span<float> coverage)
    {
        coverage.Clear();
        var vertices = _polygon is { } polygon ? polygon.Vertices : default;
        Span<float> intersections = vertices.Length <= UiPolygon.MaximumVertices
            ? stackalloc float[vertices.Length] : new float[vertices.Length];
        const int rowSamples = 4;
        var originX = offset.X - _paint.X;
        for (var y = 0; y < Height; y++)
        {
            for (var sample = 0; sample < rowSamples; sample++)
            {
                var localY = (y + (sample + .5f) / rowSamples) / _resolution + _paint.Y - offset.Y;
                if (localY < 0 || localY > _body.Y)
                    continue;
                var row = coverage.Slice(y * Width, Width);
                if (_corners is { } corners)
                {
                    var (left, right) = corners.RowInsets(localY, _body.Y);
                    AddSpan(row, (originX + left) * _resolution, (originX + _body.X - right) * _resolution, rowSamples);
                    continue;
                }
                var py = localY / _body.Y;
                var count = 0;
                for (var index = 0; index < vertices.Length; index++)
                {
                    var first = _polygon!.PreviousVertex(index);
                    var last = vertices[index];
                    if ((first.Y > py) != (last.Y > py))
                    {
                        var x = first.X + (last.X - first.X) * (py - first.Y) / (last.Y - first.Y);
                        intersections[count++] = (originX + x * _body.X) * _resolution;
                    }
                }
                intersections[..count].Sort();
                for (var pair = 0; pair + 1 < count; pair += 2)
                    AddSpan(row, intersections[pair], intersections[pair + 1], rowSamples);
            }
        }
    }

    private static void AddSpan(Span<float> row, float start, float end, int rowSamples)
    {
        var left = Math.Clamp(start, 0, row.Length);
        var right = Math.Clamp(end, 0, row.Length);
        for (var x = (int)left; x < right; x++)
            row[x] += (MathF.Min(right, x + 1) - MathF.Max(left, x)) / rowSamples;
    }

    private void RasterizeLayer(UiShadowLayer layer, Span<float> pixels, Span<float> scratch)
    {
        if (!layer.Visible)
        {
            pixels.Clear();
            return;
        }
        RasterizeOutline(layer.Offset, pixels);
        var sigma = layer.BlurRadius * _resolution * .5;
        // Three separable box passes approximate a Gaussian using constant work per pixel.
        const int passes = 3;
        var ideal = Math.Sqrt(12 * sigma * sigma / passes + 1);
        var lower = (int)Math.Floor(ideal) | 1;
        if (lower > ideal)
            lower -= 2;
        var smallPasses = (int)Math.Round((12 * sigma * sigma - passes * (lower * (double)lower + 4 * lower + 3)) / (-4 * lower - 4));
        for (var pass = 0; pass < passes; pass++)
        {
            var radius = (pass < smallPasses ? lower : lower + 2) / 2;
            if (radius == 0)
                continue;
            BoxBlur(pixels, scratch, Width, Height, 1, Width, radius);
            BoxBlur(scratch, pixels, Height, Width, Width, 1, radius);
        }
        var opacity = (layer.Color.Rgba >> 24) / 255f * layer.Opacity;
        for (var index = 0; index < pixels.Length; index++)
            pixels[index] = Math.Clamp(pixels[index], 0, 1) * opacity;
    }

    private static void BoxBlur(ReadOnlySpan<float> source, Span<float> destination, int length, int lines,
        int pixelStride, int lineStride, int radius)
    {
        var average = 1f / (radius * 2 + 1);
        for (var line = 0; line < lines; line++)
        {
            var start = line * lineStride;
            var sum = 0f;
            for (var x = 0; x <= radius && x < length; x++)
                sum += source[start + x * pixelStride];
            for (var x = 0; x < length; x++)
            {
                destination[start + x * pixelStride] = sum * average;
                var leaving = x - radius;
                var entering = x + radius + 1;
                if (leaving >= 0)
                    sum -= source[start + leaving * pixelStride];
                if (entering < length)
                    sum += source[start + entering * pixelStride];
            }
        }
    }
}
