using System.Security.Cryptography;
using Duxel.Core;
using Duxel.MacOS.App;

namespace Duxel.Gallery;

internal static class TextRasterProbe
{
    // Exercise the same Core Text backend as the Gallery, without opening a window.
    internal static int Run()
    {
        var backend = (IPlatformTextBackend)DuxelMacApp.VectorText;
        var font = DuxelMacApp.SystemFonts.PrimaryFontPath;
        var requests = new PlatformTextRasterizeRequest[]
        {
            new(font, null, "", 14),
            new(font, null, "  ", 13),
            new(font, null, "최근 240프레임  ·  대기 0.13 ms", 14),
            new(font, null, "FPS   P95  98.1    P99  90.9", 15.5f) { LetterSpacing = .25f },
            new(font, null, "שלום 0.25", 19) { RightToLeft = true }
        };
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int pooled = 0;
        foreach (var request in requests)
        {
            if (!backend.TryRasterize(request, out var first)) throw new InvalidOperationException("Core Text failed.");
            using var lease = first.PixelOwner;
            int size = checked(first.Width * first.Height * 4);
            var pixels = first.RgbaPixels.Span;
            if (pixels.Length != size) throw new InvalidOperationException("Unexpected bitmap length.");
            if (size > 0 && lease is not null) pooled++;
            bool ink = false;
            for (int i = 0; i < size; i += 4)
            {
                if (pixels[i] != 255 || pixels[i + 1] != 255 || pixels[i + 2] != 255)
                    throw new InvalidOperationException("Unexpected color in a white coverage mask.");
                ink |= pixels[i + 3] != 0;
            }
            if (ink == string.IsNullOrWhiteSpace(request.Text))
                throw new InvalidOperationException("Unexpected glyph coverage.");
            var copy = pixels.ToArray();
            hash.AppendData(copy);
            var changed = request with { Text = "다음 123.45 FPS" };
            if (!backend.TryRasterize(changed, out var next)) throw new InvalidOperationException("Second raster failed.");
            next.PixelOwner?.Dispose();
            if (!pixels.SequenceEqual(copy)) throw new InvalidOperationException("A later raster modified a live result.");
        }
        // There are three visible lines. The empty requests may have no backing store.
        Console.WriteLine($"Core Text masks={requests.Length} pooled={pooled} sha256={Convert.ToHexString(hash.GetHashAndReset())}");
        return pooled >= 3 ? 0 : 1;
    }
}
