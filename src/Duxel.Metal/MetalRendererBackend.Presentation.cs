using Duxel.Core;
using static Duxel.Metal.MetalNative;

namespace Duxel.Metal;

internal sealed unsafe partial class MetalRendererBackend
{
    private readonly IPlatformBackend _platform;
    // quadInk interpolates local coordinates across the entire primitive.
    // Resizing a fill can change coverage even along the stationary edge.
    private readonly UiSurfaceDamage _damage = new(stableFillEdges: false);
    private readonly List<UiDamageTracker.BackdropRegion> _filterSources = [];
    private PlatformSize _plannedSize;
    private long _invalidation;
    private int _plannedSamples;
    private readonly bool _reuse = Environment.GetEnvironmentVariable("DUXEL_METAL_PRESENT_REUSE") != "0";
    private readonly bool _mailbox = Environment.GetEnvironmentVariable("DUXEL_METAL_MAILBOX") != "0";
    private readonly bool _partial = Environment.GetEnvironmentVariable("DUXEL_METAL_PARTIAL") != "0";
    private bool _retained;
    private MetalControlViews? _controls;

    private bool ReadPresentation(in Stats stats)
    {
        // Count actual presentDrawable requests. The producer can render
        // multiple frames while Core Animation returns the next drawable.
        if (stats.Queued == _sequence) return false;
        _sequence = stats.Queued;
        _lastSubmit = System.Diagnostics.Stopwatch.GetTimestamp();
        return true;
    }

    // Reuse an already visible frame before taking a scarce CAMetalDrawable.
    // An animated GPU scene is never equivalent just because the UI is still.
    private bool PlanPresentation(UiDrawData data, bool capture)
    {
        var epoch = (_platform as IPlatformPresentationInvalidationBackend)?.PresentationInvalidationSequence;
        _plannedSize = _platform.FramebufferSize;
        if (epoch != _invalidation || _samples != _plannedSamples || _vsync != LastFrameMetrics.VSyncEnabled
            || _platform.IsInteractingResize || data.ThemeSnapshotCapture.HasValue || data.ThemeSnapshotReveal.HasValue)
            _damage.Repaint();
        _invalidation = epoch ?? 0;
        _plannedSamples = _samples;
        if (_controls is null && _platform is IMetalControlPresenter host &&
            (data.GetCommandFeatures() & UiDrawCommandFeatures.SystemControls) != 0)
            _controls = new(host);
        if (_controls is null)
            _damage.PlanRepairs(data, _clear, new(_plannedSize.Width, _plannedSize.Height));
        else
            _controls.Plan(data, _damage, _plannedSize, capture, _clear);
        var ink = _controls?.OverlayChanges ?? default;
        bool highlighted = _damage.Outlines.Count != 0;
        // Keep the current drawable while its outline is unchanged. Submit
        // the clean retained canvas once at expiry or when the user disables it.
        bool clearHighlight = highlighted && (!data.RepaintHighlights ||
            System.Diagnostics.Stopwatch.GetTimestamp() >= _damage.OutlineUntil);

        // VSync uses the drawable to pace continuous rendering. Never spin on
        // a reused frame, or skip a pending texture transfer or readback.
        if (_vsync || !_reuse || capture || epoch is null || clearHighlight || _damage.Repairs.Count > 0
            || data.RepaintHighlights && ink.Count > 0 || data.TextureUpdates.Count != 0 || data.RepaintDiagnosticCleanup || _sequence == 0)
            return false;
        int current = dm_current(_device, _plannedSize.Width, _plannedSize.Height, out var stats);
        Check(current);
        if (current == 0) return false;
        bool queued = ReadPresentation(in stats);
        LastFrameMetrics = new(_profile, 0, 0, 0, 0, 0, 0, 0, double.NaN)
        {
            DrawDataFrameId = data.DrawDataFrameId, PresentationReused = true, PresentationSequence = _sequence,
            RepaintBounds = ink.Bounds, RepaintRegionCount = ink.Count, RepaintPixelCount = ink.Pixels,
            RepaintHighlightActive = highlighted, RepaintHighlightDeadlineTicks = _damage.OutlineUntil,
            DisplayedSequence = _profile ? stats.Presented : null,
            PresentationTimestampTicks = _lastSubmit, PresentationMode = LastFrameMetrics.PresentationMode,
            PresentationIntervalSeconds = queued ? stats.QueueInterval : 0,
            FramebufferSize = _plannedSize, MsaaSamples = LastFrameMetrics.MsaaSamples
        };
        return true;
    }

