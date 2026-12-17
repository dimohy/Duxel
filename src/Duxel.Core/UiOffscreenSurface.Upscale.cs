using System.Numerics;
using System.Runtime.InteropServices;

namespace Duxel.Core;

public sealed partial class UiOffscreenSurface
{
    /// <summary>Fill this surface from a smaller or same-size straight RGBA8 image. Sample pixel
    /// centers with bilinear filtering in premultiplied linear light and clamp to edge texels.
    /// The input has no depth plane, so all destination depths are reset to 1.</summary>
    public void Upscale(UiImageData source, bool parallel = true)
    {
        int w = source.Width, h = source.Height;
        if (w < 1 || h < 1 || w > Width || h > Height || source.RgbaPixels?.Length != w * h * 4)
            throw new ArgumentException("Use a complete RGBA8 image no larger than the destination.", nameof(source));

        if (w == Width && h == Height)
        {
            source.RgbaPixels.CopyTo(_rgba, 0);
            Depth.Fill(1);
            return;
        }

        static Vector4 Texel(uint color)
        {
            float alpha = color >> 24;
            return new(UiSrgb.Decode(color) * alpha, alpha);
        }

        static double Center(int pixel, int size, int target) =>
            Math.Clamp((pixel + .5) * size / target - .5, 0, size - 1);

        void Row(int y)
        {
            var src = MemoryMarshal.Cast<byte, uint>(source.RgbaPixels.AsSpan());
            var row = Colors.Slice(y * Width, Width);
            double v = Center(y, h, Height);
            int a = (int)v, b = Math.Min(a + 1, h - 1);
            var top = src.Slice(a * w, w);
            var bottom = src.Slice(b * w, w);
            for (int x = 0; x < row.Length; x++)
            {
                double u = Center(x, w, Width);
                int i = (int)u, j = Math.Min(i + 1, w - 1);
                float fx = (float)(u - i);
                Vector4 p = Vector4.Lerp(Vector4.Lerp(Texel(top[i]), Texel(top[j]), fx),
                    Vector4.Lerp(Texel(bottom[i]), Texel(bottom[j]), fx), (float)(v - a));
                int alpha = Math.Clamp((int)(p.W + .5f), 0, 255);
                row[x] = alpha == 0 ? default : new(UiSrgb.Encode(p.X / p.W), UiSrgb.Encode(p.Y / p.W),
                    UiSrgb.Encode(p.Z / p.W), (byte)alpha);
            }
        }
        if (parallel && !OperatingSystem.IsBrowser() && Environment.ProcessorCount > 1 && Width * Height >= 65536)
            Parallel.For(0, Height, Row);
        else
            for (int y = 0; y < Height; y++) Row(y);
        Depth.Fill(1);
    }
}
