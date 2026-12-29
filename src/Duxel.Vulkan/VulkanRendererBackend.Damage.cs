using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Numerics;
using Duxel.Core;

namespace Duxel.Vulkan;

public sealed unsafe partial class VulkanRendererBackend
{
    private sealed class DamageImage
    {
        public bool Initialized;
        public ulong Epoch;
        public readonly List<UiDamageCommand> Commands = [];
        public readonly List<DamageCamera> Cameras = [];
    }
    private readonly bool _damageEnabled = Environment.GetEnvironmentVariable("DUXEL_VK_DAMAGE") != "0";
    private readonly string? _projectedDamageSetting = Environment.GetEnvironmentVariable("DUXEL_VK_PROJECTED_DAMAGE");
    private readonly record struct DamageCamera(Matrix4x4 Transform, UiRect? Viewport, int DepthScope);
    private readonly List<DamageCamera> _damageCameras = [];
    private readonly List<DamageCamera> _nextDamageCameras = [];
    private sealed record RetainedDamageLayer(bool CanGroup, UiTextureId Texture, UiRect Bounds);
    private readonly ConditionalWeakTable<UiPooledList<UiDrawCommand>, RetainedDamageLayer> _retainedDamageLayers = new();
    private readonly UiDamageTracker _damageTracker = new(Environment.GetEnvironmentVariable("DUXEL_VK_SPARSE_DAMAGE") != "0");
    private UiRepaintRegions _contentRepairs;
    private DamageImage[] _damageImages = [];
    // The last repaired image owns this history, including for the shared MSAA attachment.
    private DamageImage _damageLatestImage = new();
    private List<UiDamageCommand> _damageLatest => _damageLatestImage.Commands;
    private readonly List<UiDamageCommand> _damageCurrent = [];
    private readonly Stack<UiDamageCommand> _damageFree = [];
    private ulong _damageEpoch;
    private (UiVector2 Position, UiVector2 Size, UiVector2 Scale) _damageDisplay;
    private bool _damageMsaaInitialized, _damagePartial, _damageEmpty;
    private string? _damagePlanReason;
    private Rect2D _damageArea;
    private UiRect _logicalDamageFullBounds;
    private Extent2D _logicalDamageFullExtent;
    private UiVector2 _damagePixelOffset, _damagePixelScale;

    private void ResetDamageImages(int count)
    {
        _presentedDamageValid = false;
        _damageImages = new DamageImage[count];
        for (var i = 0; i < count; i++)
            _damageImages[i] = new();
        _damageLatestImage = new();
        _damageCurrent.Clear();
        _damageFree.Clear();
        _damageMsaaInitialized = false;
        _repaintImageOutlines = [];
        _repaintMsaaOutline = default;
        _repaintUntil = 0;
    }

    private void PrepareLogicalDamageSnapshot(UiDrawData data)
    {
        var start = BeginFrameProfileTiming(_profilingEnabled);
        PrepareLogicalDamageSnapshotCore(data);
        _profileDamageSnapshotTicks += EndFrameProfileTiming(_profilingEnabled, start);
    }

