using System.Buffers;
using System.Numerics;

namespace Duxel.Core;

/// <summary>Reconstruction kernel for combining samples. Gaussian width is sigma,
/// Blackman–Harris width is the support radius. Both are in output pixels.</summary>
public enum UiPixelFilter : byte { Box, Gaussian, BlackmanHarris }

public sealed partial class UiOffscreenSurface
{
    /// <summary>Resolve with a separable Gaussian pixel filter in linear light. Thin features contribute
    /// across pixel boundaries. Only samples strictly inside the pixel determine its closest depth.
    /// The filter width is the standard deviation in output pixels.</summary>
    public void ResolveFiltered(UiOffscreenSurface source, float sigma = .6f, bool parallel = true)
        => Filter(source, default, default, null, UiPixelFilter.Gaussian, sigma, parallel);

    /// <summary>Combine scene-linear samples before exposure, tone mapping and quantization.
    /// Source supplies depth and coverage. The equally sized, row-major RGB plane supplies
    /// straight radiance, including bright values above 1. The thread-safe transform returns
    /// display RGB in [0,1] and runs once per covered output pixel.</summary>
    public void ResolveRadiance(UiOffscreenSurface source, ReadOnlyMemory<Vector3> radiance,
        Func<Vector3, Vector3> toDisplay, UiPixelFilter filter = UiPixelFilter.BlackmanHarris,
        float width = 1.5f, bool parallel = true)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(toDisplay);
        if (radiance.Length != source.Width * source.Height)
            throw new ArgumentException("Provide one radiance sample per source pixel.", nameof(radiance));
        Filter(source, radiance, default, toDisplay, filter, width, parallel);
    }

    /// <summary>Reconstruct a scene-linear or auxiliary plane before a multi-pixel pass.
    /// The surface receives depth and coverage. Uncovered samples produce a zero vector.</summary>
    public void ResolveLinear(UiOffscreenSurface source, ReadOnlyMemory<Vector3> samples, Memory<Vector3> output,
        UiPixelFilter filter, float width, bool parallel = true)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (samples.Length != source.Width * source.Height || output.Length != Width * Height ||
            samples.Span.Overlaps(output.Span))
            throw new ArgumentException("Use separate planes matching the sample and output sizes.");
        Filter(source, samples, output, null, filter, width, parallel);
    }

    private void Filter(UiOffscreenSurface source, ReadOnlyMemory<Vector3> radiance, Memory<Vector3> output,
        Func<Vector3, Vector3>? toDisplay,
        UiPixelFilter filter, float width, bool parallel)
    {
        ArgumentNullException.ThrowIfNull(source);
        int scale = source.Width / Width;
        if (scale is < 2 or > 8 || source.Width % Width != 0 || source.Height % Height != 0 ||
            source.Height / Height != scale)
            throw new ArgumentException("Use the same integer scale from 2 to 8 on both axes.", nameof(source));
        float radius = filter switch
        {
            UiPixelFilter.Box => .5f,
            UiPixelFilter.Gaussian when width is >= .25f and <= 1 => width * 3,
            UiPixelFilter.BlackmanHarris when width is >= .5f and <= 4 => width,
            UiPixelFilter.Gaussian or UiPixelFilter.BlackmanHarris => throw new ArgumentOutOfRangeException(nameof(width)),
            _ => throw new ArgumentOutOfRangeException(nameof(filter))
        };
        int bleed = (int)MathF.Ceiling((radius - .5f) * scale);
        int taps = scale + bleed * 2;
        var kernel = new float[taps];
        float sum = 0;
        for (int i = 0; i < taps; i++)
        {
            float d = (i + .5f - taps * .5f) / scale;
            if (MathF.Abs(d) > radius) continue;
            float theta = MathF.PI * d / radius;
            sum += kernel[i] = filter switch
            {
                UiPixelFilter.Box => 1,
                UiPixelFilter.Gaussian => MathF.Exp(-.5f * d * d / (width * width)),
                _ => .35875f + .48829f * MathF.Cos(theta) + .14128f * MathF.Cos(2 * theta)
                    + .01168f * MathF.Cos(3 * theta)
            };
        }
        for (int i = 0; i < taps; i++) kernel[i] /= sum;

        // Reuse horizontal results in a ring of rows. Each worker needs taps * Width values.
        int rows = Math.Max(32, (Height + 31) / 32);
        int bands = (Height + rows - 1) / rows;
        void Band(int index)
        {
            int first = index * rows, end = Math.Min(Height, first + rows);
            var buffer = ArrayPool<Vector4>.Shared.Rent(checked(Width * taps));
            try
            {
                int start = 0;
                var colors = source.Colors;
                var z = source.Depth;
                for (int y = first; y < end; y++)
                {
                    for (int j = y == first ? 0 : taps - scale; j < taps; ++j)
                    {
                        int line = Math.Clamp(y * scale - bleed + j, 0, source.Height - 1);
                        var input = colors.Slice(line * source.Width, source.Width);
                        var energy = radiance.IsEmpty ? default : radiance.Span.Slice(line * source.Width, source.Width);
                        var row = buffer.AsSpan((start + j) % taps * Width, Width);
                        for (int x = 0; x < Width; ++x)
                        {
                            Vector4 total = default;
                            for (int i = 0; i < taps; i++)
                            {
                                int u = Math.Clamp(x * scale - bleed + i, 0, input.Length - 1);
                                uint p = input[u].Rgba;
                                var linear = energy.IsEmpty ? UiSrgb.Decode(p) : energy[u];
                                total += new Vector4(linear, 1) * ((p >> 24) * kernel[i]);
                            }
                            row[x] = total;
                        }
                    }
                    var result = Colors.Slice(y * Width, Width);
                    var depth = Depth.Slice(y * Width, Width);
                    for (int x = 0; x < Width; ++x)
                    {
                        Vector4 total = default;
                        for (int j = 0; j < taps; ++j)
                            total += buffer[(start + j) % taps * Width + x] * kernel[j];
                        float nearest = 1;
                        for (int j = 0; j < scale; ++j)
                        for (int i = (y * scale + j) * source.Width + x * scale, last = i + scale; i < last; ++i)
                            if ((colors[i].Rgba >> 24) != 0) nearest = Math.Min(nearest, z[i]);
                        depth[x] = nearest;
                        byte alpha = (byte)MathF.Round(total.W);
                        if (!output.IsEmpty)
                        {
                            output.Span[y * Width + x] = alpha == 0 ? Vector3.Zero :
                                new Vector3(total.X, total.Y, total.Z) / total.W;
                            result[x] = new(0, 0, 0, alpha);
                            continue;
                        }
                        if (alpha == 0) { result[x] = default; continue; }
                        total /= total.W;
                        result[x] = toDisplay == null
                            ? new(UiSrgb.Encode(total.X), UiSrgb.Encode(total.Y), UiSrgb.Encode(total.Z), alpha)
                            : Pack(new(toDisplay(new(total.X, total.Y, total.Z)), alpha / 255f));
                    }
                    start = (start + scale) % taps;
                }
            }
            finally { ArrayPool<Vector4>.Shared.Return(buffer); }
        }
        if (parallel && !OperatingSystem.IsBrowser() && Environment.ProcessorCount > 1 && bands > 1)
            Parallel.For(0, bands, Band);
        else for (int i = 0; i < bands; i++) Band(i);
    }
}