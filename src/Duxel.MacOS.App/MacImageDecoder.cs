using Duxel.Core;
using static Duxel.MacOS.App.MacNative;

namespace Duxel.MacOS.App;

/// <summary>Uses Image I/O to decode local images into straight RGBA8.</summary>
public sealed unsafe class MacImageDecoder : IUiImageDecoder
{
    public static MacImageDecoder Shared { get; } = new();

    public bool CanDecode(string path) => Path.GetExtension(path).ToLowerInvariant()
        is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp" or ".tif" or ".tiff" or ".heic" or ".icns" or ".ico";

    public UiImageData Decode(string path)
    {
        if (dx_image(Path.GetFullPath(path), out int width, out int height, out var ptr) == 0)
            throw new InvalidDataException($"Image I/O could not decode {path}.");
        try
        {
            var pixels = new ReadOnlySpan<byte>(ptr, checked(width * height * 4)).ToArray();
            for (int i = 0; i < pixels.Length; i += 4)
            {
                int alpha = pixels[i + 3];
                if (alpha is 0 or 255) continue;
                for (int j = i; j < i + 3; j++)
                    pixels[j] = (byte)Math.Min(255, (pixels[j] * 255 + alpha / 2) / alpha);
            }
            return new(width, height, pixels);
        }
        finally { dx_free(ptr); }
    }
}
