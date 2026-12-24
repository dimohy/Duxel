using System.Buffers.Binary;
using Duxel.Core;
#if WINDOWS
using Duxel.Platform.Windows;
#endif

internal static partial class TextureCompressionTests
{
    internal static void Run(string output, string[] bundles)
    {
        Directory.CreateDirectory(output);
        VerifyLayout();
        VerifyDds();
        VerifyKtx2();
        using (var fixture = new PresentationReuseTests.Fixture(3, false, PresentationTestPlatform.CreatePixelSized(512, 256)))
        {
            Check(fixture.Renderer.SupportsBcTextures, "The Vulkan BC test requires a BC-capable device.");
            VerifyBlocks(fixture);
            VerifyGlyphs(fixture, output, false);
        }
        using (var filtered = new PresentationReuseTests.Fixture(1, false, PresentationTestPlatform.CreatePixelSized(512, 256),
            fontLinearSampling: true))
            VerifyGlyphs(filtered, output, true);
        VerifyMaterials(output, bundles);
        Console.WriteLine("Texture compression checks passed.");
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }

    private static void VerifyDds()
    {
        var dds = new byte[148 + 64 + 16];
        void Set(int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(offset), value);
        Set(0, 0x20534444);
        Set(4, 124);
        Set(12, 8);
        Set(16, 8);
        Set(28, 2);
        Set(76, 32);
        Set(80, 4);
        Set(84, 0x30315844);
        Set(128, 98);
        Set(132, 3);
        Set(140, 1);
        dds[148 + 64] = 0x5a;
        var mip = UiBlockTexture.ReadDds(dds, 1);
        Check(mip.Width == 4 && mip.Height == 4 && mip.Format == UiTextureFormat.Bc7Unorm
            && mip.CreateTextureUpdate(new(10)).RgbaPixels.Span[0] == 0x5a, "DDS offset");
        Reject<InvalidDataException>(() => UiBlockTexture.ReadDds(dds.AsMemory(0, dds.Length - 1)));
        Set(144, 2);
        Check(UiBlockTexture.ReadDds(dds).Format == UiTextureFormat.Bc7Unorm, "Premultiplied BC7");
        Set(128, 71);
        Reject<NotSupportedException>(() => UiBlockTexture.ReadDds(dds));
        Set(144, 0);
        Set(140, 2);
        Reject<NotSupportedException>(() => UiBlockTexture.ReadDds(dds));
        Set(84, 0x31545844);
        Check(UiBlockTexture.ReadDds(dds).Blocks.Length == 32, "Legacy DXT1");
    }

    private static void VerifyLayout()
    {
        Check(UiTextureFormat.Bc1RgbUnorm.ByteCount(5, 7) == 32 && UiTextureFormat.Bc7Unorm.ByteCount(1, 2) == 16, "Edge blocks");
        Reject<OverflowException>(() => UiTextureFormat.Bc5Unorm.ByteCount(int.MaxValue, int.MaxValue));
        Reject<ArgumentException>(() => UiBlockTexture.Encode(new(1, 1, [20, 40, 50, 0]), UiTextureFormat.Bc1RgbUnorm));
        Reject<ArgumentException>(() => UiBlockTexture.Encode(new(2, 1, [20, 40, 50, 255]), UiTextureFormat.Bc5Unorm));
        Reject<NotSupportedException>(() => UiBlockTexture.Encode(new(1, 1, [20, 40, 50, 255]), UiTextureFormat.Bc7Unorm));
        Reject<OperationCanceledException>(() => UiBlockTexture.Encode(default, UiTextureFormat.Bc1RgbUnorm, new(true)));
        Reject<ArgumentOutOfRangeException>(() => UiTextureFormat.Bc7Unorm.ByteCount(4, 0));
        var edge = new UiTextureUpdate(UiTextureUpdateKind.Update, new(9), UiTextureFormat.Bc5Unorm, 7, 5,
            new byte[16], 4, 4, 3, 1) { IsColorImage = true };
        UiTextureLayout.ValidateBlockUpdate(edge);
        Reject<ArgumentException>(() => UiTextureLayout.ValidateBlockUpdate(edge with { X = 3 }));
        Reject<ArgumentException>(() => UiTextureLayout.ValidateBlockUpdate(edge with { RegionHeight = -1 }));
        Reject<ArgumentException>(() => UiTextureLayout.ValidateBlockUpdate(edge with { RegionWidth = 2 }));
        Reject<ArgumentException>(() => UiTextureLayout.ValidateBlockUpdate(edge with { RgbaPixels = new byte[15] }));
        Reject<ArgumentException>(() => UiTextureLayout.ValidateBlockUpdate(edge with { Kind = UiTextureUpdateKind.Create }));
    }

