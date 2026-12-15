using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.JavaScript;
using Duxel.Core;

namespace Duxel.Browser;

/// <summary>Browser renderers borrow pinned memory for the duration of each synchronous call only.</summary>
internal static unsafe partial class BrowserRenderer
{
    private static readonly ConditionalWeakTable<UiMeshGeometry, GeometryHandle> Models = new();
    private static int _nextModel;
    private static ulong _sequence;
    private static long _previousSubmit;
    private sealed class GeometryHandle { public int Id { get; } = ++_nextModel; }

    internal static UiRendererFrameMetrics Draw(UiDrawData data, UiColor background, bool vsync)
    {
        if (!_initialized)
        {
            _webGpu = IsWebGpu();
            if (!_webGpu) Configure(ReadShader("imgui_brush_stack"), ReadShader("imgui_patterned_ripple"));
            _initialized = true;
        }
        Begin((int)background.Rgba);
        CollectParticles();
        foreach (ref readonly var update in data.TextureUpdates.AsSpan())
        {
            int id = (int)update.TextureId.Value;
            if (update.ShaderBrush is { } brush)
            {
                var shader = _webGpu
                    ? brush.Program.WebGpuShaderBody ?? throw new NotSupportedException(
                        "Supply UiShaderBrushProgram.WebGpuShaderBody or open the page with ?renderer=webgl2.")
                    : brush.Program.WebGlShaderBody ?? throw new NotSupportedException(
                        "Supply UiShaderBrushProgram.WebGlShaderBody for a WebGL 2 shader brush.");
                var inverse = brush.Inverse;
                var camera = update.VectorCamera.GetValueOrDefault();
                var parameters = brush.Parameters;
                Brush(id, update.Width, update.Height, shader, brush.LogicalSize.X, brush.LogicalSize.Y,
                    camera.FullPixelSize.X, camera.FullPixelSize.Y, camera.PixelOrigin.X, camera.PixelOrigin.Y,
                    (int)&inverse, (int)&parameters);
                continue;
            }
            if (update.VectorScene is { } vector)
            {
                var camera = update.VectorCamera.GetValueOrDefault();
                fixed (Vector4* records = vector.Data.Span)
                    Vector(id, update.Width, update.Height, vector.Size.X, vector.Size.Y,
                        camera.FullPixelSize.X, camera.FullPixelSize.Y, camera.PixelOrigin.X, camera.PixelOrigin.Y,
                        camera.Stretch, (int)update.VectorBackground.Rgba, (int)records, vector.Data.Length, vector.CommandCount);
                continue;
            }
            if (update.PaintGroup is { Content: var group })
            {
                RenderLists(id, group.Bounds, group.PixelWidth, group.PixelHeight, group.DrawLists);
                continue;
            }
            fixed (byte* pixels = update.RgbaPixels.Span)
                Texture(id, (int)update.Kind, (int)update.Format, update.Width, update.Height,
                    update.X, update.Y, update.RegionWidth, update.RegionHeight, (int)pixels, update.RgbaPixels.Length,
                    update.IsColorImage, update.PreserveColorChannels);
        }
        RenderLists(0, new(data.DisplayPos.X, data.DisplayPos.Y, data.DisplaySize.X, data.DisplaySize.Y), 0, 0, data.DrawLists);
        var stats = End(data.RepaintHighlights);
        // The browser owns the compositor. Measure submissions, not GPU completion or display refresh.
        long now = Stopwatch.GetTimestamp();
        double interval = _previousSubmit == 0 ? 0 : Stopwatch.GetElapsedTime(_previousSubmit, now).TotalSeconds;
        _previousSubmit = now;
        return new(false, (ulong)stats[0], 0, stats[1], stats[8], stats[9], 0, 0, 0)
        {
            PresentationIntervalSeconds = interval, PresentationTimestampTicks = now, VSyncEnabled = vsync,
            PresentationSequence = ++_sequence, PresentationMode = UiPresentationMode.Other,
            RepaintBounds = new(data.DisplayPos.X, data.DisplayPos.Y, data.DisplaySize.X, data.DisplaySize.Y),
            SpriteInstances = stats[2], MeshInstances = stats[3], MeshTriangles = stats[4], MeshDrawCalls = stats[5],
            ShadowDrawCalls = stats[6], MeshPostPasses = stats[7]
        };
    }

    private static void RenderLists(int target, UiRect bounds, int width, int height, IReadOnlyList<UiDrawList> lists)
    {
        Target(target, bounds.X, bounds.Y, bounds.Width, bounds.Height, width, height);
        for (int i = 0; i < lists.Count; i++)
        {
            var list = lists[i];
            var scene = list.Scene3D;
            var viewport = scene?.Viewport ?? bounds;
            var transform = scene?.GetEffectiveTransform(bounds) ?? Matrix4x4.Identity;
            Stream(0, list.Vertices.AsSpan());
            Stream(1, list.Indices.AsSpan());
            if (list.RectFilledPrimitives is { } rectangles)
            {
                Stream(2, rectangles.AsSpan());
                foreach (ref readonly var cmd in list.Commands.AsSpan())
                {
                    if (!cmd.UsesVariablePrimitiveRecords && cmd.CircleCutoutIndexPlusOne == 0) continue;
                    Stream(4, rectangles.AsSpan());
                    break;
                }
            }
            if (list.CircleFilledPrimitives is { } circles) Stream(3, circles.AsSpan());
            Layer((int)&transform, viewport.X, viewport.Y, viewport.Width, viewport.Height,
                scene?.WriteDepth == true, scene?.DepthScopeId ?? 0);
            var commands = list.Commands.AsSpan();
            for (var j = 0; j < commands.Length; j++)
            {
                ref readonly var command = ref commands[j];
                if (command.Callback is { } callback) { callback(list, command); continue; }
                var clip = command.ClipRect;
                if (clip.Width <= 0 || clip.Height <= 0 || command.Opacity <= 0) continue;
                if (command.UserData is UiMeshBatch batch && (batch.View.ShadowMap.Enabled || batch.View.PostEffects.Enabled))
                {
                    int end = j + 1;
                    while (end < commands.Length && commands[end].UserData is UiMeshBatch next
                        && next.View == batch.View && commands[end].ClipRect == clip)
                        ++end;
                    DrawScene(commands[j..end], batch.View);
                    j = end - 1;
                    continue;
                }
                ApplyState(command);
                if (command.UserData is UiGpuParticleFrame particles)
                    DrawParticles(particles);
                else if (command.UserData is UiMeshBatch mesh)
                    DrawMesh(mesh);
                else
                    DrawRange((int)command.Kind, (int)command.VertexOffset, (int)command.IndexOffset,
                        (int)command.ElementCount, (int)command.PrimitiveInstanceCount);
            }
        }
    }

