using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using Duxel.Core;

namespace Duxel.Browser;

/// <summary>Browser renderers borrow pinned memory for the duration of each synchronous call only.</summary>
internal static unsafe partial class BrowserRenderer
{
    private static readonly ConditionalWeakTable<string, GeometryHandle> Layers = new();
    private static readonly ConditionalWeakTable<UiBackdropFilterProgram, GeometryHandle> Filters = new();
    private static int _nextHandle;
    private static ulong _sequence;
    private static long _previousSubmit;
    private sealed class GeometryHandle { public int Id { get; } = ++_nextHandle; }

    // Submit the visible frame first. A filter used in that frame already has a handle.
    internal static void PrepareFilters(HashSet<UiBackdropFilterProgram> pending)
    {
        foreach (var program in pending)
            Filters.GetValue(program, static p => RegisterFilter(p, prepare: true));
        pending.Clear();
    }

    private static GeometryHandle RegisterFilter(UiBackdropFilterProgram program, bool prepare)
    {
        var handle = new GeometryHandle();
        DefineFilter(handle.Id, _webGpu ? program.WebGpu : program.WebGl, prepare);
        return handle;
    }

    internal static UiRendererFrameMetrics Draw(UiDrawData data, UiColor background, bool vsync, UiVector2 canvasExtent, bool profile)
    {
        if (!_initialized)
        {
            _webGpu = IsWebGpu();
            _initialized = true;
        }
        _frameTime = Environment.TickCount64;
        CompileLightPrograms();
        Damage.PlanRepairs(data, background, canvasExtent);
        UpdateOutlines(data);
        if (Damage.Repairs.Count == 0 && data.TextureUpdates.Count == 0)
        {
            TrimModels();
            TrimLightGrids();
            return new(_timingSupported, 0, 0, 0, 0, 0, 0, 0, 0)
            {
                VSyncEnabled = vsync, PresentationSequence = _sequence, PresentationMode = UiPresentationMode.Other,
                RepaintHighlightActive = Damage.Outlines.Count > 0, RepaintHighlightDeadlineTicks = Damage.OutlineUntil
            };
        }

        Begin((int)background.Rgba, profile);
        _lightUploadBytes = 0;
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
            if (update.Kind != UiTextureUpdateKind.Destroy && update.Format.IsBlockCompressed())
            {
                if (!Features.Supports(update.Format, update.Width, update.Height))
                    throw new NotSupportedException($"Unsupported browser texture {update.Format} ({update.Width}×{update.Height}).");
                UiTextureLayout.ValidateBlockUpdate(update);
            }
            bool glyph = update.Format == UiTextureFormat.R8GlyphAlpha;
            var payload = glyph ? UiTextureLayout.ExpandGlyphAlpha(update.RgbaPixels.Span) : update.RgbaPixels;
            fixed (byte* pixels = payload.Span)
                Texture(id, (int)update.Kind, (int)(glyph ? UiTextureFormat.Rgba8Unorm : update.Format), update.Width, update.Height,
                    update.X, update.Y, update.RegionWidth, update.RegionHeight, (int)pixels, payload.Length,
                    update.IsColorImage, update.PreserveColorChannels,
                    update.Format is UiTextureFormat.Rgba8Unorm or UiTextureFormat.Rgba8Srgb && IsOpaque(payload.Span));
        }
        if (Damage.Repairs.Count != 0)
            RenderLists(0, new(data.DisplayPos.X, data.DisplayPos.Y, data.DisplaySize.X, data.DisplaySize.Y), 0, 0, data.DrawLists);
        var stats = End();
        TrimModels();
        TrimLightGrids();
        // The browser owns the compositor. Measure submissions, not GPU completion or display refresh.
        long now = Stopwatch.GetTimestamp();
        double interval = _previousSubmit == 0 ? 0 : Stopwatch.GetElapsedTime(_previousSubmit, now).TotalSeconds;
        _previousSubmit = now;
        _timingSupported = stats[11] >= 0;
        return new(_timingSupported, (ulong)stats[0], 0, stats[1], stats[8], stats[9], 0, 0, Math.Max(0, stats[11]))
        {
            PresentationIntervalSeconds = interval, PresentationTimestampTicks = now, VSyncEnabled = vsync,
            PresentationSequence = ++_sequence, PresentationMode = UiPresentationMode.Other,
            RepaintBounds = Damage.Repairs.Bounds,
            RepaintRegionCount = Damage.Repairs.Count, RepaintPixelCount = Damage.Repairs.Pixels,
            RepaintHighlightActive = Damage.Outlines.Count > 0, RepaintHighlightDeadlineTicks = Damage.OutlineUntil,
            SpriteInstances = stats[2], MeshInstances = stats[3], MeshTriangles = stats[4], MeshDrawCalls = stats[5],
            ShadowDrawCalls = stats[6], MeshPostPasses = stats[7], MeshColorPixels = stats[10],
            MeshLightUploadBytes = _lightUploadBytes
        };
    }

    // The browser reads each 64-byte record synchronously. Managed callbacks,
    // meshes and particles split runs and keep their position in the stream.
    [StructLayout(LayoutKind.Sequential)]
    private readonly struct DrawRecord(in UiDrawCommand command, UiRect clip, int repair)
    {
        public readonly UiRect Clip = clip;
        public readonly UiVector2 Shift = command.Translation;
        public readonly float Opacity = command.Opacity;
        public readonly int Texture = (int)command.TextureId.Value;
        public readonly int Secondary = (int)(command.SecondaryTextureId?.Value ?? 0);
        public readonly int Flags = (command.TintFromTextureAlpha ? 1 : 0) | (command.IsBackdropComposite ? 2 : 0) | (repair << 2);
        public readonly int Cutout = checked((int)command.CircleCutoutIndexPlusOne);
        public readonly int Kind = (int)command.Kind;
        public readonly uint Variant = command.VertexOffset;
        public readonly uint Offset = command.IndexOffset;
        public readonly uint Count = command.ElementCount;
        public readonly uint Instances = command.PrimitiveInstanceCount;
    }

    private static void RenderLists(int target, UiRect bounds, int width, int height, IReadOnlyList<UiDrawList> lists)
    {
        const int capacity = 256;
        DrawRecord* records = stackalloc DrawRecord[capacity];
        int commandIndex = 0, count = target == 0 && Damage.Partial ? Damage.Repairs.Count : 0;
        UiRect* areas = stackalloc UiRect[UiRepaintRegions.Capacity];
        for (int i = 0; i < count; i++)
            areas[i] = Damage.Repairs[i];
        // Without a history, the next frame draws the whole canvas again. A paint group is always drawn as a whole.
        bool onePass = _webGpu && (target != 0 || !Damage.HasHistory) && StaysOpen(lists);
        Target(target, bounds.X, bounds.Y, bounds.Width, bounds.Height, width, height, (int)areas, count, onePass);
        for (int i = 0; i < lists.Count; i++)
        {
            var list = lists[i];
            // The matching stamp and key keep a layer's buffers. Pass it even when no repair needs the layer,
            // so the renderer does not release them. Other lists upload in every frame that draws them.
            int skipped = 0;
            bool drawn = count == 0 || TouchesRepair(list, commandIndex, out skipped);
            if (!drawn && (list.StaticGeometryStamp == 0 || list.StaticGeometryKey is not { Length: > 0 }))
            {
                commandIndex += skipped;
                continue;
            }
            var scene = list.Scene3D;
            var viewport = scene?.Viewport ?? bounds;
            var transform = scene?.GetEffectiveTransform(bounds) ?? Matrix4x4.Identity;
            // Only retained layers promise a content stamp. The camera and
            // command state can change while their local geometry stays put.
            ulong stamp = list.StaticGeometryStamp;
            int geometry = stamp != 0 && list.StaticGeometryKey is { Length: > 0 } key
                ? Layers.GetValue(key, static _ => new()).Id : 0;
            Stream(0, list.Vertices.AsSpan(), geometry, stamp);
            Stream(1, list.Indices.AsSpan(), geometry, stamp);
            if (list.RectFilledPrimitives is { } rectangles)
            {
                Stream(2, rectangles.AsSpan(), geometry, stamp);
                if (!_webGpu && drawn)
                {
                    foreach (ref readonly var cmd in list.Commands.AsSpan())
                    {
                        if (!cmd.UsesVariablePrimitiveRecords && cmd.CircleCutoutIndexPlusOne == 0) continue;
                        Stream(4, rectangles.AsSpan(), geometry, stamp);
                        break;
                    }
                }
            }
            if (list.CircleFilledPrimitives is { } circles) Stream(3, circles.AsSpan(), geometry, stamp);
            Layer((int)&transform, viewport.X, viewport.Y, viewport.Width, viewport.Height,
                scene?.WriteDepth == true, scene?.DepthScopeId ?? 0);
            if (!drawn)
            {
                commandIndex += skipped;
                continue;
            }
            var commands = list.Commands.AsSpan();
            int pending = 0;
            for (var j = 0; j < commands.Length; j++)
            {
                ref readonly var command = ref commands[j];
                if (pending != 0 && (pending == capacity || command.Callback != null
                    || command.UserData is UiMeshBatch or UiGpuParticleFrame or UiBackdropFilterDraw))
                {
                    DrawBatch((int)records, pending);
                    pending = 0;
                }
                if (command.Callback is { } callback) { callback(list, command); continue; }
                if (count > 0 && command.ElementCount == 0)
                    continue;
                uint mask = count > 0 ? RepairMask(Damage.CommandBounds(commandIndex++)) : 1;
                if (mask == 0)
                    continue;
                var clip = command.ClipRect;
                if (clip.Width <= 0 || clip.Height <= 0 || command.Opacity <= 0) continue;
                if (command.UserData is UiBackdropFilterDraw filter && scene is null && command.CircleCutoutIndexPlusOne == 0)
                {
                    var id = Filters.GetValue(filter.Program, static p => RegisterFilter(p, prepare: false)).Id;
                    // The output of a visible filter belongs to one repair. Its
                    // input can extend into unchanged pixels of the retained image.
                    ApplyState(command, BitOperations.TrailingZeroCount(mask));
                    var rect = filter.Bounds;
                    fixed (Vector4* parameters = filter.Parameters)
                        DrawFilter(id, rect.X, rect.Y, rect.Width, rect.Height, filter.SampleMargin,
                            (int)parameters, filter.Parameters.Length * 4, filter.Snapshot?.Id ?? 0, filter.LastLevel);
                    continue;
                }
                if (command.UserData is not (UiMeshBatch or UiGpuParticleFrame))
                {
                    clip = TranslatedClip(command);
                    if (scene?.WidgetTransform is { SourceScene: null } widget)
                    {
                        clip = UiImmediateContext.IntersectRect(UiWidgetAffineLayout.MapBounds(clip, widget.ToParent), widget.ParentClip);
                        if (clip.Width <= 0 || clip.Height <= 0) continue;
                    }
                    do
                    {
                        if (pending == capacity)
                        {
                            DrawBatch((int)records, pending);
                            pending = 0;
                        }
                        records[pending++] = new(in command, clip, BitOperations.TrailingZeroCount(mask));
                        mask &= mask - 1;
                    } while (mask != 0);
                    continue;
                }
                if (command.UserData is UiMeshBatch)
                {
                    int end = SceneEnd(commands, j);
                    DrawScene(commands[j..end], scene?.LightGrid ?? default);
                    j = end - 1;
                    continue;
                }
                ApplyState(command);
                DrawParticles((UiGpuParticleFrame)command.UserData);
            }
            if (pending != 0) DrawBatch((int)records, pending);
        }
    }

    // True when one pass can draw all lists of a target, so that its samples never have to leave the GPU tiles.
    // A filter reads the picture so far. Scenes with a pass of their own use the same textures one after another,
    // so only the first of them can render before the pass of the target.
    private static bool StaysOpen(IReadOnlyList<UiDrawList> lists)
    {
        bool prepared = false;
        for (int i = 0; i < lists.Count; i++)
        {
            var commands = lists[i].Commands.AsSpan();
            for (int j = 0; j < commands.Length; j++)
            {
                ref readonly var command = ref commands[j];
                if (command.Callback is not null || command.UserData is UiBackdropFilterDraw) return false;
                if (command.UserData is not UiMeshBatch batch || command.Opacity <= 0
                    || command.ClipRect.Width <= 0 || command.ClipRect.Height <= 0)
                    continue;
                int end = SceneEnd(commands, j);
                if (batch.SharedView.Value.PostEffects.Enabled || CastsShadows(commands[j..end]))
                {
                    if (prepared) return false;
                    prepared = true;
                }
                j = end - 1;
            }
        }
        return true;
    }

    // A partial frame has no callbacks, meshes or particles, and Damage has one entry for each command
    // with elements. Count them, so the next list still finds its own entries after this one is skipped.
    private static bool TouchesRepair(UiDrawList list, int first, out int commands)
    {
        commands = 0;
        foreach (ref readonly var command in list.Commands.AsSpan())
        {
            if (command.ElementCount == 0) continue;
            if (RepairMask(Damage.CommandBounds(first + commands++)) != 0) return true;
        }
        return false;
    }

    // Layer replay keeps both geometry and its clip local. Apply the shift exactly
    // once before the viewport (and any parent widget transform) maps the scissor.
    private static UiRect TranslatedClip(in UiDrawCommand command)
    {
        var clip = command.ClipRect;
        return clip with { X = clip.X + command.Translation.X, Y = clip.Y + command.Translation.Y };
    }

    private static void ApplyState(in UiDrawCommand command, int repair = 0)
    {
        var clip = TranslatedClip(command);
        var move = command.Translation;
        SetState(clip.X, clip.Y, clip.Width, clip.Height, move.X, move.Y, command.Opacity,
            (int)command.TextureId.Value, (int)(command.SecondaryTextureId?.Value ?? 0), command.TintFromTextureAlpha,
            checked((int)command.CircleCutoutIndexPlusOne), command.IsBackdropComposite, repair);
    }

    private static void Stream<T>(int target, ReadOnlySpan<T> storage, int geometry, ulong stamp) where T : unmanaged
    {
        if (storage.IsEmpty) return;
        fixed (T* pointer = storage)
            Upload(target, (int)pointer, checked(storage.Length * sizeof(T)), geometry, (int)stamp, (int)(stamp >> 32));
    }

    private static bool _initialized, _webGpu, _timingSupported;
    private static UiTextureFeatures? _features;
    internal static UiTextureFeatures Features => _features ??= ReadFeatures(TextureFeatures());
    private static UiTextureFeatures ReadFeatures(int flags) => new((flags & 1) != 0, MaterialMaps: true)
    {
        AstcLdr = (flags & 2) != 0,
        Etc2 = (flags & 4) != 0,
        Bc7 = (flags & 8) != 0,
        RequiresWholeBlocks = (flags & 16) != 0
    };

    [JSImport("gl.textureFeatures", "duxel")]
    private static partial int TextureFeatures();
    [JSImport("gl.isWebGpu", "duxel")]
    private static partial bool IsWebGpu();
    [JSImport("gl.defineFilter", "duxel")]
    private static partial void DefineFilter(int id, string shader, bool prepare);
    [JSImport("gl.filter", "duxel")]
    private static partial void DrawFilter(int id, float x, float y, float width, float height, float margin, int parameters, int length, int snapshot, int lastLevel);
    [JSImport("gl.brush", "duxel")]
    private static partial void Brush(int id, int width, int height, string shader, float logicalWidth, float logicalHeight,
        float fullWidth, float fullHeight, float x, float y, int matrix, int parameters);
    [JSImport("gl.begin", "duxel")]
    private static partial void Begin(int clear, bool profile);
    [JSImport("gl.vector", "duxel")]
    private static partial void Vector(int id, int width, int height, float sceneWidth, float sceneHeight,
        float viewportWidth, float viewportHeight, float x, float y, bool stretch, int background,
        int pointer, int length, int count);
    [JSImport("gl.end", "duxel")]
    private static partial int[] End();
    [JSImport("gl.highlight", "duxel")]
    private static partial void Highlight(int outlines, int count);
    [JSImport("gl.target", "duxel")]
    private static partial void Target(int id, float x, float y, float w, float h, int width, int height, int areas, int count, bool onePass);
    [JSImport("gl.layer", "duxel")]
    private static partial void Layer(int matrix, float x, float y, float w, float h, bool depth, int scope);
    [JSImport("gl.upload", "duxel")]
    private static partial void Upload(int target, int pointer, int length, int geometry, int stampLow, int stampHigh);
    [JSImport("gl.texture", "duxel")]
    private static partial void Texture(int id, int kind, int format, int width, int height,
        int x, int y, int w, int h, int pointer, int length, bool color, bool raw, bool opaque);
    [JSImport("gl.state", "duxel")]
    private static partial void SetState(float x, float y, float width, float height, float dx, float dy,
        float opacity, int texture, int secondary, bool tint, int clipIndex, bool backdrop, int repair);
    [JSImport("gl.batch", "duxel")]
    private static partial void DrawBatch(int records, int count);
}
