using System.Runtime.InteropServices;

namespace Duxel.Vulkan;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PhysicalDeviceHostImageCopyFeatures
{
    public StructureType SType;
    public void* PNext;
    public uint HostImageCopy;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PhysicalDeviceHostImageCopyProperties
{
    public StructureType SType;
    public void* PNext;
    public uint SrcLayoutCount;
    public ImageLayout* SrcLayouts;
    public uint DstLayoutCount;
    public ImageLayout* DstLayouts;
    public fixed byte OptimalTilingLayoutUuid[16];
    public uint IdenticalMemoryTypeRequirements;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct PhysicalDeviceImageFormatInfo2
{
    public StructureType SType;
    public void* PNext;
    public Format Format;
    public ImageType Type;
    public ImageTiling Tiling;
    public ImageUsageFlags Usage;
    public uint Flags;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct ImageFormatProperties2
{
    public StructureType SType;
    public void* PNext;
    public Extent3D MaxExtent;
    public uint MaxMipLevels;
    public uint MaxArrayLayers;
    public SampleCountFlags SampleCounts;
    public ulong MaxResourceSize;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct HostImageCopyDevicePerformanceQuery
{
    public StructureType SType;
    public void* PNext;
    public uint OptimalDeviceAccess;
    public uint IdenticalMemoryLayout;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct MemoryToImageCopy
{
    public StructureType SType;
    public void* PNext;
    public void* HostPointer;
    public uint MemoryRowLength;
    public uint MemoryImageHeight;
    public ImageSubresourceLayers ImageSubresource;
    public Offset3D ImageOffset;
    public Extent3D ImageExtent;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct CopyMemoryToImageInfo
{
    public StructureType SType;
    public void* PNext;
    public uint Flags;
    public Image DstImage;
    public ImageLayout DstImageLayout;
    public uint RegionCount;
    public MemoryToImageCopy* Regions;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct HostImageLayoutTransitionInfo
{
    public StructureType SType;
    public void* PNext;
    public Image Image;
    public ImageLayout OldLayout;
    public ImageLayout NewLayout;
    public ImageSubresourceRange SubresourceRange;
}

public sealed unsafe partial class Vk
{
    [LibraryImport(LibraryName, EntryPoint = "vkGetPhysicalDeviceImageFormatProperties2")]
    internal static partial Result GetPhysicalDeviceImageFormatProperties2(PhysicalDevice device,
        PhysicalDeviceImageFormatInfo2* info, ImageFormatProperties2* properties);
}
