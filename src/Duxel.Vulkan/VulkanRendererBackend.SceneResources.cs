using System.Runtime.CompilerServices;

namespace Duxel.Vulkan;

/// <summary>One entry per live resource, irrespective of its draw count. Payload is the logical content.
/// Allocated includes backing alignment. Pending is retired storage still protected by in-flight frames.
/// LastUpload is a transfer count for the latest frame. Do not add these measures together.</summary>
public readonly record struct VulkanResourceUsage(int Count, ulong PayloadBytes, ulong AllocatedBytes,
    ulong PendingReleaseBytes, ulong LastUploadBytes);

/// <summary>Scene assets only, not total device memory. SharedBufferPageBytes includes unrelated users
/// of the same allocator. Reuploads count the same mesh or grid object returning after retirement.</summary>
public readonly record struct VulkanSceneResources(VulkanResourceUsage Meshes, VulkanResourceUsage Textures,
    VulkanResourceUsage LightGrids, ulong SharedBufferPageBytes, ulong IdleTextTextureBytes,
    ulong MeshReuploadBytes, ulong LightReuploadBytes);

public sealed unsafe partial class VulkanRendererBackend
{
    // A profiler must not keep the last world alive. Track only owners that left the GPU cache.
    private ConditionalWeakTable<object, object>? _retiredAssets;
    private ulong _meshReuploadBytes, _lightReuploadBytes, _textureUploadBytes;

    private void RecordRetirement(object owner)
    {
        if (_profilingEnabled) (_retiredAssets ??= new()).GetOrCreateValue(owner);
    }

    /// <summary>Call between frames on the rendering thread with CollectFrameMetrics enabled.
    /// Counts mesh geometry, uploaded 2D textures and light volumes. Excludes render targets,
    /// depth, frame uniforms and scratch storage. Takes time proportional to the live and pending entries.</summary>
    public VulkanSceneResources CaptureSceneResources()
    {
        if (!_profilingEnabled) throw new InvalidOperationException("Enable CollectFrameMetrics for resource tracking.");
        ulong mesh = 0, textures = 0, textureData = 0, light = 0, lightData = 0, pages = 0;
        ulong pendingMesh = 0, pendingTextures = 0, pendingLight = 0;
        int textureCount = 0;
        foreach (var item in _meshCache.Values)
            mesh += item.Vertices.Memory.Length + item.Indices.Memory.Length;
        foreach (var item in _textures.Values)
        {
            if (item.PayloadBytes == 0) continue;
            textureCount++;
            textures += item.AllocationBytes;
            textureData += item.PayloadBytes;
        }
        foreach (var (grid, item) in _lightGrids)
        {
            foreach (var volume in item.Volumes) light += volume.AllocationBytes;
            for (int level = 0; level < grid.LevelCount; level++)
            {
                var size = grid.Level(level);
                lightData += (ulong)size.Width * (ulong)size.Height * (ulong)size.Depth * LightCellBytes;
            }
        }
        foreach (var frame in _frames)
        {
            foreach (var item in frame.PendingBufferDestroys)
                if (item.Geometry) pendingMesh += item.StaticMemory.Length;
            foreach (var item in frame.PendingTextureDestroys)
                if (item.LightVolume) pendingLight += item.Resource.AllocationBytes;
                else if (item.Resource.PayloadBytes != 0) pendingTextures += item.Resource.AllocationBytes;
        }
        foreach (var page in _compiledMemoryPages) pages += page.Capacity;
        bool reused = LastFrameMetrics.PresentationReused;
        return new(
            new(_meshCache.Count, (ulong)_meshResidentBytes, mesh, pendingMesh, reused ? 0 : _meshGeometryBytes),
            new(textureCount, textureData, textures, pendingTextures, reused ? 0 : _textureUploadBytes),
            new(_lightGrids.Count, lightData, light, pendingLight, reused ? 0 : _lightUploadBytes),
            pages, _idleTextTextureBytes, reused ? 0 : _meshReuploadBytes, reused ? 0 : _lightReuploadBytes);
    }
}
