using System.Numerics;
using System.Runtime.InteropServices;

namespace Duxel.Core;

/// <summary>Indexed triangle vertex. Joints packs four palette indices, low byte first. Zero weights select rigid geometry.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiMeshVertex(
    Vector3 Position, Vector3 Normal, Vector2 UV, UiColor Color, uint Joints = 0, Vector4 Weights = default)
{
    /// <summary>Same joint blend for the camera, physical intersections and accessory tracking.</summary>
    public Matrix4x4 SkinTransform(ReadOnlySpan<Matrix4x4> joints)
    {
        if (Weights == default) return Matrix4x4.Identity;
        var pose = default(Matrix4x4);
        for (int j = 0; j < 4; ++j)
            if (Weights[j] > 0)
                pose += joints[(int)((Joints >> (8 * j)) & 255)] * Weights[j];
        return pose;
    }
}

/// <summary>Immutable local-space triangles. Reuse this object across frames to keep its GPU buffers resident.</summary>
public sealed class UiMeshGeometry
{
    private readonly UiMeshVertex[] _vertices;
    private readonly uint[] _indices;
    public ReadOnlySpan<UiMeshVertex> Vertices => _vertices;
    public ReadOnlySpan<uint> Indices => _indices;
    public int RequiredJoints { get; }
    public Vector3 Minimum { get; }
    public Vector3 Maximum { get; }

    public UiMeshGeometry(ReadOnlySpan<UiMeshVertex> vertices, ReadOnlySpan<uint> indices)
    {
        if (vertices.IsEmpty || indices.IsEmpty || indices.Length % 3 != 0)
            throw new ArgumentException("A mesh needs vertices and complete indexed triangles.");
        _vertices = vertices.ToArray();
        _indices = indices.ToArray();
        var min = _vertices[0].Position;
        var max = min;
        foreach (ref readonly var vertex in Vertices)
        {
            if (!UiMeshBatch.Finite(vertex.Position) || !UiMeshBatch.Finite(vertex.Normal)
                || vertex.Normal.LengthSquared() < 1e-12f || !float.IsFinite(vertex.Normal.LengthSquared())
                || !float.IsFinite(vertex.UV.X) || !float.IsFinite(vertex.UV.Y))
                throw new ArgumentException("Expected finite positions, nonzero normals and finite UV coordinates.", nameof(vertices));
            min = Vector3.Min(min, vertex.Position);
            max = Vector3.Max(max, vertex.Position);
            var weights = vertex.Weights;
            if (weights == default) continue;
            if (!UiMeshBatch.Finite(weights) || Vector4.Min(weights, Vector4.Zero) != Vector4.Zero
                || MathF.Abs(Vector4.Dot(weights, Vector4.One) - 1) > 0.0001f)
                throw new ArgumentException("Skinning weights must be nonnegative and sum to one.", nameof(vertices));
            for (var i = 0; i < 4; i++)
                if (weights[i] > 0) RequiredJoints = Math.Max(RequiredJoints, 1 + (int)((vertex.Joints >> (8 * i)) & 255));
        }
        foreach (var index in _indices)
            if (index >= _vertices.Length) throw new ArgumentOutOfRangeException(nameof(indices));
        Minimum = min;
        Maximum = max;
    }
}

public enum UiMeshShader { Lit, Unlit, Normals, Shadow }

/// <summary>Per-instance transform, RGBA multiplier and material. Zero cutoff is opaque.
/// A positive cutoff discards fragments below it. Surviving samples have full coverage before layer opacity.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiMeshInstance(
    Matrix4x4 World, Vector4 Tint, float Roughness = 0.75f, float Metallic = 0f,
    float AlphaCutoff = 0.01f, UiMeshShader Shader = UiMeshShader.Lit);

/// <summary>A point light in world units. The contribution falls smoothly to zero at Range.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiPointLight(Vector3 Position, float Range, Vector3 Color, float Intensity);

/// <summary>A directional light camera. Bias is normalized depth and NormalBias is in world units.
/// Use the default value to disable the shadow pass.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiShadowMap(Matrix4x4 ViewProjection, float Strength, float Bias, float NormalBias, int Resolution)
{
    public bool Enabled => Strength > 0;
}

