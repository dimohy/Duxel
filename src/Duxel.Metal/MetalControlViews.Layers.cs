using System.Buffers;
using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Metal;

internal static unsafe partial class MetalNative
{
    [LibraryImport(Library)]
    internal static partial int dm_paint_layers(nint device, MetalControlViews.PaintLayer* items, int count, byte* alpha, int length);
}

internal sealed partial class MetalControlViews
{
    [StructLayout(LayoutKind.Sequential)]
    internal readonly record struct PaintLayer(float X, float Y, float Width, float Height, float Radius,
        uint Ink, int Offset, int MaskWidth, int MaskHeight, float ShadowRadius, float ShadowY, float ShadowOpacity, float ShadowSpread,
        float Opacity, float FillAlpha, int Circular, float StrokeWidth,
        float ClipX, float ClipY, float ClipWidth, float ClipHeight, int ExcludeClip);

    private readonly List<PaintLayer> _layers = [];
    private readonly ArrayBufferWriter<byte> _alpha = new();

    // Use device coordinates only for text that needs a nonlinear coverage
    // adjustment. A normal glyph or symbol remains a 1:1 upload from the atlas.
    internal static UiRect AppendMask(ArrayBufferWriter<byte> target, UiSvgRaster mask, UiPaintLayer layer,
        UiRect b, out int width, out int height)
    {
        var region = layer.Source;
        int x = (int)region.X, y = (int)region.Y;
        width = (int)region.Width;
        height = (int)region.Height;
        if (x < 0 || y < 0 || width <= 0 || height <= 0 || x > mask.Width - width || y > mask.Height - height)
            throw new InvalidOperationException("Layer mask exceeded its source image.");

        var pixels = mask.Pixels.Span;
        if (layer.MaskGain == 1 && layer.MaskBias == 0)
        {
            var alpha = target.GetSpan(checked(width * height));
            for (int j = 0; j < height; j++)
            {
                int row = ((y + j) * mask.Width + x) * 4 + 3;
                for (int i = 0; i < width; i++) alpha[j * width + i] = pixels[row + 4 * i];
            }
            target.Advance(width * height);
            return b;
        }

        // Interpolate at each device pixel center before applying gain. This
        // keeps the same edges as a scaled mask even when its origin lies
        // between pixels. Pixels outside the glyph are transparent, even in an atlas.
        float scale = layer.DeviceScale;
        int left = (int)MathF.Floor(b.X*scale), top = (int)MathF.Floor(b.Y*scale);
        int w = checked((int)MathF.Ceiling((b.X+b.Width)*scale)-left);
        int h = checked((int)MathF.Ceiling((b.Y+b.Height)*scale)-top);
        if (w <= 0 || h <= 0) throw new InvalidOperationException("Empty scaled mask.");
        var corrected = target.GetSpan(checked(w*h));
        float sx = width/(b.Width*scale), sy = height/(b.Height*scale);
        for (int j=0; j<h; j++)
        {
            float v = (j+top+.5f-b.Y*scale)*sy-.5f;
            int row = (int)MathF.Floor(v);
            float fy = v-row;
            for (int i=0; i<w; i++)
            {
                float u = (i+left+.5f-b.X*scale)*sx-.5f;
                int col = (int)MathF.Floor(u);
                float fx = u-col;
                float a = float.Lerp(Sample(col,row), Sample(col+1,row), fx);
                float btm = float.Lerp(Sample(col,row+1), Sample(col+1,row+1), fx);
                float coverage = float.Lerp(a,btm,fy)*layer.MaskGain + 255*layer.MaskBias;
                corrected[j*w+i] = (byte)Math.Clamp(MathF.Round(coverage),0,255);
            }
        }
        target.Advance(w*h);
        width = w;
        height = h;
        return new(left/scale,top/scale,w/scale,h/scale);

        byte Sample(int i, int j) => (uint)i < (uint)region.Width && (uint)j < (uint)region.Height
            ? mask.Pixels.Span[((y+j)*mask.Width+x+i)*4+3] : (byte)0;
    }

    private unsafe void PresentLayers(nint device, ReadOnlySpan<Placement> items)
    {
        // Planning, clipping and mask generation are managed. Only a changed
        // set of ink layers needs the native compositor.
        if (!OperatingSystem.IsMacOS())
            throw new PlatformNotSupportedException("Metal composition requires macOS.");

        _layers.Clear();
        _alpha.ResetWrittenCount();
        foreach (ref readonly var item in items)
        {
            if (item.Visual.Layers is not { } layer) continue;
            float dx = item.Bounds.X - item.Visual.Bounds.X, dy = item.Bounds.Y - item.Visual.Bounds.Y;
            int start = _layers.Count;
            for (; layer is not null; layer = layer.Below)
            {
                var b = layer.Bounds with { X = layer.Bounds.X+dx, Y = layer.Bounds.Y+dy };
                int offset = _alpha.WrittenCount, width = 0, height = 0;
                if (layer.Mask is { } mask)
                    b = AppendMask(_alpha, mask, layer, b, out width, out height);
                var clip = layer.CapsuleClip;
                _layers.Add(new(b.X, b.Y, b.Width, b.Height, layer.Radius, layer.Color.Rgba,
                    offset, width, height, layer.ShadowRadius, layer.ShadowY, layer.ShadowOpacity, layer.ShadowSpread,
                    layer.Opacity, layer.FillAlpha, layer.Circular ? 1 : 0, layer.StrokeWidth,
                    clip.Width > 0 ? clip.X-layer.Bounds.X : 0, clip.Height > 0 ? clip.Y-layer.Bounds.Y : 0,
                    clip.Width, clip.Height, layer.ExcludeClip ? 1 : 0));
            }
            _layers.Reverse(start, _layers.Count - start);
        }
        fixed (PaintLayer* layers = CollectionsMarshal.AsSpan(_layers))
        fixed (byte* alpha = _alpha.WrittenSpan)
            if (MetalNative.dm_paint_layers(device, layers, _layers.Count, alpha, _alpha.WrittenCount) != 1)
                throw new InvalidOperationException("Could not present Duxel composition layers.");
    }
}
