namespace Duxel.Core;

/// <summary>Capabilities of the selected renderer. Query during asset loading, not for every draw.</summary>
public readonly record struct UiTextureFeatures(bool BlockCompression, bool MaterialMaps)
{
    public bool Tsnc => BlockCompression && MaterialMaps;
}

/// <summary>Immutable draw binding, independent of the camera and instance data.</summary>
public sealed class UiMeshMaterial
{
    /// <summary>Base color for ordinary maps, first latent surface for a neural material.</summary>
    public UiTextureId PrimaryTexture { get; }
    private readonly UiImmediateContext? _owner;
    private readonly (UiTextureFormat Base, UiTextureFormat Normal, UiTextureFormat Arm) _formats;
    private bool _released;
    internal UiTextureId Second { get; }
    internal UiTextureId Third { get; }
    internal UiTextureId Fourth { get; }
    internal UiTsncDecoder? Decoder { get; }
    public bool IsNeural => Decoder is not null;

    /// <summary>Borrow three uploaded maps. Use linear normal XY and ambient occlusion, roughness, metallic (RGB).</summary>
    public UiMeshMaterial(UiTextureId baseColor, UiTextureId normal, UiTextureId arm)
    {
        if (baseColor == default || normal == default || arm == default)
            throw new ArgumentException("Supply a base color, a tangent normal and an ARM map.");
        (PrimaryTexture, Second, Third) = (baseColor, normal, arm);
    }

    private UiMeshMaterial(UiImmediateContext owner, UiTextureId a, UiTextureId b, UiTextureId c,
        UiTextureId d, UiTsncDecoder? model,
        (UiTextureFormat, UiTextureFormat, UiTextureFormat) formats = default)
    {
        (_owner, PrimaryTexture, Second, Third, Fourth, Decoder) = (owner, a, b, c, d, model);
        _formats = model == null ? formats :
            (UiTextureFormat.Bc1RgbUnorm, UiTextureFormat.Bc1RgbUnorm, UiTextureFormat.Bc1RgbUnorm);
    }

    /// <summary>
    /// Synchronously prepare and upload a material. For large assets, run UiTsncTextureSet.Prepare on a worker
    /// and call UiPreparedMaterial.Upload on the presentation pass instead.
    /// </summary>
    public static UiMeshMaterial UploadTsnc(UiImmediateContext ui, UiTsncTextureSet source, UiTsncMode mode = UiTsncMode.Blocks)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(ui);
        if (!ui.IsPresentationPass) throw new InvalidOperationException("Upload during a presentation pass.");
        return source.Prepare(ui.TextureFeatures, mode).Upload(ui);
    }

    internal static UiMeshMaterial UploadInline(UiImmediateContext ui, UiTsncTextureSet source)
    {
        ArgumentNullException.ThrowIfNull(ui);
        if (!ui.IsPresentationPass) throw new InvalidOperationException("Upload during a presentation pass.");
        if (!ui.TextureFeatures.Tsnc)
            throw new NotSupportedException("Inline decoding requires BC textures and mapped meshes.");

        Span<UiTextureId> ids = stackalloc UiTextureId[4];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = ui.AllocateOwnedTextureId();
            ui.QueueTextureUpdate(source.Planes[i].CreateTextureUpdate(ids[i]));
        }
        return new(ui, ids[0], ids[1], ids[2], ids[3], source.Decoder);
    }

    /// <summary>Upload precompressed maps for fixed-function sampling. Requires support for both BC and mapped meshes.</summary>
    public static UiMeshMaterial UploadBlocks(UiImmediateContext ui, UiBlockMaterial source)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(source);
        if (!ui.IsPresentationPass) throw new InvalidOperationException("Upload during a presentation pass.");
        if (!ui.TextureFeatures.BlockCompression || !ui.TextureFeatures.MaterialMaps)
            throw new NotSupportedException("This renderer cannot sample block-compressed material maps.");
        if (source.BaseColor.Format is not (UiTextureFormat.Bc1RgbUnorm or UiTextureFormat.Bc1RgbSrgb
                or UiTextureFormat.Bc7Unorm or UiTextureFormat.Bc7Srgb)
            || source.Normal.Format != UiTextureFormat.Bc5Unorm
            || source.Arm.Format is not (UiTextureFormat.Bc1RgbUnorm or UiTextureFormat.Bc7Unorm))
            throw new ArgumentException("Expected BC1/7 color, BC5 normal XY, and linear BC1/7 ARM.", nameof(source));

        // Validate the entire set before queuing the first texture.
        var color = source.BaseColor.CreateTextureUpdate(ui.AllocateOwnedTextureId());
        var normal = source.Normal.CreateTextureUpdate(ui.AllocateOwnedTextureId());
        var arm = source.Arm.CreateTextureUpdate(ui.AllocateOwnedTextureId());
        ui.QueueTextureUpdate(color);
        ui.QueueTextureUpdate(normal);
        ui.QueueTextureUpdate(arm);
        return new(ui, color.TextureId, normal.TextureId, arm.TextureId, default, null,
            (color.Format, normal.Format, arm.Format));
    }

    /// <summary>Upload ordinary RGBA8 maps. Hosts without mapped mesh shading use only base color.</summary>
    public static UiMeshMaterial UploadDecoded(UiImmediateContext ui, UiDecodedMaterial source)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(source);
        if (!ui.IsPresentationPass) throw new InvalidOperationException("Upload during a presentation pass.");
        var color = Upload(source.BaseColor);
        return ui.TextureFeatures.MaterialMaps && source.Normal is { } normal && source.Arm is { } arm
            ? new(ui, color, Upload(normal), Upload(arm), default, null)
            : new(ui, color, default, default, default, null);

        UiTextureId Upload(UiImageData map)
        {
            var id = ui.AllocateOwnedTextureId();
            ui.QueueTextureUpdate(new(UiTextureUpdateKind.Create, id, UiTextureFormat.Rgba8Unorm,
                map.Width, map.Height, map.RgbaPixels) { IsColorImage = true, PreserveColorChannels = true });
            return id;
        }
    }

    internal UiMeshMaterial? Resolve(UiImmediateContext ui)
    {
        ObjectDisposedException.ThrowIf(_released, this);
        if (_owner != null && !ReferenceEquals(ui, _owner))
            throw new InvalidOperationException("Use the material on its original UI context.");
        // Owned bindings already checked the renderer once at upload time.
        return Second == default || (_owner == null && !ui.TextureFeatures.MaterialMaps) ? null : this;
    }

    /// <summary>Queue destruction after the last frame that uses this material. Borrowed maps stay with their caller.</summary>
    public void Release(UiImmediateContext ui)
    {
        if (_owner == null || _released) return;
        Resolve(ui);
        if (!ui.IsPresentationPass) throw new InvalidOperationException("Release during a presentation pass.");
        Destroy(PrimaryTexture, _formats.Base);
        Destroy(Second, _formats.Normal);
        Destroy(Third, _formats.Arm);
        Destroy(Fourth, UiTextureFormat.Bc1RgbUnorm);
        _released = true;
        void Destroy(UiTextureId id, UiTextureFormat format)
        {
            if (id != default)
                ui.QueueTextureUpdate(new(UiTextureUpdateKind.Destroy, id, format, 0, 0, default));
        }
    }
}