    private void PrepareLogicalDamageSnapshotCore(UiDrawData data)
    {
        var unboundGeometry = default(FrameGeometryBuffers);
        var context = CreateCommandFrameContext(default, data, in unboundGeometry);
        _damagePixelOffset = new(context.ClipOffsetX, context.ClipOffsetY);
        _damagePixelScale = new(context.ClipScaleX, context.ClipScaleY);
        _logicalDamageFullBounds = new(0, 0, context.FramebufferWidth, context.FramebufferHeight);
        _logicalDamageFullExtent = new((uint)context.FramebufferWidthPixels, (uint)context.FramebufferHeightPixels);
        _damageArea = new(new(0, 0), new((uint)context.FramebufferWidthPixels, (uint)context.FramebufferHeightPixels));
        _damageEmpty = _damagePartial = false;
        _damageSnapshotPrepared = true;
        _damageSnapshotUsable = false;
        _damageTracker.BeginFrame(_logicalDamageFullBounds, _damagePixelOffset, _damagePixelScale);
        _damagePlanReason = "disabled";
        if (!_damageEnabled)
            return;
        var display = (data.DisplayPos, data.DisplaySize, data.FramebufferScale);
        if (_damageDisplay != display)
        {
            _damageEpoch++;
            _damageDisplay = display;
        }

        // Rebuild depth from all intersecting commands within each repair area.
        _nextDamageCameras.Clear();
        var hasOtherDepthScene = false;
        foreach (var list in data.DrawLists.AsSpan())
        {
            if (list.Scene3D is { } scene && !IsScreenAlignedScene(scene))
            {
                // Identity projection is used by viewport-clipped parallax layers.
                if (_projectedDamageSetting != "0" && (scene.Transform.IsIdentity || _projectedDamageSetting == "1")
                    && IsDamagePlane(scene))
                {
                    if (hasOtherDepthScene)
                    {
                        RejectProjectedDamage();
                        return;
                    }
                    var candidate = new DamageCamera(scene.Transform, scene.Viewport, scene.DepthScopeId);
                    if (_nextDamageCameras.Count == 0 || _nextDamageCameras[^1] != candidate)
                        _nextDamageCameras.Add(candidate);
                    if (GetRetainedDamageLayer(list) is { CanGroup: true })
                        continue;
                }
                else
                {
                    if (_nextDamageCameras.Count > 0 || !SupportsPartialDamage(scene, data.DisplayPos))
                    {
                        RejectProjectedDamage();
                        return;
                    }
                    hasOtherDepthScene = true;
                }
            }
            foreach (ref readonly var command in list.Commands.AsSpan())
                if (command.Callback is not null || command.UserData is not (null or UiBackdropFilterDraw))
                {
                    _damagePlanReason = command.Callback is not null ? "callback" : "command-user-data";
                    InvalidateLogicalDamage();
                    return;
                }
        }
        if (!CollectionsMarshal.AsSpan(_damageCameras).SequenceEqual(CollectionsMarshal.AsSpan(_nextDamageCameras)))
        {
            // Identity planes can move or clip as their host scrolls. Each acquired image
            // records their old viewports. Keep the full fallback for other camera changes.
            if (_damageCameras.Exists(static camera => !camera.Transform.IsIdentity) ||
                _nextDamageCameras.Exists(static camera => !camera.Transform.IsIdentity))
                _damageEpoch++;
            _damageCameras.Clear();
            _damageCameras.AddRange(_nextDamageCameras);
        }

        _damageCurrent.Clear();
        foreach (var list in data.DrawLists.AsSpan())
        {
            var key = list.StaticGeometryKey;
            var revision = key is null ? 0 : list.GetStaticGeometryStamp();
            var widget = list.Scene3D?.WidgetTransform;
            var plane = _damageCameras.Count > 0 && list.Scene3D is { } projected && IsDamagePlane(projected) ? (UiLayer3D?)projected : null;
            if (plane is { } layer && GetRetainedDamageLayer(list) is { CanGroup: true } retained)
            {
                AppendRetainedDamageLayer(list, key!, revision, layer, retained, in context);
                continue;
            }
            foreach (ref readonly var command in list.Commands.AsSpan())
                if (command.ElementCount != 0)
                    AppendDamageCommand(list, in command, key, revision, widget, plane, in context);
        }

        _damageSnapshotUsable = true;
    }

    private void RejectProjectedDamage()
    {
        _damagePlanReason = "projected-scene";
        InvalidateLogicalDamage();
    }

    private RetainedDamageLayer? GetRetainedDamageLayer(UiDrawList list)
    {
        if (list.StaticGeometryKey is null || !list.HasOwnedOpacityRanges || list.CommandStateStamp == 0)
            return null;
        if (_retainedDamageLayers.TryGetValue(list.Commands, out var retained))
            return retained;
        UiTextureId? texture = null;
        var singleTexture = true;
        foreach (ref readonly var command in list.Commands.AsSpan())
        {
            if (command.Callback is not null || command.UserData is not null || command.SecondaryTextureId.HasValue
                || command.ElementCount != 0 && texture is { } current && current != command.TextureId)
            {
                singleTexture = false;
                break;
            }
            if (command.ElementCount == 0)
                continue;
            texture = command.TextureId;
        }
        // A split texture dependency invalidates per command, not per layer.
        if (singleTexture && texture is { } single && TryGetLayerBounds(list, out var bounds))
            retained = new(true, single, bounds);
        else
            retained = new(false, default, default);
        _retainedDamageLayers.Add(list.Commands, retained);
        return retained;
    }

