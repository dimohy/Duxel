using Duxel.Core;
using System.Collections.Generic;
using System;
using VkBuffer = Duxel.Vulkan.Buffer;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private unsafe void CreateImageViews()
    {
        _swapchainImageViews = new ImageView[_swapchainImages.Length];

        for (var i = 0; i < _swapchainImages.Length; i++)
        {
            var createInfo = new ImageViewCreateInfo
            {
                SType = StructureType.ImageViewCreateInfo,
                Image = _swapchainImages[i],
                ViewType = ImageViewType.Type2D,
                Format = _swapchainFormat,
                Components = new ComponentMapping(
                    ComponentSwizzle.Identity,
                    ComponentSwizzle.Identity,
                    ComponentSwizzle.Identity,
                    ComponentSwizzle.Identity
                ),
                SubresourceRange = new ImageSubresourceRange(
                    ImageAspectFlags.ColorBit,
                    0,
                    1,
                    0,
                    1
                ),
            };

            ImageView view;
            Check(_vk.CreateImageView(_device, &createInfo, null, &view));
            _swapchainImageViews[i] = view;
        }
    }

    private void QueueBufferDestroy(VkBuffer buffer, DeviceMemory memory, StaticMemorySlice slice = default, bool geometry = false)
    {
        if (buffer.Handle is 0)
        {
            return;
        }

        if (_frames.Length == 0)
        {
            DestroyBufferResource(new BufferResource(buffer, memory), slice);
            return;
        }

        var frameCount = _frames.Length;
        var frame = _frameIndex % frameCount;
        var destroyFrame = _frameIndex + frameCount;
        _frames[frame].PendingBufferDestroys.Add(new PendingBufferDestroy(new BufferResource(buffer, memory), destroyFrame, slice, geometry));
    }

    private void DestroyBufferResource(BufferResource resource, StaticMemorySlice slice = default)
    {
        if (resource.Buffer.Handle is not 0)
        {
            _vk.DestroyBuffer(_device, resource.Buffer, null);
        }

        if (resource.Memory.Handle is not 0)
        {
            _vk.FreeMemory(_device, resource.Memory, null);
        }

        if (slice.Page is not null)
            ReleaseStaticMemoryRange(in slice);
    }

    // Called only after this slot's fence completed. Retirement is attached to
    // slot q % N with deadline q + N; that fence covers submission q and all
    // earlier graphics submissions that could reference the removed resource.
    private void FlushRetiredBuffersAfterFrameFence(int frame)
    {
        if (_frames.Length == 0)
        {
            return;
        }

        var list = _frames[frame].PendingBufferDestroys;
        if (list.Count == 0)
        {
            return;
        }

        var hasDueDestroy = false;
        for (var i = 0; i < list.Count; i++)
        {
            if (_frameIndex >= list[i].DestroyFrame)
            {
                hasDueDestroy = true;
                break;
            }
        }

        if (!hasDueDestroy)
        {
            return;
        }

        var write = 0;
        for (var i = 0; i < list.Count; i++)
        {
            var entry = list[i];
            if (_frameIndex >= entry.DestroyFrame)
            {
                DestroyBufferResource(entry.Resource, entry.StaticMemory);
                continue;
            }

            list[write++] = entry;
        }

        if (write < list.Count)
        {
            list.RemoveRange(write, list.Count - write);
        }
    }

    private void FlushPendingBufferDestroysAll()
    {
        if (_frames.Length == 0)
        {
            return;
        }

        // The caller has already established that the device is idle or lost.
        RecycleAllVectorWorkAfterFrameFences();

        for (var i = 0; i < _frames.Length; i++)
        {
            var list = _frames[i].PendingBufferDestroys;
            foreach (var entry in list)
            {
                DestroyBufferResource(entry.Resource, entry.StaticMemory);
            }
            list.Clear();
        }
    }

    private unsafe void CreateBuffer(
        nuint size,
        BufferUsageFlags usage,
        MemoryPropertyFlags properties,
        out VkBuffer buffer,
        out DeviceMemory memory,
        MemoryPropertyFlags preferredProperties = 0
    )
    {
        buffer = CreateUnboundBuffer(size, usage);

        _vk.GetBufferMemoryRequirements(_device, buffer, out var memRequirements);

        // Memory type selection is capability policy: when the caller states a
        // preferred set (e.g. BAR memory for shader-pulled dynamic geometry) and
        // the device exposes it, that type is used; otherwise the required set
        // decides. Missing required properties still fail explicitly.
        var plainTypeIndex = FindMemoryType(memRequirements.MemoryTypeBits, properties);
        var memoryTypeIndex = preferredProperties is not 0
            && TryFindMemoryType(memRequirements.MemoryTypeBits, properties | preferredProperties, out var preferredTypeIndex)
            ? preferredTypeIndex
            : plainTypeIndex;
        var deviceAddress = (usage & BufferUsageFlags.ShaderDeviceAddressBit) != 0;
        var result = AllocateBufferMemory(memRequirements.Size, memoryTypeIndex, deviceAddress, out memory);
        FailValidationAllocation(memoryTypeIndex, memory, ref result);
        // The part of the video memory that the CPU can write may be full.
        if (result == Result.ErrorOutOfDeviceMemory && memoryTypeIndex != plainTypeIndex)
            result = AllocateBufferMemory(memRequirements.Size, plainTypeIndex, deviceAddress, out memory);
        Check(result);
        Check(_vk.BindBufferMemory(_device, buffer, memory, 0));
    }

    private VkBuffer CreateUnboundBuffer(nuint size, BufferUsageFlags usage)
    {
        var queueFamilies = stackalloc uint[2];
        uint queueFamilyIndexCount = 0;
        uint* queueFamilyIndices = null;
        var sharingMode = SharingMode.Exclusive;
        if (_transferQueueFamily != _graphicsQueueFamily)
        {
            queueFamilies[0] = _graphicsQueueFamily;
            queueFamilies[1] = _transferQueueFamily;
            queueFamilyIndexCount = 2;
            queueFamilyIndices = queueFamilies;
            sharingMode = SharingMode.Concurrent;
        }

        var bufferInfo = stackalloc BufferCreateInfo[1];
        bufferInfo[0] = new BufferCreateInfo
        {
            SType = StructureType.BufferCreateInfo,
            Size = size,
            Usage = usage,
            SharingMode = sharingMode,
            QueueFamilyIndexCount = queueFamilyIndexCount,
            PQueueFamilyIndices = queueFamilyIndices,
        };

        var localBuffer = default(VkBuffer);
        Check(_vk.CreateBuffer(_device, bufferInfo, null, &localBuffer));
        return localBuffer;
    }

    private DeviceMemory AllocateBufferMemory(ulong size, uint memoryTypeIndex, bool deviceAddress)
    {
        Check(AllocateBufferMemory(size, memoryTypeIndex, deviceAddress, out var memory));
        return memory;
    }

    private Result AllocateBufferMemory(ulong size, uint memoryTypeIndex, bool deviceAddress, out DeviceMemory memory)
    {
        var flags = new MemoryAllocateFlagsInfo
        {
            SType = StructureType.MemoryAllocateFlagsInfo,
            Flags = MemoryAllocateFlags.DeviceAddressBit,
        };
        var allocation = new MemoryAllocateInfo
        {
            SType = StructureType.MemoryAllocateInfo,
            PNext = deviceAddress ? (nint)(&flags) : 0,
            AllocationSize = size,
            MemoryTypeIndex = memoryTypeIndex,
        };
        var allocated = default(DeviceMemory);
        var result = _vk.AllocateMemory(_device, &allocation, null, &allocated);
        memory = allocated;
        return result;
    }

    private ulong GetBufferDeviceAddress(VkBuffer buffer)
    {
        var info = new BufferDeviceAddressInfo
        {
            SType = StructureType.BufferDeviceAddressInfo,
            Buffer = buffer,
        };
        return _vk.GetBufferDeviceAddress(_device, &info);
    }

    private unsafe ulong CreateImage(
        int width,
        int height,
        Format format,
        ImageTiling tiling,
        ImageUsageFlags usage,
        MemoryPropertyFlags properties,
        out Image image,
        out DeviceMemory memory,
        SampleCountFlags samples = SampleCountFlags.Count1Bit,
        uint mipLevels = 1
    )
        => CreateBoundImage(width, height, format, tiling, usage, properties,
            samples, false, out image, out memory, out _, out _, mipLevels);

    private ulong CreateBoundImage(
        int width, int height, Format format, ImageTiling tiling, ImageUsageFlags usage,
        MemoryPropertyFlags properties, SampleCountFlags samples, bool shareTextMemory,
        out Image image, out DeviceMemory memory, out StaticMemorySlice slice, out bool hostTransfer, uint mipLevels = 1, int depth = 1)
    {
        var queueFamilies = stackalloc uint[2];
        uint queueFamilyIndexCount = 0;
        uint* queueFamilyIndices = null;
        var sharingMode = SharingMode.Exclusive;
        if (_transferQueueFamily != _graphicsQueueFamily)
        {
            queueFamilies[0] = _graphicsQueueFamily;
            queueFamilies[1] = _transferQueueFamily;
            queueFamilyIndexCount = 2;
            queueFamilyIndices = queueFamilies;
            sharingMode = SharingMode.Concurrent;
        }

        var imageInfo = stackalloc ImageCreateInfo[1];
        imageInfo[0] = new ImageCreateInfo
        {
            SType = StructureType.ImageCreateInfo,
            ImageType = depth > 1 ? ImageType.Type3D : ImageType.Type2D,
            Extent = new Extent3D((uint)width, (uint)height, (uint)depth),
            MipLevels = mipLevels,
            ArrayLayers = 1,
            Format = format,
            Tiling = tiling,
            InitialLayout = ImageLayout.Undefined,
            Usage = usage,
            Samples = samples,
            SharingMode = sharingMode,
            QueueFamilyIndexCount = queueFamilyIndexCount,
            PQueueFamilyIndices = queueFamilyIndices,
        };

        var localImage = default(Image);
        Check(_vk.CreateImage(_device, imageInfo, null, &localImage));
        hostTransfer = (usage & ImageUsageFlags.HostTransferBit) != 0;
        _vk.GetImageMemoryRequirements(_device, localImage, out var requirements);
        if (hostTransfer && !TryFindMemoryType(requirements.MemoryTypeBits, properties, out _))
        {
            // HOST_TRANSFER can change the compatible memory types. Keep device-local sampling.
            _vk.DestroyImage(_device, localImage, null);
            return CreateBoundImage(width, height, format, tiling, usage & ~ImageUsageFlags.HostTransferBit,
                properties, samples, shareTextMemory, out image, out memory, out slice, out hostTransfer);
        }
        image = localImage;
        memory = default;
        slice = default;
        try
        {
            var type = FindMemoryType(requirements.MemoryTypeBits, properties);
            if (shareTextMemory && requirements.Size <= TextImageMemoryPageBytes)
            {
                // These are ordinary optimal-tiled images with no external memory.
                // Use image-only pages to keep them separate from linear buffers.
                slice = RentTextImageMemory(type, requirements.Size, requirements.Alignment);
                Check(_vk.BindImageMemory(_device, image, slice.Page!.Memory, slice.Offset));
            }
            else
            {
                memory = AllocateBufferMemory(requirements.Size, type, deviceAddress: false);
                Check(_vk.BindImageMemory(_device, image, memory, 0));
            }
            return requirements.Size;
        }
        catch
        {
            DestroyBoundImage(image, memory, slice);
            throw;
        }
    }

    private void DestroyBoundImage(Image image, DeviceMemory memory, in StaticMemorySlice slice)
    {
        _vk.DestroyImage(_device, image, null);
        if (slice.Page is not null)
            ReleaseTextImageMemory(slice);
        else if (memory.Handle != 0)
            _vk.FreeMemory(_device, memory, null);
    }

    private ImageView CreateImageView(Image image, Format format, ComponentMapping components = default,
        ImageAspectFlags aspect = ImageAspectFlags.ColorBit, uint mipLevels = 1, ImageViewType type = ImageViewType.Type2D)
    {
        var viewInfo = new ImageViewCreateInfo
        {
            SType = StructureType.ImageViewCreateInfo,
            Image = image,
            ViewType = type,
            Format = format,
            Components = components,
            SubresourceRange = new ImageSubresourceRange
            {
                AspectMask = aspect,
                BaseMipLevel = 0,
                LevelCount = mipLevels,
                BaseArrayLayer = 0,
                LayerCount = 1,
            },
        };

        ImageView view = default;
        Check(_vk.CreateImageView(_device, &viewInfo, null, &view));
        return view;
    }

    private uint FindMemoryType(uint typeFilter, MemoryPropertyFlags properties)
    {
        if (TryFindMemoryType(typeFilter, properties, out var index))
        {
            return index;
        }

        throw new InvalidOperationException("Failed to find a suitable memory type.");
    }

    private bool TryFindMemoryType(uint typeFilter, MemoryPropertyFlags properties, out uint index)
    {
        for (var i = 0; i < _memoryProperties.MemoryTypeCount; i++)
        {
            if ((typeFilter & (1u << i)) == 0)
            {
                continue;
            }

            if ((_memoryProperties.GetMemoryType((int)i).PropertyFlags & properties) == properties)
            {
                index = (uint)i;
                return true;
            }
        }

        index = 0;
        return false;
    }

    private static Format ToVkFormat(UiTextureFormat format) => format switch
    {
        UiTextureFormat.Rgba8Unorm => Format.R8G8B8A8Unorm,
        UiTextureFormat.Rgba8Srgb => Format.R8G8B8A8Srgb,
        UiTextureFormat.R8CoverageUnorm or UiTextureFormat.R8GlyphAlpha => Format.R8Unorm,
        UiTextureFormat.Bc1RgbUnorm => Format.Bc1RgbUnormBlock,
        UiTextureFormat.Bc1RgbSrgb => Format.Bc1RgbSrgbBlock,
        UiTextureFormat.Bc5Unorm => Format.Bc5UnormBlock,
        UiTextureFormat.Bc7Unorm => Format.Bc7UnormBlock,
        UiTextureFormat.Bc7Srgb => Format.Bc7SrgbBlock,
        UiTextureFormat.Astc4x4Unorm => Format.Astc4x4UnormBlock,
        UiTextureFormat.Astc4x4Srgb => Format.Astc4x4SrgbBlock,
        UiTextureFormat.Etc2RgbaUnorm => Format.Etc2RgbaUnormBlock,
        UiTextureFormat.Etc2RgbaSrgb => Format.Etc2RgbaSrgbBlock,
        UiTextureFormat.Etc2RgbUnorm => Format.Etc2RgbUnormBlock,
        UiTextureFormat.Etc2RgbSrgb => Format.Etc2RgbSrgbBlock,
        UiTextureFormat.EacRg11Unorm => Format.EacR11G11UnormBlock,
        _ => throw new InvalidOperationException($"Unsupported texture format: {format}.")
    };

    private unsafe void CreateMsaaColorImage()
    {
        if(_msaaColorImage.Handle!=0)return;
        if (_msaaSampleCount == SampleCountFlags.Count1Bit)
        {
            _msaaColorImage = default;
            _msaaColorMemory = default;
            _msaaColorImageView = default;
            _msaaColorAllocationBytes=0;_msaaColorExtent=default;
            return;
        }

        var extent=UsesResizableMsaaCapacity()
            ?new Extent2D(RoundRenderTargetCapacity(_swapchainExtent.Width,_maxImageDimension2D),RoundRenderTargetCapacity(_swapchainExtent.Height,_maxImageDimension2D))
            :_swapchainExtent;
        _msaaColorExtent=extent;
        var imageInfo = new ImageCreateInfo
        {
            SType = StructureType.ImageCreateInfo,
            ImageType = ImageType.Type2D,
            Extent = new Extent3D(extent.Width, extent.Height, 1),
            MipLevels = 1,
            ArrayLayers = 1,
            Format = _swapchainFormat,
            Tiling = ImageTiling.Optimal,
            InitialLayout = ImageLayout.Undefined,
            Usage = ImageUsageFlags.TransientAttachmentBit | ImageUsageFlags.ColorAttachmentBit,
            Samples = _msaaSampleCount,
            SharingMode = SharingMode.Exclusive,
        };

        fixed (Image* img = &_msaaColorImage)
        {
            Check(_vk.CreateImage(_device, &imageInfo, null, img));
        }

        _vk.GetImageMemoryRequirements(_device, _msaaColorImage, out var memRequirements);
        _msaaColorAllocationBytes=memRequirements.Size;

        var allocInfo = new MemoryAllocateInfo
        {
            SType = StructureType.MemoryAllocateInfo,
            AllocationSize = memRequirements.Size,
            MemoryTypeIndex = FindMemoryType(memRequirements.MemoryTypeBits, MemoryPropertyFlags.DeviceLocalBit),
        };

        fixed (DeviceMemory* mem = &_msaaColorMemory)
        {
            Check(_vk.AllocateMemory(_device, &allocInfo, null, mem));
        }

        Check(_vk.BindImageMemory(_device, _msaaColorImage, _msaaColorMemory, 0));

        var viewInfo = new ImageViewCreateInfo
        {
            SType = StructureType.ImageViewCreateInfo,
            Image = _msaaColorImage,
            ViewType = ImageViewType.Type2D,
            Format = _swapchainFormat,
            SubresourceRange = new ImageSubresourceRange
            {
                AspectMask = ImageAspectFlags.ColorBit,
                BaseMipLevel = 0,
                LevelCount = 1,
                BaseArrayLayer = 0,
                LayerCount = 1,
            },
        };

        fixed (ImageView* view = &_msaaColorImageView)
        {
            Check(_vk.CreateImageView(_device, &viewInfo, null, view));
        }
    }

    private void DestroyMsaaColorImage()
    {
        _msaaColorAllocationBytes=0;
        _msaaColorExtent=default;
        if (_msaaColorImageView.Handle is not 0)
        {
            DestroyRenderTargetView(_msaaColorImageView);
            _msaaColorImageView = default;
        }

        if (_msaaColorImage.Handle is not 0)
        {
            _vk.DestroyImage(_device, _msaaColorImage, null);
            _msaaColorImage = default;
        }

        if (_msaaColorMemory.Handle is not 0)
        {
            _vk.FreeMemory(_device, _msaaColorMemory, null);
            _msaaColorMemory = default;
        }
    }

    private readonly List<Image> _pendingTextureShaderReadTransitions = new();
    private readonly HashSet<ulong> _pendingTextureShaderReadTransitionImages = new();

    private int _profileImageTransitionCount;
    private int _profileImageTransitionToTransferDstCount;
    private int _profileImageTransitionToShaderReadCount;
    private int _profileImageTransitionPresentCount;
    private int _profileImageTransitionColorAttachmentCount;
    private int _profileImageTransitionTransferStageCompatibleCount;
    private int _profileImageTransitionGraphicsStageRequiredCount;
    private long _profileImageTransitionTicks;

    private readonly record struct ImageLayoutTransitionBarrier(
        AccessFlags SourceAccess,
        AccessFlags DestinationAccess,
        PipelineStageFlags SourceStage,
        PipelineStageFlags DestinationStage,
        bool TransferQueueStageCompatible);

    private void ResetImageTransitionProfileCounters()
    {
        _profileImageTransitionCount = 0;
        _profileImageTransitionToTransferDstCount = 0;
        _profileImageTransitionToShaderReadCount = 0;
        _profileImageTransitionPresentCount = 0;
        _profileImageTransitionColorAttachmentCount = 0;
        _profileImageTransitionTransferStageCompatibleCount = 0;
        _profileImageTransitionGraphicsStageRequiredCount = 0;
        _profileImageTransitionTicks = 0L;
    }

    private ImageLayout PrepareTextureUploadTransferLayout(Image image, ImageLayout initialLayout)
    {
        if (!UsesDedicatedTransferUploadQueue())
        {
            return initialLayout;
        }

        if (IsPendingTextureShaderReadTransition(image))
        {
            return ImageLayout.TransferDstOptimal;
        }

        if (initialLayout != ImageLayout.ShaderReadOnlyOptimal)
        {
            return initialLayout;
        }

        var prepareCommandBuffer = BeginTextureUploadPrepareCommands();
        TransitionImageLayout(
            prepareCommandBuffer,
            image,
            ImageLayout.ShaderReadOnlyOptimal,
            ImageLayout.TransferDstOptimal);
        return ImageLayout.TransferDstOptimal;
    }

    private void CompleteTextureUploadTransferLayout(CommandBuffer commandBuffer, Image image)
    {
        if (!UsesDedicatedTransferUploadQueue())
        {
            TransitionImageLayout(commandBuffer, image, ImageLayout.TransferDstOptimal, ImageLayout.ShaderReadOnlyOptimal);
            return;
        }

        QueuePendingTextureShaderReadTransition(image);
    }

    private void RecordPendingTextureShaderReadTransitions(CommandBuffer commandBuffer)
    {
        if (_pendingTextureShaderReadTransitions.Count is 0)
        {
            return;
        }

        for (var i = 0; i < _pendingTextureShaderReadTransitions.Count; i++)
        {
            TransitionImageLayout(
                commandBuffer,
                _pendingTextureShaderReadTransitions[i],
                ImageLayout.TransferDstOptimal,
                ImageLayout.ShaderReadOnlyOptimal);
        }

        _pendingTextureShaderReadTransitions.Clear();
        _pendingTextureShaderReadTransitionImages.Clear();
    }

    private void QueuePendingTextureShaderReadTransition(Image image)
    {
        if (_pendingTextureShaderReadTransitionImages.Add(image.Handle))
        {
            _pendingTextureShaderReadTransitions.Add(image);
        }
    }

    private bool IsPendingTextureShaderReadTransition(Image image)
    {
        return _pendingTextureShaderReadTransitionImages.Contains(image.Handle);
    }

    private void ForgetPendingTextureShaderReadTransition(Image image)
    {
        if (!_pendingTextureShaderReadTransitionImages.Remove(image.Handle))
        {
            return;
        }

        for (var i = 0; i < _pendingTextureShaderReadTransitions.Count; i++)
        {
            if (_pendingTextureShaderReadTransitions[i].Handle != image.Handle)
            {
                continue;
            }

            _pendingTextureShaderReadTransitions.RemoveAt(i);
            return;
        }
    }

    private void TransitionImageLayout(CommandBuffer commandBuffer, Image image, ImageLayout oldLayout, ImageLayout newLayout)
    {
        var transitionStart = BeginFrameProfileTiming(_profilingEnabled);
        var transition = ResolveImageLayoutTransitionBarrier(oldLayout, newLayout);
        var barrier = new ImageMemoryBarrier
        {
            SType = StructureType.ImageMemoryBarrier,
            OldLayout = oldLayout,
            NewLayout = newLayout,
            SrcAccessMask = transition.SourceAccess,
            DstAccessMask = transition.DestinationAccess,
            SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
            DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
            Image = image,
            SubresourceRange = new ImageSubresourceRange
            {
                AspectMask = ImageAspectFlags.ColorBit,
                BaseMipLevel = 0,
                LevelCount = 1,
                BaseArrayLayer = 0,
                LayerCount = 1,
            },
        };

        _vk.CmdPipelineBarrier(
            commandBuffer,
            transition.SourceStage,
            transition.DestinationStage,
            0,
            0,
            null,
            0,
            null,
            1,
            &barrier
        );

        RecordImageLayoutTransitionProfile(
            oldLayout,
            newLayout,
            transition.TransferQueueStageCompatible,
            EndFrameProfileTiming(_profilingEnabled, transitionStart));
    }

    private void RecordImageLayoutTransitionProfile(
        ImageLayout oldLayout,
        ImageLayout newLayout,
        bool transferQueueStageCompatible,
        long transitionTicks)
    {
        if (!_profilingEnabled)
        {
            return;
        }

        _profileImageTransitionCount++;
        _profileImageTransitionTicks += transitionTicks;

        if (newLayout == ImageLayout.TransferDstOptimal)
        {
            _profileImageTransitionToTransferDstCount++;
        }

        if (newLayout == ImageLayout.ShaderReadOnlyOptimal)
        {
            _profileImageTransitionToShaderReadCount++;
        }

        if (oldLayout == ImageLayout.PresentSrcKhr || newLayout == ImageLayout.PresentSrcKhr)
        {
            _profileImageTransitionPresentCount++;
        }

        if (oldLayout == ImageLayout.ColorAttachmentOptimal || newLayout == ImageLayout.ColorAttachmentOptimal)
        {
            _profileImageTransitionColorAttachmentCount++;
        }

        if (transferQueueStageCompatible)
        {
            _profileImageTransitionTransferStageCompatibleCount++;
        }
        else
        {
            _profileImageTransitionGraphicsStageRequiredCount++;
        }
    }

    private static ImageLayoutTransitionBarrier ResolveImageLayoutTransitionBarrier(
        ImageLayout oldLayout,
        ImageLayout newLayout)
    {
        if (oldLayout == ImageLayout.Undefined && newLayout == ImageLayout.TransferDstOptimal)
        {
            return CreateImageLayoutTransitionBarrier(
                0,
                AccessFlags.TransferWriteBit,
                PipelineStageFlags.TopOfPipeBit,
                PipelineStageFlags.TransferBit);
        }

        if (oldLayout == ImageLayout.ShaderReadOnlyOptimal && newLayout == ImageLayout.TransferDstOptimal)
        {
            return CreateImageLayoutTransitionBarrier(
                AccessFlags.ShaderReadBit,
                AccessFlags.TransferWriteBit,
                PipelineStageFlags.FragmentShaderBit,
                PipelineStageFlags.TransferBit);
        }

        if (oldLayout == ImageLayout.TransferDstOptimal && newLayout == ImageLayout.ShaderReadOnlyOptimal)
        {
            return CreateImageLayoutTransitionBarrier(
                AccessFlags.TransferWriteBit,
                AccessFlags.ShaderReadBit,
                PipelineStageFlags.TransferBit,
                PipelineStageFlags.FragmentShaderBit);
        }

        if (oldLayout == ImageLayout.PresentSrcKhr && newLayout == ImageLayout.TransferSrcOptimal)
        {
            return CreateImageLayoutTransitionBarrier(
                AccessFlags.MemoryReadBit,
                AccessFlags.TransferReadBit,
                PipelineStageFlags.BottomOfPipeBit,
                PipelineStageFlags.TransferBit);
        }

        if (oldLayout == ImageLayout.TransferSrcOptimal && newLayout == ImageLayout.PresentSrcKhr)
        {
            return CreateImageLayoutTransitionBarrier(
                AccessFlags.TransferReadBit,
                0,
                PipelineStageFlags.TransferBit,
                PipelineStageFlags.BottomOfPipeBit);
        }

        if (oldLayout == ImageLayout.Undefined && newLayout == ImageLayout.ColorAttachmentOptimal)
        {
            return CreateImageLayoutTransitionBarrier(
                0,
                AccessFlags.ColorAttachmentWriteBit,
                PipelineStageFlags.TopOfPipeBit,
                PipelineStageFlags.ColorAttachmentOutputBit);
        }

        if (oldLayout == ImageLayout.ColorAttachmentOptimal && newLayout == ImageLayout.TransferSrcOptimal)
        {
            return CreateImageLayoutTransitionBarrier(
                AccessFlags.ColorAttachmentWriteBit,
                AccessFlags.TransferReadBit,
                PipelineStageFlags.ColorAttachmentOutputBit,
                PipelineStageFlags.TransferBit);
        }

        if (oldLayout == ImageLayout.TransferSrcOptimal && newLayout == ImageLayout.ColorAttachmentOptimal)
        {
            return CreateImageLayoutTransitionBarrier(
                AccessFlags.TransferReadBit,
                AccessFlags.ColorAttachmentReadBit | AccessFlags.ColorAttachmentWriteBit,
                PipelineStageFlags.TransferBit,
                PipelineStageFlags.ColorAttachmentOutputBit);
        }

        if (oldLayout == ImageLayout.TransferDstOptimal && newLayout == ImageLayout.PresentSrcKhr)
        {
            return CreateImageLayoutTransitionBarrier(
                AccessFlags.TransferWriteBit,
                0,
                PipelineStageFlags.TransferBit,
                PipelineStageFlags.BottomOfPipeBit);
        }

        throw new InvalidOperationException("Unsupported image layout transition.");
    }

    private static ImageLayoutTransitionBarrier CreateImageLayoutTransitionBarrier(
        AccessFlags sourceAccess,
        AccessFlags destinationAccess,
        PipelineStageFlags sourceStage,
        PipelineStageFlags destinationStage)
    {
        return new ImageLayoutTransitionBarrier(
            sourceAccess,
            destinationAccess,
            sourceStage,
            destinationStage,
            IsTransferQueueStageCompatible(sourceStage)
                && IsTransferQueueStageCompatible(destinationStage));
    }

    private static bool IsTransferQueueStageCompatible(PipelineStageFlags stage)
    {
        const PipelineStageFlags transferQueueStages =
            PipelineStageFlags.TopOfPipeBit
            | PipelineStageFlags.TransferBit
            | PipelineStageFlags.BottomOfPipeBit;

        return (stage & ~transferQueueStages) == 0;
    }
}

