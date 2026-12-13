using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private bool _captureFrame;
    private Buffer _captureBuffer;
    private DeviceMemory _captureMemory;
    private int _captureBytes;

    /// <summary>Synchronously read this application's next submitted frame. Returns false when a fresh frame is needed.</summary>
    public bool TryRenderAndCapture(UiDrawData drawData, out UiImageData image)
    {
        image = default;
        if (_platform.IsWindowCaptureExcluded) throw new InvalidOperationException("Frame capture is disabled for this window.");
        if (_captureFrame) throw new InvalidOperationException("A capture is already in progress.");
        _captureFrame = true;
        try
        {
            bool presented = TryRenderDrawData(drawData);
            if (_captureBuffer.Handle == 0) return false;
            WaitForAllInFlightFrameFences();
            if (!presented) return false;
            void* mapped;
            Check(_vk.MapMemory(_device, _captureMemory, 0, (nuint)_captureBytes, 0, &mapped));
            byte[] pixels;
            try { pixels = new ReadOnlySpan<byte>(mapped, _captureBytes).ToArray(); }
            finally { _vk.UnmapMemory(_device, _captureMemory); }
            if (_swapchainFormat is Format.B8G8R8A8Unorm or Format.B8G8R8A8Srgb)
                for (int i = 0; i < pixels.Length; i += 4)
                    (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
            image = new((int)_frameRenderExtent.Width, (int)_frameRenderExtent.Height, pixels);
            return true;
        }
        finally
        {
            if (_captureBuffer.Handle != 0) _vk.DestroyBuffer(_device, _captureBuffer, null);
            if (_captureMemory.Handle != 0) _vk.FreeMemory(_device, _captureMemory, null);
            _captureBuffer = default;
            _captureMemory = default;
            _captureFrame = false;
        }
    }

    private void RecordFrameCopy(CommandBuffer commandBuffer, uint imageIndex)
    {
        if (_swapchainFormat is not (Format.B8G8R8A8Unorm or Format.B8G8R8A8Srgb or Format.R8G8B8A8Unorm or Format.R8G8B8A8Srgb))
            throw new NotSupportedException("Frame capture requires an RGBA or BGRA 8-bit surface.");
        _captureBytes = checked((int)(_frameRenderExtent.Width * _frameRenderExtent.Height * 4));
        CreateBuffer((nuint)_captureBytes, BufferUsageFlags.TransferDstBit,
            MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit, out _captureBuffer, out _captureMemory);
        var region = new BufferImageCopy
        {
            ImageSubresource = new ImageSubresourceLayers { AspectMask = ImageAspectFlags.ColorBit, LayerCount = 1 },
            ImageExtent = new Extent3D(_frameRenderExtent.Width, _frameRenderExtent.Height, 1),
        };
        CopyColorAttachment(commandBuffer, imageIndex, _captureBuffer, region);
    }

    private void CopyColorAttachment(CommandBuffer commandBuffer, uint imageIndex, Buffer buffer, BufferImageCopy region)
    {
        var barrier = new ImageMemoryBarrier
        {
            SType = StructureType.ImageMemoryBarrier,
            SrcAccessMask = AccessFlags.ColorAttachmentWriteBit,
            DstAccessMask = AccessFlags.TransferReadBit,
            OldLayout = ImageLayout.ColorAttachmentOptimal,
            NewLayout = ImageLayout.TransferSrcOptimal,
            SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
            DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
            Image = _swapchainImages[imageIndex],
            SubresourceRange = new ImageSubresourceRange { AspectMask = ImageAspectFlags.ColorBit, LevelCount = 1, LayerCount = 1 },
        };
        _vk.CmdPipelineBarrier(commandBuffer, PipelineStageFlags.ColorAttachmentOutputBit, PipelineStageFlags.TransferBit,
            0, 0, null, 0, null, 1, &barrier);
        _vk.CmdCopyImageToBuffer(commandBuffer, _swapchainImages[imageIndex], ImageLayout.TransferSrcOptimal,
            buffer, 1, &region);
        barrier.SrcAccessMask = AccessFlags.TransferReadBit;
        barrier.DstAccessMask = AccessFlags.ColorAttachmentWriteBit;
        barrier.OldLayout = ImageLayout.TransferSrcOptimal;
        barrier.NewLayout = ImageLayout.ColorAttachmentOptimal;
        _vk.CmdPipelineBarrier(commandBuffer, PipelineStageFlags.TransferBit, PipelineStageFlags.ColorAttachmentOutputBit,
            0, 0, null, 0, null, 1, &barrier);
    }
}