    // Even an identical draw has different pixel bounds after a projection
    // change. A full repaint of the acquired image alone cannot refresh them.
    private UiDamageCommand? PreviousDamageCommand(int slot) =>
        _damageLatestImage.Epoch == _damageEpoch && slot < _damageLatest.Count ? _damageLatest[slot] : null;

    private void AppendRetainedDamageLayer(UiDrawList list, string key, ulong revision, UiLayer3D plane,
        RetainedDamageLayer retained, in CommandFrameContext context)
    {
        var commandRevision = list.Commands.OpacityRevision;
        var textureRevision = _paintTextureRevisions.GetValueOrDefault(retained.Texture);
        var previous = PreviousDamageCommand(_damageCurrent.Count);
        if (previous is not null && previous.RetainedCommandRevision == commandRevision && previous.Key == key
            && previous.Revision == revision && previous.ProjectedPlane == plane && previous.TextureRevision == textureRevision)
        {
            _damageCurrent.Add(previous);
            return;
        }
        var view = GetLayerViewportTransform(plane, in context);
        var snapshot = _damageFree.TryPop(out var reusable) ? reusable : new UiDamageCommand();
        snapshot.Command = default;
        snapshot.WidgetTransform = null;
        snapshot.ProjectedPlane = plane;
        snapshot.RetainedCommandRevision = commandRevision;
        snapshot.Key = key;
        snapshot.Revision = revision;
        snapshot.Bounds = ProjectDamageBounds(retained.Bounds, default, in view, in context);
        snapshot.TextureRevision = textureRevision;
        snapshot.SecondaryTextureRevision = 0;
        snapshot.GeometryLength = snapshot.IndexLength = snapshot.PaintMaskCount = 0;
        snapshot.IndexOrigin = 0;
        _damageCurrent.Add(snapshot);
    }

    private void AppendDamageCommand(UiDrawList list, in UiDrawCommand command, string? key, ulong revision,
        UiWidgetDrawTransform? widget, UiLayer3D? plane, in CommandFrameContext context)
    {
        if (command.UserData is UiBackdropFilterDraw backdrop && plane is null && widget is null && command.CircleCutoutIndexPlusOne == 0)
        {
            var source = BackdropSourcePixels(backdrop, in command, in context, out _);
            _damageTracker.AddBackdropSource(source);
        }
        var textureRevision = _paintTextureRevisions.GetValueOrDefault(command.TextureId);
        var secondaryRevision = command.SecondaryTextureId is { } secondary ? _paintTextureRevisions.GetValueOrDefault(secondary) : 0;
        var previous = PreviousDamageCommand(_damageCurrent.Count);
        var snapshot = _damageTracker.Capture(list, in command, key, revision, widget, plane,
            textureRevision, secondaryRevision, previous, _damageFree);
        if (plane is { } projection && !ReferenceEquals(previous, snapshot))
        {
            var view = GetLayerViewportTransform(projection, in context);
            snapshot.Bounds = command.HasBounds
                ? ProjectDamageBounds(command.Bounds, command.Translation, in view, in context) : view.PixelViewport;
        }
        _damageCurrent.Add(snapshot);
    }

    private void InvalidateLogicalDamage()
    {
        _damageEpoch++;
        _damageCameras.Clear();
        _presentedDamageValid = false;
        _damageCurrent.Clear();
        foreach (var old in _damageImages)
        {
            ReleaseDamageCommands(old.Commands);
            old.Cameras.Clear();
        }
        _damageFree.Clear();
    }

    private void PrepareFrameDamage(UiDrawData data, uint imageIndex)
    {
        if (!_damageSnapshotPrepared)
            PrepareLogicalDamageSnapshot(data);
        var start = BeginFrameProfileTiming(_profilingEnabled);
        PlanAcquiredImageRepair(imageIndex);
        _profileDamageRepairTicks = EndFrameProfileTiming(_profilingEnabled, start);
    }

