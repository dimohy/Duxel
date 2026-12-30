using System.Diagnostics;

namespace Duxel.Core;

// For backends retaining a single logical image. A failed acquire or an external
// invalidation must discard this history before the next comparison.
internal sealed class UiSurfaceDamage(bool stableFillEdges = true, bool reuseBackdropPixels = false)
{
    internal UiRepaintRegions Repairs, Outlines;
    internal long OutlineUntil { get; private set; }
    internal bool HasHistory { get; private set; }
    internal bool Partial { get; private set; }

    private readonly UiDamageTracker Damage = new() { StableFillEdges = stableFillEdges };
    private readonly Stack<UiDamageCommand> Available = [];
    private readonly Dictionary<UiTextureId, ulong> TextureRevisions = [];
    private readonly List<(int Index, bool SamePrefix)> _filters = [];
    private ulong _textureRevision;
    private List<UiDamageCommand> _previous = [], _current = [];
    private (UiVector2 Origin, UiVector2 Size, UiVector2 Pixels, UiColor Clear) _display;

    internal UiRect CommandBounds(int index) => _previous[index].Bounds;

    internal void PlanRepairs(UiDrawData data, UiColor background, UiVector2 pixels,
        IReadOnlySet<UiSystemControlVisual>? composited = null, UiRepaintRegions layerChanges = default)
    {
        var display = (data.DisplayPos, data.DisplaySize, pixels, background);
        var full = new UiRect(0, 0, pixels.X, pixels.Y);
        var scale = new UiVector2(pixels.X / data.DisplaySize.X, pixels.Y / data.DisplaySize.Y);
        Damage.BeginFrame(full, data.DisplayPos, scale);
        _filters.Clear();
        foreach (ref readonly var update in data.TextureUpdates.AsSpan())
        {
            if (update.Kind == UiTextureUpdateKind.Destroy)
                TextureRevisions.Remove(update.TextureId);
            else
                TextureRevisions[update.TextureId] = ++_textureRevision;
        }

        Partial = false;
        Repairs = new(full);
        // A projection, a custom callback or a simulated particle system can
        // change pixels independently of its submitted 2D command bytes.
        foreach (var list in data.DrawLists.AsSpan())
        {
            if (list.Scene3D is { } scene && !scene.IsPixelAlignedPresentation &&
                scene is not { WriteDepth: false, Viewport: null, DepthScopeId: 0, WidgetTransform.SourceScene: null })
            {
                Repaint();
                return;
            }
            foreach (ref readonly var command in list.Commands.AsSpan())
                if (command.Callback is not null || command.UserData is not (null or UiBackdropFilterDraw or UiSystemControlVisual))
                {
                    Repaint();
                    return;
                }
        }

        // Each snapshot owns framebuffer bounds as well as its draw bytes. A
        // resize can leave a command identical but move the pixels it covers.
        bool sameDisplay = HasHistory && _display == display;
        bool samePrefix = true;
        foreach (var list in data.DrawLists.AsSpan())
        {
            string? key = list.StaticGeometryStamp != 0 ? list.StaticGeometryKey : null;
            var widget = list.Scene3D?.WidgetTransform;
            foreach (ref readonly var command in list.Commands.AsSpan())
            {
                if (command.ElementCount == 0)
                    continue;
                // The compositor supplies damage for its visible shapes. The
                // hidden fallback, including its blur input, is not on the
                // retained surface. Its commands rejoin the normal diff on
                // occlusion, clipping or readback. Editors retain Metal text.
                if (composited is not null && command.UserData is not null &&
                    UiSystemControlVisual.From(command.UserData) is { } view &&
                    composited.Contains(view) && view.EditorViewport.Width <= 0)
                    continue;
                int index = _current.Count;
                var old = sameDisplay && index < _previous.Count ? _previous[index] : null;
                var texture = TextureRevisions.GetValueOrDefault(command.TextureId);
                var paired = command.SecondaryTextureId is { } other ? TextureRevisions.GetValueOrDefault(other) : 0;
                // The shared tracker applies command.Translation to both the geometry and its local clip.
                var snapshot = Damage.Capture(list, in command, key, key is null ? 0 : list.StaticGeometryStamp,
                    widget, null, texture, paired, old, Available);
                _current.Add(snapshot);
                samePrefix &= ReferenceEquals(snapshot, old);
                if (sameDisplay && command.UserData is UiBackdropFilterDraw && list.Scene3D is null && command.CircleCutoutIndexPlusOne == 0)
                    _filters.Add((index, samePrefix));
            }
        }
        if (sameDisplay)
        {
            Repairs = layerChanges;
            Damage.CompareDamageCommands(_previous, _current, ref Repairs);
            if (Repairs.Count > 0 && _filters.Count > 0)
                PlanBackdrops(data, full);
            Damage.FinalizeRepairs(ref Repairs);
            Partial = Repairs.Count != 1 || Repairs[0] != full;
        }

        for (int i = 0; i < _previous.Count; i++)
            if ((i >= _current.Count || !ReferenceEquals(_previous[i], _current[i])) && Available.Count < _current.Count)
                Available.Push(_previous[i]);
        while (Available.Count > _current.Count)
            Available.Pop();
        _previous.Clear();
        (_current, _previous) = (_previous, _current);
        _display = display;
        HasHistory = true;
    }

