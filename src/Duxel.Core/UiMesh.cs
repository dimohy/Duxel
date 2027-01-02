using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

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

    /// <summary>The alpha of every vertex, from 0 to 1, or zero when they differ. Renderers use it to find surfaces
    /// without holes. At the edge of a triangle, multisampling can extrapolate a varying alpha below its smallest value.</summary>
    internal float SharedAlpha { get; }

    /// <summary>What the browser renderer keeps about its GPU copy, so that it does not look it up for every draw.</summary>
    internal object? BrowserModel { get; set; }

    /// <summary>The app does not expect to draw this geometry again.</summary>
    internal bool Replaced { get; private set; }

    /// <summary>Say that another geometry has taken the place of this one. Renderers free its GPU copy soon after
    /// the last frame that draws it, instead of keeping it for a camera that may turn back. The geometry stays usable.
    /// Drawing it again uploads it again.</summary>
    public void MarkReplaced() => Replaced = true;

    public UiMeshGeometry(ReadOnlySpan<UiMeshVertex> vertices, ReadOnlySpan<uint> indices)
        : this(vertices.ToArray(), indices.ToArray(), 0)
    {
    }

    /// <summary>Use both arrays as they are instead of copying them. Do not change them afterwards.</summary>
    public static UiMeshGeometry Wrap(UiMeshVertex[] vertices, uint[] indices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(indices);
        return new(vertices, indices, 0);
    }

    private UiMeshGeometry(UiMeshVertex[] vertices, uint[] indices, int joints)
    {
        if (vertices.Length == 0 || indices.Length == 0 || indices.Length % 3 != 0)
            throw new ArgumentException("A mesh needs vertices and complete indexed triangles.");
        _vertices = vertices;
        _indices = indices;
        // Position, normal and UV are eight consecutive numbers. The fourth lane of the bounds is not used.
        var min = Unsafe.As<UiMeshVertex, Vector4>(ref vertices[0]);
        var max = min;
        var zero = Vector4.Zero;
        uint alpha = vertices[0].Color.Rgba >> 24, varying = 0;
        bool valid = true;
        foreach (ref var vertex in vertices.AsSpan())
        {
            ref var numbers = ref Unsafe.As<UiMeshVertex, Vector4>(ref vertex);
            // Zero stays zero as long as every number is finite.
            zero += numbers * 0 + Unsafe.Add(ref numbers, 1) * 0;
            min = Vector4.Min(min, numbers);
            max = Vector4.Max(max, numbers);
            float length = vertex.Normal.LengthSquared();
            valid &= length >= 1e-12f && length <= float.MaxValue;
            varying |= vertex.Color.Rgba >> 24 ^ alpha;
            var weights = vertex.Weights;
            if (weights == default) continue;
            if (!UiMeshBatch.Finite(weights) || Vector4.Min(weights, Vector4.Zero) != Vector4.Zero
                || MathF.Abs(Vector4.Dot(weights, Vector4.One) - 1) > 0.0001f)
                throw new ArgumentException("Skinning weights must be nonnegative and sum to one.", nameof(vertices));
            for (var i = 0; i < 4; i++)
                if (weights[i] > 0) joints = Math.Max(joints, 1 + (int)((vertex.Joints >> (8 * i)) & 255));
        }
        if (!valid || zero != Vector4.Zero)
            throw new ArgumentException("Expected finite positions, nonzero normals and finite UV coordinates.", nameof(vertices));
        if (Highest(indices) >= (uint)vertices.Length) throw new ArgumentOutOfRangeException(nameof(indices));
        RequiredJoints = joints;
        Minimum = min.AsVector128().AsVector3();
        Maximum = max.AsVector128().AsVector3();
        SharedAlpha = varying == 0 ? alpha / 255f : 0;
    }

    private static uint Highest(ReadOnlySpan<uint> values)
    {
        uint highest = 0;
        if (values.Length >= Vector<uint>.Count)
        {
            var wide = Vector<uint>.Zero;
            for (; values.Length >= Vector<uint>.Count; values = values[Vector<uint>.Count..])
                wide = Vector.Max(wide, new Vector<uint>(values));
            for (int i = 0; i < Vector<uint>.Count; i++) highest = Math.Max(highest, wide[i]);
        }
        foreach (uint value in values) highest = Math.Max(highest, value);
        return highest;
    }
}

