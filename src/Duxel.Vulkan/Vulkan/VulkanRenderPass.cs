using System.Runtime.InteropServices;

namespace Duxel.Vulkan;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct AttachmentDescription2
{
    public StructureType SType;
    public void* PNext;
    public uint Flags;
    public Format Format;
    public SampleCountFlags Samples;
    public AttachmentLoadOp LoadOp;
    public AttachmentStoreOp StoreOp;
    public AttachmentLoadOp StencilLoadOp;
    public AttachmentStoreOp StencilStoreOp;
    public ImageLayout InitialLayout;
    public ImageLayout FinalLayout;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct AttachmentReference2
{
    public StructureType SType;
    public void* PNext;
    public uint Attachment;
    public ImageLayout Layout;
    public ImageAspectFlags AspectMask;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SubpassDescription2
{
    public StructureType SType;
    public void* PNext;
    public uint Flags;
    public PipelineBindPoint PipelineBindPoint;
    public uint ViewMask;
    public uint InputAttachmentCount;
    public AttachmentReference2* PInputAttachments;
    public uint ColorAttachmentCount;
    public AttachmentReference2* PColorAttachments;
    public AttachmentReference2* PResolveAttachments;
    public AttachmentReference2* PDepthStencilAttachment;
    public uint PreserveAttachmentCount;
    public uint* PPreserveAttachments;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RenderPassCreateInfo2
{
    public StructureType SType;
    public void* PNext;
    public uint Flags;
    public uint AttachmentCount;
    public AttachmentDescription2* PAttachments;
    public uint SubpassCount;
    public SubpassDescription2* PSubpasses;
    public uint DependencyCount;
    public void* PDependencies;
    public uint CorrelatedViewMaskCount;
    public uint* PCorrelatedViewMasks;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RenderPassBeginInfo
{
    public StructureType SType;
    public void* PNext;
    public RenderPass RenderPass;
    public Framebuffer Framebuffer;
    public Rect2D RenderArea;
    public uint ClearValueCount;
    public ClearValue* PClearValues;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SubpassBeginInfo
{
    public StructureType SType;
    public void* PNext;
    public SubpassContents Contents;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SubpassEndInfo
{
    public StructureType SType;
    public void* PNext;
}

public sealed unsafe partial class Vk
{
    [LibraryImport(LibraryName, EntryPoint = "vkCreateRenderPass2")]
    internal static partial Result CreateRenderPass2(Device device, RenderPassCreateInfo2* createInfo,
        AllocationCallbacks* allocator, RenderPass* renderPass);

    [LibraryImport(LibraryName, EntryPoint = "vkDestroyRenderPass")]
    internal static partial void DestroyRenderPass(Device device, RenderPass renderPass, AllocationCallbacks* allocator);

    [LibraryImport(LibraryName, EntryPoint = "vkCreateFramebuffer")]
    internal static partial Result CreateFramebuffer(Device device, FramebufferCreateInfo* createInfo,
        AllocationCallbacks* allocator, Framebuffer* framebuffer);

    [LibraryImport(LibraryName, EntryPoint = "vkDestroyFramebuffer")]
    internal static partial void DestroyFramebuffer(Device device, Framebuffer framebuffer, AllocationCallbacks* allocator);

    [LibraryImport(LibraryName, EntryPoint = "vkCmdBeginRenderPass2")]
    internal static partial void CmdBeginRenderPass2(CommandBuffer commandBuffer, RenderPassBeginInfo* beginInfo,
        SubpassBeginInfo* subpassBegin);

    [LibraryImport(LibraryName, EntryPoint = "vkCmdEndRenderPass2")]
    internal static partial void CmdEndRenderPass2(CommandBuffer commandBuffer, SubpassEndInfo* subpassEnd);
}

internal enum SubpassContents : uint
{
    Inline = 0,
}
