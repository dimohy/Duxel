using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Metal;

internal interface IMetalControlPresenter
{
    // The host takes ownership of this immutable snapshot, never a pooled command list.
    void ShowControls(UiSystemControlVisual[] controls);
}

// Duxel's ink layers and the optional NSViews sit above the Metal canvas.
// Keep a complete Metal rendition when the final order cannot be preserved.
internal sealed partial class MetalControlViews(IMetalControlPresenter presenter)
{
    private readonly record struct Placement(UiSystemControlVisual Visual, UiRect Bounds, UiRect Face, UiRect Damage);
    private readonly List<Placement> _views = [];
    private readonly HashSet<UiSystemControlVisual> _visible = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<UiSystemControlVisual, int> _visited = new(ReferenceEqualityComparer.Instance);
    private Placement[] _shown = [];

    internal UiRect ClipForMetal(object data, UiRect clip)
    {
        var view = UiSystemControlVisual.From(data);
        if (view is null || !_visible.Contains(view)) return clip;
        var inner = view.EditorViewport;
        if (inner.Width <= 0 || inner.Height <= 0) return default;
        return UiImmediateContext.IntersectRect(clip, inner with
        {
            X = inner.X + view.Bounds.X,
            Y = inner.Y + view.Bounds.Y
        });
    }

    // A change to an overlay affects the displayed pixels and diagnostic
    // outlines, but not the retained Metal texture under that overlay.
    internal UiRepaintRegions OverlayChanges { get; private set; }

    internal void Plan(UiDrawData data, UiSurfaceDamage damage, PlatformSize pixels, bool capture, UiColor background)
    {
        _views.Clear();
        _visible.Clear();
        _visited.Clear();
        if (!capture && !data.ThemeSnapshotCapture.HasValue && !data.ThemeSnapshotReveal.HasValue &&
            data.DisplaySize.X > 0 && data.DisplaySize.Y > 0 &&
            (data.GetCommandFeatures() & UiDrawCommandFeatures.SystemControls) != 0)
            Collect(data);

        UiRepaintRegions changes = default, native = default;
        if (damage.HasHistory && data.DisplaySize.X > 0 && data.DisplaySize.Y > 0)
        {
            var views = CollectionsMarshal.AsSpan(_views);
            // A visible ink group replaces the entire Metal fallback. Compare
            // the shapes that actually made it to the screen, in paint order.
            // Native views still need to retire their old fallback footprint.
            int start = 0, oldEnd = _shown.Length, newEnd = views.Length;
            while (start < oldEnd && start < newEnd && Same(_shown[start],views[start])) start++;
            while (oldEnd > start && newEnd > start && Same(_shown[oldEnd-1],views[newEnd-1]))
            {
                oldEnd--;
                newEnd--;
            }
            for (int i = start; i < oldEnd || i < newEnd; i++)
                Compare(i < oldEnd ? _shown[i] : default, i < newEnd ? views[i] : default);
        }
        OverlayChanges = changes;
        damage.PlanRepairs(data, background, new(pixels.Width, pixels.Height), _visible, native);

        static bool Same(Placement before, Placement after) =>
            before.Bounds == after.Bounds && before.Visual == after.Visual;

        void Compare(Placement before, Placement after)
        {
            var a = before.Visual;
            var b = after.Visual;
            if (a is not null && b is not null && Same(before,after)) return;
            if (a is { Part: not UiSystemControl.Drawing } || b is { Part: not UiSystemControl.Drawing })
            {
                if (a is not null && b is not null && a.Part == b.Part && before.Bounds == after.Bounds)
                {
                    // A standard LTR AppKit choice has a square leading
                    // indicator. Its title stays fixed on press and release.
                    // Only the native overlay changes, even if its hidden
                    // Metal rendition contains a moving backdrop filter.
                    var rect = after.Bounds;
                    if (b.Part is UiSystemControl.Checkbox or UiSystemControl.Radio &&
                        a.Title == b.Title && a.Dark == b.Dark && a.Enabled == b.Enabled)
                        rect = rect with { Width = Math.Min(rect.Width, rect.Height) };
                    Include(ref changes, rect, 2);
                    return;
                }
                if (a is not null) Include(ref native, before.Damage, 1);
                if (b is not null) Include(ref native, after.Damage, 1);
                return;
            }

            var prior = a?.Layers;
            var next = b?.Layers;
            if (a is not null && b is not null && before.Bounds == after.Bounds && a.Bounds == b.Bounds)
            {
                // An unchanged title may sit over a different set of layers
                // after a check mark is inserted. Compare the title itself.
                while (prior is not null && next is not null && prior.Bounds == next.Bounds &&
                    prior with { Below = next.Below } == next)
                {
                    prior = prior.Below;
                    next = next.Below;
                }

                // The moving thumb can add layers above an unchanged rail.
                // Align the two linked stacks from the bottom and stop when
                // the remaining suffix, including its order, is identical.
                int difference = Depth(prior) - Depth(next);
                while (difference > 0) { IncludeInk(before, prior!); prior = prior!.Below; --difference; }
                while (difference < 0) { IncludeInk(after, next!); next = next!.Below; ++difference; }
                while (prior != next)
                {
                    IncludeInk(before, prior!);
                    IncludeInk(after, next!);
                    prior = prior!.Below;
                    next = next!.Below;
                }
                return;
            }
            for (; prior is not null; prior = prior.Below) IncludeInk(before, prior);
            for (; next is not null; next = next.Below) IncludeInk(after, next);
        }

        static int Depth(UiPaintLayer? layer)
        {
            int depth = 0;
            for (; layer is not null; layer = layer.Below) ++depth;
            return depth;
        }

        void IncludeInk(Placement group, UiPaintLayer layer)
        {
            var b = layer.Bounds;
            var rect = b with
            {
                X = b.X + group.Bounds.X - group.Visual.Bounds.X,
                Y = b.Y + group.Bounds.Y - group.Visual.Bounds.Y
            };
            // Estimate the visible part of a soft shadow for the outline.
            // At distance d sigma the half-plane Gaussian tail is bounded
            // by .5 exp(-d²/2). Stop below half an 8-bit step as it fades.
            float alpha = layer.ShadowOpacity * layer.Opacity;
            if (alpha > 0)
            {
                float sigma = MathF.Min(2, MathF.Sqrt(2 * MathF.Log(Math.Max(1, alpha * 255))));
                float spread = Math.Max(0, sigma * layer.ShadowRadius + layer.ShadowSpread);
                var shadow = new UiRect(rect.X-spread, rect.Y-spread+layer.ShadowY,
                    rect.Width+2*spread, rect.Height+2*spread);
                rect = UiDrawListBuilder.Union(rect, shadow);
            }
            Include(ref changes, rect, 2);
        }

        void Include(ref UiRepaintRegions regions, UiRect rect, int pad)
        {
            float sx = pixels.Width / data.DisplaySize.X, sy = pixels.Height / data.DisplaySize.Y;
            float l = Math.Max(0, MathF.Floor(rect.X * sx) - pad);
            float t = Math.Max(0, MathF.Floor(rect.Y * sy) - pad);
            float r = Math.Min(pixels.Width, MathF.Ceiling((rect.X + rect.Width) * sx) + pad);
            float b = Math.Min(pixels.Height, MathF.Ceiling((rect.Y + rect.Height) * sy) + pad);
            if (r > l && b > t) regions.Add(new(l, t, r - l, b - t));
        }
    }