    private void Highlight()
    {
        UiRect* areas = stackalloc UiRect[UiRepaintRegions.Capacity];
        for (int i = 0; i < _damage.Outlines.Count; i++) areas[i] = _damage.Outlines[i];
        Check(dm_highlight(_device, areas, _damage.Outlines.Count));
    }

    private bool CanRepair(UiDrawData data, int width, int height, bool retain) =>
        retain && _retained && _damage.Partial && _plannedSize == new PlatformSize(width, height) &&
        !data.ThemeSnapshotReveal.HasValue && !data.ThemeSnapshotCapture.HasValue;

    private readonly record struct TargetPlan(UiRepaintRegions Areas, bool PreserveSamples, int BackdropWidth, int BackdropHeight, int LastLevel);

    // A resumed pass needs the multisample colours. All live filters in the
    // pass also need the same texture size for normalized sample coordinates.
    // Growing it between two overlapping lenses changes rounding on replay.
    private TargetPlan PlanTarget(nuint target, IReadOnlyList<UiDrawList> lists, UiRect bounds, int width, int height, UiRepaintRegions areas)
    {
        _filterSources.Clear();
        bool preserve = false;
        int maxWidth = 0, maxHeight = 0, lastLevel = 0;
        float sx = width / bounds.Width, sy = height / bounds.Height;
        for (int i = 0; i < lists.Count; i++)
        {
            var list = lists[i];
            var features = list.GetCommandFeatures();
            if (list.Scene3D is { WriteDepth: true } ||
                (features & (UiDrawCommandFeatures.Mesh | UiDrawCommandFeatures.Callbacks)) != 0)
            {
                preserve = true;
                areas = default;
            }
            if ((features & UiDrawCommandFeatures.BackdropFilter) == 0) continue;
            foreach (ref readonly var cmd in list.Commands.AsSpan())
            {
                if (cmd.UserData is not UiBackdropFilterDraw filter) continue;
                // Match RenderLists. A lens supplied by the compositor never
                // samples this target and requires no saved multisamples.
                if (target == 0 && filter.Control is not null && _controls is not null &&
                    _controls.ClipForMetal(filter, cmd.ClipRect) is { Width: <= 0 } or { Height: <= 0 }) continue;
                preserve = true;
                if (list.Scene3D is not null) areas = default;
                if (filter.Snapshot is not null)
                {
                    areas = default;
                    continue;
                }
                if (cmd.CircleCutoutIndexPlusOne != 0) areas = default;
                var b = filter.Bounds;
                float x = (b.X + cmd.Translation.X - bounds.X) * sx;
                float y = (b.Y + cmd.Translation.Y - bounds.Y) * sy;
                float m = filter.SampleMargin;
                // Round outwards like dm_filter, allowing for fused multiply-add at an edge.
                float left = MathF.Max(0, MathF.Floor(x - m * sx) - 1);
                float top = MathF.Max(0, MathF.Floor(y - m * sy) - 1);
                float right = MathF.Min(width, MathF.Ceiling(x + (b.Width + m) * sx) + 1);
                float bottom = MathF.Min(height, MathF.Ceiling(y + (b.Height + m) * sy) + 1);
                if (left >= right || top >= bottom) continue;
                maxWidth = Math.Max(maxWidth, (int)(right - left));
                maxHeight = Math.Max(maxHeight, (int)(bottom - top));
                lastLevel = Math.Max(lastLevel, filter.LastLevel);
                if (areas.Count > 0)
                {
                    // A rounded edge can meet the output of another filter.
                    // Include the inputs of only the lenses that we will draw.
                    var clip = cmd.ClipRect;
                    var output = new UiRect((clip.X + cmd.Translation.X - bounds.X) * sx - 1,
                        (clip.Y + cmd.Translation.Y - bounds.Y) * sy - 1, clip.Width * sx + 2, clip.Height * sy + 2);
                    _filterSources.Add(new(new(left, top, right-left, bottom-top), output));
                }
            }
        }
        if (areas.Count > 0)
        {
            // dm_filter returns before ending the pass for a clipped lens.
            // Only overlapping filters need their source and stored samples.
            bool filtered = UiDamageTracker.ExpandBackdropRepairs(ref areas, _filterSources);
            if (areas.Pixels >= (long)width * height * .75) areas = default;
            else preserve = filtered;
        }
        return new(areas, preserve, maxWidth, maxHeight, lastLevel);
    }
}