    private static void ApplyState(in UiDrawCommand command)
    {
        var clip = command.ClipRect;
        var move = command.Translation;
        SetState(clip.X, clip.Y, clip.Width, clip.Height, move.X, move.Y, command.Opacity,
            (int)command.TextureId.Value, (int)(command.SecondaryTextureId?.Value ?? 0), command.TintFromTextureAlpha,
            checked((int)command.CircleCutoutIndexPlusOne), command.IsBackdropComposite);
    }

    // Adjacent batches in a mesh layer share the light camera, depth and post-processing surface.
    private static void DrawScene(ReadOnlySpan<UiDrawCommand> commands, UiMeshView view)
    {
        for (int phase = view.ShadowMap.Enabled ? 0 : 1; phase < 2; phase++)
        {
            Scene(phase, view.ShadowMap.Resolution, view.PostEffects.Enabled);
            foreach (ref readonly var command in commands)
            {
                ApplyState(command);
                DrawMesh((UiMeshBatch)command.UserData!);
            }
        }
        Scene(2, 0, view.PostEffects.Enabled);
    }

    [JSImport("gl.scene", "duxel")]
    private static partial void Scene(int phase, int shadowResolution, bool effects);

    private static void DrawMesh(UiMeshBatch mesh)
    {
        int id = Models.GetValue(mesh.Geometry, static _ => new()).Id;
        if (!HasModel(id))
        {
            fixed (UiMeshVertex* vertices = mesh.Geometry.Vertices)
            fixed (uint* indices = mesh.Geometry.Indices)
                Model(id, (int)vertices, mesh.Geometry.Vertices.Length * sizeof(UiMeshVertex),
                    (int)indices, mesh.Geometry.Indices.Length);
        }
        var view = mesh.View;
        fixed (UiMeshInstance* instances = mesh.Instances)
        fixed (Matrix4x4* joints = mesh.Joints)
            Mesh(id, (int)&view, (int)instances, mesh.Instances.Length, (int)joints, mesh.Joints.Length);
    }

    private static void Stream<T>(int target, ReadOnlySpan<T> storage) where T : unmanaged
    {
        if (storage.IsEmpty) return;
        fixed (T* pointer = storage) Upload(target, (int)pointer, checked(storage.Length * sizeof(T)));
    }

    private static bool _initialized, _webGpu;
    [JSImport("gl.isWebGpu", "duxel")]
    private static partial bool IsWebGpu();
    private static string ReadShader(string name)
    {
        using var stream = typeof(BrowserRenderer).Assembly.GetManifestResourceStream("Shaders." + name)
            ?? throw new InvalidOperationException($"Missing built-in shader {name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [JSImport("gl.configure", "duxel")]
    private static partial void Configure(string compositing, string ripple);
    [JSImport("gl.brush", "duxel")]
    private static partial void Brush(int id, int width, int height, string shader, float logicalWidth, float logicalHeight,
        float fullWidth, float fullHeight, float x, float y, int matrix, int parameters);
    [JSImport("gl.begin", "duxel")]
    private static partial void Begin(int clear);
    [JSImport("gl.vector", "duxel")]
    private static partial void Vector(int id, int width, int height, float sceneWidth, float sceneHeight,
        float viewportWidth, float viewportHeight, float x, float y, bool stretch, int background,
        int pointer, int length, int count);
    [JSImport("gl.end", "duxel")]
    private static partial int[] End(bool highlight);
    [JSImport("gl.target", "duxel")]
    private static partial void Target(int id, float x, float y, float w, float h, int width, int height);
    [JSImport("gl.layer", "duxel")]
    private static partial void Layer(int matrix, float x, float y, float w, float h, bool depth, int scope);
    [JSImport("gl.upload", "duxel")]
    private static partial void Upload(int target, int pointer, int length);
    [JSImport("gl.texture", "duxel")]
    private static partial void Texture(int id, int kind, int format, int width, int height,
        int x, int y, int w, int h, int pointer, int length, bool color, bool raw);
    [JSImport("gl.state", "duxel")]
    private static partial void SetState(float x, float y, float width, float height, float dx, float dy,
        float opacity, int texture, int secondary, bool tint, int clipIndex, bool backdrop);
    [JSImport("gl.draw", "duxel")]
    private static partial void DrawRange(int kind, int variant, int offset, int count, int instances);
    [JSImport("gl.hasModel", "duxel")]
    private static partial bool HasModel(int id);
    [JSImport("gl.model", "duxel")]
    private static partial void Model(int id, int vertices, int size, int indices, int count);
    [JSImport("gl.mesh", "duxel")]
    private static partial void Mesh(int id, int view, int instances, int count, int joints, int paletteSize);
}
