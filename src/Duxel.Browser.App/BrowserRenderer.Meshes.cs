using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using Duxel.Core;

namespace Duxel.Browser;

internal static unsafe partial class BrowserRenderer
{
    // JavaScript reads the 16 words of each batch by index, in gpu-scenes.js and scenes.js.
    [StructLayout(LayoutKind.Sequential)]
    private struct MeshRecord
    {
        public int Model, Texture;
        public float Opacity;
        public int Solid;
        public int First, CameraCount, ShadowStart, Count;
        public int Normal, Arm, Fourth;
        public int Weights, WeightBytes, Width, Activation;
        public int Reserved;
    }

    // The view keeps its 65 words. The constants of a light grid and everything after them start at a multiple of 16 bytes.
    private const int LightOffset = 272;
    private const int ViewBytes = LightOffset + 192;
    private static byte* _scene;
    private static int _sceneBytes;

    /// <summary>Adjacent batches with the same camera, light and clip share a shadow map, depth and a post-processing surface.</summary>
    private static bool SharesScene(in UiDrawCommand first, in UiDrawCommand next)
    {
        if (next.UserData is not UiMeshBatch mesh || next.ClipRect != first.ClipRect || next.Translation != first.Translation)
            return false;
        var view = ((UiMeshBatch)first.UserData!).SharedView;
        return ReferenceEquals(mesh.SharedView, view) || view.Holds(mesh.SharedView.Value);
    }

    private static int SceneEnd(ReadOnlySpan<UiDrawCommand> commands, int start)
    {
        int end = start + 1;
        while (end < commands.Length && SharesScene(commands[start], commands[end])) ++end;
        return end;
    }

    private static bool CastsShadows(ReadOnlySpan<UiDrawCommand> scene)
    {
        if (!((UiMeshBatch)scene[0].UserData!).SharedView.Value.ShadowMap.Enabled) return false;
        foreach (ref readonly var command in scene)
        {
            var mesh = (UiMeshBatch)command.UserData!;
            if (command.Opacity > 0 && mesh.ShadowStart < mesh.Instances.Length) return true;
        }
        return false;
    }

    // Pack all batches of a scene, then cross to JavaScript once. The browser uploads the instances and joints
    // as they are and draws them for the shadow map and for the camera.
    private static void DrawScene(ReadOnlySpan<UiDrawCommand> commands, in UiLightGridView light)
    {
        int count = 0, instanceCount = 0, jointCount = 0, weightBytes = 0;
        foreach (ref readonly var command in commands)
        {
            if (command.Opacity <= 0) continue;
            var mesh = (UiMeshBatch)command.UserData!;
            count++;
            instanceCount += mesh.Instances.Length;
            jointCount += mesh.Joints.Length;
            weightBytes += mesh.Material?.Decoder?.ModelBytes ?? 0;
        }
        if (count == 0) return;
        int lightGrid = LightGridId(light, out var lightPlace);
        ReserveScene(checked(ViewBytes + count * sizeof(MeshRecord) + instanceCount * sizeof(UiMeshInstance)
            + jointCount * sizeof(Matrix4x4) + weightBytes));

        var records = (MeshRecord*)(_scene + ViewBytes);
        var instances = (UiMeshInstance*)(records + count);
        var joints = (Matrix4x4*)(instances + instanceCount);
        var weights = (float*)(joints + jointCount);
        int record = 0, instance = 0, joint = 0;
        foreach (ref readonly var command in commands)
        {
            if (command.Opacity <= 0) continue;
            var mesh = (UiMeshBatch)command.UserData!;
            var source = mesh.Instances;
            var copy = new Span<UiMeshInstance>(instances + instance, source.Length);
            source.CopyTo(copy);
            // The low three bits encode the mode. WebGL and WebGPU share the palette index above it.
            float* mode = (float*)(instances + instance) + 23;
            for (int i = 0; i < copy.Length; i++, mode += 24)
                *mode = copy[i].BrowserMode(joint);
            mesh.Joints.CopyTo(new(joints + joint, mesh.Joints.Length));

            var material = mesh.Material;
            var decoder = material?.Decoder;
            records[record++] = new()
            {
                Model = ModelId(mesh.Geometry),
                Texture = (int)command.TextureId.Value,
                Opacity = command.Opacity,
                Solid = mesh.IsSolid(opaqueTexture: false) ? 2 : mesh.IsSolid(opaqueTexture: true) ? 1 : 0,
                First = instance,
                CameraCount = mesh.CameraCount,
                ShadowStart = mesh.ShadowStart,
                Count = source.Length,
                Normal = (int)(material?.Second.Value ?? 0),
                Arm = (int)(material?.Third.Value ?? 0),
                Fourth = (int)(material?.Fourth.Value ?? 0),
                Weights = decoder is null ? 0 : (int)weights,
                WeightBytes = decoder?.ModelBytes ?? 0,
                Width = decoder?.Width ?? 0,
                Activation = decoder?.Activation ?? 0
            };
            if (decoder is not null)
            {
                decoder.Weights.CopyTo(new Span<float>(weights, decoder.Weights.Length));
                weights += decoder.Weights.Length;
            }
            instance += source.Length;
            joint += mesh.Joints.Length;
        }

        var shared = ((UiMeshBatch)commands[0].UserData!).SharedView;
        *(UiMeshView*)_scene = shared.Value;
        if (lightGrid != 0) *(UiLightGridData*)(_scene + LightOffset) = light.Grid.Pack(light, lightPlace);
        var effects = shared.Value.PostEffects;
        int shadowResolution = CastsShadows(commands) ? shared.Value.ShadowMap.Resolution : 0;
        var clip = TranslatedClip(commands[0]);
        Meshes(clip.X, clip.Y, clip.Width, clip.Height, (int)_scene, shadowResolution,
            effects.Enabled, effects.RenderScale, (int)records, count, (int)instances, instanceCount, (int)joints, jointCount, lightGrid);
    }

