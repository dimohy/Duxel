namespace Duxel.Core;

/// <summary>Capabilities of the selected renderer. Query during asset loading, not for every draw.</summary>
public readonly record struct UiTextureFeatures(bool BlockCompression, bool MaterialMaps)
{
    /// <summary>ASTC LDR 4×4, including sRGB.</summary>
    public bool AstcLdr { get; init; }
    /// <summary>ETC2 RGB and ETC2 RGBA8 including sRGB, and EAC RG11.</summary>
    public bool Etc2 { get; init; }
    /// <summary>BC7 is available even if the full BC1, BC5 and BC7 set is not.</summary>
    public bool Bc7 { get => BlockCompression || _bc7; init => _bc7 = value; }
    private readonly bool _bc7;
    /// <summary>Each compressed base texture must be a multiple of four texels in both axes.</summary>
    public bool RequiresWholeBlocks { get; init; }

    public bool Tsnc => BlockCompression && MaterialMaps;

    public bool Supports(UiTextureFormat format) => format switch
    {
        UiTextureFormat.Astc4x4Unorm or UiTextureFormat.Astc4x4Srgb => AstcLdr,
        UiTextureFormat.Etc2RgbaUnorm or UiTextureFormat.Etc2RgbaSrgb
            or UiTextureFormat.Etc2RgbUnorm or UiTextureFormat.Etc2RgbSrgb or UiTextureFormat.EacRg11Unorm => Etc2,
        UiTextureFormat.Bc7Unorm or UiTextureFormat.Bc7Srgb => Bc7,
        UiTextureFormat.Bc1RgbUnorm or UiTextureFormat.Bc1RgbSrgb or UiTextureFormat.Bc5Unorm => BlockCompression,
        UiTextureFormat.Rgba8Unorm or UiTextureFormat.Rgba8Srgb
            or UiTextureFormat.R8CoverageUnorm or UiTextureFormat.R8GlyphAlpha => true,
        _ => false
    };

    /// <summary>Check dimensions as well as the GPU format before preparing a single-level texture.</summary>
    public bool Supports(UiTextureFormat format, int width, int height) =>
        width > 0 && height > 0 && Supports(format)
        && (!RequiresWholeBlocks || !format.IsBlockCompressed() || ((width | height) & 3) == 0);

    /// <summary>Select a prepared color variant. Prefer high quality 4×4 blocks, then ETC2, then RGBA8.</summary>
    public UiTextureFormat PreferredColorFormat(bool opaque = false, bool srgb = false)
    {
        if (AstcLdr) return srgb ? UiTextureFormat.Astc4x4Srgb : UiTextureFormat.Astc4x4Unorm;
        if (Bc7) return srgb ? UiTextureFormat.Bc7Srgb : UiTextureFormat.Bc7Unorm;
        if (Etc2 && opaque) return srgb ? UiTextureFormat.Etc2RgbSrgb : UiTextureFormat.Etc2RgbUnorm;
        if (Etc2) return srgb ? UiTextureFormat.Etc2RgbaSrgb : UiTextureFormat.Etc2RgbaUnorm;
        return srgb ? UiTextureFormat.Rgba8Srgb : UiTextureFormat.Rgba8Unorm;
    }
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
        if (!source.SupportsInline(ui.TextureFeatures))
            throw new NotSupportedException("Inline decoding requires BC textures and mapped meshes.");

        Span<UiTextureId> ids = stackalloc UiTextureId[4];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = ui.AllocateOwnedTextureId();
            ui.QueueTextureUpdate(source.Planes[i].CreateTextureUpdate(ids[i]));
        }
        return new(ui, ids[0], ids[1], ids[2], ids[3], source.Decoder);
    }

    /// <summary>Upload compatible BC, ASTC or ETC2/EAC maps. Only the base color may use sRGB.</summary>
    public static UiMeshMaterial UploadBlocks(UiImmediateContext ui, UiBlockMaterial source)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(source);
        if (!ui.IsPresentationPass) throw new InvalidOperationException("Upload during a presentation pass.");
        var features = ui.TextureFeatures;
        static bool Linear(UiTextureFormat format) => format is UiTextureFormat.Bc1RgbUnorm or UiTextureFormat.Bc7Unorm
            or UiTextureFormat.Astc4x4Unorm or UiTextureFormat.Etc2RgbUnorm or UiTextureFormat.Etc2RgbaUnorm;
        static bool Color(UiTextureFormat format) => Linear(format) || format is UiTextureFormat.Bc1RgbSrgb or UiTextureFormat.Bc7Srgb
            or UiTextureFormat.Astc4x4Srgb or UiTextureFormat.Etc2RgbSrgb or UiTextureFormat.Etc2RgbaSrgb;
        if (source.BlueMetallic is { } pair)
        {
            bool Matches(UiBlockTexture map) => map.Format == pair.Format && map.Width == pair.Width && map.Height == pair.Height;
            if (pair.Format is not (UiTextureFormat.Bc5Unorm or UiTextureFormat.EacRg11Unorm)
                || !Matches(source.BaseColor) || !Matches(source.Normal) || !Matches(source.Arm))
                throw new ArgumentException("Four equal-sized BC5 or EAC RG11 maps are required for channel pairs.", nameof(source));
        }
        else if (!Color(source.BaseColor.Format) || !Linear(source.Arm.Format) ||
            source.Normal.Format is not (UiTextureFormat.Bc5Unorm or UiTextureFormat.EacRg11Unorm or UiTextureFormat.Astc4x4Unorm
                or UiTextureFormat.Bc7Unorm or UiTextureFormat.Etc2RgbaUnorm))
            throw new ArgumentException("Expected a color map, linear normal XY and linear ARM.", nameof(source));

        bool Accepts(UiBlockTexture map) => features.Supports(map.Format, map.Width, map.Height);
        if (!features.MaterialMaps || !Accepts(source.BaseColor) || !Accepts(source.Normal) || !Accepts(source.Arm))
            throw new NotSupportedException("This renderer cannot sample the supplied formats or dimensions as material maps.");
        // Validate the entire set before queuing the first texture.
        var color = source.BaseColor.CreateTextureUpdate(ui.AllocateOwnedTextureId());
        var normal = source.Normal.CreateTextureUpdate(ui.AllocateOwnedTextureId());
        var arm = source.Arm.CreateTextureUpdate(ui.AllocateOwnedTextureId());
        var fourth = source.BlueMetallic?.CreateTextureUpdate(ui.AllocateOwnedTextureId());
        ui.QueueTextureUpdate(color);
        ui.QueueTextureUpdate(normal);
        ui.QueueTextureUpdate(arm);
        if (fourth is { } extra) ui.QueueTextureUpdate(extra);
        return new(ui, color.TextureId, normal.TextureId, arm.TextureId, fourth?.TextureId ?? default, null,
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
        // Both neural surfaces and channel pairs use the same format in slots one and four.
        Destroy(Fourth, _formats.Base);
        _released = true;
        void Destroy(UiTextureId id, UiTextureFormat format)
        {
            if (id != default)
                ui.QueueTextureUpdate(new(UiTextureUpdateKind.Destroy, id, format, 0, 0, default));
        }
    }
}