    private void Collect(UiDrawData data)
    {
        foreach (var list in data.DrawLists.AsSpan())
        {
            if (list.Scene3D is { IsPixelAlignedPresentation: false })
            {
                // A projected surface can cover arbitrary earlier controls.
                _views.Clear();
                _visible.Clear();
                continue;
            }
            foreach (ref readonly var command in list.Commands.AsSpan())
            {
                if (command.Callback is not null)
                {
                    _views.Clear();
                    _visible.Clear();
                    continue;
                }
                if (command.Opacity <= 0 || command.ElementCount == 0) continue;
                var view = UiSystemControlVisual.From(command.UserData);
                float dx = command.Translation.X - data.DisplayPos.X, dy = command.Translation.Y - data.DisplayPos.Y;
                var area = UiDamageTracker.ScreenDamageBounds(in command, null);
                float halo = command.UserData is UiBackdropFilterDraw filter ? filter.SampleMargin : 0;
                area = new(area.X - data.DisplayPos.X - halo, area.Y - data.DisplayPos.Y - halo,
                    area.Width + 2 * halo, area.Height + 2 * halo);
                if (view is null)
                {
                    Cover(area, _views.Count);
                    continue;
                }
                var frame = view.Bounds;
                frame = frame with { X = frame.X + dx, Y = frame.Y + dy };
                // The first command paints the bezel. A retained parent can crop
                // it after recording. Subsequent captions, segments and lenses
                // use their own narrower clips inside the same control.
                bool eligible = view.PendingCaptions == 0 && command.Opacity == 1 && command.CircleCutoutIndexPlusOne == 0 &&
                    (view.Part != UiSystemControl.Drawing || view.Layers is not null);
                if (view.Part is UiSystemControl.ComboBox or UiSystemControl.TextField)
                    eligible &= view.Title.Length == 0 && view.EditorViewport is { Width: > 0, Height: > 0 };
                if (_visited.TryGetValue(view, out int index))
                {
                    if (!_visible.Contains(view))
                    {
                        Cover(area, _views.Count);
                        continue;
                    }
                    var previous = _views[index];
                    // A retained command range replayed twice cannot be
                    // replaced by a single layer at the first location.
                    if (!eligible || previous.Bounds != frame || index != _views.Count - 1)
                    {
                        _visible.Remove(view);
                        Cover(previous.Damage, index);
                        Cover(area, _views.Count);
                        continue;
                    }
                    if (area.Width > 0 && area.Height > 0)
                        _views[index] = previous with { Damage = UiDrawListBuilder.Union(previous.Damage, area) };
                    continue;
                }
                var clip = command.ClipRect;
                var part = command.UserData is UiBackdropFilterDraw effect
                    ? UiImmediateContext.IntersectRect(view.Bounds, effect.Bounds) : view.Bounds;
                if (!eligible || part.X < clip.X || part.Y < clip.Y ||
                    part.X + part.Width > clip.X + clip.Width || part.Y + part.Height > clip.Y + clip.Height ||
                    _views.Count >= 128 || frame.X < 0 || frame.Y < 0 ||
                    frame.X + frame.Width > data.DisplaySize.X || frame.Y + frame.Height > data.DisplaySize.Y)
                {
                    _visited.Add(view, -1);
                    Cover(area, _views.Count);
                    continue;
                }
                // Adjacent ink layers, including overlapping shadows, keep
                // their draw order. A backdrop still needs all samples on Metal.
                if (view.Part != UiSystemControl.Drawing)
                    Cover(frame, _views.Count);
                else if (halo > 0)
                    Cover(area, _views.Count);
                else
                    Cover(area, _views.Count, keepInk: true);
                var footprint = area.Width > 0 && area.Height > 0 ? UiDrawListBuilder.Union(frame, area) : frame;
                _visited.Add(view, _views.Count);
                // Test later paint against the presented shapes. The Metal
                // fallback may read a much larger area for refraction.
                var face = frame;
                for (var layer = view.Layers; layer is not null; layer = layer.Below)
                {
                    // A projected shadow can fall across the next row without
                    // the thumb being covered. IncludeInk still tracks all of it.
                    if (layer.IsProjectedShadow) continue;
                    var b = layer.Bounds;
                    face = UiDrawListBuilder.Union(face, b with { X = b.X + dx, Y = b.Y + dy });
                }
                _views.Add(new(view, frame, face, footprint));
                _visible.Add(view);
            }
        }
        // During collection stable indices let us invalidate earlier ink
        // when a later group needs to fall back. Compact only once.
        int output = 0;
        for (int i = 0; i < _views.Count; ++i)
            if (_visible.Contains(_views[i].Visual)) _views[output++] = _views[i];
        _views.RemoveRange(output, _views.Count - output);
    }

