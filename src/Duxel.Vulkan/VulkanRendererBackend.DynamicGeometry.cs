using Duxel.Core;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using VkBuffer = Duxel.Vulkan.Buffer;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private const nuint DozenVertexBufferMinimumBytes = 64 * 1024;

    // Small layers do not need thousands of primitive slots. Grow from actual
    // demand, with headroom for incremental animation and a cap on unused space.
    private static nuint StreamBufferCapacity(nuint required, nuint previous, nuint maxPadding)
    {
        const nuint minimum = 4096;
        var growth = Math.Min(previous / 2, maxPadding);
        return Math.Max(minimum, Math.Max(required, previous + growth));
    }

    private void EnsureVertexBufferCapacity(int frame, int vertexCount)
    {
        var frameData = _frames[frame];
        var renderBuffers = frameData.RenderBuffers;
        var requiredSize = (nuint)vertexCount * (nuint)sizeof(UiVertex);
        if (renderBuffers.VertexBuffer.Handle is not 0 && renderBuffers.VertexSize >= requiredSize)
        {
            return;
        }

        if (renderBuffers.VertexBuffer.Handle is not 0)
        {
            if (renderBuffers.VertexMappedPtr is not null)
            {
                _vk.UnmapMemory(_device, renderBuffers.VertexMemory);
                renderBuffers.VertexMappedPtr = null;
            }

            QueueBufferDestroy(renderBuffers.VertexBuffer, renderBuffers.VertexMemory);
            renderBuffers.VertexBuffer = default;
            renderBuffers.VertexMemory = default;
            renderBuffers.VertexAddress = 0;
        }

        var newSize = StreamBufferCapacity(requiredSize, renderBuffers.VertexSize, (nuint)(5_000 * sizeof(UiVertex)));
        // Fit the initial Dozen vertex stream in one D3D12 placement unit.
        // This lets small geometry grow inside the same mapped Vulkan buffer.
        if (_devicePolicy.DriverId == DriverId.MesaDozen)
            newSize = Math.Max(newSize, DozenVertexBufferMinimumBytes);

        CreateBuffer(
            newSize,
            BufferUsageFlags.ShaderDeviceAddressBit,
            MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit,
            out renderBuffers.VertexBuffer,
            out renderBuffers.VertexMemory,
            preferredProperties: MemoryPropertyFlags.DeviceLocalBit | MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit);
        renderBuffers.VertexAddress = GetBufferDeviceAddress(renderBuffers.VertexBuffer);

        renderBuffers.VertexMappedPtr = MapFrameGeometryMemory(renderBuffers.VertexMemory, frame, "vertex", renderBuffers.VertexSize, requiredSize, newSize);

        renderBuffers.VertexSize = newSize;
        frameData.RenderBuffers = renderBuffers;
        _frames[frame] = frameData;
    }

    private void EnsureIndexBufferCapacity(int frame, int indexCount)
    {
        var frameData = _frames[frame];
        var renderBuffers = frameData.RenderBuffers;
        var requiredSize = (nuint)indexCount * sizeof(uint);
        if (renderBuffers.IndexBuffer.Handle is not 0 && renderBuffers.IndexSize >= requiredSize)
        {
            return;
        }

        if (renderBuffers.IndexBuffer.Handle is not 0)
        {
            if (renderBuffers.IndexMappedPtr is not null)
            {
                _vk.UnmapMemory(_device, renderBuffers.IndexMemory);
                renderBuffers.IndexMappedPtr = null;
            }

            QueueBufferDestroy(renderBuffers.IndexBuffer, renderBuffers.IndexMemory);
            renderBuffers.IndexBuffer = default;
            renderBuffers.IndexMemory = default;
        }

        var newSize = StreamBufferCapacity(requiredSize, renderBuffers.IndexSize, (nuint)(10_000 * sizeof(uint)));

        CreateBuffer(
            newSize,
            BufferUsageFlags.IndexBufferBit,
            MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit,
            out renderBuffers.IndexBuffer,
            out renderBuffers.IndexMemory);

        renderBuffers.IndexMappedPtr = MapFrameGeometryMemory(renderBuffers.IndexMemory, frame, "index", renderBuffers.IndexSize, requiredSize, newSize);

        renderBuffers.IndexSize = newSize;
        frameData.RenderBuffers = renderBuffers;
        _frames[frame] = frameData;
    }

    private void EnsurePrimitiveBufferCapacity(int frame, int primitiveCount)
    {
        if (primitiveCount is 0)
        {
            return;
        }

        var frameData = _frames[frame];
        var renderBuffers = frameData.RenderBuffers;
        var requiredSize = (nuint)primitiveCount * (nuint)sizeof(PrimitiveInstance);
        if (renderBuffers.PrimitiveBuffer.Handle is not 0 && renderBuffers.PrimitiveSize >= requiredSize)
        {
            return;
        }

        if (renderBuffers.PrimitiveBuffer.Handle is not 0)
        {
            if (renderBuffers.PrimitiveMappedPtr is not null)
            {
                _vk.UnmapMemory(_device, renderBuffers.PrimitiveMemory);
                renderBuffers.PrimitiveMappedPtr = null;
            }

            QueueBufferDestroy(renderBuffers.PrimitiveBuffer, renderBuffers.PrimitiveMemory);
            renderBuffers.PrimitiveBuffer = default;
            renderBuffers.PrimitiveMemory = default;
            renderBuffers.PrimitiveAddress = 0;
        }

        var newSize = StreamBufferCapacity(requiredSize, renderBuffers.PrimitiveSize, (nuint)(5_000 * sizeof(PrimitiveInstance)));

        CreateBuffer(
            newSize,
            BufferUsageFlags.ShaderDeviceAddressBit,
            MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit,
            out renderBuffers.PrimitiveBuffer,
            out renderBuffers.PrimitiveMemory,
            preferredProperties: MemoryPropertyFlags.DeviceLocalBit | MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit);
        renderBuffers.PrimitiveAddress = GetBufferDeviceAddress(renderBuffers.PrimitiveBuffer);

        renderBuffers.PrimitiveMappedPtr = MapFrameGeometryMemory(renderBuffers.PrimitiveMemory, frame, "primitive", renderBuffers.PrimitiveSize, requiredSize, newSize);
        renderBuffers.PrimitiveSize = newSize;
        frameData.RenderBuffers = renderBuffers;
        _frames[frame] = frameData;
    }

    private void* MapFrameGeometryMemory(DeviceMemory memory, int slot, string stream, nuint previous, nuint required, nuint size)
    {
        void* mapped;
        var result = _vk.MapMemory(_device, memory, 0, size, 0, &mapped);
        if (result != Result.Success)
        {
            TraceVulkanFailure(result);
            throw new InvalidOperationException(
                $"Vulkan vkMapMemory failed for the {stream} stream in frame {_frameIndex}, slot {slot}, on {_devicePolicy.DeviceName}. " +
                $"Previous {previous} bytes, required {required} bytes, map size {size} bytes, result {result}.");
        }
        if (_profileLoggingEnabled)
            WriteVulkanProfileLine($"[duxel-vk-geometry] frame={_frameIndex} slot={slot} stream={stream} previous={previous} required={required} mapped={size}");
        return mapped;
    }

    private void DestroyGeometryBuffers()
    {
        DestroyStaticGeometryBuffers();

        for (var i = 0; i < _frames.Length; i++)
        {
            var frame = _frames[i];
            if (frame is null)
            {
                continue;
            }

            var renderBuffers = frame.RenderBuffers;

            DestroyFrameVertexBuffer(ref renderBuffers);
            DestroyFrameIndexBuffer(ref renderBuffers);
            DestroyFramePrimitiveBuffer(ref renderBuffers);

            frame.RenderBuffers = renderBuffers;
            _frames[i] = frame;
        }
    }

    private void DestroyFrameVertexBuffer(ref FrameRenderBuffers renderBuffers)
    {
        if (renderBuffers.VertexBuffer.Handle is 0)
        {
            return;
        }

        if (renderBuffers.VertexMappedPtr is not null)
        {
            _vk.UnmapMemory(_device, renderBuffers.VertexMemory);
            renderBuffers.VertexMappedPtr = null;
        }

        DestroyBufferResource(new BufferResource(renderBuffers.VertexBuffer, renderBuffers.VertexMemory));
        renderBuffers.VertexBuffer = default;
        renderBuffers.VertexMemory = default;
        renderBuffers.VertexSize = 0;
    }

    private void DestroyFrameIndexBuffer(ref FrameRenderBuffers renderBuffers)
    {
        if (renderBuffers.IndexBuffer.Handle is 0)
        {
            return;
        }

        if (renderBuffers.IndexMappedPtr is not null)
        {
            _vk.UnmapMemory(_device, renderBuffers.IndexMemory);
            renderBuffers.IndexMappedPtr = null;
        }

        DestroyBufferResource(new BufferResource(renderBuffers.IndexBuffer, renderBuffers.IndexMemory));
        renderBuffers.IndexBuffer = default;
        renderBuffers.IndexMemory = default;
        renderBuffers.IndexSize = 0;
    }

    private void DestroyFramePrimitiveBuffer(ref FrameRenderBuffers renderBuffers)
    {
        if (renderBuffers.PrimitiveBuffer.Handle is 0)
        {
            return;
        }

        if (renderBuffers.PrimitiveMappedPtr is not null)
        {
            _vk.UnmapMemory(_device, renderBuffers.PrimitiveMemory);
            renderBuffers.PrimitiveMappedPtr = null;
        }

        DestroyBufferResource(new BufferResource(renderBuffers.PrimitiveBuffer, renderBuffers.PrimitiveMemory));
        renderBuffers.PrimitiveBuffer = default;
        renderBuffers.PrimitiveMemory = default;
        renderBuffers.PrimitiveSize = 0;
    }

    private readonly record struct FrameGeometryBuffers(
        VkBuffer VertexBuffer,
        ulong VertexAddress,
        VkBuffer IndexBuffer,
        VkBuffer PrimitiveBuffer,
        ulong PrimitiveAddress);

    private FrameGeometryBuffers PrepareFrameGeometryForRecording(
        UiDrawData drawData,
        int frameSlot,
        FrameResources frameData,
        uint imageIndex,
        bool profileEnabled,
        out long uploadTicks)
    {
        var uploadStart = BeginFrameProfileTiming(profileEnabled);
        // Include damage planning in this phase before any streamed upload or capacity growth.
        PrepareFrameDamage(drawData, imageIndex);
        PrepareRepaintHighlight(drawData, imageIndex);
        var classifyLayers = _frameUsesDepthLayers && (!_damageEmpty || _repaintDiagnosticRedraw);
        _hasNormalizedPlaneCamera = false;
        PrepareLayerVisibilityFrame(classifyLayers ? drawData.DrawLists.Count : 0);
        var camera = classifyLayers ? CreateCommandFrameContext(default, drawData, default) : default;
        var geometryCounts = PrepareStaticGeometryForFrame(drawData, _frameStaticBindings, classifyLayers, in camera);

        if (_damageEmpty && !_repaintDiagnosticRedraw)
        {
            _profileDynamicGeometryUploadBytes = 0;
            PruneStaticGeometryCachesIfNeeded(_frameIndex);
            uploadTicks = EndFrameProfileTiming(profileEnabled, uploadStart);
            return default;
        }

        EnsureDynamicGeometryCapacity(frameSlot, in geometryCounts);
        UploadDynamicGeometry(frameSlot, drawData);
        PruneStaticGeometryCachesIfNeeded(_frameIndex);

        uploadTicks = EndFrameProfileTiming(profileEnabled, uploadStart);

        var renderBuffers = frameData.RenderBuffers;
        return new FrameGeometryBuffers(
            renderBuffers.VertexBuffer,
            renderBuffers.VertexAddress,
            renderBuffers.IndexBuffer,
            renderBuffers.PrimitiveBuffer,
            renderBuffers.PrimitiveAddress);
    }

    private void EnsureDynamicGeometryCapacity(int frameSlot, in FrameGeometryCounts geometryCounts)
    {
        if (geometryCounts.DynamicVertexCount > 0 && geometryCounts.DynamicIndexCount > 0)
        {
            EnsureVertexBufferCapacity(frameSlot, geometryCounts.DynamicVertexCount);
            EnsureIndexBufferCapacity(frameSlot, geometryCounts.DynamicIndexCount);
        }

        var dynamicPrimitiveSentinelCount = 0;
        EnsurePrimitiveBufferCapacity(
            frameSlot,
            geometryCounts.RectPrimitiveCount + geometryCounts.CirclePrimitiveCount + dynamicPrimitiveSentinelCount);
    }

    private readonly List<int> _dynamicDrawListIndices = new();
    private ulong _profileDynamicGeometryUploadBytes;

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void UploadDynamicGeometry(int frame, UiDrawData drawData)
    {
        var frameData = _frames[frame];
        var renderBuffers = frameData.RenderBuffers;

        var vertexDst = (byte*)renderBuffers.VertexMappedPtr;
        var indexDst = (byte*)renderBuffers.IndexMappedPtr;
        var primitiveDst = (PrimitiveInstance*)renderBuffers.PrimitiveMappedPtr;
        ulong copiedBytes = 0;

        for (var dynamicListIndex = 0; dynamicListIndex < _dynamicDrawListIndices.Count; dynamicListIndex++)
        {
            var drawList = drawData.DrawLists[_dynamicDrawListIndices[dynamicListIndex]];
            var vertices = drawList.Vertices.AsSpan();
            copiedBytes += (ulong)vertices.Length * (ulong)sizeof(UiVertex);
            if (!vertices.IsEmpty)
            {
                MemoryMarshal.AsBytes(vertices).CopyTo(new Span<byte>(vertexDst, vertices.Length * sizeof(UiVertex)));

                vertexDst += (uint)(vertices.Length * sizeof(UiVertex));
            }

            var indices = drawList.Indices.AsSpan();
            copiedBytes += (ulong)indices.Length * sizeof(uint);
            if (!indices.IsEmpty)
            {
                fixed (uint* indexSrc = indices)
                {
                    var indexBytes = (uint)(indices.Length * sizeof(uint));
                    Unsafe.CopyBlockUnaligned(indexDst, indexSrc, indexBytes);
                    indexDst += indexBytes;
                }
            }

            if (drawList.RectFilledPrimitives is not null)
            {
                var primitives = drawList.RectFilledPrimitives.AsSpan();
                copiedBytes += (ulong)primitives.Length * (ulong)sizeof(PrimitiveInstance);
                for (var i = 0; i < primitives.Length; i++)
                {
                    primitiveDst[i] = CreateRectPrimitiveInstance(in primitives[i]);
                }

                primitiveDst += primitives.Length;
            }

            if (drawList.CircleFilledPrimitives is not null)
            {
                var primitives = drawList.CircleFilledPrimitives.AsSpan();
                copiedBytes += (ulong)primitives.Length * (ulong)sizeof(PrimitiveInstance);
                for (var i = 0; i < primitives.Length; i++)
                {
                    primitiveDst[i] = CreateCirclePrimitiveInstance(in primitives[i]);
                }

                primitiveDst += primitives.Length;
            }
        }
        _profileDynamicGeometryUploadBytes = copiedBytes;
    }
}

