using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private const int MinimumHostUploadBytes = 512 * 1024;
    private bool _hostImageCopyEnabled;
    private bool? _hostCopyToShaderRead;
    private delegate* unmanaged<Device, uint, HostImageLayoutTransitionInfo*, Result> _transitionImageLayout;
    private delegate* unmanaged<Device, CopyMemoryToImageInfo*, Result> _copyMemoryToImage;

    private int FindStartupHostUpload(ReadOnlySpan<UiTextureUpdate> updates)
    {
        if (!_hostImageCopyEnabled || _submittedFrameSequence != 0)
            return -1;

        for (var i = 0; i < updates.Length; i++)
        {
            ref readonly var update = ref updates[i];
            if (update.Kind == UiTextureUpdateKind.Create && update.CoversEntireTexture
                && update.Format != UiTextureFormat.R8GlyphAlpha
                && update.RgbaPixels.Length >= MinimumHostUploadBytes
                && !RequiresPremultiplication(update, update.IsColorImage)
                && !_textures.ContainsKey(update.TextureId) && SupportsHostUpload(update))
                return i;
        }
        return -1;
    }

    private bool SupportsHostUpload(in UiTextureUpdate update)
    {
        _hostCopyToShaderRead ??= LoadHostCopyForShaderRead();
        if (!_hostCopyToShaderRead.Value)
            return false;

        var info = new PhysicalDeviceImageFormatInfo2
        {
            SType = StructureType.PhysicalDeviceImageFormatInfo2,
            Format = ToVkFormat(update.Format),
            Type = ImageType.Type2D,
            Tiling = ImageTiling.Optimal,
            Usage = ImageUsageFlags.SampledBit | ImageUsageFlags.TransferDstBit | ImageUsageFlags.HostTransferBit,
        };
        var performance = new HostImageCopyDevicePerformanceQuery { SType = StructureType.HostImageCopyDevicePerformanceQuery };
        var properties = new ImageFormatProperties2 { SType = StructureType.ImageFormatProperties2, PNext = &performance };
        var result = Vk.GetPhysicalDeviceImageFormatProperties2(_physicalDevice, &info, &properties);
        if (result == Result.ErrorFormatNotSupported)
            return false;
        Check(result);
        return performance.OptimalDeviceAccess != 0 && (properties.SampleCounts & SampleCountFlags.Count1Bit) != 0
            && (uint)update.Width <= properties.MaxExtent.Width && (uint)update.Height <= properties.MaxExtent.Height
            && (ulong)update.RgbaPixels.Length <= properties.MaxResourceSize;
    }

    private bool LoadHostCopyForShaderRead()
    {
        var copy = new PhysicalDeviceHostImageCopyProperties { SType = StructureType.PhysicalDeviceHostImageCopyProperties };
        var properties = new PhysicalDeviceProperties2 { SType = StructureType.PhysicalDeviceProperties2, PNext = &copy };
        _vk.GetPhysicalDeviceProperties2(_physicalDevice, &properties);
        var layouts = new ImageLayout[copy.DstLayoutCount];
        fixed (ImageLayout* pointer = layouts)
        {
            copy.DstLayouts = pointer;
            _vk.GetPhysicalDeviceProperties2(_physicalDevice, &properties);
        }
        if (Array.IndexOf(layouts, ImageLayout.ShaderReadOnlyOptimal, 0, checked((int)copy.DstLayoutCount)) < 0)
            return false;

        _transitionImageLayout = (delegate* unmanaged<Device, uint, HostImageLayoutTransitionInfo*, Result>)
            _vk.GetDeviceProcAddr(_device, "vkTransitionImageLayout");
        _copyMemoryToImage = (delegate* unmanaged<Device, CopyMemoryToImageInfo*, Result>)
            _vk.GetDeviceProcAddr(_device, "vkCopyMemoryToImage");
        return _transitionImageLayout != null && _copyMemoryToImage != null;
    }

    private void UploadNewTextureFromHost(Image image, UiTextureUpdate update)
    {
        // Only a newly allocated, not-yet-submitted image takes this path. Subsequent
        // updates and pooled images keep the queue ordering of staging uploads.
        var transition = new HostImageLayoutTransitionInfo
        {
            SType = StructureType.HostImageLayoutTransitionInfo,
            Image = image,
            OldLayout = ImageLayout.Undefined,
            NewLayout = ImageLayout.ShaderReadOnlyOptimal,
            SubresourceRange = new(ImageAspectFlags.ColorBit, 0, 1, 0, 1),
        };
        Check(_transitionImageLayout(_device, 1, &transition));
        fixed (byte* pixels = update.RgbaPixels.Span)
        {
            var region = new MemoryToImageCopy
            {
                SType = StructureType.MemoryToImageCopy,
                HostPointer = pixels,
                ImageSubresource = new() { AspectMask = ImageAspectFlags.ColorBit, LayerCount = 1 },
                ImageExtent = new((uint)update.Width, (uint)update.Height, 1),
            };
            var copy = new CopyMemoryToImageInfo
            {
                SType = StructureType.CopyMemoryToImageInfo,
                DstImage = image,
                DstImageLayout = ImageLayout.ShaderReadOnlyOptimal,
                RegionCount = 1,
                Regions = &region,
            };
            Check(_copyMemoryToImage(_device, &copy));
        }
    }
}