    private static void ReserveScene(int bytes)
    {
        if (bytes <= _sceneBytes) return;
        NativeMemory.Free(_scene);
        _scene = null;
        _sceneBytes = 0;
        int size = Math.Max(64 * 1024, checked(bytes + bytes / 2));
        _scene = (byte*)NativeMemory.Alloc((nuint)size);
        _sceneBytes = size;
    }

    // Models stay on the GPU while frames draw them. The app owns the geometry, so an entry does not keep it alive.
    private sealed class ResidentModel(UiMeshGeometry geometry)
    {
        public readonly WeakReference<UiMeshGeometry> Owner = new(geometry);
        public int Id, Bytes;
        public long LastUse;
    }

    // Browsers end a tab that takes too much memory, and phones do so early. This is for models that no frame draws.
    private const long IdleModelBudget = 24 * 1024 * 1024;
    private const int TrimInterval = 500;
    private static readonly List<ResidentModel> Models = [];
    private static long _frameTime, _modelTrimTime;

    // The prefix through Color is identical on both paths. A single weighted vertex
    // needs the full joint and weight attributes for the entire draw.
    private const int RigidVertexBytes = 36;

    private static int ModelId(UiMeshGeometry geometry)
    {
        if (geometry.BrowserModel is not ResidentModel model)
            geometry.BrowserModel = model = new(geometry);
        if (model.Id == 0)
        {
            bool rigid = geometry.RequiredJoints == 0;
            int vertexBytes = checked(geometry.Vertices.Length * (rigid ? RigidVertexBytes : sizeof(UiMeshVertex)));
            int bytes = checked(vertexBytes + geometry.Indices.Length * sizeof(uint));
            model.Id = UploadModel(geometry, rigid, vertexBytes, model.Bytes != 0);
            // Release clears the id, but this size stays with the geometry for a later upload.
            model.Bytes = bytes;
            Models.Add(model);
        }
        model.LastUse = _frameTime;
        return model.Id;
    }

