using System.Numerics;

namespace Duxel.Core;

/// <summary>Write-only staging for a group of mesh instances. SubmitMeshBuffer exchanges the
/// storage with the current frame, so the producer can immediately fill the next group.</summary>
public sealed class UiMeshInstanceBuffer
{
    internal PooledBuffer<UiMeshInstance> Storage = new();
    // Both stay empty until an instance skips a pass.
    private readonly PooledBuffer<UiMeshPasses> _passes = new();
    private PooledBuffer<UiMeshInstance>? _sorted;

    public int Count => Storage.Count;
    /// <summary>Borrow the instances until the next mutation or submission of this buffer.</summary>
    public ReadOnlySpan<UiMeshInstance> AsSpan() => Storage.AsSpan();
    public void Add(UiMeshInstance instance) => Add(instance, UiMeshPasses.All);

    /// <summary>Name the passes that can show the instance, so that the others skip it. A shadow drawn with
    /// <see cref="UiMeshShader.Shadow"/> keeps all instances of its group in order and in every pass.</summary>
    public void Add(in UiMeshInstance instance, UiMeshPasses passes)
    {
        passes &= UiMeshPasses.All;
        if (passes == 0) return;
        if (passes != UiMeshPasses.All || _passes.Count > 0)
        {
            while (_passes.Count < Storage.Count) _passes.Add(UiMeshPasses.All);
            _passes.Add(passes);
        }
        Storage.Add(instance);
    }

    public void Clear()
    {
        Storage.Clear();
        _passes.Clear();
    }

    /// <summary>Give each pass one range. The camera comes first and keeps the order of Add, because the last of several
    /// surfaces in the same plane wins. A shadow map only stores the nearest depth, so its order does not count.</summary>
    internal (int CameraCount, int ShadowStart) Arrange()
    {
        int count = Storage.Count;
        if (_passes.Count == 0) return (count, 0);
        int camera = 0, both = 0, first = 0;
        foreach (var passes in _passes.AsSpan())
        {
            if (passes == UiMeshPasses.Shadow) continue;
            if (passes == UiMeshPasses.All && both++ == 0) first = camera;
            camera++;
        }
        // The ranges overlap when the instances for both passes end the camera's range. Otherwise add them a second time.
        bool overlap = both > 0 && first + both == camera;
        bool repeat = both > 0 && !overlap;
        if (repeat || (camera > 0 && camera < count))
        {
            var sorted = _sorted ??= new();
            sorted.EnsureCapacity(count + (repeat ? both : 0));
            for (int i = 0; i < count; i++)
                if (_passes[i] != UiMeshPasses.Shadow) sorted.Add(Storage[i]);
            for (int i = 0; i < count; i++)
                if (_passes[i] == UiMeshPasses.Shadow || (repeat && _passes[i] == UiMeshPasses.All)) sorted.Add(Storage[i]);
            (Storage, _sorted) = (sorted, Storage);
            _sorted.Clear();
        }
        _passes.Clear();
        return (camera, overlap ? first : camera);
    }
}

// A stream belongs to one submitted frame. The producer can run ahead or discard
// a drawing pass; only that frame's consumer may make its storage available again.
internal sealed class UiFrameStreams(Stack<UiFrameStreams> pool)
{
    private readonly List<UiMeshBatch> _meshes = [];
    private readonly List<UiSharedMeshView> _views = [];
    private int _meshCount, _viewCount;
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
            _meshCount = _viewCount = 0;
            if (pool.Count < 4) pool.Push(this);
        }
    }

    internal UiMeshBatch NextMesh()
    {
        if (_meshCount == _meshes.Count) _meshes.Add(new());
        return _meshes[_meshCount++];
    }

    /// <summary>The batches of a scene arrive one after another with equal views.</summary>
    internal UiSharedMeshView ShareView(in UiMeshView view)
    {
        if (_viewCount > 0 && _views[_viewCount - 1].Holds(view)) return _views[_viewCount - 1];
        if (_viewCount == _views.Count) _views.Add(new());
        var shared = _views[_viewCount];
        shared.Set(view);
        _viewCount++;
        return shared;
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
        UiMeshBatch { FrameOwned: true } mesh => new UiMeshBatch(mesh),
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

    // Open layers whose drawing outlives the frame.
    private int _retainedLayers;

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
        if (_retainedLayers > 0)
        {
            draw.AppendMesh(new(geometry, view, instances, texture, joints, source, material), viewport);
            return;
        }
        var streams = FrameStreams;
        var shared = streams.ShareView(view);
        var batch = streams.NextMesh();
        batch.Set(geometry, shared, instances, texture, joints, source, material);
        draw.AppendMesh(batch, viewport);
    }
}
