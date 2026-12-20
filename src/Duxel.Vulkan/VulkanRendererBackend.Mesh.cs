using System.Numerics;
using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private Pipeline _meshPipeline;
    private readonly Dictionary<UiMeshGeometry, ResidentMesh> _meshCache = [];
    private readonly List<UiMeshGeometry> _idleMeshes = [];
    // Resolve each batch once. Shadow, offscreen and main draws share the same frame record.
    private readonly record struct MeshDraw(ResidentMesh Geometry, MeshPass? Pass, ulong Offset);
    private readonly Dictionary<UiMeshBatch, MeshDraw> _meshDraws = [];
    private MeshBuffer[] _meshFrames = [];
    private ulong _meshFrameAddress;
    private long _meshFrameId;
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

    // mesh_geometry.glsl reads a 256-byte view, counts and bindless texture indices,
    // then 96-byte instances and 64-byte joint matrices.
    [StructLayout(LayoutKind.Sequential)]
    private struct MeshHeader
    {
        public UiMeshView View;
        public int InstanceCount;
        public int JointCount;
        public uint ShadowSlot, PostSlot;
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
                _meshGeometryBytes += (ulong)vertices.Length + (ulong)indices.Length;
            }
            catch
            {
                ReleaseMeshBuffer(resident.Vertices, false);
                ReleaseMeshBuffer(resident.Indices, false);
                throw;
            }
        }
        resident.LastUse = _meshFrameId;
        return resident;
    }

    // The selected slot has passed its fence. Other slots can still read their own frame records.
    private void PrepareMeshResources(UiDrawData data, int slot)
    {
        _meshCalls = _meshInstances = 0;
        _meshTriangles = 0;
        _meshGeometryBytes = _meshFrameBytes = 0;
        _meshDraws.Clear();
        ResetMeshPasses();
        _meshFrameId++;
        TrimModels();
        if (_meshCache.Count != 0 && _meshFrameId % 30 == 0)
        {
            foreach (var (key, value) in _meshCache)
                if (_meshFrameId - value.LastUse > 120) _idleMeshes.Add(key);
            foreach (var key in _idleMeshes)
            {
                var old = _meshCache[key];
                ReleaseMeshBuffer(old.Vertices, true);
                ReleaseMeshBuffer(old.Indices, true);
                _meshCache.Remove(key);
            }
            _idleMeshes.Clear();
        }

        if ((data.GetCommandFeatures() & UiDrawCommandFeatures.Mesh) == 0)
        {
            TrimMeshPasses();
            return;
        }
        if (_meshPipeline.Handle == 0)
        {
            if (sizeof(UiMeshVertex) != 56 || sizeof(UiMeshInstance) != 96 || sizeof(MeshHeader) != 272 || sizeof(MaterialBinding) != 32)
                throw new InvalidOperationException("Incompatible mesh shader layout.");
            fixed (Pipeline* pipeline = &_meshPipeline)
                CreateCustomDepthPipeline(LoadEmbeddedShader("Duxel.Vulkan.Shaders.mesh.vert.spv"),
                    LoadEmbeddedShader("Duxel.Vulkan.Shaders.mesh.frag.spv"), pipeline, DepthPass.Mesh);
        }
        var size = 0;
        foreach (var list in data.DrawLists.AsSpan())
        {
            if ((list.GetCommandFeatures() & UiDrawCommandFeatures.Mesh) == 0) continue;
            if (list.Scene3D is not { WriteDepth: true, Viewport: not null })
                throw new InvalidOperationException("Meshes require an explicit viewport and depth writes.");
            var pass = PrepareMeshPass(list, data.FramebufferScale);
            foreach (ref readonly var command in list.Commands.AsSpan())
            {
                if (command.UserData is not UiMeshBatch batch) continue;
                ref var draw = ref CollectionsMarshal.GetValueRefOrAddDefault(_meshDraws, batch, out var exists);
                if (exists)
                {
                    if (pass != null || draw.Pass != null)
                        throw new InvalidOperationException("A mesh batch with effects can belong to only one draw in the frame.");
                    continue;
                }
                draw = new(UseMesh(batch.Geometry), pass, (ulong)size);
                if (batch.Material is { } material) PrepareMaterial(material);
                size = checked(size + sizeof(MeshHeader) + batch.Instances.Length * sizeof(UiMeshInstance)
                    + batch.Joints.Length * sizeof(Matrix4x4));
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
        foreach (var (batch, draw) in _meshDraws)
        {
            var start = (byte*)frame.Data + draw.Offset;
            var pass = draw.Pass;
            var instances = batch.Instances;
            var joints = batch.Joints;
            *(MeshHeader*)start = new MeshHeader
            {
                View = batch.View, InstanceCount = instances.Length, JointCount = joints.Length,
                ShadowSlot = pass?.Shadow?.Color.SlotIndex ?? 0, PostSlot = pass?.Post?.Color.SlotIndex ?? 0
            };
            var instanceData = (UiMeshInstance*)(start + sizeof(MeshHeader));
            instances.CopyTo(new Span<UiMeshInstance>(instanceData, instances.Length));
            var jointData = (Matrix4x4*)(instanceData + instances.Length);
            if (!joints.IsEmpty) joints.CopyTo(new Span<Matrix4x4>(jointData, joints.Length));
        }
        _meshFrameAddress = frame.Address;
        _meshFrameBytes = (ulong)size;
    }

    private void ReleaseMeshBuffer(in MeshBuffer buffer, bool deferred)
    {
        if (buffer.Buffer.Handle == 0) return;
        if (deferred) QueueBufferDestroy(buffer.Buffer, default, buffer.Memory);
        else DestroyBufferResource(new(buffer.Buffer, default), buffer.Memory);
    }

    private void DestroyMeshResources()
    {
        DestroyMeshPasses();
        DestroyMaterials();
        foreach (var mesh in _meshCache.Values)
        {
            ReleaseMeshBuffer(mesh.Vertices, false);
            ReleaseMeshBuffer(mesh.Indices, false);
        }
        foreach (var frame in _meshFrames) ReleaseMeshBuffer(frame, false);
        _meshFrames = [];
        _meshCache.Clear();
        _meshDraws.Clear();
        if (_meshPipeline.Handle != 0) _vk.DestroyPipeline(_device, _meshPipeline, null);
        _meshPipeline = default;
    }
}