public enum UiMeshShader
{
    Lit, Unlit, Normals, Shadow,
    /// <summary>Horizontal, translucent water. UVs are surface coordinates in metres (repeat every 32).
    /// The two material factors hold wave strength and animation phase in turns, both in [0,1].
    /// The instance tint is the still water colour, including its opacity.</summary>
    Water,
    /// <summary>Water with the projected, transparent texture from UiWaterReflection.
    /// UVs span that patch. World XZ in metres supplies the wave coordinates.</summary>
    ReflectiveWater,
    /// <summary>Displace a triangulated XZ sheet and refract a view of the submerged scene.
    /// UV.X is depth in metres below the still surface. UV.Y is wave amplitude from zero at
    /// a fixed edge to one in open water. World XZ supplies the wave coordinates.</summary>
    RefractiveWater,
    /// <summary>Water with local displacements already in vertex Y and their slopes
    /// in the upward normals. Keep the same metre UVs as the surrounding Water.</summary>
    DisturbedWater
}

/// <summary>Per-instance transform, RGBA multiplier and material. Zero cutoff is opaque.
/// A positive cutoff discards fragments below it. Shadow and water modes blend with the background.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct UiMeshInstance(
    Matrix4x4 World, Vector4 Tint, float Roughness = 0.75f, float Metallic = 0f,
    float AlphaCutoff = 0.01f, UiMeshShader Shader = UiMeshShader.Lit)
{
    // The final word keeps the existing 96-byte instance layout. Both browser backends transport
    // it as an exact integer in a float, leaving 21 bits for the palette base and three for mode.
    internal const int MaxJointCount = 1 << 21;
    private readonly uint _mode = Mode(Shader);
    private static uint Mode(UiMeshShader shader) => (uint)shader <= (uint)UiMeshShader.DisturbedWater ?
        (uint)shader : throw new ArgumentOutOfRangeException(nameof(shader));

    public UiMeshShader Shader
    {
        get => (UiMeshShader)(_mode & 7);
        init => _mode = (_mode & ~7u) | Mode(value);
    }

    /// <summary>First matrix of this instance's pose in the batch. Vertex joint indices remain local bytes.</summary>
    public int JointOffset
    {
        get => (int)(_mode >> 3);
        init
        {
            if ((uint)value >= MaxJointCount) throw new ArgumentOutOfRangeException(nameof(value));
            _mode = (_mode & 7) | ((uint)value << 3);
        }
    }

    internal float BrowserMode(int firstJoint)
    {
        if ((uint)firstJoint >= MaxJointCount - JointOffset)
            throw new ArgumentOutOfRangeException(nameof(firstJoint), "Scene joint offset exceeds float precision.");
        return _mode + ((uint)firstJoint << 3);
    }

    internal bool Blended => Shader >= UiMeshShader.Shadow;

    /// <summary>Use the standard instance layout without giving waves a separate uniform buffer.</summary>
    public static UiMeshInstance Water(Matrix4x4 world, Vector4 tint, float strength, float phase) =>
        new(world, tint, strength, phase, Shader: UiMeshShader.Water);

    /// <summary>Use with UiWaterReflection.Geometry and its current texture. The texture's alpha
    /// masks reflected scenery only. Clear texels still show the water.</summary>
    public static UiMeshInstance ReflectiveWater(Vector4 tint, float strength, float phase) =>
        new(Matrix4x4.Identity, tint, strength, phase, 0, UiMeshShader.ReflectiveWater);

    /// <summary>Supply a separate premultiplied RGBA texture of the submerged scene, captured
    /// with this view before drawing water. Transparent texels leave the existing bed visible.</summary>
    public static UiMeshInstance RefractiveWater(Matrix4x4 world, Vector4 tint, float strength, float phase) =>
        new(world, tint, strength, phase, 0, UiMeshShader.RefractiveWater);

    /// <summary>Combine wind waves with a local height field. Supply normal = normalize(-dh/dx, 1, -dh/dz).</summary>
    public static UiMeshInstance DisturbedWater(Matrix4x4 world, Vector4 tint, float strength, float phase) =>
        new(world, tint, strength, phase, 0, UiMeshShader.DisturbedWater);

    /// <summary>Return the displacement in metres and the upward normal before distance filtering.
    /// Use Water's metre UV, or the world XZ of ReflectiveWater and RefractiveWater. The wave
    /// repeats every 32 metres and one phase turn. Strength and phase must be in [0,1].</summary>
    public static float WaterHeight(Vector2 metres, float strength, float phase, out Vector3 normal)
    {
        if (!float.IsFinite(metres.X) || !float.IsFinite(metres.Y)) throw new ArgumentOutOfRangeException(nameof(metres));
        if (!UiSharedMeshView.Unit(strength)) throw new ArgumentOutOfRangeException(nameof(strength));
        if (!UiSharedMeshView.Unit(phase)) throw new ArgumentOutOfRangeException(nameof(phase));
        float scale = UiWaterWave.Scale(strength);
        var wave = UiWaterWave.Evaluate(metres, phase, new(scale), scale);
        normal = UiWaterWave.Normal(wave);
        return wave.Z;
    }
}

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