/// <summary>Composite an isolated mesh layer after resolving its samples. Exposure is in stops,
/// saturation is an offset from natural color, and vignette and glow are strengths. Zero is neutral.
/// All batches in this dedicated mesh layer must use one view and clip. Its depth is private.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiMeshPostEffects(float Exposure, float Saturation, float Vignette, float Glow)
{
    // Stored as zero at native resolution. This keeps default effects neutral and the GPU header compact.
    private readonly float _scale;

    /// <summary>Linear resolution of an isolated GPU mesh layer, from 0.5 to 1. The UI and shadow map retain their sizes.</summary>
    public float RenderScale
    {
        get => _scale == 0 ? 1 : _scale;
        init
        {
            if (value is not (>= .5f and <= 1f)) throw new ArgumentOutOfRangeException(nameof(RenderScale));
            _scale = value == 1 ? 0 : value;
        }
    }

    public bool Enabled => this != default;
}

/// <summary>Row-vector view-projection, world-space eye and directional light. Clip depth ranges from zero to one.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiMeshView(
    Matrix4x4 ViewProjection, Vector3 Eye, float Ambient, Vector3 ToLight, float Intensity, Vector3 LightColor, float FogDensity,
    Vector3 FogColor, float FogStart)
{
    public UiPointLight PointLight { get; init; }
    public UiShadowMap ShadowMap { get; init; }
    public UiMeshPostEffects PostEffects { get; init; }
}

/// <summary>Snapshot of an indexed, instanced draw. All instances share a texture and an optional skin pose.</summary>
public sealed class UiMeshBatch
{
    private UiMeshInstance[] _instances = [];
    private PooledBuffer<UiMeshInstance>? _transferred;
    private Matrix4x4[] _joints = [];
    private int _instanceCount, _jointCount;
    private UiMeshGeometry? _geometry;
    public UiMeshGeometry Geometry => _geometry ?? throw new ObjectDisposedException(nameof(UiMeshBatch));
    public UiMeshView View { get; private set; }
    public UiTextureId Texture { get; private set; }
    public UiMeshMaterial? Material { get; private set; }
    public ReadOnlySpan<UiMeshInstance> Instances => _transferred is { Count: > 0 }
        ? _transferred.AsSpan() : _instances.AsSpan(0, _instanceCount);
    public ReadOnlySpan<Matrix4x4> Joints => _joints.AsSpan(0, _jointCount);
    internal bool FrameOwned { get; }

    internal UiMeshBatch() => FrameOwned = true;

    public UiMeshBatch(UiMeshGeometry geometry, UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiTextureId texture = default, ReadOnlySpan<Matrix4x4> joints = default)
        => Set(geometry, view, instances, texture, joints);

    internal UiMeshBatch(UiMeshGeometry geometry, UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiTextureId texture, ReadOnlySpan<Matrix4x4> joints, UiMeshMaterial? material)
        => Set(geometry, view, instances, texture, joints, material: material);