    private void PlanBackdrops(UiDrawData data, UiRect full)
    {
        // Match backdropRegion in backdrop.js, including its double precision
        // pixel edges at fractional zoom. The copy and mip grid never shrink.
        double sx = full.Width / (double)data.DisplaySize.X, sy = full.Height / (double)data.DisplaySize.Y;
        int budget = _current.Count;
        foreach (var (index, samePrefix) in _filters)
        {
            var snapshot = _current[index];
            ref readonly var command = ref snapshot.Command;
            var filter = (UiBackdropFilterDraw)command.UserData!;
            var b = filter.Bounds;
            double x = (b.X + (double)command.Translation.X - data.DisplayPos.X) * sx;
            double y = (b.Y + (double)command.Translation.Y - data.DisplayPos.Y) * sy;
            double left = Math.Max(0, Math.Floor(x - filter.SampleMargin * sx));
            double top = Math.Max(0, Math.Floor(y - filter.SampleMargin * sy));
            double right = Math.Min(full.Width, Math.Ceiling(x + (b.Width + (double)filter.SampleMargin) * sx));
            double bottom = Math.Min(full.Height, Math.Ceiling(y + (b.Height + (double)filter.SampleMargin) * sy));
            var source = new UiRect((float)left, (float)top, (float)(right - left), (float)(bottom - top));
            // A later edit in the halo cannot change an unchanged prefix.
            var trigger = samePrefix ? snapshot.Bounds : source;
            var replay = source;
            // Limit all suffix scans together to one extra traversal per frame.
            // Indirect hits in chains of filters can still replay the whole input.
            int remaining = _current.Count - index - 1;
            if (reuseBackdropPixels && filter.Snapshot is null && remaining <= budget &&
                Repairs.OverlapMask(trigger) != 0)
            {
                budget -= remaining;
                replay = BackdropReplay(index, source);
            }
            Damage.AddBackdropSource(replay, trigger);
        }
    }

    // Outside the repairs the retained image equals the final image. It also
    // equals this filter's input wherever neither the filter nor any later draw
    // writes. Reconstruct the rest before sampling, including unchanged labels
    // on top of the glass. Removed or moved content is covered by the frame diff.
    private UiRect BackdropReplay(int index, UiRect source)
    {
        var replay = UiImmediateContext.IntersectRect(_current[index].Bounds, source);
        if (replay.Width <= 0 || replay.Height <= 0)
            return source;
        for (int j = index + 1; j < _current.Count; j++)
        {
            var bounds = _current[j].Bounds;
            if (bounds.Y >= source.Y + source.Height || bounds.Y + bounds.Height <= source.Y ||
                bounds.X >= source.X + source.Width || bounds.X + bounds.Width <= source.X)
                continue;
            UiRepaintRegions.Union(ref replay, UiImmediateContext.IntersectRect(bounds, source));
            if (replay == source)
                return source;
        }
        float l = MathF.Floor(replay.X), t = MathF.Floor(replay.Y);
        return new(l, t, MathF.Ceiling(replay.X + replay.Width) - l, MathF.Ceiling(replay.Y + replay.Height) - t);
    }

    /// <summary>Forget the retained picture. The next frame repaints the whole canvas.</summary>
    internal void Repaint()
    {
        _previous.Clear();
        Available.Clear();
        HasHistory = false;
    }

    internal void UpdateOutlines(UiDrawData data)
    {
        if (!data.RepaintHighlights && Outlines.Count == 0)
            return;
        long now = Stopwatch.GetTimestamp();
        if (!data.RepaintHighlights)
            Outlines = default;
        else if (!data.RepaintDiagnosticCleanup && Repairs.Count > 0)
        {
            Outlines = Repairs;
            OutlineUntil = now + Stopwatch.Frequency / 5;
        }
        else if (now >= OutlineUntil)
            Outlines = default;
    }
}
