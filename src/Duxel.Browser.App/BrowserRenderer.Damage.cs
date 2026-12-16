using System.Diagnostics;
using Duxel.Core;

namespace Duxel.Browser;

internal static unsafe partial class BrowserRenderer
{
    // Both web backends retain a single colour surface. Keep a single history,
    // separate from paint-group targets, which are always rebuilt on demand.
    private static readonly UiDamageTracker Damage = new();
    private static readonly Stack<UiDamageCommand> Available = [];
    private static readonly Dictionary<UiTextureId, ulong> TextureRevisions = [];
    private static ulong _textureRevision;
    private static List<UiDamageCommand> _previous = [], _current = [];
    private static (UiVector2 Origin, UiVector2 Size, UiVector2 Pixels, UiColor Clear) _display;
    private static UiRepaintRegions _repairs, _outlines;
    private static long _outlineUntil;
    private static bool _hasHistory, _partial;

    private static void PlanRepairs(UiDrawData data, UiColor background, UiVector2 pixels)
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

        _partial = false;
        _repairs = new(full);
        // A projection, a custom callback or a simulated particle system can
        // change pixels independently of its submitted 2D command bytes.
        foreach (var list in data.DrawLists.AsSpan())
        {
            if (list.Scene3D is { } scene && !scene.IsPixelAlignedPresentation &&
                scene is not { WriteDepth: false, Viewport: null, DepthScopeId: 0, WidgetTransform.SourceScene: null })
            {
                Invalidate();
                return;
            }
            foreach (ref readonly var command in list.Commands.AsSpan())
                if (command.Callback is not null || command.UserData is not (null or UiBackdropFilterDraw))
                {
                    Invalidate();
                    return;
                }
        }

        foreach (var list in data.DrawLists.AsSpan())
        {
            string? key = list.StaticGeometryStamp != 0 ? list.StaticGeometryKey : null;
            var widget = list.Scene3D?.WidgetTransform;
            foreach (ref readonly var command in list.Commands.AsSpan())
            {
                if (command.ElementCount == 0)
                    continue;
                if (command.UserData is UiBackdropFilterDraw filter && list.Scene3D is null && command.CircleCutoutIndexPlusOne == 0)
                {
                    // Match backdropRegion in backdrop.js. JS computes the
                    // pixel edges in double precision, including at fractional DPI.
                    var b = filter.Bounds;
                    double sx = pixels.X / (double)data.DisplaySize.X, sy = pixels.Y / (double)data.DisplaySize.Y;
                    double x = (b.X + (double)command.Translation.X - data.DisplayPos.X) * sx;
                    double y = (b.Y + (double)command.Translation.Y - data.DisplayPos.Y) * sy;
                    double left = Math.Max(0, Math.Floor(x - filter.SampleMargin * sx));
                    double top = Math.Max(0, Math.Floor(y - filter.SampleMargin * sy));
                    double right = Math.Min(full.Width, Math.Ceiling(x + (b.Width + (double)filter.SampleMargin) * sx));
                    double bottom = Math.Min(full.Height, Math.Ceiling(y + (b.Height + (double)filter.SampleMargin) * sy));
                    Damage.AddBackdropSource(new((float)left, (float)top, (float)(right - left), (float)(bottom - top)));
                }

                int index = _current.Count;
                var old = index < _previous.Count ? _previous[index] : null;
                var texture = TextureRevisions.GetValueOrDefault(command.TextureId);
                var paired = command.SecondaryTextureId is { } other ? TextureRevisions.GetValueOrDefault(other) : 0;
                // Browser scissors are already screen-relative for untransformed
                // layers. The common tracker expects the clip in command space.
                var local = command;
                if (widget is null && command.Translation != default)
                    local = command with { ClipRect = command.ClipRect with {
                        X = command.ClipRect.X - command.Translation.X, Y = command.ClipRect.Y - command.Translation.Y } };
                _current.Add(Damage.Capture(list, in local, key, key is null ? 0 : list.StaticGeometryStamp,
                    widget, null, texture, paired, old, Available));
            }
        }
        if (_hasHistory && _display == display)
        {
            _repairs = default;
            Damage.CompareDamageCommands(_previous, _current, ref _repairs);
            Damage.FinalizeRepairs(ref _repairs);
            _partial = _repairs.Count != 1 || _repairs[0] != full;
        }

        for (int i = 0; i < _previous.Count; i++)
            if ((i >= _current.Count || !ReferenceEquals(_previous[i], _current[i])) && Available.Count < _current.Count)
                Available.Push(_previous[i]);
        while (Available.Count > _current.Count)
            Available.Pop();
        _previous.Clear();
        (_current, _previous) = (_previous, _current);
        _display = display;
        _hasHistory = true;

        static void Invalidate()
        {
            _previous.Clear();
            Available.Clear();
            _hasHistory = false;
        }
    }

    // Bit zero is an unrestricted draw. Subsequent bits refer to the exact
    // framebuffer scissors, so a command spanning two edits can share a stream.
    private static uint RepairMask(UiRect bounds)
    {
        uint result = 0;
        for (int i = 0; i < _repairs.Count; i++)
        {
            var area = _repairs[i];
            if (bounds.X + bounds.Width > area.X && bounds.X < area.X + area.Width &&
                bounds.Y + bounds.Height > area.Y && bounds.Y < area.Y + area.Height)
                result |= 2u << i;
        }
        return result;
    }

    private static void UpdateOutlines(UiDrawData data)
    {
        if (!data.RepaintHighlights && _outlines.Count == 0)
            return;
        long now = Stopwatch.GetTimestamp();
        if (!data.RepaintHighlights)
            _outlines = default;
        else if (!data.RepaintDiagnosticCleanup && _repairs.Count > 0)
        {
            _outlines = _repairs;
            _outlineUntil = now + Stopwatch.Frequency / 5;
        }
        else if (now >= _outlineUntil)
            _outlines = default;

        UiRect* areas = stackalloc UiRect[UiRepaintRegions.Capacity];
        for (int i = 0; i < _outlines.Count; i++)
            areas[i] = _outlines[i];
        Highlight((int)areas, _outlines.Count);
    }
}
