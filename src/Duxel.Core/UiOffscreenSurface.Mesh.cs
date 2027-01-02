using System.Numerics;

namespace Duxel.Core;

/// <summary>Perspective-correct inputs after coverage and depth tests. Color includes lighting and fog, BaseColor is unlit.</summary>
public readonly record struct UiMeshFragment(int X, int Y, float Depth, Vector3 Position, Vector3 Normal, Vector2 UV,
    Vector4 BaseColor, Vector4 Color, double Seconds)
{
    /// <summary>Filtered visibility of the key light. A light grid also hides it where little sky is visible.
    /// One without both, and without incident light in the shadow pass.</summary>
    public float LightVisibility { get; init; } = 1;
    /// <summary>Caller-defined index for the material on this draw.</summary>
    public int SurfaceIndex { get; init; }
    /// <summary>Offset in the original index buffer and perspective-correct weights of corners B and C.
    /// The weight of A is 1 - B - C. Clipping does not change the source triangle.</summary>
    public (int FirstIndex, Vector2 Coordinates) Triangle { get; init; } = (-1, default);
    /// <summary>Deformed face normal before smooth shading or texture relief. Useful for ray offsets.</summary>
    public Vector3 FaceNormal { get; init; }
}

/// <summary>Return a straight RGBA color. Zero alpha discards the sample without writing depth.</summary>
public delegate Vector4 UiMeshFragmentShader(in UiMeshFragment input, in UiMeshInstance instance, in UiMeshView view);

/// <summary>A tangent-space normal texture in linear RGB. Strength scales the tangent plane, not Z.</summary>
public readonly record struct UiNormalMap(UiImageData Image, float Strength = 1);

/// <summary>AsAuthored keeps the original normal for both sides. Front uses counterclockwise triangles.
/// DoubleSided reverses the normal for back-facing triangles before lighting.</summary>
public enum UiMeshFaces { AsAuthored, Front, DoubleSided }

public sealed partial class UiOffscreenSurface
{
    // Reuse Duxel's validation and instance/joint storage without submitting a GPU frame.
    private readonly UiMeshBatch _batch = new();
    private readonly UiSharedMeshView _batchView = new();
    private Vertex[] _vertices = [];
    private List<int>[] _bands = [];
    private bool _drawing;

    /// <summary>Stored lamp light and sky for lit instances in the following mesh draws. The default value uses none.
    /// Cells that change during a draw may already appear in it.</summary>
    public UiLightGridView LightGrid { get; set; }

    /// <summary>Draw indexed triangles. Supply CPU texture pixels for textured geometry and a previously rendered
    /// sun depth plane for a view with shadows. Apply view.PostEffects once, after submitting the whole layer.
    /// With parallelRows the shader must be thread-safe. Each pixel sees the same triangle order as a serial draw.</summary>
    public void DrawMesh(UiMeshGeometry geometry, in UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        double seconds = 0, UiMeshFragmentShader? shader = null, UiImageData? texture = null,
        ReadOnlySpan<Matrix4x4> joints = default, UiOffscreenSurface? shadow = null, bool parallelRows = false) =>
        DrawMappedMesh(geometry, view, instances, null, seconds, shader, texture, joints, shadow, parallelRows);