    private void Cover(UiRect area, int count, bool keepInk = false)
    {
        for (int i = count - 1; i >= 0; --i)
        {
            var prior = _views[i];
            // Only an overlap with the presented control can displace
            // it. In that case restore the entire fallback sampling area.
            bool ink = prior.Visual.Part == UiSystemControl.Drawing;
            if (keepInk && ink || !Overlaps(prior.Face, area) ||
                !_visible.Remove(prior.Visual)) continue;
            Cover(prior.Damage, i);
        }
    }

    private static bool Overlaps(UiRect a, UiRect b) => b.Width > 0 && b.Height > 0 &&
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;

    internal void Present(nint device)
    {
        var items = CollectionsMarshal.AsSpan(_views);
        if (items.SequenceEqual(_shown)) return;

        // A moving fallback changes its repair footprint even while AppKit
        // owns the gesture. Resending the pre-release value can interrupt a
        // native animation when the main thread drains that stale snapshot.
        bool painting = !SamePresentation(items, _shown, drawing: true);
        bool controls = !SamePresentation(items, _shown, drawing: false);
        if (painting) PresentLayers(device, items);
        if (controls)
            presenter.ShowControls(_views.Where(static p => p.Visual.Part != UiSystemControl.Drawing)
                .Select(static p => p.Visual with { Bounds = p.Bounds }).ToArray());
        CommitPresentation();
    }

    internal void CommitPresentation()
    {
        var items = CollectionsMarshal.AsSpan(_views);
        if (_shown.Length != items.Length) _shown = items.ToArray();
        else items.CopyTo(_shown);
    }

    private static bool SamePresentation(ReadOnlySpan<Placement> a, ReadOnlySpan<Placement> b, bool drawing)
    {
        int j = 0;
        foreach (ref readonly var item in a)
        {
            if ((item.Visual.Part == UiSystemControl.Drawing) != drawing) continue;
            while (j < b.Length && (b[j].Visual.Part == UiSystemControl.Drawing) != drawing) j++;
            if (j == b.Length || item.Bounds != b[j].Bounds || item.Visual != b[j].Visual) return false;
            j++;
        }
        for (; j < b.Length; j++)
            if ((b[j].Visual.Part == UiSystemControl.Drawing) == drawing) return false;
        return true;
    }
}