/// <summary>The passes that draw an instance. An object outside the picture can still cast a shadow into it,
/// and an object outside the shadow map cannot.</summary>
[Flags]
public enum UiMeshPasses { Camera = 1, Shadow = 2, All = Camera | Shadow }

/// <summary>A checked view that the batches of a scene share, so that they neither copy nor check it again.</summary>
internal sealed class UiSharedMeshView
{
    public UiMeshView Value;

    public void Set(in UiMeshView view)
    {
        if (!UiMeshBatch.Finite(view.ViewProjection) || !UiMeshBatch.Finite(view.Eye) || !UiMeshBatch.Finite(view.ToLight)
            || !UiMeshBatch.Finite(view.LightColor) || !UiMeshBatch.Finite(view.FogColor) || view.ToLight.LengthSquared() < 1e-12f
            || !float.IsFinite(view.ToLight.LengthSquared()) || !Nonnegative(view.Ambient)
            || !Nonnegative(view.Intensity) || !Nonnegative(view.FogDensity) || !Nonnegative(view.FogStart))
            throw new ArgumentException("Invalid camera, lighting or fog.", nameof(view));
        var point = view.PointLight;
        if (!UiMeshBatch.Finite(point.Position) || !UiMeshBatch.Finite(point.Color) || Vector3.Min(point.Color, Vector3.Zero) != Vector3.Zero ||
            !Nonnegative(point.Intensity) || !Nonnegative(point.Range) || (point.Intensity > 0 && point.Range <= 0))
            throw new ArgumentException("Invalid point light.", nameof(view));
        var shadow = view.ShadowMap;
        if (!Unit(shadow.Strength) || !Unit(shadow.Bias) || !Nonnegative(shadow.NormalBias) ||
            !UiMeshBatch.Finite(shadow.ViewProjection) || (shadow.Resolution != 0 &&
            (shadow.Resolution is < 128 or > 4096 || !BitOperations.IsPow2(shadow.Resolution))) ||
            (shadow.Enabled && (shadow.Resolution == 0 || !Matrix4x4.Invert(shadow.ViewProjection, out _))))
            throw new ArgumentException("Invalid shadow projection, strength, bias or resolution.", nameof(view));
        if (!UiMeshBatch.ValidEffects(view.PostEffects))
            throw new ArgumentException("Invalid mesh post-processing settings.", nameof(view));
        Value = view;
    }

