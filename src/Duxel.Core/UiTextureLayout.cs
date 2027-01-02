using System.Numerics;
using System.Runtime.InteropServices;

namespace Duxel.Core;

/// <summary>Tightly packed, single-level texture payloads. Dimensions and region offsets are in texels.</summary>
public static class UiTextureLayout
{
    // A partial upload cannot prove opacity for the rest of the image.
    internal static bool IsOpaqueRgba8(in UiTextureUpdate update)
    {
        if (update.Format != UiTextureFormat.Rgba8Unorm || !update.CoversEntireTexture ||
            update.RgbaPixels.IsEmpty || update.RgbaPixels.Length != (long)update.Width * update.Height * 4)
            return false;
        var pixels = update.RgbaPixels.Span;
        var index = 0;
        if (Vector.IsHardwareAccelerated)
        {
            var rgba = MemoryMarshal.Cast<byte, uint>(pixels);
            var opaque = new Vector<uint>(BitConverter.IsLittleEndian ? 0xff000000u : 0x000000ffu);
            var width = Vector<uint>.Count;
            for (; index <= rgba.Length - width; index += width)
            {
                var values = new Vector<uint>(rgba[index..]);
                if (!Vector.EqualsAll(values & opaque, opaque))
                    return false;
            }
        }

        for (var alpha = index * 4 + 3; alpha < pixels.Length; alpha += 4)
            if (pixels[alpha] != byte.MaxValue)
                return false;
        return true;
    }

    public static bool IsBlockCompressed(this UiTextureFormat format) =>
        format is >= UiTextureFormat.Bc1RgbUnorm and <= UiTextureFormat.Bc7Srgb
            or >= UiTextureFormat.Astc4x4Unorm and <= UiTextureFormat.EacRg11Unorm;

    public static int BlockBytes(this UiTextureFormat format) => format switch
    {
        UiTextureFormat.Bc1RgbUnorm or UiTextureFormat.Bc1RgbSrgb
            or UiTextureFormat.Etc2RgbUnorm or UiTextureFormat.Etc2RgbSrgb => 8,
        UiTextureFormat.Bc5Unorm or UiTextureFormat.Bc7Unorm or UiTextureFormat.Bc7Srgb
            or UiTextureFormat.Astc4x4Unorm or UiTextureFormat.Astc4x4Srgb
            or UiTextureFormat.Etc2RgbaUnorm or UiTextureFormat.Etc2RgbaSrgb or UiTextureFormat.EacRg11Unorm => 16,
        UiTextureFormat.Rgba8Unorm or UiTextureFormat.Rgba8Srgb => 4,
        UiTextureFormat.R8CoverageUnorm or UiTextureFormat.R8GlyphAlpha => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(format))
    };

    public static int ByteCount(this UiTextureFormat format, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (format.IsBlockCompressed())
        {
            width = 1 + (width - 1) / 4;
            height = 1 + (height - 1) / 4;
        }
        return checked(width * height * format.BlockBytes());
    }

    /// <summary>Restore the original white-on-transparent RGBA atlas before linear filtering.</summary>
    public static byte[] ExpandGlyphAlpha(ReadOnlySpan<byte> alpha)
    {
        var pixels = new byte[checked(alpha.Length * 4)];
        for (int i = 0; i < alpha.Length; i++)
        {
            if (alpha[i] == 0) continue;
            pixels[4 * i] = pixels[4 * i + 1] = pixels[4 * i + 2] = 255;
            pixels[4 * i + 3] = alpha[i];
        }
        return pixels;
    }

    /// <summary>Compressed updates must begin at block boundaries. Only the right and bottom edges may end inside a block.</summary>
    public static void ValidateBlockUpdate(in UiTextureUpdate update)
    {
        int w = update.EffectiveRegionWidth, h = update.EffectiveRegionHeight;
        if (!update.Format.IsBlockCompressed() || update.Kind is not (UiTextureUpdateKind.Create or UiTextureUpdateKind.Update)
            || !update.IsColorImage || update.RegionWidth < 0 || update.RegionHeight < 0
            || update.Width <= 0 || update.Height <= 0 || update.X < 0 || update.Y < 0
            || update.X > update.Width - w || update.Y > update.Height - h
            || (update.Kind == UiTextureUpdateKind.Create && !update.CoversEntireTexture)
            || ((update.X | update.Y) & 3) != 0
            || ((w & 3) != 0 && update.X != update.Width - w)
            || ((h & 3) != 0 && update.Y != update.Height - h)
            || update.RgbaPixels.Length != update.Format.ByteCount(w, h))
            throw new ArgumentException("Expected complete, tightly packed 4×4 blocks for a color image.", nameof(update));
    }
}