    /// <summary>Draw with optional tangent-space relief derived from the deformed triangle and UV coordinates.
    /// Degenerate UVs use the original normal. The normal texture shares the base color UVs.
    /// Bilinear filtering clamps to texel centers. A depth-only pass honors cutouts but omits shading and color writes.</summary>
    public void DrawMappedMesh(UiMeshGeometry geometry, in UiMeshView view, ReadOnlySpan<UiMeshInstance> instances,
        UiNormalMap? normals, double seconds = 0, UiMeshFragmentShader? shader = null, UiImageData? texture = null,
        ReadOnlySpan<Matrix4x4> joints = default, UiOffscreenSurface? shadow = null, bool parallelRows = false,
        bool bilinear = false, bool depthOnly = false, int surfaceIndex = 0,
        UiMeshFaces faces = UiMeshFaces.AsAuthored)
    {
        if (!Enum.IsDefined(faces)) throw new ArgumentOutOfRangeException(nameof(faces));
        if (depthOnly && shader != null) throw new ArgumentException("A depth pass cannot run a color shader.", nameof(shader));
        if (normals is { } map && (!float.IsFinite(map.Strength) || map.Image.Width <= 0 || map.Image.Height <= 0 ||
            map.Image.RgbaPixels?.LongLength != (long)map.Image.Width * map.Image.Height * 4))
            throw new ArgumentException("Supply a finite strength and an RGBA8 normal map.", nameof(normals));
        if (_drawing) throw new InvalidOperationException("Mesh passes cannot be nested on the same surface.");
        if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (texture is {} image && (image.Width <= 0 || image.Height <= 0 ||
            image.RgbaPixels?.Length != checked(image.Width * image.Height * 4)))
            throw new ArgumentException("Expected complete RGBA8 texture data.", nameof(texture));
        var sun = view.ShadowMap;
        if (sun.Enabled && (shadow == null || shadow == this || shadow.Width != sun.Resolution || shadow.Height != sun.Resolution))
            throw new ArgumentException("Supply the light's depth surface at the requested resolution.", nameof(shadow));
        LightGrid.Validate();
        // The rows read the cells without a lock, so a fragment shader may use the grid as well.
        var cells = LightGrid.Grid is { } grid ? new CellLight(grid, grid.Pack(LightGrid, grid.Place)) : null;
        _drawing = true;
        try
        {
            _batchView.Set(view);
            _batch.Set(geometry, _batchView, instances, default, joints);
            if (_vertices.Length < geometry.Vertices.Length) _vertices = new Vertex[geometry.Vertices.Length];
            foreach (ref readonly var instance in _batch.Instances)
            {
                if (depthOnly && instance.Blended) continue;
                Transform(geometry.Vertices, view.ViewProjection, instance, _batch.Joints[instance.JointOffset..]);
                var material = new RasterState(seconds, shader, texture, shadow, Vector3.Normalize(view.ToLight), 0, Height, normals, bilinear, depthOnly, surfaceIndex,
                    faces, instance.World.GetDeterminant() < 0, cells);
                if (parallelRows && !OperatingSystem.IsBrowser() && Height >= 64 && Environment.ProcessorCount > 1)
                {
                    DrawBands(geometry, instance, view, material);
                    continue;
                }
                var indices = geometry.Indices;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    ref readonly var a = ref _vertices[indices[i]];
                    ref readonly var b = ref _vertices[indices[i + 1]];
                    ref readonly var c = ref _vertices[indices[i + 2]];
                    if ((a.Outside & b.Outside & c.Outside) != 0) continue;
                    if ((a.Outside | b.Outside | c.Outside) != 0) Clip(a, b, c, instance, view, material, i);
                    else Triangle(a, b, c, instance, view, material, i);
                }
            }
        }
        finally
        {
            _batch.Reset();
            _drawing = false;
        }
    }

    private sealed record CellLight(UiLightGrid Grid, UiLightGridData Data);

    private readonly record struct RasterState(double Seconds, UiMeshFragmentShader? Shader, UiImageData? Texture,
        UiOffscreenSurface? Shadow, Vector3 Light, int FirstRow, int EndRow, UiNormalMap? Normals,
        bool Bilinear, bool DepthOnly, int SurfaceIndex, UiMeshFaces Faces, bool Mirrored, CellLight? Cells);

    private void DrawBands(UiMeshGeometry mesh, UiMeshInstance instance, UiMeshView view, RasterState state)
    {
        // Schedule independent horizontal strips. Bin indices in submission order, including transparent triangles.
        // Bound scratch space even when every triangle covers the entire screen.
        const int maxBands = 64;
        const int batch = 3 * 32768;
        int rows = Math.Max(16, (Height + maxBands - 1) / maxBands);
        int count = (Height + rows - 1) / rows;
        if (_bands.Length != count)
        {
            _bands = new List<int>[count];
            for (int i = 0; i < count; ++i) _bands[i] = [];
        }
        var indices = mesh.Indices;
        for (int first = 0; first < indices.Length;)
        {
            foreach (var band in _bands) band.Clear();
            int limit = first + Math.Min(batch, indices.Length - first);
            for (int i = first; i < limit; i += 3)
            {
                ref readonly var a = ref _vertices[indices[i]];
                ref readonly var b = ref _vertices[indices[i + 1]];
                ref readonly var c = ref _vertices[indices[i + 2]];
                if ((a.Outside & b.Outside & c.Outside) != 0) continue;
                int start = 0, end = count - 1;
                // Perspective division only bounds a triangle entirely in front of the eye.
                if (a.Clip.W > 0 && b.Clip.W > 0 && c.Clip.W > 0)
                {
                    float u = Project(a.Clip).Y, v = Project(b.Clip).Y, w = Project(c.Clip).Y;
                    float lo = MathF.Min(u, MathF.Min(v, w)), hi = MathF.Max(u, MathF.Max(v, w));
                    start = (int)Math.Clamp(lo - 1, 0, Height - 1) / rows;
                    end = (int)Math.Clamp(hi + 1, 0, Height - 1) / rows;
                }
                for (int band = start; band <= end; ++band) _bands[band].Add(i);
            }
            Parallel.For(0, count, Draw);
            first = limit;
        }

        void Draw(int band)
        {
            var span = mesh.Indices;
            var strip = state with { FirstRow = band * rows, EndRow = Math.Min(Height, (band + 1) * rows) };
            foreach (int i in _bands[band])
            {
                ref readonly var a = ref _vertices[span[i]];
                ref readonly var b = ref _vertices[span[i + 1]];
                ref readonly var c = ref _vertices[span[i + 2]];
                if ((a.Outside | b.Outside | c.Outside) != 0) Clip(a, b, c, instance, view, strip, i);
                else Triangle(a, b, c, instance, view, strip, i);
            }
        }
    }

    private readonly record struct Vertex(Vector4 Clip, Vector3 Position, Vector3 Normal, Vector2 UV, Vector4 Color, int Outside)
    {
        public static Vertex Lerp(in Vertex a, in Vertex b, float t) =>
            new(Vector4.Lerp(a.Clip, b.Clip, t), Vector3.Lerp(a.Position, b.Position, t),
                Vector3.Lerp(a.Normal, b.Normal, t), Vector2.Lerp(a.UV, b.UV, t), Vector4.Lerp(a.Color, b.Color, t), 0);
    }

    private void Transform(ReadOnlySpan<UiMeshVertex> vertices, in Matrix4x4 vp,
        in UiMeshInstance instance, ReadOnlySpan<Matrix4x4> joints)
    {
        var normalTransform = NormalMatrix(instance.World);
        for (int i = 0; i < vertices.Length; ++i)
        {
            ref readonly var v = ref vertices[i];
            var world = instance.World;
            var normal = normalTransform;
            if (v.Weights != default)
            {
                world = UiMatrix.Multiply(v.SkinTransform(joints), world);
                normal = NormalMatrix(world);
            }
            var position = UiMatrix.Transform(new Vector4(v.Position, 1), world);
            if (instance.Shader == UiMeshShader.RefractiveWater && instance.Roughness > 0)
            {
                float scale = UiWaterWave.Scale(instance.Roughness) * Math.Clamp(v.UV.Y, 0, 1);
                position.Y += UiWaterWave.Evaluate(new(position.X, position.Z), instance.Metallic, new(scale), scale).Z;
            }
            var clip = UiMatrix.Transform(position, vp);
            int outside = (clip.X < -clip.W ? 1 : 0) | (clip.X > clip.W ? 2 : 0) |
                          (clip.Y < -clip.W ? 4 : 0) | (clip.Y > clip.W ? 8 : 0) |
                          (clip.Z < 0 ? 16 : 0) | (clip.Z > clip.W ? 32 : 0);
            var color = instance.Blended ? instance.Tint : instance.Tint * Unpack(v.Color);
            _vertices[i] = new(clip, new(position.X, position.Y, position.Z),
                UnitNormal(Vector3.TransformNormal(v.Normal, normal)), v.UV, color, outside);
        }
    }

    private static Matrix4x4 NormalMatrix(in Matrix4x4 matrix) =>
        Matrix4x4.Invert(matrix, out var inverse) ? Matrix4x4.Transpose(inverse) : default;

    private static Vector3 UnitNormal(Vector3 n)
    {
        // Squared cross products scale with the fourth power of the edge length.
        // An absolute cutoff turns valid microfacets into horizontal shadow receivers.
        float lengthSquared = n.LengthSquared();
        if (float.IsNormal(lengthSquared)) return n / MathF.Sqrt(lengthSquared);
        float peak = MathF.Max(MathF.Abs(n.X), MathF.Max(MathF.Abs(n.Y), MathF.Abs(n.Z)));
        return peak > 0 && float.IsFinite(peak) ? Vector3.Normalize(n / peak) : Vector3.UnitY;
    }

    private static float Distance(Vector4 p, int plane) => plane switch
    {
        0 => p.W + p.X, 1 => p.W - p.X, 2 => p.W + p.Y, 3 => p.W - p.Y, 4 => p.Z, _ => p.W - p.Z
    };

    // Only the clipping scratch space needs extra coordinates. Shared mesh vertices can belong
    // to many triangles and therefore cannot store a single pair of corner weights.
    private readonly record struct Clipped(Vertex Vertex, Vector2 Coordinates);

    // Clip before perspective division. A clipped triangle has at most 3 + 6 vertices.
    private void Clip(in Vertex a, in Vertex b, in Vertex c, in UiMeshInstance instance,
        in UiMeshView view, in RasterState state, int firstIndex)
    {
        Span<Clipped> input = stackalloc Clipped[10];
        Span<Clipped> output = stackalloc Clipped[10];
        input[0] = new(a, Vector2.Zero);
        input[1] = new(b, Vector2.UnitX);
        input[2] = new(c, Vector2.UnitY);
        int count = 3;
        for (int plane = 0; plane < 6; plane++)
        {
            if (((a.Outside | b.Outside | c.Outside) & (1 << plane)) == 0) continue;
            int n = 0;
            var last = input[count - 1];
            float d0 = Distance(last.Vertex.Clip, plane);
            for (int i = 0; i < count; ++i)
            {
                var next = input[i];
                var d1 = Distance(next.Vertex.Clip, plane);
                if ((d1 > 0 && d0 < 0) || (d1 < 0 && d0 > 0))
                {
                    // Interpolate a shared edge in exactly the same direction on both
                    // faces. Reversing a floating-point lerp can otherwise leave a seam.
                    var inside = d0 > 0 ? last : next;
                    var outside = d0 > 0 ? next : last;
                    float t = d0 > 0 ? d0 / (d0 - d1) : d1 / (d1 - d0);
                    output[n++] = new(Vertex.Lerp(inside.Vertex, outside.Vertex, t),
                        Vector2.Lerp(inside.Coordinates, outside.Coordinates, t));
                }
                if (d1 >= 0) output[n++] = next;
                last = next;
                d0 = d1;
            }
            if (n < 3) return;
            count = n;
            var temp = input;
            input = output;
            output = temp;
        }
        for (int i = 1; i + 1 < count; ++i)
            Triangle(input[0].Vertex, input[i].Vertex, input[i + 1].Vertex, instance, view, state, firstIndex,
                new(input[0].Coordinates, input[i].Coordinates, input[i + 1].Coordinates));
    }

    private Vector2 Project(Vector4 p) => new((p.X / p.W + 1) * (.5f * Width) - .5f, (1 - p.Y / p.W) * (.5f * Height) - .5f);
    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    private readonly record struct Corners(Vector2 A, Vector2 B, Vector2 C);

    private void Triangle(in Vertex a, in Vertex b, in Vertex c, in UiMeshInstance instance,
        in UiMeshView view, in RasterState state, int firstIndex, Corners? clipped = null)
    {
        if (!(a.Clip.W > 0 && b.Clip.W > 0 && c.Clip.W > 0)) return;
        var p = Project(a.Clip);
        var q = Project(b.Clip);
        var r = Project(c.Clip);
        var area = Cross(q - p, r - p);
        if (!(Math.Abs(area) > 1e-8f)) return;
        // Project flips Y. A negative model determinant reverses the glTF front-face rule.
        bool back = (area > 0) != state.Mirrored;
        if (back && state.Faces == UiMeshFaces.Front) return;
        bool flip = back && state.Faces == UiMeshFaces.DoubleSided;
        var min = Vector2.Max(new Vector2(0, state.FirstRow), Vector2.Min(p, Vector2.Min(q, r)));
        var max = Vector2.Min(new Vector2(Width - 1, state.EndRow - 1), Vector2.Max(p, Vector2.Max(q, r)));
        var inverseW = Vector3.One / new Vector3(a.Clip.W, b.Clip.W, c.Clip.W);
        var z = new Vector3(a.Clip.Z, b.Clip.Z, c.Clip.Z) * inverseW;
        // Rounded barycentric weights need not sum to exactly one. A constant-depth face
        // must retain the same depth when it moves across a coplanar layer.
        bool constantDepth = z.X == z.Y && z.X == z.Z;
        Vector3 face = state.Shader == null ? default : UnitNormal(Vector3.Cross(b.Position - a.Position, c.Position - a.Position));
        Vector3 tangent = default, bitangent = default;
        if (state.Normals != null)
        {
            var u = b.UV - a.UV;
            var v = c.UV - a.UV;
            float det = Cross(u, v);
            if (MathF.Abs(det) > 1e-12f)
            {
                var e = b.Position - a.Position;
                var f = c.Position - a.Position;
                tangent = (e * v.Y - f * u.Y) / det;
                bitangent = (f * u.X - e * v.X) / det;
            }
        }
        var colors = Colors;
        // Adjacent faces of a translucent sheet must not blend a shared sample twice.
        // Use the top-left fill rule in screen space, independent of mesh winding.
        static bool TopLeft(Vector2 from, Vector2 to) => from.Y > to.Y || (from.Y == to.Y && from.X < to.X);
        bool blend = instance.Blended;
        bool skipA = blend && TopLeft(q, r) != (area > 0);
        bool skipB = blend && TopLeft(r, p) != (area > 0);
        bool skipC = blend && TopLeft(p, q) != (area > 0);
        // A plain unlit cutout (including a reflection silhouette) only needs interpolated color and coverage.
        bool unlit = instance.Shader == UiMeshShader.Unlit && state.Shader == null && view.FogDensity == 0;
        for (int y = (int)MathF.Ceiling(min.Y); y <= max.Y; ++y)
        for (int x = (int)MathF.Ceiling(min.X); x <= max.X; ++x)
        {
            var pos = new Vector2(x, y);
            var weights = new Vector3(Cross(q - pos, r - pos), Cross(r - pos, p - pos), Cross(p - pos, q - pos)) / area;
            if (weights.X < 0 || weights.Y < 0 || weights.Z < 0) continue;
            if ((skipA && weights.X == 0) || (skipB && weights.Y == 0) || (skipC && weights.Z == 0)) continue;
            var depth = constantDepth ? z.X : Vector3.Dot(weights, z);
            var index = y * Width + x;
            if (!(depth >= 0 && depth <= _depth[index])) continue;
            if (state.DepthOnly && instance.AlphaCutoff == 0)
            {
                _depth[index] = depth;
                continue;
            }
            weights *= inverseW;
            weights /= weights.X + weights.Y + weights.Z;
            var uv = a.UV * weights.X + b.UV * weights.Y + c.UV * weights.Z;
            var tint = a.Color * weights.X + b.Color * weights.Y + c.Color * weights.Z;
            var texel = state.Texture is {} texture && instance.Shader < UiMeshShader.ReflectiveWater
                ? texture.SampleClamped(uv, state.Bilinear) : Vector4.One;
            if (tint.W * texel.W < instance.AlphaCutoff) continue;
            if (state.DepthOnly || unlit)
            {
                if (!state.DepthOnly) colors[index] = Pack((tint * texel) with { W = 1 });
                _depth[index] = depth;
                continue;
            }
            var world = a.Position * weights.X + b.Position * weights.Y + c.Position * weights.Z;
            var normal = UnitNormal(a.Normal * weights.X + b.Normal * weights.Y + c.Normal * weights.Z);
            var smooth = flip ? -normal : normal;
            if (state.Normals is { } map && tangent != Vector3.Zero && map.Strength != 0)
            {
                var t = tangent - normal * Vector3.Dot(tangent, normal);
                if (t.LengthSquared() > 1e-12f)
                {
                    t = Vector3.Normalize(t);
                    var v = Vector3.Cross(normal, t);
                    if (Vector3.Dot(v, bitangent) < 0) v = -v;
                    var tex = map.Image.SampleClamped(uv, state.Bilinear) * 2 - Vector4.One;
                    var perturbed = (t * tex.X + v * tex.Y) * map.Strength + normal * tex.Z;
                    if (perturbed.LengthSquared() > 1e-12f) normal = Vector3.Normalize(perturbed);
                }
            }
            if (flip) normal = -normal;
            var color = instance.Blended ? tint : tint * texel;
            var result = Shade(world, normal, smooth, uv, color, instance, view, state, out float visibility);
            if (state.Shader != null)
            {
                var fragment = new UiMeshFragment(x, y, depth, world, normal, uv, color, result, state.Seconds)
                {
                    Triangle = (firstIndex, clipped is { } source
                        ? source.A * weights.X + source.B * weights.Y + source.C * weights.Z
                        : new(weights.Y, weights.Z)),
                    LightVisibility = visibility, SurfaceIndex = state.SurfaceIndex,
                    FaceNormal = Vector3.Dot(face, normal) >= 0 ? face : -face
                };
                result = state.Shader(fragment, instance, view);
            }
            if (!(result.W > 0)) continue;
            if (result.W < 1) result = Over(result, Unpack(colors[index]));
            colors[index] = Pack(result);
            _depth[index] = depth;
        }
    }

    private static Vector4 Over(Vector4 front, Vector4 back)
    {
        var k = (1 - front.W) * back.W;
        var alpha = front.W + k;
        var rgba = (front * front.W + back * k) / alpha;
        rgba.W = alpha;
        return rgba;
    }
}
