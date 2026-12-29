using System.Diagnostics;

namespace Duxel.Core;

// For backends retaining a single logical image. A failed acquire or an external
// invalidation must discard this history before the next comparison.
internal sealed class UiSurfaceDamage(bool stableFillEdges = true)
{
    internal UiRepaintRegions Repairs, Outlines;
    internal long OutlineUntil { get; private set; }
    internal bool HasHistory { get; private set; }
    internal bool Partial { get; private set; }

    private readonly UiDamageTracker Damage = new() { StableFillEdges = stableFillEdges };
    private readonly Stack<UiDamageCommand> Available = [];
    private readonly Dictionary<UiTextureId, ulong> TextureRevisions = [];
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
                if (command.UserData is UiBackdropFilterDraw filter && list.Scene3D is null && command.CircleCutoutIndexPlusOne == 0)
                {
                    // Match backdropRegion in backdrop.js. It computes the
                    // pixel edges in double precision, including at fractional DPI.
                    var b = filter.Bounds;
                    double sx = pixels.X / (double)data.DisplaySize.X, sy = pixels.Y / (double)data.DisplaySize.Y;
                    double x = (b.X + (double)command.Translation.X - data.DisplayPos.X) * sx;
                    double y = (b.Y + (double)command.Translation.Y - data.DisplayPos.Y) * sy;
                    double left = Math.Max(0, Math.Floor(x - filter.SampleMargin * sx));
                    double top = Math.Max(0, Math.Floor(y - filter.SampleMargin * sy));
                    double right = Math.Min(full.Width, Math.Ceiling(x + (b.Width + (double)filter.SampleMargin) * sx));
                    double bottom = Math.Min(full.Height, Math.Ceiling(y + (b.Height + (double)filter.SampleMargin) * sy));
                    // No preceding draw changed inside an unchanged prefix. Later
                    // content in the sampling halo cannot affect this earlier lens.
                    // A replay touching its output still needs the complete halo.
                    Damage.AddBackdropSource(new((float)left, (float)top, (float)(right - left), (float)(bottom - top)),
                        samePrefix ? snapshot.Bounds : null);
                }

            }
        }
        if (sameDisplay)
        {
            Repairs = layerChanges;
            Damage.CompareDamageCommands(_previous, _current, ref Repairs);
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