    private static void VerifyBlocks(PresentationReuseTests.Fixture f)
    {
        const int size = 1024;
        var image = new UiTextureId(136);
        byte[] Show(UiTextureFormat format, byte[] block)
        {
            var bytes = new byte[format.ByteCount(size, size)];
            for (int i = 0; i < bytes.Length; i += block.Length) block.CopyTo(bytes, i);
            f.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Create, image, format, size, size, bytes) { IsColorImage = true });
            var pixels = f.Capture(ui => ui.GetWindowDrawList().AddImage(image, new(0, 0), new(512, 256),
                default, new(1, 1), new(255, 255, 255)));
            Console.WriteLine($"{format}: {bytes.Length} uploaded bytes, {f.Renderer.ValidationTextureAllocationBytes(image)} allocated");
            return pixels;
        }
        var red = Show(UiTextureFormat.Rgba8Unorm, [255, 0, 0, 255]);
        ulong rgba = f.Renderer.ValidationTextureAllocationBytes(image);
        foreach (var format in new[] { UiTextureFormat.Bc1RgbUnorm, UiTextureFormat.Bc1RgbSrgb, UiTextureFormat.Bc5Unorm })
        {
            var bytes = new byte[format.BlockBytes()];
            if (format == UiTextureFormat.Bc5Unorm) bytes[0] = 255;
            else bytes[1] = 248;
            Check(Show(format, bytes).AsSpan().SequenceEqual(red), $"Color mismatch {format}");
            var encoded = UiBlockTexture.Encode(new(1, 1, [255, 0, 0, 255]), format);
            Check(Show(format, encoded.Blocks.ToArray()).AsSpan().SequenceEqual(red), $"Encoded edge {format}");
            Check(f.Renderer.ValidationTextureAllocationBytes(image) * (format == UiTextureFormat.Bc5Unorm ? 4u : 8u) <= rgba, "BC allocation");
        }
        var white = Show(UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]);
        Check(!red.AsSpan().SequenceEqual(white), "Image draw was empty");
        // BC7 mode 6 with both endpoints white and their P-bits set.
        var whiteBlock = Enumerable.Repeat((byte)255, 16).ToArray();
        whiteBlock[0] = 0xc0;
        foreach (var format in new[] { UiTextureFormat.Bc7Unorm, UiTextureFormat.Bc7Srgb })
        {
            Check(Show(format, whiteBlock).AsSpan().SequenceEqual(white), $"Color mismatch {format}");
            Check(f.Renderer.ValidationTextureAllocationBytes(image) * 4 <= rgba, "BC7 allocation");
        }

        // Misaligned preceding bytes, two batched BC regions and a short right/bottom edge.
        var odd = new UiTextureId(137);
        f.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Create, odd, UiTextureFormat.R8CoverageUnorm, 3, 1, new byte[3]));
        const UiTextureFormat bc = UiTextureFormat.Bc5Unorm;
        f.Context.QueueTextureUpdate(new UiBlockTexture(bc, 7, 5, new byte[bc.ByteCount(7, 5)]).CreateTextureUpdate(image));
        foreach (int x in new[] { 0, 4 })
        {
            var data = new byte[16];
            data[x == 0 ? 0 : 8] = 255;
            f.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Update, image, bc, 7, 5, data, x, 4, x == 0 ? 4 : 3, 1)
                { IsColorImage = true });
        }
        var result = f.Capture(ui => ui.GetWindowDrawList().AddImage(image, new(0, 0), new(512, 256),
            default, new(1, 1), new(255, 255, 255)));
        Check(result[(255 * 512 + 20) * 4] > 245 && result[(255 * 512 + 490) * 4 + 1] > 245
            && result[0] < 5 && result[1] < 5, "BC partial edge uploads");
    }

#if WINDOWS
    private sealed class Grayscale : IPlatformGlyphBitmapRasterizer
    {
        public string CacheKeyTag => "validation-gray-" + WindowsDirectWriteGlyphRasterizer.Instance.CacheKeyTag;
        public bool TryRasterize(string path, int code, int index, int size, int over, float scale, float render,
            out GlyphRasterizationResult result)
        {
            bool ok = WindowsDirectWriteGlyphRasterizer.Instance.TryRasterize(path, code, index, size, over, scale, render, out result);
            result = result with { Rgb = null };
            return ok;
        }
    }

#endif
    private static void VerifyGlyphs(PresentationReuseTests.Fixture f, string output, bool linear)
    {
        const string sample = "한글을 읽다. 꽃과 흙, 값 0123 Ag";
#if WINDOWS
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "malgun.ttf");
#else
        string path = PresentationTestPlatform.Fonts[2];