    private void PlanAcquiredImageRepair(uint imageIndex)
    {
        var image = _damageImages[imageIndex];
        var full = _logicalDamageFullBounds;
        _damageArea = new(new(0, 0), _logicalDamageFullExtent);
        _damageEmpty = _damagePartial = false;
        if (!_damageSnapshotUsable)
        {
            _contentRepairs = new(full);
            return;
        }
        var dirty = default(UiRepaintRegions);
        if (!image.Initialized || image.Epoch != _damageEpoch)
        {
            _damagePlanReason = !image.Initialized ? "uninitialized-image" : "image-epoch";
            dirty = new(full);
        }
        else
        {
            _damagePlanReason = "compared";
            CompareDamageHistory(image, ref dirty);
            // The shared multisample attachment and this resolved image may hold
            // different historical frames. Repair the union before partial resolve.
            if (_msaaSampleCount != SampleCountFlags.Count1Bit && !ReferenceEquals(image, _damageLatestImage))
                CompareDamageHistory(_damageLatestImage, ref dirty);
        }
        _damageTracker.FinalizeRepairs(ref dirty);
        OverrideValidationDamage(ref dirty, in full);
        _contentRepairs = dirty;
        _damageEmpty = dirty.Count == 0;
        _damageArea = _damageEmpty ? new(new(0, 0), new(1, 1)) : RepaintRectToRenderArea(dirty.Bounds);
        _damagePartial = dirty.Count != 1 || dirty[0] != full;
        // Acquire new readers before releasing old ones: unchanged nodes may be shared.
        foreach (var command in _damageCurrent)
            command.Readers++;
        ReleaseDamageCommands(image.Commands);
        image.Commands.AddRange(_damageCurrent);
        image.Cameras.Clear();
        image.Cameras.AddRange(_damageCameras);
        image.Epoch = _damageEpoch;
        _damageLatestImage = image;
        // A shrinking scene must not keep the largest historical spare pool.
        TrimDamageSnapshotPool();
    }

    private void CompareDamageHistory(DamageImage image, ref UiRepaintRegions dirty)
    {
        _damageTracker.CompareDamageCommands(image.Commands, _damageCurrent, ref dirty);
        var previous = CollectionsMarshal.AsSpan(image.Cameras);
        var current = CollectionsMarshal.AsSpan(_damageCameras);
        if (previous.SequenceEqual(current))
            return;

        // A scope change can also change depth clears, so include the entire old and
        // new viewport even where the changing plane itself has no painted geometry.
        var first = 0;
        while (first < previous.Length && first < current.Length && previous[first] == current[first])
            first++;
        while (previous.Length > first && current.Length > first && previous[^1] == current[^1])
        {
            previous = previous[..^1];
            current = current[..^1];
        }
        foreach (ref readonly var camera in previous[first..])
            _damageTracker.IncludeDamageBounds(ref dirty, DamageViewport(camera.Viewport));
        foreach (ref readonly var camera in current[first..])
            _damageTracker.IncludeDamageBounds(ref dirty, DamageViewport(camera.Viewport));
    }

    private UiRect DamageViewport(UiRect? viewport) => viewport is { } bounds
        ? new((bounds.X - _damagePixelOffset.X) * _damagePixelScale.X,
            (bounds.Y - _damagePixelOffset.Y) * _damagePixelScale.Y,
            bounds.Width * _damagePixelScale.X, bounds.Height * _damagePixelScale.Y)
        : _logicalDamageFullBounds;

    private void TrimDamageSnapshotPool()
    {
        var spareLimit = (long)_damageLatest.Count * (_damageImages.Length + 1);
        while (_damageFree.Count > spareLimit)
            _damageFree.Pop();
    }

    private void ReleaseDamageCommands(List<UiDamageCommand> commands)
    {
        foreach (var command in commands)
            if (--command.Readers == 0)
                _damageFree.Push(command);
        commands.Clear();
    }

    partial void OverrideValidationDamage(ref UiRepaintRegions dirty, in UiRect full);

    private static bool SupportsPartialDamage(UiLayer3D scene, UiVector2 displayPosition) =>
        IsScreenAlignedScene(scene) || (displayPosition == default
            && scene is { WriteDepth: false, Viewport: null, DepthScopeId: 0, WidgetTransform: { SourceScene: null } });

