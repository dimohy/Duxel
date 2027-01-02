using System.Buffers;
using System.Runtime.InteropServices;
using Duxel.Core;
using static Duxel.MacOS.App.MacNative;

namespace Duxel.MacOS.App;

internal sealed unsafe partial class MacTextBackend : IPlatformTextBackend, IPlatformTextLayoutBackend, IPlatformControlInkBackend,
    IPlatformFontMetricsBackend, IPlatformFontVariantBackend, IPlatformGlyphBitmapRasterizer, IPlatformVectorTextBackend
{
    // Core Text owns the local system face and script fallback. Only the atlas needs a file.
    internal const string SystemFace = "/System/Library/Fonts/SFNS.ttf";
    internal static readonly UiTypographyFonts Fonts = new(SystemFace, "system:semibold", "system:bold")
    {
        Medium = "system:medium", Italic = "system:italic", Monospace = "system:mono"
    };
    internal static readonly MacTextBackend Shared = new();
    public ulong TextLayoutVersion => 0;
    public string CacheKeyTag => "macos-coretext-gray-v2";

    public string GetFontVariantResource(string fontResource, PlatformFontSimulation simulation)
    {
        if ((simulation & ~PlatformFontSimulation.BoldOblique) != 0)
            throw new ArgumentOutOfRangeException(nameof(simulation));
        var (face, current) = Resolve(fontResource);
        return (current | (int)simulation) == 0 ? face : $"dx-font:{current | (int)simulation}:{face}";
    }

    private static (string Face, int Style) Resolve(string resource) =>
        resource.StartsWith("dx-font:", StringComparison.Ordinal) && resource.Length > 10 && resource[9] == ':'
            ? (resource[10..], resource[8] - '0') : (resource, 0);

    private static Text Layout(in PlatformTextMeasureRequest request, bool draw, bool vector = false, byte tone = 0)
    {
        var mode = vector ? TextMode.Outline : !draw ? TextMode.Measure : (tone & 1) == 0 ? TextMode.LightInk : TextMode.DarkInk;
        var (font, style) = Resolve(request.FontPath);
        var fallback = request.SecondaryFontPath is { } name ? Resolve(name).Face : null;
        fixed (char* p = request.Text)
        {
            if (dx_text(font, fallback, style, p, request.Text.Length, request.FontSize, request.LetterSpacing,
                    request.RightToLeft ? 1 : 0, mode, ((sbyte)tone >> 1) / 64f, out var text) == 0)
                throw new InvalidOperationException($"Core Text could not shape '{font}' at {request.FontSize} pixels.");
            return text;
        }
    }

    public bool TryGetFontMetrics(string fontPath, float fontSize, out PlatformFontMetrics metrics)
    {
        var t = Layout(new(fontPath, null, string.Empty, fontSize), false);
        metrics = new(t.Ascent, t.Descent, t.Leading)
        {
            Underline = new(t.Underline, t.Thickness), LineThrough = new(-t.Ascent * .36f, t.Thickness)
        };
        return true;
    }

    public bool TryMeasure(in PlatformTextMeasureRequest request, out PlatformTextMeasureResult result)
    {
        var t = Layout(request, false);
        result = new(t.Width, t.Height, t.Baseline);
        return true;
    }

    public bool TryLayout(in PlatformTextMeasureRequest request, out PlatformTextLayoutResult result)
    {
        var t = Layout(request, false);
        result = new(t.Width, t.Height, t.Baseline, t.Ascent, t.Advance) { OriginX = t.OriginX };
        return true;
    }

    // Core Text smooths dark ink over a light background differently from
    // light ink over a dark background. Only the raster cache varies by tone.
    public byte GetRasterTone(UiColor foreground)
    {
        var rgb = foreground.Rgba;
        var luminance = 54 * (rgb & 255) + 183 * ((rgb >> 8) & 255) + 19 * ((rgb >> 16) & 255);
        return luminance < 128 * 256 ? (byte)1 : (byte)0;
    }

    // Keep the foreground in bit zero and the signed 1/64-pixel
    // difference from the snapped origin in the remaining seven bits.
    public byte GetRasterVariant(UiColor foreground, float offsetX) =>
        unchecked((byte)(((int)MathF.Round(offsetX * 64) << 1) | GetRasterTone(foreground)));

    public bool TryRasterize(in PlatformTextRasterizeRequest request, out PlatformTextRasterizeResult result) =>
        TryRasterize(request, 0, out result);

    public bool TryRasterize(in PlatformTextRasterizeRequest request, byte tone, out PlatformTextRasterizeResult result) =>
        TryRasterizeControl(request, tone, 255, out result);

    public bool TryRasterizeControl(in PlatformTextRasterizeRequest request, byte tone, ushort coverage,
        out PlatformTextRasterizeResult result)
    {
        var t = Layout(new(request.FontPath, request.SecondaryFontPath, request.Text, request.FontSize)
            { LetterSpacing = request.LetterSpacing, RightToLeft = request.RightToLeft }, true, tone: tone);
        IMemoryOwner<byte>? owner = null;
        try
        {
            // Live counters frequently miss the text cache. Keep the storage
            // leased until the atlas copy or the texture upload has finished.
            var alpha = new ReadOnlySpan<byte>(t.Pixels, checked(t.Width * t.Height));
            var bytes = checked(alpha.Length * 4);
            var pixels = Memory<byte>.Empty;
            if (bytes != 0)
            {
                owner = MemoryPool<byte>.Shared.Rent(bytes);
                pixels = owner.Memory[..bytes];
                WriteMask(alpha, MemoryMarshal.Cast<byte, uint>(pixels.Span), coverage);
            }
            result = new(t.Width, t.Height, pixels, t.Baseline, t.Ascent, t.Advance)
                { OriginX = t.OriginX, PixelOwner = owner };
            owner = null;
            return true;
        }
        finally
        {
            owner?.Dispose();
            dx_free(t.Pixels);
        }
    }

    private static void WriteMask(ReadOnlySpan<byte> alpha, Span<uint> rgba, ushort coverage)
    {
        // On both macOS architectures a little-endian RGBA word has alpha in its high byte.
        const uint white = 0x00ff_ffff;
        if (coverage == 255)
        {
            for (int i = 0; i < alpha.Length; i++)
                rgba[i] = white | ((uint)alpha[i] << 24);
            return;
        }
        // Round fractional control ink up before compositing the background.
        int bias = coverage > 255 ? 127 : 254;
        for (int i = 0; i < alpha.Length; i++)
            rgba[i] = white | ((uint)Math.Min(255, (alpha[i] * coverage + bias) / 255) << 24);
    }

    public bool TryRasterize(string fontPath, int codepoint, int glyphIndex, int fontSize, int oversample,
        float sourceScale, float renderScale, out GlyphRasterizationResult result)
    {
        if (oversample is < 1 or > 8 || glyphIndex <= 0) throw new ArgumentException("Invalid atlas glyph or oversampling.");
        var t = Layout(new(fontPath, null, char.ConvertFromUtf32(codepoint), fontSize * sourceScale * oversample), true);
        try
        {
            int w = (t.Width + oversample - 1) / oversample, h = (t.Height + oversample - 1) / oversample;
            byte[] alpha = new byte[checked(w * h)];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int sum = 0;
                for (int j = y * oversample; j < Math.Min((y + 1) * oversample, t.Height); j++)
                for (int i = x * oversample; i < Math.Min((x + 1) * oversample, t.Width); i++)
                    sum += t.Pixels[j * t.Width + i];
                alpha[y*w+x] = (byte)((sum + oversample*oversample/2) / (oversample*oversample));
            }
            result = new(w, h, alpha, true, t.OriginX / oversample, -t.Baseline / oversample, t.Advance / oversample);
            return true;
        }
        finally { dx_free(t.Pixels); }
    }
}
