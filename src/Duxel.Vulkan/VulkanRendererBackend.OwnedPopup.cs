using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private readonly List<OwnedPopupPresentation> _ownedPopupPresentations = [];

    /// <summary>
    /// Presents an opaque paint-group output using this renderer's device. Call between
    /// renderer operations and create the surface on the popup's platform event thread.
    /// Dispose this presentation before disposing its native popup.
    /// </summary>
    public OwnedPopupPresentation CreateOwnedPopupPresentation(IPlatformOwnedPopup popup, UiTextureId paintGroupOutput)
        => CreateOwnedPopupPresentation(popup, paintGroupOutput, static create => create());

    internal OwnedPopupPresentation CreateOwnedPopupPresentation(IPlatformOwnedPopup popup, UiTextureId paintGroupOutput,
        Func<Func<nuint>, nuint> createOnPlatformThread)
    {
        ArgumentNullException.ThrowIfNull(popup);
        ObjectDisposedException.ThrowIf(_device.Handle == 0, this);
        var surface = createOnPlatformThread(() => popup.CreateSurface((nuint)_instance.Handle));
        var presentation = new OwnedPopupPresentation(this, popup, paintGroupOutput, new(surface));
        _ownedPopupPresentations.Add(presentation);
        return presentation;
    }

    public sealed class OwnedPopupPresentation : IDisposable
    {
        private readonly VulkanRendererBackend _renderer;
        private readonly IPlatformOwnedPopup _popup;
        private SurfaceKHR _surface;
        private SwapchainKHR _swapchain;
        private PlatformSize _extent;
        private Format _format;
        private CommandPool _pool;
        private CommandBuffer _command;
        private Semaphore _available;
        private Fence _copied;
        private Image[] _images = [];
        private Semaphore[] _ready = [];
        private readonly List<Fence> _presentFences = [];
        private Image _copySource;
        private bool _recreate;
        private bool _hasPresented;

        internal UiTextureId Output { get; set; }

        internal OwnedPopupPresentation(VulkanRendererBackend renderer, IPlatformOwnedPopup popup, UiTextureId output, SurfaceKHR surface)
        {
            _renderer = renderer;
            _popup = popup;
            Output = output;
            _surface = surface;
            try
            {
                Bool32 supported;
                Check(renderer._khrSurface.GetPhysicalDeviceSurfaceSupport(renderer._physicalDevice,
                    renderer._graphicsQueueFamily, _surface, &supported));
                if (!supported)
                    throw new NotSupportedException("The renderer's graphics queue cannot present to the popup surface.");

                var poolInfo = new CommandPoolCreateInfo
                {
                    SType = StructureType.CommandPoolCreateInfo,
                    QueueFamilyIndex = renderer._graphicsQueueFamily
                };
                CommandPool pool;
                Check(renderer._vk.CreateCommandPool(renderer._device, &poolInfo, null, &pool));
                _pool = pool;
                var allocation = new CommandBufferAllocateInfo
                {
                    SType = StructureType.CommandBufferAllocateInfo,
                    CommandPool = pool,
                    Level = CommandBufferLevel.Primary,
                    CommandBufferCount = 1
                };
                CommandBuffer command;
                Check(renderer._vk.AllocateCommandBuffers(renderer._device, &allocation, &command));
                _command = command;
                _available = CreateSemaphore();
                var fenceInfo = new FenceCreateInfo { SType = StructureType.FenceCreateInfo };
                Fence copied;
                Check(renderer._vk.CreateFence(renderer._device, &fenceInfo, null, &copied));
                _copied = copied;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>
        /// Prepares the swapchain at the popup's placed size. The popup may still be hidden
        /// and its paint group can be supplied later. Call between renderer operations.
        /// </summary>
        /// <returns>False when the native surface has yet to reach the requested size.</returns>
        public bool TryPrepare()
        {
            ObjectDisposedException.ThrowIf(_surface.Handle == 0, this);
            return EnsureSwapchain(_popup.FramebufferSize, _renderer._swapchainFormat);
        }

        /// <summary>Submits the latest output, or returns false when the output or a swapchain image is pending.</summary>
        public bool TryPresent() => TryPresent(null);

        internal bool TryPresent(UiOwnedPopupBlit? blit)
        {
            ObjectDisposedException.ThrowIf(_surface.Handle == 0, this);
            var renderer = _renderer;
            if (!renderer._paintGroupOutputs.TryGetValue(Output, out var group) || !group.Initialized ||
                !renderer._textures.TryGetValue(Output, out var source))
                return false;

            var size = _popup.FramebufferSize;
            if (size.Width != source.Width || size.Height != source.Height)
                return false;
            if (_copySource.Handle != 0)
            {
                if (!renderer.IsFenceComplete(_copied))
                    return false;
                _copySource = default;
            }
            if (!EnsureSwapchain(size, source.Format))
                return false;

            var completedPresents = 0;
            while (completedPresents < _presentFences.Count && renderer.IsFenceComplete(_presentFences[completedPresents]))
            {
                renderer._presentFencePool.Push(_presentFences[completedPresents]);
                completedPresents++;
            }
            _presentFences.RemoveRange(0, completedPresents);
            uint index;
            var acquire = renderer._khrSwapchain.AcquireNextImage(renderer._device, _swapchain, 0, _available, default, &index);
            if (acquire is Result.NotReady or Result.Timeout)
                return false;
            if (acquire == Result.ErrorOutOfDateKhr)
            {
                _recreate = true;
                return false;
            }
            if (acquire != Result.SuboptimalKhr)
                Check(acquire);

            RecordCopy(source.Image, _images[index], blit);
            var available = _available;
            var ready = _ready[index];
            var command = _command;
            var copied = _copied;
            var stage = PipelineStageFlags.TransferBit;
            var submit = new SubmitInfo
            {
                SType = StructureType.SubmitInfo,
                WaitSemaphoreCount = 1,
                PWaitSemaphores = &available,
                PWaitDstStageMask = &stage,
                CommandBufferCount = 1,
                PCommandBuffers = &command,
                SignalSemaphoreCount = 1,
                PSignalSemaphores = &ready
            };
            Check(renderer._vk.ResetFences(renderer._device, 1, &copied));
            Check(renderer._vk.QueueSubmit(renderer._graphicsQueue, 1, &submit, copied));
            _copySource = source.Image;

            var swapchain = _swapchain;
            var present = new PresentInfoKHR
            {
                SType = StructureType.PresentInfoKhr,
                WaitSemaphoreCount = 1,
                PWaitSemaphores = &ready,
                SwapchainCount = 1,
                PSwapchains = &swapchain,
                PImageIndices = &index
            };
            var fence = default(Fence);
            var fenceInfo = new SwapchainPresentFenceInfoEXT
            {
                SType = StructureType.SwapchainPresentFenceInfoEXT,
                SwapchainCount = 1,
                PFences = &fence
            };
            if (renderer._swapchainMaintenanceEnabled)
            {
                fence = renderer.RentPresentFence();
                present.PNext = &fenceInfo;
            }
            var result = renderer._khrSwapchain.QueuePresent(renderer._graphicsQueue, &present);
            if (fence.Handle != 0)
            {
                if (result is Result.Success or Result.SuboptimalKhr or Result.ErrorOutOfDateKhr or Result.ErrorSurfaceLostKhr)
                    _presentFences.Add(fence);
                else
                    renderer._vk.DestroyFence(renderer._device, fence, null);
            }
            _recreate = acquire == Result.SuboptimalKhr || result is Result.SuboptimalKhr or Result.ErrorOutOfDateKhr;
            if (result == Result.ErrorOutOfDateKhr)
                return false;
            if (result != Result.SuboptimalKhr)
                Check(result);
            if (!_hasPresented)
            {
                _hasPresented = true;
                renderer._options.DiagnosticsLog?.Invoke($"VulkanPopup[FirstSubmit] {_extent.Width}x{_extent.Height}");
            }
            return true;
        }

        private bool EnsureSwapchain(PlatformSize size, Format format)
        {
            if (_swapchain.Handle != 0 && !_recreate && _extent == size && _format == format)
                return true;
            ReleaseSwapchain();
            return CreateSwapchain(size, format);
        }

        private bool CreateSwapchain(PlatformSize size, Format format)
        {
            var renderer = _renderer;
            SurfaceCapabilitiesKHR caps;
            Check(renderer._khrSurface.GetPhysicalDeviceSurfaceCapabilities(renderer._physicalDevice, _surface, &caps));
            var width = (uint)size.Width;
            var height = (uint)size.Height;
            if ((caps.CurrentExtent.Width != uint.MaxValue && (caps.CurrentExtent.Width != width || caps.CurrentExtent.Height != height)) ||
                width < caps.MinImageExtent.Width || width > caps.MaxImageExtent.Width ||
                height < caps.MinImageExtent.Height || height > caps.MaxImageExtent.Height)
                return false;
            if ((caps.SupportedUsageFlags & ImageUsageFlags.TransferDstBit) == 0)
                throw new NotSupportedException("The popup swapchain cannot be a transfer destination.");

            uint count = 0;
            Check(renderer._khrSurface.GetPhysicalDeviceSurfaceFormats(renderer._physicalDevice, _surface, &count, null));
            var formats = new SurfaceFormatKHR[count];
            fixed (SurfaceFormatKHR* ptr = formats)
                Check(renderer._khrSurface.GetPhysicalDeviceSurfaceFormats(renderer._physicalDevice, _surface, &count, ptr));
            var selectedIndex = Array.FindIndex(formats, candidate => candidate.Format == format || candidate.Format == Format.Undefined);
            if (selectedIndex < 0)
                throw new NotSupportedException("The popup surface cannot present the renderer's paint-group format.");
            var imageCount = caps.MinImageCount + 1;
            if (caps.MaxImageCount != 0)
                imageCount = Math.Min(imageCount, caps.MaxImageCount);
            var info = new SwapchainCreateInfoKHR
            {
                SType = StructureType.SwapchainCreateInfoKhr,
                Surface = _surface,
                MinImageCount = imageCount,
                ImageFormat = format,
                ImageColorSpace = formats[selectedIndex].ColorSpace,
                ImageExtent = new(width, height),
                ImageArrayLayers = 1,
                ImageUsage = ImageUsageFlags.TransferDstBit,
                ImageSharingMode = SharingMode.Exclusive,
                PreTransform = caps.CurrentTransform,
                CompositeAlpha = ChooseCompositeAlpha(caps.SupportedCompositeAlpha),
                PresentMode = PresentModeKHR.FifoKhr,
                Clipped = true
            };
            renderer._options.DiagnosticsLog?.Invoke($"VulkanPopup[SwapchainBegin] {size.Width}x{size.Height} FIFO");
            SwapchainKHR swapchain;
            var create = renderer._khrSwapchain.CreateSwapchain(renderer._device, &info, null, &swapchain);
            if (create == Result.ErrorOutOfDateKhr)
                return false;
            Check(create);
            _swapchain = swapchain;
            try
            {
                Check(renderer._khrSwapchain.GetSwapchainImages(renderer._device, swapchain, &count, null));
                _images = new Image[count];
                fixed (Image* images = _images)
                    Check(renderer._khrSwapchain.GetSwapchainImages(renderer._device, swapchain, &count, images));
                _ready = new Semaphore[count];
                for (var i = 0; i < _ready.Length; i++)
                    _ready[i] = CreateSemaphore();
            }
            catch
            {
                ReleaseSwapchain();
                throw;
            }
            _extent = size;
            _format = format;
            _recreate = false;
            _hasPresented = false;
            renderer._options.DiagnosticsLog?.Invoke($"VulkanPopup[SwapchainReady] {size.Width}x{size.Height} images={_images.Length}");
            return true;
        }

        private Semaphore CreateSemaphore()
        {
            var info = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
            Semaphore result;
            Check(_renderer._vk.CreateSemaphore(_renderer._device, &info, null, &result));
            return result;
        }

        private void RecordCopy(Image source, Image destination, UiOwnedPopupBlit? blit)
        {
            var renderer = _renderer;
            Check(renderer._vk.ResetCommandPool(renderer._device, _pool, 0));
            renderer.BeginCommandBufferRecording(_command);
            var barriers = stackalloc ImageMemoryBarrier[2];
            barriers[0] = PaintGroupBarrier(source, ImageLayout.ShaderReadOnlyOptimal, ImageLayout.TransferSrcOptimal,
                AccessFlags.ShaderReadBit | AccessFlags.ColorAttachmentWriteBit, AccessFlags.TransferReadBit);
            barriers[1] = PaintGroupBarrier(destination, ImageLayout.Undefined, ImageLayout.TransferDstOptimal,
                0, AccessFlags.TransferWriteBit);
            renderer._vk.CmdPipelineBarrier(_command, PipelineStageFlags.FragmentShaderBit | PipelineStageFlags.ColorAttachmentOutputBit,
                PipelineStageFlags.TransferBit, 0, 0, null, 0, null, 2, barriers);
            var layer = new ImageSubresourceLayers { AspectMask = ImageAspectFlags.ColorBit, LayerCount = 1 };
            if (blit is { Source: var from, Destination: var to })
            {
                var region = new ImageBlit
                {
                    SrcSubresource = layer, SrcStart = new(from.X, from.Y, 0), SrcEnd = new(from.X + from.Width, from.Y + from.Height, 1),
                    DstSubresource = layer, DstStart = new(to.X, to.Y, 0), DstEnd = new(to.X + to.Width, to.Y + to.Height, 1)
                };
                renderer._vk.CmdBlitImage(_command, source, ImageLayout.TransferSrcOptimal, destination, ImageLayout.TransferDstOptimal, 1, &region, Filter.Linear);
            }
            else
            {
                var copy = new ImageCopy
                {
                    SrcSubresource = layer,
                    DstSubresource = layer,
                    Extent = new Extent3D { Width = (uint)_extent.Width, Height = (uint)_extent.Height, Depth = 1 }
                };
                renderer._vk.CmdCopyImage(_command, source, ImageLayout.TransferSrcOptimal, destination, ImageLayout.TransferDstOptimal, 1, &copy);
            }
            barriers[0] = PaintGroupBarrier(source, ImageLayout.TransferSrcOptimal, ImageLayout.ShaderReadOnlyOptimal,
                AccessFlags.TransferReadBit, AccessFlags.ShaderReadBit | AccessFlags.ColorAttachmentWriteBit);
            barriers[1] = PaintGroupBarrier(destination, ImageLayout.TransferDstOptimal, ImageLayout.PresentSrcKhr,
                AccessFlags.TransferWriteBit, 0);
            renderer._vk.CmdPipelineBarrier(_command, PipelineStageFlags.TransferBit,
                PipelineStageFlags.FragmentShaderBit | PipelineStageFlags.ColorAttachmentOutputBit, 0, 0, null, 0, null, 2, barriers);
            renderer.EndCommandBufferRecording(_command);
        }

        internal void CompleteCopyFrom(Image image)
        {
            if (_copySource.Handle == image.Handle && image.Handle != 0)
                CompleteCopy();
        }

        private void CompleteCopy()
        {
            if (_copySource.Handle == 0)
                return;
            var copied = _copied;
            var result = _renderer._vk.WaitForFences(_renderer._device, 1, &copied, true, ulong.MaxValue);
            if (result != Result.ErrorDeviceLost)
                Check(result);
            _copySource = default;
        }

        private void ReleaseSwapchain()
        {
            if (_swapchain.Handle == 0)
                return;
            var renderer = _renderer;
            CompleteCopy();
            if (renderer._swapchainMaintenanceEnabled)
            {
                if (_presentFences.Count > 0)
                {
                    var fence = _presentFences[^1];
                    var result = renderer._vk.WaitForFences(renderer._device, 1, &fence, true, ulong.MaxValue);
                    if (result != Result.ErrorDeviceLost)
                        Check(result);
                    renderer.RecyclePresentFences(_presentFences);
                }
            }
            else
                _ = renderer.TryWaitForDeviceIdle("RetireOwnedPopupSwapchain", finalCleanup: true);
            foreach (var semaphore in _ready)
                if (semaphore.Handle != 0)
                    renderer._vk.DestroySemaphore(renderer._device, semaphore, null);
            renderer._khrSwapchain.DestroySwapchain(renderer._device, _swapchain, null);
            _swapchain = default;
            _ready = [];
            _images = [];
        }

        public void Dispose()
        {
            if (_surface.Handle == 0)
                return;
            var renderer = _renderer;
            ReleaseSwapchain();
            if (_copied.Handle != 0)
                renderer._vk.DestroyFence(renderer._device, _copied, null);
            if (_available.Handle != 0)
                renderer._vk.DestroySemaphore(renderer._device, _available, null);
            if (_pool.Handle != 0)
                renderer._vk.DestroyCommandPool(renderer._device, _pool, null);
            renderer._khrSurface.DestroySurface(renderer._instance, _surface, null);
            _surface = default;
            renderer._ownedPopupPresentations.Remove(this);
        }
    }
}