    public bool Holds(in UiMeshView view) => MemoryMarshal.AsBytes(new ReadOnlySpan<UiMeshView>(in Value))
        .SequenceEqual(MemoryMarshal.AsBytes(new ReadOnlySpan<UiMeshView>(in view)));

    internal static bool Nonnegative(float v) => v >= 0 && float.IsFinite(v);
    internal static bool Unit(float v) => v is >= 0 and <= 1;
}

/// <summary>Snapshot of an indexed, instanced draw. All instances share a texture and an optional skin pose.</summary>
public sealed class UiMeshBatch
{
    private UiMeshInstance[] _instances = [];
    private PooledBuffer<UiMeshInstance>? _transferred;
    private Matrix4x4[] _joints = [];
    private int _instanceCount, _jointCount;
    private bool _cutByColor, _cutByTexture;
    private UiMeshGeometry? _geometry;
    private UiSharedMeshView? _view;
    public UiMeshGeometry Geometry => _geometry ?? throw new ObjectDisposedException(nameof(UiMeshBatch));
    public UiMeshView View => _view?.Value ?? default;
    public UiTextureId Texture { get; private set; }
    public UiMeshMaterial? Material { get; private set; }
    /// <summary>An instance that the camera and the shadow map draw can appear once for each of them.</summary>
    public ReadOnlySpan<UiMeshInstance> Instances => _transferred is { Count: > 0 }
        ? _transferred.AsSpan() : _instances.AsSpan(0, _instanceCount);
    public ReadOnlySpan<Matrix4x4> Joints => _joints.AsSpan(0, _jointCount);
    internal bool FrameOwned { get; }
    internal UiSharedMeshView SharedView => _view ?? throw new ObjectDisposedException(nameof(UiMeshBatch));

    /// <summary>The camera draws the first instances.</summary>
    internal int CameraCount { get; private set; }

    /// <summary>The shadow map draws the last instances, starting with this one. Nothing casts a shadow at the instance count.</summary>
    internal int ShadowStart { get; private set; }

    /// <summary>Some instance blends with what lies below it.</summary>
    internal bool Blends { get; private set; }

    /// <summary>No sample can fall below its cutoff, so a renderer can test depth before shading and skip blending.</summary>
    internal bool IsSolid(bool opaqueTexture) => !_cutByColor && (opaqueTexture || !_cutByTexture);

    internal UiMeshBatch() => FrameOwned = true;

    public UiMeshBatch(UiMeshGeometry geometry, UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiTextureId texture = default, ReadOnlySpan<Matrix4x4> joints = default)
        => Set(geometry, view, instances, texture, joints);

    internal UiMeshBatch(UiMeshGeometry geometry, UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiTextureId texture, ReadOnlySpan<Matrix4x4> joints, UiMeshInstanceBuffer? source, UiMeshMaterial? material)
        => Set(geometry, view, instances, texture, joints, source, material);

    /// <summary>A copy that outlives the frame of its source.</summary>
    internal UiMeshBatch(UiMeshBatch source)
    {
        _geometry = source.Geometry;
        _view = new() { Value = source.SharedView.Value };
        Texture = source.Texture;
        Material = source.Material;
        _instances = source.Instances.ToArray();
        _joints = source.Joints.ToArray();
        (_instanceCount, _jointCount) = (_instances.Length, _joints.Length);
        (CameraCount, ShadowStart, Blends) = (source.CameraCount, source.ShadowStart, source.Blends);
        (_cutByColor, _cutByTexture) = (source._cutByColor, source._cutByTexture);
    }

    internal void Set(UiMeshGeometry geometry, in UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiTextureId texture, ReadOnlySpan<Matrix4x4> joints, UiMeshInstanceBuffer? source = null, UiMeshMaterial? material = null)
    {
        var shared = new UiSharedMeshView();
        shared.Set(view);
        Set(geometry, shared, instances, texture, joints, source, material);
    }

