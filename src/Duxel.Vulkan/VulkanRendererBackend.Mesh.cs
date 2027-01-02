using System.Numerics;
using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private readonly Pipeline[] _meshPipelines = new Pipeline[8];
    private readonly Dictionary<UiMeshGeometry, ResidentMesh> _meshCache = [];
    private readonly List<UiMeshGeometry> _idleMeshes = [];
    // Resolve each batch once. Shadow, offscreen and main draws share the same frame record.
    // Offsets count from the start of the frame buffer.
    private readonly record struct MeshDraw(ResidentMesh Geometry, MeshPass? Pass, int Light, int View, int Instances, bool Solid);
    private readonly Dictionary<UiMeshBatch, MeshDraw> _meshDraws = [];
    private readonly List<(UiSharedMeshView View, MeshPass? Pass, int Light, int Offset)> _meshViews = [];
    private MeshBuffer[] _meshFrames = [];
    private ulong _meshFrameAddress;
    private long _meshFrameId, _meshTime;
    private ulong _meshGeometryBytes, _meshFrameBytes;
    private int _meshCalls, _meshInstances;
    private long _meshTriangles;

    private struct MeshBuffer
    {
        public Buffer Buffer;
        public StaticMemorySlice Memory;
        public void* Data;
        public ulong Address;
        public int Capacity;
    }

    private sealed class ResidentMesh
    {
        public MeshBuffer Vertices, Indices;
        public long LastUse;
    }

    // mesh_view.glsl reads a 260-byte view and bindless texture indices once per scene.
    // mesh_geometry.glsl reads 96-byte instances and then 64-byte joint matrices for each draw.
    [StructLayout(LayoutKind.Sequential)]
    private struct MeshHeader
    {
        public UiMeshView View;
        public uint Reserved, ShadowSlot, PostSlot;
    }

    // Turning around soon needs the same meshes again. Keep them for a while unless they take too much memory.
    private const long MeshIdleMilliseconds = 30_000;
    private long _meshBudgetBytes, _meshResidentBytes, _meshTrimTime;

    /// <summary>Meshes lie where the CPU can write them. Without a resizable BAR, that is a small part of the video memory.</summary>
    private void SelectMeshBudget()
    {
        const MemoryPropertyFlags writable = MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit;
        if (!TryFindMemoryType(uint.MaxValue, writable | MemoryPropertyFlags.DeviceLocalBit, out var type))
            type = FindMemoryType(uint.MaxValue, writable);
        _meshBudgetBytes = (long)Math.Min(256ul << 20, _memoryProperties.GetHeapSize(type) / 4);
    }

    private MeshBuffer AllocateMeshBuffer(int bytes, bool index = false)
    {
        var result = new MeshBuffer { Capacity = bytes };
        var flags = index ? BufferUsageFlags.IndexBufferBit : BufferUsageFlags.StorageBuffer | BufferUsageFlags.ShaderDeviceAddressBit;
        CreateCompiledBuffer((ulong)bytes, flags, out result.Buffer, out result.Memory, out result.Data);
        if (!index) result.Address = GetBufferDeviceAddress(result.Buffer);
        return result;
    }

    private ResidentMesh UseMesh(UiMeshGeometry geometry)
    {
        if (!_meshCache.TryGetValue(geometry, out var resident))
        {
            var vertices = MemoryMarshal.AsBytes(geometry.Vertices);
            var indices = MemoryMarshal.AsBytes(geometry.Indices);
            resident = new() { Vertices = AllocateMeshBuffer(vertices.Length) };
            try
            {
                resident.Indices = AllocateMeshBuffer(indices.Length, index: true);
                vertices.CopyTo(new Span<byte>(resident.Vertices.Data, vertices.Length));
                indices.CopyTo(new Span<byte>(resident.Indices.Data, indices.Length));
                _meshCache.Add(geometry, resident);
                if (_retiredAssets?.Remove(geometry) == true) _meshReuploadBytes += (ulong)vertices.Length + (ulong)indices.Length;
                _meshGeometryBytes += (ulong)vertices.Length + (ulong)indices.Length;
                _meshResidentBytes += (long)vertices.Length + indices.Length;
            }
            catch
            {
                ReleaseMeshBuffer(resident.Vertices, false);
                ReleaseMeshBuffer(resident.Indices, false);
                throw;
            }
        }
        resident.LastUse = _meshTime;
        return resident;
    }

    private void TrimMeshes(long previousFrame)
    {
        if (_meshCache.Count == 0 || _meshTime - _meshTrimTime < 500) return;
        _meshTrimTime = _meshTime;
        // Above the budget, drop the ones that have rested longest, but nothing that was on the screen a moment ago.
        // The app may have drawn nothing for a while, so the meshes of its last frame always stay.
        bool full = _meshResidentBytes > _meshBudgetBytes;
        long idle = full ? 1000 : MeshIdleMilliseconds;
        foreach (var (key, value) in _meshCache)
        {
            if (value.LastUse >= previousFrame) continue;
            if (key.Replaced) DropMesh(key, value);
            else if (_meshTime - value.LastUse > idle) _idleMeshes.Add(key);
        }
        if (full) _idleMeshes.Sort((a, b) => _meshCache[a].LastUse.CompareTo(_meshCache[b].LastUse));
        foreach (var key in _idleMeshes)
        {
            var old = _meshCache[key];
            if (_meshTime - old.LastUse <= MeshIdleMilliseconds && _meshResidentBytes <= _meshBudgetBytes) break;
            DropMesh(key, old);
        }
        _idleMeshes.Clear();
    }

    private void DropMesh(UiMeshGeometry geometry, ResidentMesh mesh)
    {
        _meshResidentBytes -= (long)mesh.Vertices.Capacity + mesh.Indices.Capacity;
        RecordRetirement(geometry);
        ReleaseMeshBuffer(mesh.Vertices, true, geometry: true);
        ReleaseMeshBuffer(mesh.Indices, true, geometry: true);
        _meshCache.Remove(geometry);
    }

    /// <summary>A solid surface has no holes, so it needs no blending and hidden samples can be rejected before shading.</summary>
    private Pipeline GetMeshPipeline(bool solid, bool skinned, bool light)
    {
        int index = (solid ? 1 : 0) + (skinned ? 2 : 0) + (light ? 4 : 0);
        if (_meshPipelines[index].Handle == 0)
            fixed (Pipeline* pipeline = &_meshPipelines[index])
                CreateCustomDepthPipeline(Spirv.MeshVert,
                    light ? Spirv.MeshLightFrag : Spirv.MeshFrag, pipeline, DepthPass.Mesh, solid, skinned);
        return _meshPipelines[index];
    }

    // The selected slot has passed its fence. Other slots can still read their own frame records.
    private void PrepareMeshResources(UiDrawData data, int slot)
    {
        _meshCalls = _meshInstances = 0;
        _meshTriangles = 0;
        _meshGeometryBytes = _meshFrameBytes = 0;
        _meshReuploadBytes = _lightReuploadBytes = 0;
        _meshDraws.Clear();
        _meshViews.Clear();
        ResetMeshPasses();
        _meshFrameId++;
        var previousFrame = _meshTime;
        _meshTime = Environment.TickCount64;
        TrimModels();
        TrimMeshes(previousFrame);
        ResetLightGrids(previousFrame);

        if ((data.GetCommandFeatures() & UiDrawCommandFeatures.Mesh) == 0)
        {
            TrimMeshPasses();
            return;
        }
        if (sizeof(UiMeshVertex) != 56 || sizeof(UiMeshInstance) != 96 || sizeof(UiMeshView) != 260 || sizeof(MeshHeader) != 272 || sizeof(LightHeader) != 224 || sizeof(MaterialBinding) != 32)
            throw new InvalidOperationException("Incompatible mesh shader layout.");
        var size = 0;
        foreach (var list in data.DrawLists.AsSpan())
        {
            if ((list.GetCommandFeatures() & UiDrawCommandFeatures.Mesh) == 0) continue;
            if (list.Scene3D is not { WriteDepth: true, Viewport: not null })
                throw new InvalidOperationException("Meshes require an explicit viewport and depth writes.");
            var pass = PrepareMeshPass(list, data.FramebufferScale);
            int light = PrepareLightGrid(list.Scene3D.Value.LightGrid);
            foreach (ref readonly var command in list.Commands.AsSpan())
            {
                if (command.UserData is not UiMeshBatch batch) continue;
                ref var draw = ref CollectionsMarshal.GetValueRefOrAddDefault(_meshDraws, batch, out var exists);
                if (exists)
                {
                    if (pass != null || draw.Pass != null)
                        throw new InvalidOperationException("A mesh batch with effects can belong to only one draw in the frame.");
                    if (light != draw.Light)
                        throw new InvalidOperationException("A mesh batch can use only one light grid view in the frame.");
                    continue;
                }
                // Every record is a multiple of 16 bytes, so all of them stay aligned.
                if (_meshViews.Count == 0 || _meshViews[^1].View != batch.SharedView || _meshViews[^1].Pass != pass || _meshViews[^1].Light != light)
                {
                    _meshViews.Add((batch.SharedView, pass, light, size));
                    size = checked(size + sizeof(MeshHeader) + (light < 0 ? 0 : sizeof(LightHeader)));
                }
                var texture = command.TextureId;
                bool opaque = IsWhiteTextureId(texture) || batch.Material?.Decoder != null || _knownOpaqueMaterialTextures.Contains(texture);
                draw = new(UseMesh(batch.Geometry), pass, light, _meshViews[^1].Offset, size, batch.IsSolid(opaque));
                if (batch.Material is { } material) PrepareMaterial(material);
                size = checked(size + batch.Instances.Length * sizeof(UiMeshInstance) + batch.Joints.Length * sizeof(Matrix4x4));
            }
        }
        TrimMeshPasses();
        if (size == 0) return;
        if (_meshFrames.Length != _frames.Length) Array.Resize(ref _meshFrames, _frames.Length);
        ref var frame = ref _meshFrames[slot];
        if (frame.Capacity < size)
        {
            var replacement = AllocateMeshBuffer(size <= 1 << 30 ? (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(size, 4096)) : size);
            ReleaseMeshBuffer(frame, true);
            frame = replacement;
        }
        foreach (var (view, pass, light, offset) in _meshViews)
        {
            var header = (MeshHeader*)((byte*)frame.Data + offset);
            header->View = view.Value;
            header->ShadowSlot = pass?.Shadow?.Color.SlotIndex ?? 0;
            header->PostSlot = pass?.Post?.Color.SlotIndex ?? 0;
            if (light >= 0) *(LightHeader*)(header + 1) = _lightViews[light].Header;
        }
        foreach (var (batch, draw) in _meshDraws)
        {
            var instances = batch.Instances;
            var joints = batch.Joints;
            var instanceData = (UiMeshInstance*)((byte*)frame.Data + draw.Instances);
            instances.CopyTo(new Span<UiMeshInstance>(instanceData, instances.Length));
            if (!joints.IsEmpty) joints.CopyTo(new Span<Matrix4x4>(instanceData + instances.Length, joints.Length));
        }
        _meshFrameAddress = frame.Address;
        _meshFrameBytes = (ulong)size;
    }

    private void ReleaseMeshBuffer(in MeshBuffer buffer, bool deferred, bool geometry = false)
    {
        if (buffer.Buffer.Handle == 0) return;
        if (deferred) QueueBufferDestroy(buffer.Buffer, default, buffer.Memory, geometry);
        else DestroyBufferResource(new(buffer.Buffer, default), buffer.Memory);
    }

    private void DestroyMeshResources()
    {
        DestroyMeshPasses();
        DestroyMaterials();
        DestroyLightGrids();
        foreach (var mesh in _meshCache.Values)
        {
            ReleaseMeshBuffer(mesh.Vertices, false);
            ReleaseMeshBuffer(mesh.Indices, false);
        }
        foreach (var frame in _meshFrames) ReleaseMeshBuffer(frame, false);
        _meshFrames = [];
        _meshCache.Clear();
        _meshResidentBytes = 0;
        _meshDraws.Clear();
        _meshViews.Clear();
        DestroyPipelines(_meshPipelines);
    }

    private void DestroyPipelines(Pipeline[] pipelines)
    {
        foreach (var pipeline in pipelines)
            if (pipeline.Handle != 0) _vk.DestroyPipeline(_device, pipeline, null);
        Array.Clear(pipelines);
    }
}
