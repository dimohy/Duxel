using System.Numerics;
using System.Runtime.InteropServices;

namespace Duxel.Core;

/// <summary>Indexed triangle vertex. Joints packs four palette indices, low byte first. Zero weights select rigid geometry.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiMeshVertex(
    Vector3 Position, Vector3 Normal, Vector2 UV, UiColor Color, uint Joints = 0, Vector4 Weights = default);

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

/// <summary>Row-vector view-projection, world-space eye and directional light. Clip depth ranges from zero to one.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiMeshView(
    Matrix4x4 ViewProjection, Vector3 Eye, float Ambient, Vector3 ToLight, float Intensity, Vector3 LightColor, float FogDensity,
    Vector3 FogColor, float FogStart);

/// <summary>Snapshot of an indexed, instanced draw. All instances share a texture and an optional skin pose.</summary>
public sealed class UiMeshBatch
{
    private readonly UiMeshInstance[] _instances;
    private readonly Matrix4x4[] _joints;
    public UiMeshGeometry Geometry { get; }
    public UiMeshView View { get; }
    public UiTextureId Texture { get; }
    public ReadOnlySpan<UiMeshInstance> Instances => _instances;
    public ReadOnlySpan<Matrix4x4> Joints => _joints;

    public UiMeshBatch(UiMeshGeometry geometry, UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiTextureId texture = default, ReadOnlySpan<Matrix4x4> joints = default)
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
        Geometry = geometry;
        View = view;
        Texture = texture;
        _instances = instances.ToArray();
        _joints = joints.ToArray();
        foreach (ref readonly var instance in Instances)
        {
            if (!Finite(instance.World) || !Finite(instance.Tint) || !Unit(instance.Roughness)
                || !Unit(instance.Metallic) || !Nonnegative(instance.AlphaCutoff) || !Enum.IsDefined(instance.Shader))
                throw new ArgumentException("Invalid instance transform or material.", nameof(instances));
        }
        foreach (ref readonly var joint in Joints)
            if (!Finite(joint)) throw new ArgumentException("Invalid joint matrix.", nameof(joints));
    }

    internal static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
    internal static bool Finite(Vector4 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W);
    private static bool Finite(in Matrix4x4 m)
        => Finite(new Vector4(m.M11, m.M12, m.M13, m.M14)) && Finite(new Vector4(m.M21, m.M22, m.M23, m.M24))
            && Finite(new Vector4(m.M31, m.M32, m.M33, m.M34)) && Finite(new Vector4(m.M41, m.M42, m.M43, m.M44));
    private static bool Nonnegative(float v) => v >= 0 && float.IsFinite(v);
    private static bool Unit(float v) => v is >= 0 and <= 1;
}

public sealed partial class UiDrawListBuilder
{
    /// <summary>Draw in a depth-writing layer with an explicit viewport. Matrices are supplied by the batch.</summary>
    public void AddMesh(UiMeshBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!IsPresentationPass) return;
        if (_scene3D is not { WriteDepth: true, Viewport: { } viewport } || viewport.Width <= 0 || viewport.Height <= 0)
            throw new InvalidOperationException("Mesh rendering needs a depth-writing 3D layer with a viewport.");
        var texture = batch.Texture == default ? _sharedData?.WhiteTexture ?? _currentTexture : batch.Texture;
        AddGpuMarker(viewport, texture, batch);
    }
}