    internal void Set(UiMeshGeometry geometry, UiSharedMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiTextureId texture, ReadOnlySpan<Matrix4x4> joints, UiMeshInstanceBuffer? source = null, UiMeshMaterial? material = null)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (instances.IsEmpty) throw new ArgumentException("At least one instance is required.", nameof(instances));
        if (joints.Length < geometry.RequiredJoints || joints.Length > UiMeshInstance.MaxJointCount)
            throw new ArgumentException("The joint palette does not cover the mesh or exceeds the batch limit.", nameof(joints));
        bool cutByColor = false, cutByTexture = false, hasOffsets = false;
        int blended = 0;
        foreach (ref readonly var instance in instances)
        {
            if (!Finite(instance.World) || !Finite(instance.Tint) || !UiSharedMeshView.Unit(instance.Roughness)
                || !UiSharedMeshView.Unit(instance.Metallic) || !UiSharedMeshView.Nonnegative(instance.AlphaCutoff)
                || (uint)instance.Shader > (uint)UiMeshShader.DisturbedWater)
                throw new ArgumentException("Invalid instance transform or material.", nameof(instances));
            if (instance.JointOffset != 0)
            {
                if (geometry.RequiredJoints == 0 || instance.JointOffset > joints.Length - geometry.RequiredJoints)
                    throw new ArgumentException("Each pose must cover all joints of a skinned mesh.", nameof(joints));
                hasOffsets = true;
            }
            if (instance.Blended) blended++;
            if (instance.AlphaCutoff <= 0) continue;
            cutByTexture = true;
            // Leave some room for the rounding of interpolated colors.
            cutByColor |= !(MathF.Min(1, instance.Tint.W * geometry.SharedAlpha) > instance.AlphaCutoff * 1.0001f);
        }
        if (!hasOffsets && joints.Length > 256)
            throw new ArgumentException("A single pose cannot exceed 256 joints.", nameof(joints));
        foreach (ref readonly var joint in joints)
            if (!Finite(joint)) throw new ArgumentException("Invalid joint matrix.", nameof(joints));
        // Water and projected shadows blend in submission order and never cast shadows themselves.
        int count = instances.Length;
        (CameraCount, ShadowStart) = blended > 0 || source is null ? (count, blended == count ? count : 0) : source.Arrange();
        Blends = blended > 0;
        (_cutByColor, _cutByTexture) = (cutByColor || Blends, cutByTexture);
        _geometry = geometry;
        _view = view;
        Texture = texture;
        Material = material;
        UiFrameStreams.Copy(joints, ref _joints, FrameOwned);
        if (source is null || !FrameOwned)
        {
            UiFrameStreams.Copy(source is null ? instances : source.AsSpan(), ref _instances, FrameOwned);
            _instanceCount = source?.Count ?? count;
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
        _view = null;
        Material = null;
        _transferred?.Clear();
        _instanceCount = _jointCount = 0;
    }

    // A finite number times zero is zero. Infinity and NaN become NaN, which equals nothing.
    internal static bool Finite(Vector3 v) => v * 0 == Vector3.Zero;
    internal static bool Finite(Vector4 v) => v * 0 == Vector4.Zero;
    internal static bool Finite(in Matrix4x4 m)
    {
        ref var row = ref Unsafe.As<Matrix4x4, Vector4>(ref Unsafe.AsRef(in m));
        return row * 0 + Unsafe.Add(ref row, 1) * 0 + Unsafe.Add(ref row, 2) * 0 + Unsafe.Add(ref row, 3) * 0 == Vector4.Zero;
    }

    internal static bool ValidEffects(UiMeshPostEffects post) =>
        MathF.Abs(post.Exposure) <= 4 && MathF.Abs(post.Saturation) <= 1 && UiSharedMeshView.Unit(post.Vignette) && UiSharedMeshView.Unit(post.Glow);
}

public sealed partial class UiDrawListBuilder
{
    /// <summary>Draw in a depth-writing layer with an explicit viewport. Matrices are supplied by the batch.
    /// A batch that appears in several layers of a frame needs the same light grid view in each of them.</summary>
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