#endif
        UiFontSource[] sources = [new(path, sample.Select(ch => (int)ch).ToArray())];
        var oldCache = Environment.GetEnvironmentVariable("DUXEL_CACHE_DIRECTORY");
        var oldDisk = Environment.GetEnvironmentVariable("DUXEL_FONT_DISK_CACHE");
        try
        {
            Environment.SetEnvironmentVariable("DUXEL_CACHE_DIRECTORY", Path.GetFullPath(Path.Combine(output, "cache")));
            Environment.SetEnvironmentVariable("DUXEL_FONT_DISK_CACHE", "1");
#if WINDOWS
            UiFontAtlasBuilder.ConfigurePlatformGlyphRasterizerFactory(() => new Grayscale());
#endif
            var atlas = UiFontAtlasBuilder.CreateFromTtfMerged(sources, 28, 512, 256);
            Check(atlas.Pixels.Length == 512 * 256 && atlas.Format == UiTextureFormat.R8GlyphAlpha
                && atlas.Glyphs.ContainsKey('흙') && atlas.Pixels.Any(v => v is > 0 and < 255), "Expected grayscale Hangul");
            UiFontAtlasBuilder.ClearCache();
            Check(UiFontAtlasBuilder.TryCreateFromTtfMergedCached(sources, 28, 512, 256, 1, 2, out var loaded)
                && loaded!.Format == atlas.Format && loaded.Pixels.AsSpan().SequenceEqual(atlas.Pixels), "Grayscale disk round trip");
            var legacy = new byte[atlas.Pixels.Length * 4];
            for (int i = 0; i < atlas.Pixels.Length; i++)
                if (atlas.Pixels[i] != 0)
                {
                    legacy.AsSpan(i * 4, 3).Fill(255);
                    legacy[i * 4 + 3] = atlas.Pixels[i];
                }
            var id = new UiTextureId(1);
            var renderedAtlas = atlas;
            void Text(UiImmediateContext ui)
            {
                var list = ui.GetWindowDrawList();
                list.AddRectFilled(new(0, 0, 512, 256), new(238, 235, 220), ui.WhiteTextureId);
                for (int i = 0; i < 4; i++)
                    list.AddText(renderedAtlas, sample, new(8 + i * .25f, 18 + i * 48), new(15, 28, 57), id,
                        new(0, 0, 512, 256), UiTextSettings.Default);
            }
            f.Context.QueueTextureUpdate(new(UiTextureUpdateKind.Create, id, UiTextureFormat.Rgba8Unorm, 512, 256, legacy));
            var original = f.Capture(Text);
            var originalBytes = f.Renderer.ValidationTextureAllocationBytes(id);
            f.Context.QueueTextureUpdate(atlas.CreateTextureUpdate(id));
            var compact = f.Capture(Text);
            var uploaded = f.Renderer.ValidationTextureAllocationBytes(id);
            f.WriteCapturePng(Path.Combine(output, linear ? "glyph-linear.png" : "glyph-nearest.png"), compact);
            Check(compact.AsSpan().SequenceEqual(original) && compact.Count(v => v < 80) > 500, "Glyph output changed or missing");
            // Some drivers add a few kilobytes to every texture.
            Check(uploaded <= originalBytes / (linear ? 2u : 4u) + 8192, $"Glyph allocation {originalBytes} -> {uploaded}");
            Console.WriteLine($"Glyphs linear={linear}: {originalBytes} -> {uploaded} bytes, identical readback");
            void VerifyCompact(UiFontAtlas full, string mode)
            {
                UiFontAtlas Pack() => UiFontAtlasBuilder.CreateFromTtfMerged(sources, 28, 512, 256, 1, 2,
                    includeKerning: true, persist: true, compactHeight: true);
                renderedAtlas = full;
                f.Context.QueueTextureUpdate(full.CreateTextureUpdate(id));
                var before = f.Capture(Text);
                var allocated = f.Renderer.ValidationTextureAllocationBytes(id);
                var packed = Pack();
                UiFontAtlasBuilder.ClearCache();
                renderedAtlas = Pack();
                Check(renderedAtlas.Height == packed.Height && packed.Height < full.Height
                    && packed.Pixels.AsSpan().SequenceEqual(renderedAtlas.Pixels)
                    && full.Width == 512 && full.Height == 256 && full.Format == packed.Format, "Compact cache mismatch");
                f.Context.QueueTextureUpdate(renderedAtlas.CreateTextureUpdate(id));
                var after = f.Capture(Text);
                var compactBytes = f.Renderer.ValidationTextureAllocationBytes(id);
                Check(before.AsSpan().SequenceEqual(after) && compactBytes < allocated, "Compact atlas changed glyph pixels");
                Console.WriteLine($"Packed {mode}, linear={linear}: {full.Height} -> {packed.Height} rows, {allocated} -> {compactBytes} bytes, identical readback");
            }
            VerifyCompact(atlas, "gray");
#if WINDOWS
            UiFontAtlasBuilder.ConfigurePlatformGlyphRasterizerFactory(() => WindowsDirectWriteGlyphRasterizer.Instance);
            var rgb = UiFontAtlasBuilder.CreateFromTtfMerged(sources, 28, 512, 256);
            Check(rgb.Format == UiTextureFormat.Rgba8Unorm && rgb.Pixels.Length == legacy.Length, "Subpixel glyphs must keep RGBA");
            VerifyCompact(rgb, "ClearType");
#endif
        }
        finally
        {
#if WINDOWS
            UiFontAtlasBuilder.ConfigurePlatformGlyphRasterizerFactory(() => WindowsDirectWriteGlyphRasterizer.Instance);
#endif
            UiFontAtlasBuilder.ClearCache();
            Environment.SetEnvironmentVariable("DUXEL_CACHE_DIRECTORY", oldCache);
            Environment.SetEnvironmentVariable("DUXEL_FONT_DISK_CACHE", oldDisk);
        }
    }
}
