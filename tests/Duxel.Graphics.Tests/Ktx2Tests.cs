using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Gallery;

internal static partial class TextureCompressionTests
{
    private static void VerifyKtx2()
    {
        var bc = new UiTextureFeatures(true, true);
        var mobile = new UiTextureFeatures(false, true) { AstcLdr = true, Etc2 = true };
        var etc = mobile with { AstcLdr = false };
        Check(mobile.PreferredColorFormat() == UiTextureFormat.Astc4x4Unorm
            && etc.PreferredColorFormat(opaque: true) == UiTextureFormat.Etc2RgbUnorm
            && etc.PreferredColorFormat(srgb: true) == UiTextureFormat.Etc2RgbaSrgb
            && bc.PreferredColorFormat() == UiTextureFormat.Bc7Unorm
            && default(UiTextureFeatures).PreferredColorFormat() == UiTextureFormat.Rgba8Unorm, "format selection");
        Check(etc.Supports(UiTextureFormat.EacRg11Unorm) && !bc.Supports(UiTextureFormat.EacRg11Unorm)
            && UiTextureFormat.EacRg11Unorm.ByteCount(5, 3) == 32, "EAC channel pair layout and device support");
        foreach (string part in new[] { "rg-eac-rg11", "xy-eac-rg11", "or-eac-rg11", "bm-eac-rg11",
            "color-astc", "normal-astc", "arm-astc" })
        {
            using var file = GalleryResource.Open($"Materials.Celadon-{part}.ktx2")!;
            var layer = UiBlockTexture.ReadKtx2(file, mobile, 512, 256, out int mip);
            var format = part.EndsWith("-astc", StringComparison.Ordinal) ? UiTextureFormat.Astc4x4Unorm : UiTextureFormat.EacRg11Unorm;
            Check(mip == 0 && layer.Format == format && layer.Width == 512 && layer.Height == 256 &&
                layer.Blocks.Length == 131072, "baked material map " + part);
        }
        var complete = bc with { RequiresWholeBlocks = true };
        Check(!complete.Supports(UiTextureFormat.Bc7Unorm, 10, 12)
            && complete.Supports(UiTextureFormat.Rgba8Unorm, 10, 12)
            && bc.Supports(UiTextureFormat.Bc7Unorm, 10, 12), "physical block alignment");
        var odd = new UiImageData(3, 1, new byte[12]);
        Check(UiPreparedMaterial.FromMaps(complete, odd, odd, odd).Mode == UiTsncMode.Decoded,
            "maps with a partial edge get decoded storage");
        foreach (var (suffix, device, size) in new[] { ("bc7", bc, 24576), ("astc", mobile, 24576), ("etc-rgb", etc, 12288) })
        {
            using var stream = GalleryResource.Open($"Materials.alpine-lake-{suffix}.ktx2")!;
            byte[] raw = new byte[stream.Length];
            stream.ReadExactly(raw);
            var format = device.PreferredColorFormat(opaque: true);
            for (int level = 0; level < 4; ++level)
            {
                var image = UiBlockTexture.ReadKtx2(raw, level);
                int width = 192 >> level, height = 128 >> level;
                int offset = (int)BinaryPrimitives.ReadUInt64LittleEndian(raw.AsSpan(80 + 24 * level));
                int length = size >> (2 * level);
                Check(image.Width == width && image.Height == height && image.Format == format &&
                    image.Blocks.Equals(raw.AsMemory(offset, length)), "borrow exact KTX 2 range");
                UiTextureLayout.ValidateBlockUpdate(image.CreateTextureUpdate(new(77)));
                using var source = new MeasuredStream(raw);
                var selected = UiBlockTexture.ReadKtx2(source, device, width, height, out int actual);
                Check(actual == level && selected.Blocks.Span.SequenceEqual(image.Blocks.Span)
                    && source.BytesRead == 204 + length, "read only the header, index, descriptor prefix and chosen mip");
            }
            stream.Position = 0;
            UiBlockTexture.ReadKtx2(stream, device, 96, 65, out int tall);
            Check(tall == 0, "both dimensions must fit");
            stream.Position = 0;
            UiBlockTexture.ReadKtx2(stream, device, 1, 1, out int tiny);
            Check(tiny == 3, "partial chain uses last provided level");
            stream.Position = 0;
            Reject<NotSupportedException>(() => UiBlockTexture.ReadKtx2(stream, default, 3, 1, out _));
            Reject<ArgumentOutOfRangeException>(() => UiBlockTexture.ReadKtx2(raw, 4));
            Reject<InvalidDataException>(() => UiBlockTexture.ReadKtx2(raw.AsMemory(0, raw.Length - 1), 3));
            Reject<InvalidDataException>(() => UiBlockTexture.ReadKtx2(raw.AsMemory(0, 76)));
            foreach (int index in new[] { 0, 40, 48, 52, 56, 64, 79, 80, 88, 96, 152, 160, 168, 192, 196 })
            {
                raw[index] ^= 0xff;
                Reject<InvalidDataException>(() => UiBlockTexture.ReadKtx2(raw, 1));
                raw[index] ^= 0xff;
            }
            raw[44] = 2;
            Reject<NotSupportedException>(() => UiBlockTexture.ReadKtx2(raw));
            raw[44] = 0;
            raw[12] = 0;
            Reject<NotSupportedException>(() => UiBlockTexture.ReadKtx2(raw));
        }
        ReadOnlySpan<byte> pixels = [10, 20, 30, 40, 50, 60, 70, 80, 90];
        using var ppm = new MemoryStream();
        ppm.Write("P6\n3 1\n255\n"u8);
        ppm.Write(pixels);
        ppm.Position = 0;
        Check(UiImageTexture.ReadPpm(ppm).RgbaPixels.AsSpan().SequenceEqual(
            new byte[] { 10, 20, 30, 255, 40, 50, 60, 255, 70, 80, 90, 255 }), "in-place RGB to RGBA");
        ppm.SetLength(ppm.Length - 1);
        ppm.Position = 0;
        Reject<EndOfStreamException>(() => UiImageTexture.ReadPpm(ppm));
        Console.WriteLine("KTX 2 device, level, exact read, bounds and PPM checks passed.");
    }

    private sealed class MeasuredStream(byte[] bytes) : MemoryStream(bytes)
    {
        public int BytesRead { get; private set; }
        public override int Read(Span<byte> buffer)
        {
            int count = base.Read(buffer);
            BytesRead += count;
            return count;
        }
    }
}