    private static int UploadModel(UiMeshGeometry geometry, bool rigid, int vertexBytes, bool reupload)
    {
        // Both renderers consume the buffer synchronously. Only pack on a cache miss.
        byte[]? packed = rigid ? ArrayPool<byte>.Shared.Rent(vertexBytes) : null;
        try
        {
            fixed (UiMeshVertex* vertices = geometry.Vertices)
            fixed (uint* indices = geometry.Indices)
            fixed (byte* target = packed)
            {
                if (rigid)
                    for (int i = 0; i < geometry.Vertices.Length; ++i)
                        Unsafe.CopyBlockUnaligned(target + i * RigidVertexBytes, vertices + i, RigidVertexBytes);
                return Model(rigid ? (int)target : (int)vertices, geometry.Vertices.Length,
                    (int)indices, geometry.Indices.Length, reupload, rigid);
            }
        }
        finally
        {
            if (packed is not null) ArrayPool<byte>.Shared.Return(packed);
        }
    }

    // Runs between frames, so nothing that is being recorded still needs a model. A camera that turns back soon needs
    // the same models again, so they rest for up to 30 seconds. Above the budget, free those that have rested longest.
    // Models that nobody can draw again leave at once.
    private static void TrimModels()
    {
        if (_frameTime - _modelTrimTime < TrimInterval) return;
        _modelTrimTime = _frameTime;
        var models = CollectionsMarshal.AsSpan(Models);
        long idleBytes = 0;
        int kept = 0;
        foreach (var model in models)
        {
            long idle = _frameTime - model.LastUse;
            if (idle > 30000 || idle > 0 && (!model.Owner.TryGetTarget(out var geometry) || geometry.Replaced))
            {
                Release(model);
                continue;
            }
            if (idle > 1000) idleBytes += model.Bytes;
            models[kept++] = model;
        }
        Models.RemoveRange(kept, Models.Count - kept);
        if (idleBytes <= IdleModelBudget) return;
        Models.Sort(static (a, b) => a.LastUse.CompareTo(b.LastUse));
        int freed = 0;
        for (; idleBytes > IdleModelBudget; freed++)
        {
            idleBytes -= Models[freed].Bytes;
            Release(Models[freed]);
        }
        Models.RemoveRange(0, freed);
    }

    /// <summary>Time until cleanup in milliseconds, or -1 if no extra wake is needed.</summary>
    internal static double NextTrim(double? untilUi)
    {
        // Avoid walking the model list on every animation frame. Light grids have no cooldown.
        long earliest = _modelTrimTime + TrimInterval;
        if (untilUi <= 0 || (Lights.Count == 0 && untilUi <= earliest - _frameTime)) return -1;
        long due = long.MaxValue, newest = 0, bytes = 0;
        foreach (var model in Models)
        {
            if (model.LastUse == _frameTime) continue;
            if (!model.Owner.TryGetTarget(out var geometry) || geometry.Replaced) due = _frameTime;
            due = Math.Min(due, model.LastUse + 30001);
            newest = Math.Max(newest, model.LastUse);
            bytes += model.Bytes;
        }
        if (bytes > IdleModelBudget) due = Math.Min(due, newest + 1001);
        due = Math.Max(due, earliest);
        foreach (var volumes in Lights)
            if (volumes.LastUse != _frameTime) due = Math.Min(due, volumes.LastUse + 30001);
        return due == long.MaxValue ? -1 : Math.Max(1, due - _frameTime);
    }

    private static void Release(ResidentModel model)
    {
        DropModel(model.Id);
        model.Id = 0;
    }

    /// <summary>The browser rejected a call. An upload may have failed, so send every model and light grid again.</summary>
    internal static void Recover()
    {
        Repaint();
        foreach (var model in Models) Release(model);
        Models.Clear();
        DropLightGrids();
    }

    // Meshes need no blending when neither their colors nor their texture can be transparent.
    private static bool IsOpaque(ReadOnlySpan<byte> pixels)
    {
        var colors = MemoryMarshal.Cast<byte, uint>(pixels);
        return !colors.IsEmpty && !colors.ContainsAnyInRange(0u, 0xfeffffffu);
    }

    [JSImport("gl.meshes", "duxel")]
    private static partial void Meshes(float x, float y, float width, float height, int view, int shadowResolution,
        bool effects, float renderScale, int records, int count, int instances, int instanceCount, int joints, int jointCount, int lightGrid);
    [JSImport("gl.model", "duxel")]
    private static partial int Model(int vertices, int vertexCount, int indices, int indexCount, bool reupload, bool rigid);
    [JSImport("gl.dropModel", "duxel")]
    private static partial void DropModel(int id);
}
