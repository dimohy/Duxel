using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private UiTextureId? _themeSnapshot;

    private void RetireUnusedThemeSnapshot(UiTextureId? incoming)
    {
        if (_themeSnapshot is not { } id)
            return;
        var texture = _textures[id];
        if (id == incoming && texture.Width == _frameRenderExtent.Width && texture.Height == _frameRenderExtent.Height
            && texture.Format == _swapchainFormat)
            return;
        RetireThemeSnapshot(id);
        _themeSnapshot = null;
    }

    private void RetireThemeSnapshot(UiTextureId id)
    {
        _colorImageTextures.Remove(id);
        DestroyTexture(id);
    }

    private void RecordThemeSnapshot(CommandBuffer command, uint imageIndex, UiTextureId id)
    {
        var width = checked((int)_frameRenderExtent.Width);
        var height = checked((int)_frameRenderExtent.Height);
        var bytes = CreateImage(width, height, _swapchainFormat, ImageTiling.Optimal,
            ImageUsageFlags.SampledBit | ImageUsageFlags.TransferDstBit,
            MemoryPropertyFlags.DeviceLocalBit, out var image, out var memory);
        var view = default(ImageView);
        try
        {
            view = CreateImageView(image, _swapchainFormat,
                new(ComponentSwizzle.Identity, ComponentSwizzle.Identity, ComponentSwizzle.Identity, ComponentSwizzle.One));
            var slot = AllocateBindlessTextureSlot(view, false);
            _textures.Add(id, new(image, memory, view, slot, width, height, _swapchainFormat, bytes));
            _colorImageTextures.Add(id);
        }
        catch
        {
            if (view.Handle != 0)
                _vk.DestroyImageView(_device, view, null);
            DestroyBoundImage(image, memory, default);
            throw;
        }

        var source = _swapchainImages[imageIndex];
        TransitionImageLayout(command, source, ImageLayout.ColorAttachmentOptimal, ImageLayout.TransferSrcOptimal);
        TransitionImageLayout(command, image, ImageLayout.Undefined, ImageLayout.TransferDstOptimal);
        var layers = new ImageSubresourceLayers { AspectMask = ImageAspectFlags.ColorBit, LayerCount = 1 };
        var copy = new ImageCopy
        {
            SrcSubresource = layers,
            DstSubresource = layers,
            Extent = new Extent3D { Width = _frameRenderExtent.Width, Height = _frameRenderExtent.Height, Depth = 1 }
        };
        _vk.CmdCopyImage(command, source, ImageLayout.TransferSrcOptimal, image, ImageLayout.TransferDstOptimal, 1, &copy);
        TransitionImageLayout(command, source, ImageLayout.TransferSrcOptimal, ImageLayout.ColorAttachmentOptimal);
        TransitionImageLayout(command, image, ImageLayout.TransferDstOptimal, ImageLayout.ShaderReadOnlyOptimal);

        // On a rapid reversal, the image we just copied can contain the previous reveal.
        if (_themeSnapshot is { } previous)
            RetireThemeSnapshot(previous);
        _themeSnapshot = id;
    }
}
