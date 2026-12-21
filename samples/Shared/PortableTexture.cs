using Duxel.Core;

namespace Duxel.Samples;

/// <summary>One opaque image. Bake the three KTX 2 variants with Make-Ktx2.cs --opaque.</summary>
public sealed class PortableTexture
{
    public UiTextureId Id { get; private set; }
    public UiTextureFormat Format { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int Mip { get; private set; }
    public int Bytes => Id == default ? 0 : Format.ByteCount(Width, Height);
    private (int Width, int Height) _requested;

    /// <summary>Open just one variant. Reuse the uploaded level until the target size or format changes.</summary>
    public bool TryUpdate(UiImmediateContext ui, Func<string, Stream?> open, string name, UiVector2 displaySize,
        bool compressed = true, bool matchSize = true)
    {
        if (!ui.IsPresentationPass) return false;
        var features = ui.TextureFeatures;
        var format = compressed ? features.PreferredColorFormat(opaque: true) : UiTextureFormat.Rgba8Unorm;
        var scale = ui.DisplayFramebufferScale;
        bool chooseMip = matchSize && format.IsBlockCompressed();
        int w = chooseMip ? Math.Max(1, (int)MathF.Ceiling(displaySize.X * scale.X)) : int.MaxValue;
        int h = chooseMip ? Math.Max(1, (int)MathF.Ceiling(displaySize.Y * scale.Y)) : int.MaxValue;
        if (Id != default && format == Format && _requested == (w, h)) return true;

        string suffix = format switch
        {
            UiTextureFormat.Bc7Unorm => "-bc7.ktx2",
            UiTextureFormat.Astc4x4Unorm => "-astc.ktx2",
            UiTextureFormat.Etc2RgbUnorm => "-etc-rgb.ktx2",
            _ => ".ppm"
        };
        using var file = open(name + suffix);
        if (file is null) return false; // The host schedules another frame after the download.
        UiTextureUpdate update;
        int mip = 0;
        if (format.IsBlockCompressed())
        {
            var level = UiBlockTexture.ReadKtx2(file, features, w, h, out mip);
            if (level.Format != format) throw new InvalidDataException("The KTX 2 variant has the wrong format.");
            update = level.CreateTextureUpdate(ui.AllocateOwnedTextureId());
        }
        else
        {
            var image = UiImageTexture.ReadPpm(file);
            update = new(UiTextureUpdateKind.Create, ui.AllocateOwnedTextureId(), format,
                image.Width, image.Height, image.RgbaPixels) { IsColorImage = true };
        }
        Release(ui);
        ui.QueueTextureUpdate(update);
        (Id, Width, Height, Format, Mip) = (update.TextureId, update.Width, update.Height, format, mip);
        _requested = (w, h);
        return true;
    }

    public void Release(UiImmediateContext ui)
    {
        if (Id == default) return;
        ui.QueueTextureUpdate(new(UiTextureUpdateKind.Destroy, Id, Format, Width, Height, default));
        Id = default;
    }
}
