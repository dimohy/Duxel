using System.Diagnostics;
using System.Numerics;
using System.Runtime.Versioning;
using System.Text;
using Duxel.Core;
using static Duxel.Metal.MetalNative;

namespace Duxel.Metal;

/// <summary>Native Metal submission of Duxel triangle, analytic shape and texture command streams.</summary>
[SupportedOSPlatform("macos")]
internal sealed unsafe partial class MetalRendererBackend : IDesktopRendererBackend
{
    private nint _device;
    private readonly bool _profile;
    private readonly UiTextureId _whiteTexture, _fontTexture;
    private readonly HashSet<UiTextureId> _opaqueTextures = [];
    private bool _vsync;
    private int _samples;
    private ulong _sequence;
    private long _lastSubmit;
    private UiColor _clear;
    private const int MessageSize = 4096;
    public UiTextureFeatures TextureFeatures { get; }
    public UiRendererFrameMetrics LastFrameMetrics { get; private set; }
    public bool HasPendingPresentationWork => false;
    public bool FramePaced { private get; set; }
    public bool CanUseProjectedGlyphText(int samples) => false;

    internal MetalRendererBackend(nint layer, IPlatformBackend platform, bool vsync, int samples, int frames, bool linearFont, UiTextureId font,
        UiTextureId white, bool profile, Action<string>? diagnostics)
    {
        if (layer == 0) throw new ArgumentException("A CAMetalLayer must be supplied.", nameof(layer));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frames);
        _profile = profile;
        _whiteTexture = white;
        _fontTexture = font;
        _platform = platform;
        _vsync = vsync;
        SetMsaaSamples(samples);
        byte* message = stackalloc byte[MessageSize];
        var source = string.Join("\n", ReadShader("Clipping"), ReadShader("Paint"), ReadShader("UI"));
        _device = dm_create(layer, source, frames, white.Value, font.Value, linearFont ? 0 : 1, profile ? 1 : 0,
            out int features, message, MessageSize);
        if (_device == 0) throw new InvalidOperationException(Message(message));
        TextureFeatures = new((features & 1) != 0, MaterialMaps: true)
        {
            AstcLdr = (features & 2) != 0, Etc2 = (features & 4) != 0, RequiresWholeBlocks = true
        };
        diagnostics?.Invoke($"MetalInit[Device] {Message(message)}");
    }

    private static string ReadShader(string name)
    {
        using var source = typeof(MetalRendererBackend).Assembly.GetManifestResourceStream($"Duxel.Metal.{name}.metal")
            ?? throw new InvalidOperationException($"Missing Metal shader {name}.");
        using var reader = new StreamReader(source, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static string Message(byte* message) => System.Runtime.InteropServices.Marshal.PtrToStringUTF8((nint)message)!;
    private void Check(int result)
    {
        if (result >= 0) return;
        byte* message = stackalloc byte[MessageSize];
        dm_error(_device, message, MessageSize);
        throw new InvalidOperationException($"Metal submission failed. {Message(message)}");
    }

    public void CreateDeviceObjects() => ObjectDisposedException.ThrowIf(_device == 0, this);
    public void InvalidateDeviceObjects() => Dispose();
    public void SetMinImageCount(int count) => ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
    public void SetVSync(bool enable) => _vsync = enable;
    public void SetMsaaSamples(int samples) => _samples = samples is 1 or 2 or 4 or 8 ? samples
        : throw new ArgumentOutOfRangeException(nameof(samples), "Expected a Metal sample count of 1, 2, 4, or 8.");
    public void SetClearColor(UiColor color) => _clear = color;
    public void RenderDrawData(UiDrawData data) => TryRenderDrawData(data);
    public bool TryRenderDrawData(UiDrawData data) => Render(data, false, out _);
    public bool TryRenderAndCapture(UiDrawData data, out UiImageData image) => Render(data, true, out image);

    private bool Render(UiDrawData data, bool capture, out UiImageData image)
    {
        ObjectDisposedException.ThrowIf(_device == 0, this);
        image = default;
        if (PlanPresentation(data, capture))
        {
            _controls?.Present(_device);
            return true;
        }
        bool mesh = (data.GetCommandFeatures() & UiDrawCommandFeatures.Mesh) != 0;
        bool mailbox = !_vsync && !capture && !FramePaced && !_platform.IsInteractingResize && _sequence > 0 &&
            UseMailbox(_mailbox, mesh);
        // A dynamic scene invalidates the retained 2D image every frame.
        // Without a mailbox or diagnostics, resolve straight to the drawable.
        bool retain = _partial && _reuse && !capture && !_platform.IsInteractingResize &&
            (_damage.HasHistory || !mesh ||
                data.RepaintHighlights || _damage.Outlines.Count != 0 ||
                data.ThemeSnapshotCapture.HasValue || data.ThemeSnapshotReveal.HasValue);
        var mode = mailbox ? SurfaceMode.Mailbox : retain ? SurfaceMode.Retained : SurfaceMode.Direct;
        double refresh = _profile && mode == SurfaceMode.Direct && _vsync && mesh && !capture && !_platform.IsInteractingResize
            ? (_platform as IPlatformRefreshIntervalProvider)?.RefreshIntervalSeconds ?? 0 : 0;
        if (_latency.Begin(_plannedSize, refresh)) mode = SurfaceMode.DirectLowLatency;
        double acquireAt = _align && !FramePaced && mode == SurfaceMode.Direct ? _latency.AcquireAt : 0;
        int acquired = dm_begin(_device, _vsync ? 1 : 0, _samples, mode, acquireAt, out int width, out int height);
        if (acquired <= 0) _damage.Repaint();
        Check(acquired);
        if (acquired == 0) return false;
        bool partial = CanRepair(data, width, height, retain);
        var repairs = partial ? _damage.Repairs : default;
        _retained = false;
        Stats stats;
        try
        {
            BeginMeshes();
            PrepareParticles(data);
            foreach (ref readonly var update in data.TextureUpdates.AsSpan()) Update(in update);
            var bounds = new UiRect(data.DisplayPos.X, data.DisplayPos.Y, data.DisplaySize.X, data.DisplaySize.Y);
            byte[]? pixels = capture ? new byte[checked(width * height * 4)] : null;
            if (partial && repairs.Count == 0)
            {
                // VSync still needs a drawable to pace submissions. A texture
                // upload or an expired outline need not replay the UI either.
                Check(dm_load_canvas(_device));
            }
            else
            {
                repairs = RenderLists(0, bounds, width, height, _clear, data.DrawLists, repairs);
                partial = repairs.Count > 0;
                if (partial) Check(dm_repair(_device));
                else repairs = new(new(0, 0, width, height));
            }
            VerifyRepair(data, bounds, width, height, partial, ref pixels);
            // The canvas is complete. Add compositor changes only now, for
            // the displayed outline and metrics, without redrawing the canvas.
            if (partial && _controls is not null)
            {
                var ink = _controls.OverlayChanges;
                for (int i = 0; i < ink.Count; i++) repairs.Add(ink[i]);
            }
            _damage.Repairs = repairs;
            _damage.UpdateOutlines(data);
            Check(dm_theme(_device, data.ThemeSnapshotCapture?.Value ?? 0, data.ThemeSnapshotReveal?.Value ?? 0));
            if (_damage.Outlines.Count > 0) Highlight();
            fixed (byte* p = pixels)
                Check(dm_end(_device, p, pixels?.Length ?? 0, out stats));
            if (capture) image = new(width, height, pixels!);
            else if (pixels is not null) CompareRepair(pixels, in repairs, width);
        }
        catch
        {
            _damage.Repaint();
            dm_abort(_device);
            throw;
        }
        _controls?.Present(_device);
        bool queued = ReadPresentation(in stats);
        _latency.Record(in stats);
        if (_plannedSize != new PlatformSize(width, height)) _damage.Repaint();
        _retained = retain;
        LastFrameMetrics = new(_profile, stats.Uploaded, 0, stats.Draws, 0, 0, 0, 0, stats.GpuUs)
        {
            DrawDataFrameId = data.DrawDataFrameId,
            GpuParticleCount = _particleCount, GpuParticleDispatches = _particleDispatches,
            GpuParticleInitialUploadBytes = _particleUpload,
            MeshDrawCalls = _meshDraws, ShadowDrawCalls = _shadowDraws, MeshPostPasses = _meshPost,
            MeshInstances = _meshInstances, MeshTriangles = _meshTriangles, MeshColorPixels = _colorPixels,
            MeshGeometryUploadBytes = _geometryBytes, MeshInstanceUploadBytes = _instanceBytes, MeshLightUploadBytes = _lightBytes,
            FramebufferSize = new(width, height), MsaaSamples = stats.Samples,
            RepaintBounds = repairs.Bounds, RepaintRegionCount = repairs.Count, RepaintPixelCount = repairs.Pixels,
            RepaintHighlightActive = _damage.Outlines.Count > 0, RepaintHighlightDeadlineTicks = _damage.OutlineUntil,
            RepaintDiagnosticRedraw = data.RepaintDiagnosticCleanup,
            VSyncEnabled = _vsync, PresentationSequence = _sequence, PresentationTimestampTicks = _lastSubmit,
            DisplayedSequence = _profile ? stats.Presented : null,
            PresentationIntervalSeconds = queued ? stats.QueueInterval : 0,
            PresentationMode = _vsync ? UiPresentationMode.Fifo : mailbox ? UiPresentationMode.Mailbox : UiPresentationMode.Immediate
        };
        return true;
    }

    private void Update(in UiTextureUpdate update)
    {
        var id = update.TextureId.Value;
        _opaqueTextures.Remove(update.TextureId);
        if (update.PaintGroup is { Content: var group })
        {
            RenderLists(id, group.Bounds, group.PixelWidth, group.PixelHeight, default, group.DrawLists);
            return;
        }
        if (update.VectorScene is { } scene)
        {
            RenderVector(in update, scene);
            return;
        }
        if (update.ShaderBrush is { } brush)
        {
            RenderBrush(in update, brush);
            return;
        }
        if (update.Kind != UiTextureUpdateKind.Destroy && update.Format.IsBlockCompressed())
        {
            if (!TextureFeatures.Supports(update.Format, update.Width, update.Height))
                throw new NotSupportedException($"The Metal device does not support {update.Format} at {update.Width}×{update.Height}.");
            UiTextureLayout.ValidateBlockUpdate(update);
        }
        fixed (byte* pixels = update.RgbaPixels.Span)
            Check(dm_texture(_device, id, (int)update.Kind, (int)update.Format, update.Width, update.Height, update.X,
                update.Y, update.EffectiveRegionWidth, update.EffectiveRegionHeight, pixels, update.RgbaPixels.Length,
                update.IsColorImage || update.PreserveColorChannels ? 0 : 2));
        if (update.Kind != UiTextureUpdateKind.Destroy && update.TextureId != _fontTexture && UiTextureLayout.IsOpaqueRgba8(update))
            _opaqueTextures.Add(update.TextureId);
    }

    private readonly HashSet<int> _vectorStacks = [];
    private readonly Dictionary<UiBackdropFilterProgram, int> _filters = [];
    private readonly Dictionary<UiShaderBrushProgram, int> _brushes = [];

    private void RenderBrush(in UiTextureUpdate update, UiShaderBrushDispatch brush)
    {
        if (update.Width < 1 || update.Height < 1 || (long)update.Width * update.Height > 16 * 1024 * 1024
            || update.Format != UiTextureFormat.Rgba8Unorm || !update.RgbaPixels.IsEmpty)
            throw new ArgumentException("Shader rendering requires a bounded RGBA8 output with no CPU pixels.");
        if (!_brushes.TryGetValue(brush.Program, out int key))
        {
            if (string.IsNullOrWhiteSpace(brush.Program.MetalShaderBody))
                throw new NotSupportedException("Set MetalShaderBody on the shader brush for macOS.");
            key = -1 - _brushes.Count;
            string source = ReadShader("Brush").Replace("/* DUXEL_SHADE */", brush.Program.MetalShaderBody);
            Check(dm_filterProgram(_device, key, source));
            _brushes.Add(brush.Program, key);
        }
        var m = brush.Inverse;
        var size = update.VectorCamera?.FullPixelSize ?? new(update.Width, update.Height);
        var origin = update.VectorCamera?.PixelOrigin ?? default;
        Vector4* p = stackalloc Vector4[6] {
            brush.Parameters.First, brush.Parameters.Second, brush.Parameters.Third,
            new(m.M11, m.M12, m.M21, m.M22), new(brush.LogicalSize.X, brush.LogicalSize.Y, size.X, size.Y),
            new(m.M31, m.M32, origin.X, origin.Y)
        };
        Check(dm_brush(_device, key, update.TextureId.Value, update.Width, update.Height, p));
    }

    private void Filter(UiBackdropFilterDraw filter, in UiDrawCommand cmd, UiRect clip, in TargetPlan plan)
    {
        if (!_filters.TryGetValue(filter.Program, out int key))
        {
            if (filter.Program.Metal.Length == 0)
                throw new NotSupportedException("Provide a Metal fragment shader to UiBackdropFilterProgram.Load on macOS.");
            key = _filters.Count + 1;
            Check(dm_filterProgram(_device, key, filter.Program.Metal));
            _filters.Add(filter.Program, key);
        }
        var bounds = filter.Bounds;
        bounds = bounds with { X = bounds.X + cmd.Translation.X, Y = bounds.Y + cmd.Translation.Y };
        fixed (Vector4* p = filter.Parameters)
            Check(dm_filter(_device, key, clip, bounds, filter.SampleMargin, cmd.Opacity, filter.Snapshot?.Id ?? 0,
                filter.LastLevel, p, filter.Parameters.Length, plan.BackdropWidth, plan.BackdropHeight, plan.LastLevel));
    }

    partial void VerifyRepair(UiDrawData data, UiRect bounds, int width, int height, bool partial, ref byte[]? pixels);
    partial void CompareRepair(byte[] reference, in UiRepaintRegions repairs, int width);

    private static UiRect TranslateClip(UiRect clip, UiVector2 offset) =>
        clip with { X = clip.X + offset.X, Y = clip.Y + offset.Y };

    private UiRepaintRegions RenderLists(nuint target, UiRect bounds, int width, int height, UiColor color,
        IReadOnlyList<UiDrawList> lists, UiRepaintRegions repairs = default, bool allowPreparation = true)
    {
        var plan = PlanTarget(target, lists, bounds, width, height, repairs);
        Span<CameraRange> cameras = stackalloc CameraRange[CameraCapacity];
        int cameraCount = allowPreparation && _prepareMeshes && target == 0 && plan.PreserveSamples &&
            _controls is null ? PlanCameras(lists, cameras) : 0;
        if (cameraCount > 0) PrepareMeshes(lists, cameras[..cameraCount], bounds, width, height);
        int camera = 0;
        UiRect* areas = stackalloc UiRect[UiRepaintRegions.Capacity];
        for (int i = 0; i < plan.Areas.Count; i++) areas[i] = plan.Areas[i];
        Check(dm_target_regions(_device, target, bounds, width, height, color.Rgba,
            plan.PreserveSamples && cameraCount == 0 ? 1 : 0, areas, plan.Areas.Count));
        const int capacity = 256;
        Draw* batch = stackalloc Draw[capacity];
        for (int i = 0; i < lists.Count; i++)
        {
            if (camera < cameraCount && cameras[camera].Start == i)
            {
                // The marker triangles keep mesh commands alive on the CPU.
                // No UI vertex or index stream is consumed by the composite.
                ref readonly var range = ref cameras[camera];
                Check(dm_compositeMesh(_device, range.Viewport, range.Clip, camera + 1));
                camera++;
                i = range.End - 1;
                continue;
            }
            var list = lists[i];
            var scene = list.Scene3D;
            var viewport = scene?.Viewport ?? bounds;
            var matrix = scene?.GetEffectiveTransform(bounds) ?? Matrix4x4.Identity;
            var rects = list.RectFilledPrimitives is { } r ? r.AsSpan() : default;
            var circles = list.CircleFilledPrimitives is { } c ? c.AsSpan() : default;
            fixed (UiDrawVertex* v = list.Vertices.AsSpan())
            fixed (uint* indices = list.Indices.AsSpan())
            fixed (UiRectFilledPrimitive* rp = rects)
            fixed (UiCircleFilledPrimitive* cp = circles)
                Check(dm_layer(_device, viewport, &matrix, v, list.Vertices.Count, indices, list.Indices.Count, rp, rects.Length,
                    cp, circles.Length, scene?.WriteDepth == true ? 1 : 0, scene?.DepthScopeId ?? 0));

            int pending = 0;
            var commands = list.Commands.AsSpan();
            for (int j = 0; j < commands.Length; j++)
            {
                ref readonly var cmd = ref commands[j];
                var localClip = cmd.ClipRect;
                if (target == 0 && cmd.UserData is not null && _controls is not null)
                {
                    localClip = _controls.ClipForMetal(cmd.UserData,localClip);
                    if (localClip.Width <= 0 || localClip.Height <= 0) continue;
                }
                if (pending > 0 && (pending == capacity || cmd.Callback is not null || cmd.UserData is not null))
                {
                    Check(dm_draw(_device, batch, pending));
                    pending = 0;
                }
                if (cmd.Callback is { } callback) { callback(list, cmd); continue; }
                if (cmd.ElementCount == 0 || cmd.Opacity <= 0) continue;
                var clip = TranslateClip(localClip, cmd.Translation);
                if (scene?.WidgetTransform is { SourceScene: null } widget)
                    clip = UiImmediateContext.IntersectRect(UiWidgetAffineLayout.MapBounds(clip, widget.ToParent), widget.ParentClip);
                if (clip.Width <= 0 || clip.Height <= 0) continue;
                if (cmd.UserData is UiBackdropFilterDraw filter)
                {
                    Filter(filter, in cmd, clip, in plan);
                    continue;
                }
                if (cmd.UserData is UiGpuParticleFrame particles)
                {
                    Check(dm_particleDraw(_device, _particles[particles.System].Key, clip, cmd.Translation, cmd.Opacity));
                    continue;
                }
                if (cmd.UserData is UiMeshBatch mesh)
                {
                    if (_controls is null && IsMeshLayer(list))
                    {
                        int cameraEnd = CameraEnd(lists, i);
                        DrawCamera(lists, i, cameraEnd, clip);
                        i = cameraEnd - 1;
                        break;
                    }
                    int end = MeshEnd(commands, j, mesh);
                    DrawMeshes(commands[j..end], clip, scene?.LightGrid ?? default);
                    j = end - 1;
                    continue;
                }
                batch[pending++] = new(in cmd, clip);
            }
            if (pending > 0) Check(dm_draw(_device, batch, pending));
        }
        return plan.Areas;
    }

    public void Dispose()
    {
        var device = Interlocked.Exchange(ref _device, 0);
        if (device != 0) dm_dispose(device);
    }
}