    private static bool IsDamagePlane(UiLayer3D scene)
    {
        var m = scene.Transform;
        return scene is { PlaneModel: not null, WidgetTransform: null, IsScreenSpacePresentation: false }
            && m.M12 == 0 && m.M21 == 0 && m.M14 == 0 && m.M24 == 0 && m.M44 == 1
            && float.IsFinite(m.M11) && float.IsFinite(m.M22)
            && float.IsFinite(m.M41) && float.IsFinite(m.M42);
    }

    private static UiRect ProjectDamageBounds(UiRect bounds, UiVector2 translation,
        in LayerViewportTransform view, in CommandFrameContext context)
    {
        var model = view.PlaneModel!.Value.Translation;
        var x = (bounds.X + translation.X + model.X) * context.ScaleX + context.TranslateX;
        var y = (bounds.Y + translation.Y + model.Y) * context.ScaleY + context.TranslateY;
        var a = Vector4.Transform(new Vector4(x, y, 0, 1), view.Transform);
        var b = Vector4.Transform(new Vector4(x + bounds.Width * context.ScaleX, y + bounds.Height * context.ScaleY, 0, 1), view.Transform);
        var viewport = view.PixelViewport;
        if (!float.IsFinite(a.X) || !float.IsFinite(a.Y) || !float.IsFinite(b.X) || !float.IsFinite(b.Y))
            return viewport;
        float PixelX(float value) => viewport.X + (value + 1) * .5f * viewport.Width;
        float PixelY(float value) => viewport.Y + (value + 1) * .5f * viewport.Height;
        var left = Math.Clamp(PixelX(MathF.Min(a.X, b.X)) - 2, viewport.X, viewport.X + viewport.Width);
        var top = Math.Clamp(PixelY(MathF.Min(a.Y, b.Y)) - 2, viewport.Y, viewport.Y + viewport.Height);
        var right = Math.Clamp(PixelX(MathF.Max(a.X, b.X)) + 2, viewport.X, viewport.X + viewport.Width);
        var bottom = Math.Clamp(PixelY(MathF.Max(a.Y, b.Y)) + 2, viewport.Y, viewport.Y + viewport.Height);
        return new(left, top, right - left, bottom - top);
    }

    private bool IsOutsideDamageArea(UiRect pixels) =>
        pixels.Width <= 0 || pixels.Height <= 0
        || pixels.X >= _damageArea.Offset.X + _damageArea.Extent.Width
        || pixels.Y >= _damageArea.Offset.Y + _damageArea.Extent.Height
        || pixels.X + pixels.Width <= _damageArea.Offset.X || pixels.Y + pixels.Height <= _damageArea.Offset.Y;

    private bool IsOutsideFrameDamage(in UiDrawCommand command, in CommandFrameContext context, UiLayer3D? scene)
    {
        if (!_damagePartial)
            return false;
        if (_damageEmpty)
            return true;
        if (_damageCameras.Count > 0 && scene is { } plane && IsDamagePlane(plane))
        {
            if (!command.HasBounds)
                return false;
            var view = GetLayerViewportTransform(plane, in context);
            return IsOutsideDamageArea(ProjectDamageBounds(command.Bounds, command.Translation, in view, in context));
        }
        var widget = scene?.WidgetTransform;
        var bounds = widget is null ? command.HasBounds && command.UserData is not UiBackdropFilterDraw ? command.Bounds : command.ClipRect
            : UiDamageTracker.ScreenDamageBounds(in command, widget);
        if (widget is not null && (bounds.Width <= 0 || bounds.Height <= 0))
            return true;
        if (widget is null)
            bounds = bounds with { X = bounds.X + command.Translation.X, Y = bounds.Y + command.Translation.Y };
        var x = (bounds.X - context.ClipOffsetX) * context.ClipScaleX;
        var y = (bounds.Y - context.ClipOffsetY) * context.ClipScaleY;
        return x - 2 >= _damageArea.Offset.X + _damageArea.Extent.Width
            || y - 2 >= _damageArea.Offset.Y + _damageArea.Extent.Height
            || x + bounds.Width * context.ClipScaleX + 2 <= _damageArea.Offset.X
            || y + bounds.Height * context.ClipScaleY + 2 <= _damageArea.Offset.Y;
    }
}
