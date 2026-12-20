using System.Numerics;

namespace Duxel.Core;

/// <summary>Write-only staging for a group of mesh instances. SubmitMeshBuffer exchanges the
/// storage with the current frame, so the producer can immediately fill the next group.</summary>
public sealed class UiMeshInstanceBuffer
{
    internal PooledBuffer<UiMeshInstance> Storage = new();
    public int Count => Storage.Count;
    /// <summary>Borrow the instances until the next mutation or submission of this buffer.</summary>
    public ReadOnlySpan<UiMeshInstance> AsSpan() => Storage.AsSpan();
    public void Add(UiMeshInstance instance) => Storage.Add(instance);
    public void Clear() => Storage.Clear();
}

// A stream belongs to one submitted frame. The producer can run ahead or discard
// a drawing pass; only that frame's consumer may make its storage available again.
internal sealed class UiFrameStreams(Stack<UiFrameStreams> pool)
{
    private readonly List<UiMeshBatch> _meshes = [];
    private int _meshCount;
    private long _epoch;
    private bool _inUse;

    internal readonly record struct Lease(UiFrameStreams Owner, long Epoch)
    {
        internal void Return() => Owner.Release(Epoch);
    }

    internal static Lease Rent(Stack<UiFrameStreams> pool)
    {
        lock (pool)
        {
            var streams = pool.TryPop(out var available) ? available : new UiFrameStreams(pool);
            streams._inUse = true;
            return new(streams, ++streams._epoch);
        }
    }

    private void Release(long epoch)
    {
        lock (pool)
        {
            if (!_inUse || epoch != _epoch) return;
            _inUse = false;
            for (int i = 0; i < _meshCount; i++) _meshes[i].Reset();
            _meshCount = 0;
            if (pool.Count < 4) pool.Push(this);
        }
    }

    internal UiMeshBatch NextMesh()
    {
        if (_meshCount == _meshes.Count) _meshes.Add(new());
        return _meshes[_meshCount++];
    }

    internal static void Copy<T>(ReadOnlySpan<T> source, ref T[] buffer, bool reusable) where T : unmanaged
    {
        if (source.Length > buffer.Length)
            buffer = new T[reusable ? checked((int)BitOperations.RoundUpToPowerOf2((uint)source.Length)) : source.Length];
        source.CopyTo(buffer);
    }

    // A public copy of a draw list can outlive its original draw data.
    internal static object? Detach(object? payload) => payload switch
    {
        UiMeshBatch { FrameOwned: true } m => new UiMeshBatch(m.Geometry, m.View, m.Instances, m.Texture, m.Joints, m.Material),
        _ => payload
    };
}

public sealed partial class UiImmediateContext
{
    private readonly Stack<UiFrameStreams> _streamPool = new();
    private UiFrameStreams.Lease? _streams;
    private UiFrameStreams FrameStreams => (_streams ??= UiFrameStreams.Rent(_streamPool)).Owner;

    internal UiFrameStreams.Lease? TakeFrameStreams()
    {
        var current = _streams;
        _streams = null;
        return current;
    }

    private bool IsRetainedDrawing()
    {
        foreach (var frame in _layerFrames)
            if (frame.Options.StaticCache || frame.Options.ContentVersion.HasValue) return true;
        return false;
    }

    /// <summary>Snapshot a dynamic mesh in the current depth layer. The caller can reuse
    /// both input spans immediately. Frame storage is returned on draw-data disposal.</summary>
    public void SubmitMesh(UiMeshGeometry geometry, in UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiTextureId texture = default, ReadOnlySpan<Matrix4x4> joints = default)
        => SubmitMeshCore(geometry, view, instances, texture, joints, null);

    /// <summary>Consumes the instances and leaves the buffer empty, even on a layout pass.
    /// Retained layers take an independent snapshot. A failed validation leaves the input intact.</summary>
    public void SubmitMeshBuffer(UiMeshGeometry geometry, in UiMeshView view, UiMeshInstanceBuffer instances,
        UiTextureId texture = default, ReadOnlySpan<Matrix4x4> joints = default)
    {
        ArgumentNullException.ThrowIfNull(instances);
        SubmitMeshCore(geometry, view, instances.Storage.AsSpan(), texture, joints, instances);
        instances.Clear();
    }

    /// <summary>Submit a mapped material. Roughness and metallic instance values multiply the corresponding channels.</summary>
    public void SubmitMaterialMesh(UiMeshGeometry geometry, in UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiMeshMaterial material, ReadOnlySpan<Matrix4x4> joints = default)
    {
        ArgumentNullException.ThrowIfNull(material);
        SubmitMeshCore(geometry, view, instances, material.PrimaryTexture, joints, null, material.Resolve(this));
    }

    private void SubmitMeshCore(UiMeshGeometry geometry, in UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiTextureId texture, ReadOnlySpan<Matrix4x4> joints, UiMeshInstanceBuffer? source, UiMeshMaterial? material = null)
    {
        if (!IsPresentationPass) return;
        var draw = GetWindowDrawList();
        var viewport = draw.RequireMeshViewport();
        if (IsRetainedDrawing())
        {
            draw.AppendMesh(new(geometry, view, instances, texture, joints, material), viewport);
            return;
        }
        var batch = FrameStreams.NextMesh();
        batch.Set(geometry, view, instances, texture, joints, source, material);
        draw.AppendMesh(batch, viewport);
    }
}
