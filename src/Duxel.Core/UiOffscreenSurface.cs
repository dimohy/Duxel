using System.Numerics;
using System.Runtime.InteropServices;

namespace Duxel.Core;

/// <summary>A borrowed view of an RGBA8 raster and normalized device depths. The owner may reuse both planes after the call.</summary>
public readonly ref struct UiSurfaceView
{
    private readonly UiOffscreenSurface _surface;
    internal UiSurfaceView(UiOffscreenSurface surface) => _surface = surface;
    public int Width => _surface.Width;
    public int Height => _surface.Height;
    public int Stride => _surface.Stride;
    public ReadOnlySpan<byte> RgbaPixels => _surface.RgbaPixels;
    public ReadOnlySpan<UiColor> Colors => _surface.Colors;
    public ReadOnlySpan<float> Depth => _surface.Depth;
    public UiImageData Snapshot() => new(Width, Height, RgbaPixels.ToArray());
}

/// <summary>Write one complete scan line. Source coordinates start at the top left. Passes may run on multiple threads.</summary>
public delegate void UiSurfacePass(UiSurfaceView first, UiSurfaceView second, double seconds, float mix,
    int y, Span<UiColor> colors, Span<float> depth);

/// <summary>Window-independent CPU render target. Each pixel is straight RGBA8 followed by a separate depth value, near 0 to far 1.</summary>
public sealed partial class UiOffscreenSurface
{
    private readonly byte[] _rgba;
    private readonly float[] _depth;
    public int Width { get; }
    public int Height { get; }
    public int Stride => Width * 4;
    public Span<byte> RgbaPixels => _rgba;
    public Span<UiColor> Colors => MemoryMarshal.Cast<byte, UiColor>(_rgba.AsSpan());
    public Span<float> Depth => _depth;
    public UiSurfaceView View => new(this);

    public UiOffscreenSurface(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (!BitConverter.IsLittleEndian) throw new PlatformNotSupportedException("Expected little-endian RGBA.");
        Width = width;
        Height = height;
        _rgba = new byte[checked(width * height * 4)];
        _depth = new float[width * height];
        Array.Fill(_depth, 1f);
    }

    public void Clear(UiColor color, float depth = 1)
    {
        if (!(depth >= 0 && depth <= 1)) throw new ArgumentOutOfRangeException(nameof(depth));
        Colors.Fill(color);
        Depth.Fill(depth);
    }

    /// <summary>Run a two-input transition or a one-input filter (supply the same source twice) into separate storage.</summary>
    public void Composite(UiOffscreenSurface first, UiOffscreenSurface second, double seconds, float mix,
        UiSurfacePass pass, bool parallel = true)
    {
        ArgumentNullException.ThrowIfNull(pass);
        CheckSource(first);
        CheckSource(second);
        if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (!(mix >= 0 && mix <= 1)) throw new ArgumentOutOfRangeException(nameof(mix));
        void Row(int y) => pass(first.View, second.View, seconds, mix, y,
            Colors.Slice(y * Width, Width), Depth.Slice(y * Width, Width));

        if (parallel && !OperatingSystem.IsBrowser() && Environment.ProcessorCount > 1 && _depth.Length >= 65536)
            Parallel.For(0, Height, Row);
        else
            for (int y = 0; y < Height; y++) Row(y);
    }

    private void CheckSource(UiOffscreenSurface source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source == this || source.Width != Width || source.Height != Height)
            throw new ArgumentException("Use a separate source of the same size as the destination.", nameof(source));
    }

    public static Vector4 Unpack(UiColor color)
    {
        var c = color.Rgba;
        return new Vector4(c & 255, (c >> 8) & 255, (c >> 16) & 255, c >> 24) / 255;
    }

    public static UiColor Pack(Vector4 rgba)
    {
        var v = Vector4.Clamp(rgba, Vector4.Zero, Vector4.One) * 255 + new Vector4(.5f);
        return new UiColor((byte)v.X, (byte)v.Y, (byte)v.Z, (byte)v.W);
    }

    /// <summary>Interpolate straight, opaque scene colors and their depth planes.</summary>
    public static void Dissolve(UiSurfaceView a, UiSurfaceView b, double seconds, float mix,
        int y, Span<UiColor> colors, Span<float> depth)
    {
        var offset = y * a.Width;
        var left = a.Colors.Slice(offset, colors.Length);
        var right = b.Colors.Slice(offset, colors.Length);
        var z0 = a.Depth.Slice(offset, colors.Length);
        var z1 = b.Depth.Slice(offset, colors.Length);
        for (int i = 0; i < colors.Length; ++i)
        {
            colors[i] = Pack(Vector4.Lerp(Unpack(left[i]), Unpack(right[i]), mix));
            depth[i] = z0[i] + (z1[i] - z0[i]) * mix;
        }
    }
}
