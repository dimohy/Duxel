using System.Numerics;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal double MinimumNotificationDurationSeconds { get; set; }
    private string? _presenceRemovedFocus;
    internal void RenderPresenceChild(UiWidget child, UiPresencePaint paint, UiRect bounds, UiRect? clip, bool live, float opacity,
        bool blockPointer = false, float scale = 1, UiRect? paintBounds = null)
    {
        if (!live)
        {
            RenderPresenceExit(paint, bounds, clip, opacity, scale);
            return;
        }
        var clipRect = clip ?? CurrentClipRect;
        var viewport = IntersectRect(clipRect, CurrentClipRect);
        var captureBounds = IntersectRect(paintBounds ?? bounds, viewport);
        if (captureBounds.Width <= 0 || captureBounds.Height <= 0)
        {
            RenderParentDataChild(child, null, bounds, clipRect, blockPointer);
            return;
        }
        var capture = BeginInteractivePaintGroup(paint.Group, captureBounds);
        var matrix = PresenceTransform(bounds, scale);
        var first = _currentTabStops.Count;
        var completed = false;
        try
        {
            using WidgetAffineSpaceScope? coordinates = scale == 1 ? null : BeginWidgetAffineSpace(matrix, scale, viewport, rasterScale: 1);
            RenderParentDataChild(child, null, bounds, coordinates?.LocalClip ?? clipRect, blockPointer,
                clipToAllocation: paintBounds is null);
            completed = true;
        }
        finally
        {
            EndInteractivePaintGroup(capture, completed, opacity, scale == 1 ? null : UiWidgetAffineLayout.MapBounds(captureBounds, matrix));
        }
        paint.Members.Clear();
        for (var i = first; i < _currentTabStops.Count; i++)
            paint.Members.Add(_currentTabStops[i].Id);
        paint.Root = bounds;
        paint.Captured = true;
    }

    internal void RenderPresenceExit(UiPresencePaint paint, UiRect bounds, UiRect? clip, float opacity, float scale = 1)
    {
        if (_state.FocusedId is { } focused && paint.Members.Contains(focused))
            _presenceRemovedFocus = focused;
        if (_state.ActiveId is { } active && paint.Members.Contains(active))
        {
            _state.ActiveId = null;
            _imeHandler?.SetCompositionOwner(null);
            CancelControlSpace();
        }
        if (opacity <= 0 || !paint.Captured)
            return;
        using var clipped = BeginControlClip(clip ?? CurrentClipRect);
        var binding = paint.Group.For(this);
        if (binding.Content is { } content)
        {
            var position = content.Bounds with
            {
                X = content.Bounds.X + bounds.X - paint.Root.X,
                Y = content.Bounds.Y + bounds.Y - paint.Root.Y
            };
            var destination = scale == 1 ? position : UiWidgetAffineLayout.MapBounds(position, PresenceTransform(bounds, scale));
            CompositeInteractivePaintGroup(binding, destination, opacity);
        }
    }

    private static Matrix3x2 PresenceTransform(UiRect bounds, float scale)
        => scale == 1 ? Matrix3x2.Identity
            : Matrix3x2.CreateScale(scale, new Vector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2));

    private void CompletePresenceFocusRetirement()
    {
        var removed = _presenceRemovedFocus;
        _presenceRemovedFocus = null;
        if (removed is null || _state.FocusedId != removed)
            return;
        var pointerDismissal = removed == _pointerActivatedFocus && !_state.NavCursorVisible;
        var previous = pointerDismissal ? -1 : FindTabStop(_previousTabStops, removed);
        var candidate = -1;
        if (previous >= 0)
        {
            for (var i = previous + 1; i < _previousTabStops.Count; i++)
                if ((candidate = FindTabStop(_currentTabStops, _previousTabStops[i].Id)) >= 0)
                    break;
            if (candidate < 0)
                for (var i = previous - 1; i >= 0; i--)
                    if ((candidate = FindTabStop(_currentTabStops, _previousTabStops[i].Id)) >= 0)
                        break;
        }
        if (candidate < 0)
        {
            _state.FocusedId = _ownedControlFocus = null;
            _state.ActiveId = null;
            _imeHandler?.SetCompositionOwner(null);
            CancelControlSpace();
            return;
        }
        var stop = _currentTabStops[candidate];
        FocusGroupControl(stop.Id, keyboard: true);
        _focusedControlSeen = true;
        _focusedControlTier = stop.PopupTier;

        static int FindTabStop(List<ControlTabStop> stops, string id)
        {
            for (var i = 0; i < stops.Count; i++)
                if (stops[i].Id == id)
                    return i;
            return -1;
        }
    }
}