    internal void Set(UiMeshGeometry geometry, in UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiTextureId texture, ReadOnlySpan<Matrix4x4> joints, UiMeshInstanceBuffer? source = null, UiMeshMaterial? material = null)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (instances.IsEmpty) throw new ArgumentException("At least one instance is required.", nameof(instances));
        if (joints.Length < geometry.RequiredJoints || joints.Length > 256)
            throw new ArgumentException("The joint palette does not cover the mesh or exceeds 256 joints.", nameof(joints));
        if (!Finite(view.ViewProjection) || !Finite(view.Eye) || !Finite(view.ToLight)
            || !Finite(view.LightColor) || !Finite(view.FogColor) || view.ToLight.LengthSquared() < 1e-12f
            || !float.IsFinite(view.ToLight.LengthSquared()) || !Nonnegative(view.Ambient)
            || !Nonnegative(view.Intensity) || !Nonnegative(view.FogDensity) || !Nonnegative(view.FogStart))
            throw new ArgumentException("Invalid camera, lighting or fog.", nameof(view));
        var point = view.PointLight;
        if (!Finite(point.Position) || !Finite(point.Color) || Vector3.Min(point.Color, Vector3.Zero) != Vector3.Zero ||
            !Nonnegative(point.Intensity) || !Nonnegative(point.Range) || (point.Intensity > 0 && point.Range <= 0))
            throw new ArgumentException("Invalid point light.", nameof(view));
        var shadow = view.ShadowMap;
        if (!Unit(shadow.Strength) || !Unit(shadow.Bias) || !Nonnegative(shadow.NormalBias) ||
            !Finite(shadow.ViewProjection) || (shadow.Resolution != 0 &&
            (shadow.Resolution is < 128 or > 4096 || !BitOperations.IsPow2(shadow.Resolution))) ||
            (shadow.Enabled && (shadow.Resolution == 0 || !Matrix4x4.Invert(shadow.ViewProjection, out _))))
            throw new ArgumentException("Invalid shadow projection, strength, bias or resolution.", nameof(view));
        if (!ValidEffects(view.PostEffects))
            throw new ArgumentException("Invalid mesh post-processing settings.", nameof(view));
        foreach (ref readonly var instance in instances)
        {
            if (!Finite(instance.World) || !Finite(instance.Tint) || !Unit(instance.Roughness)
                || !Unit(instance.Metallic) || !Nonnegative(instance.AlphaCutoff) || !Enum.IsDefined(instance.Shader))
                throw new ArgumentException("Invalid instance transform or material.", nameof(instances));
        }
        foreach (ref readonly var joint in joints)
            if (!Finite(joint)) throw new ArgumentException("Invalid joint matrix.", nameof(joints));
        _geometry = geometry;
        View = view;
        Texture = texture;
        Material = material;
        UiFrameStreams.Copy(joints, ref _joints, FrameOwned);
        if (source is null)
        {
            UiFrameStreams.Copy(instances, ref _instances, FrameOwned);
            _instanceCount = instances.Length;
        }
        else
        {
            // Neither side exposes writable spans. The previous lease is already
            // retired, so its empty storage can go straight back to the producer.
            (_transferred, source.Storage) = (source.Storage, _transferred ?? new());
        }
        _jointCount = joints.Length;
    }

    internal void Reset()
    {
        _geometry = null;
        Material = null;
        _transferred?.Clear();
        _instanceCount = _jointCount = 0;
    }

    internal static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
    internal static bool Finite(Vector4 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W);
    private static bool Finite(in Matrix4x4 m)
        => Finite(new Vector4(m.M11, m.M12, m.M13, m.M14)) && Finite(new Vector4(m.M21, m.M22, m.M23, m.M24))
            && Finite(new Vector4(m.M31, m.M32, m.M33, m.M34)) && Finite(new Vector4(m.M41, m.M42, m.M43, m.M44));
    private static bool Nonnegative(float v) => v >= 0 && float.IsFinite(v);
    internal static bool ValidEffects(UiMeshPostEffects post) =>
        MathF.Abs(post.Exposure) <= 4 && MathF.Abs(post.Saturation) <= 1 && Unit(post.Vignette) && Unit(post.Glow);
    private static bool Unit(float v) => v is >= 0 and <= 1;
}

public sealed partial class UiDrawListBuilder
{
    /// <summary>Draw in a depth-writing layer with an explicit viewport. Matrices are supplied by the batch.</summary>
    public void AddMesh(UiMeshBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!IsPresentationPass) return;
        AppendMesh(batch, RequireMeshViewport());
    }

    internal UiRect RequireMeshViewport()
    {
        if (_scene3D is not { WriteDepth: true, Viewport: { } viewport } || viewport.Width <= 0 || viewport.Height <= 0)
            throw new InvalidOperationException("Mesh rendering needs a depth-writing 3D layer with a viewport.");
        return viewport;
    }

    internal void AppendMesh(UiMeshBatch batch, UiRect viewport)
    {
        var texture = batch.Texture == default ? _sharedData?.WhiteTexture ?? _currentTexture : batch.Texture;
        AddGpuMarker(viewport, texture, batch);
    }
}
