namespace Duxel.Core;

internal interface IUiVerticalScrollNode
{
    IUiVerticalScrollNode? ScrollParent { get; set; }
    IUiNestedScrollConnection? ScrollConnection { get; }
    bool ScrollEnabled { get; }
    double ScrollRange { get; }
    double ScrollOffset { get; set; }
    void OnScrollDragEnded(bool cancelled) { }
}

/// <summary>Routes movement through the vertical scroll views hit by an input gesture.</summary>
internal sealed class UiVerticalScrollRoute(IUiVerticalScrollNode? root = null, bool allowsIndependentDrag = false)
{
    private List<IUiVerticalScrollNode>? _hitPath;
    private UiVerticalScrollRoute? _enclosingTracker;
    private bool _selecting, _dragging;
    private int _confirmedDepth;

    internal bool AllowsIndependentDrag => allowsIndependentDrag && (_enclosingTracker?.AllowsIndependentDrag ?? true);

    internal Tracking Track(UiImmediateContext ui, UiRect bounds, bool acceptsPress)
    {
        var selecting = acceptsPress && ui.DragPointer.LeftMousePressed &&
            ui.CanTrackViewportDrag && ui.IsControlHovering(bounds);
        return selecting || _hitPath is { Count: > 1 } ? new(this, ui, selecting) : default;
    }

    private void Begin(bool selecting, UiVerticalScrollRoute? enclosingTracker)
    {
        _enclosingTracker = enclosingTracker;
        _selecting = selecting;
        _confirmedDepth = 0;
        if (selecting)
            Clear();
    }

    private void End()
    {
        try
        {
            if (!_selecting && _hitPath is { } path && path.Count > _confirmedDepth)
            {
                if (_dragging)
                    NotifyDragEnd(cancelled: true, start: _confirmedDepth);
                path.RemoveRange(_confirmedDepth, path.Count - _confirmedDepth);
            }
        }
        finally { _enclosingTracker = null; }
    }

    internal void Enter(IUiVerticalScrollNode view, bool hit)
    {
        _enclosingTracker?.Enter(view, hit);
        if (_selecting)
        {
            if (hit)
                Capture(view, view.ScrollParent);
            return;
        }

        if (_hitPath is not { } captured)
            return;
        var index = captured.IndexOf(view);
        if (index < _confirmedDepth)
            return;
        IUiVerticalScrollNode? current = view;
        for (var i = index; i >= 0; i--)
        {
            if (current is null || !ReferenceEquals(current, captured[i]))
                return;
            current = current.ScrollParent;
        }
        if (current is null)
            _confirmedDepth = index + 1;
    }

    internal void Capture(IUiVerticalScrollNode view, IUiVerticalScrollNode? parent)
    {
        var path = _hitPath ??= [];
        path.Clear();
        path.Add(view);
        for (var ancestor = parent; ancestor is not null; ancestor = ancestor.ScrollParent)
            path.Add(ancestor);
        path.Reverse();
    }

    internal void Clear()
    {
        if (_dragging)
        {
            _dragging = false;
            NotifyDragEnd(cancelled: true);
        }
        _hitPath?.Clear();
    }

    private int ViewCount => _hitPath is { Count: > 0 } path ? path.Count : root is null ? 0 : 1;

    private IUiVerticalScrollNode ViewAt(int index) => _hitPath is { Count: > 0 } path ? path[index] : root!;

    internal float BeforeFling(float available)
    {
        if (!float.IsFinite(available))
            return 0;
        var count = ViewCount;
        for (var i = 0; i < count && available != 0; i++)
            if (ViewAt(i) is { ScrollEnabled: true } view)
                available -= (float)view.ScrollConnection.BeforeFling(UiScrollAxis.Vertical, available);
        return available;
    }

    internal float AfterFling(float consumed, float available)
    {
        var remaining = available;
        for (var i = ViewCount - 1; i >= 0; i--)
            if (ViewAt(i) is { ScrollEnabled: true } view)
                remaining -= (float)view.ScrollConnection.AfterFling(UiScrollAxis.Vertical,
                    consumed + (double)available - remaining, remaining);
        return remaining;
    }

    internal UiVerticalScrollFling FinishDrag(UiDragPhase phase, float velocity, bool reducedMotion)
    {
        var cancelled = phase == UiDragPhase.Cancelled;
        var fling = new UiVerticalScrollFling(cancelled || reducedMotion ? 0 : BeforeFling(velocity));
        if (_dragging)
        {
            _dragging = false;
            NotifyDragEnd(cancelled);
        }
        if (!fling.IsActive)
            AfterFling(0, 0);
        return fling;
    }

    private void NotifyDragEnd(bool cancelled, int start = 0)
    {
        for (var i = ViewCount - 1; i >= start && i < ViewCount; i--)
            ViewAt(i).OnScrollDragEnded(cancelled);
    }

    internal double Scroll(double delta, UiNestedScrollSource source = UiNestedScrollSource.Drag)
    {
        _dragging |= source == UiNestedScrollSource.Drag && delta != 0;
        var count = ViewCount;
        var offered = delta;
        for (var i = 0; i < count && offered != 0; i++)
            if (ViewAt(i) is { ScrollEnabled: true } view)
                offered -= view.ScrollConnection.Before(UiScrollAxis.Vertical, source, offered);

        var remaining = offered;
        for (var i = count - 1; i >= 0; i--)
        {
            if (ViewAt(i) is not { ScrollEnabled: true } view)
                continue;
            remaining = ScrollLocal(view, remaining);
            remaining -= view.ScrollConnection.After(UiScrollAxis.Vertical, source, offered - remaining, remaining);
        }
        return remaining;
    }

    private static double ScrollLocal(IUiVerticalScrollNode view, double delta)
    {
        if (delta == 0)
            return 0;
        var maximum = view.ScrollRange;
        var offset = Math.Min(view.ScrollOffset, maximum);
        view.ScrollOffset = Math.Clamp(offset + delta, 0, maximum);
        var remaining = delta - (view.ScrollOffset - offset);
        return delta > 0 ? Math.Max(0, remaining) : Math.Min(0, remaining);
    }

    internal bool CanScrollBackward()
    {
        var count = ViewCount;
        for (var i = 0; i < count; i++)
            if (ViewAt(i) is { ScrollEnabled: true, ScrollOffset: > 0 })
                return true;
        return false;
    }

    internal bool HasScrollableContent()
    {
        var count = ViewCount;
        for (var i = 0; i < count; i++)
            if (ViewAt(i) is { ScrollEnabled: true } view && (view.ScrollRange > 0 || view.ScrollConnection is not null))
                return true;
        return false;
    }

    internal float ContentOffset(IUiVerticalScrollNode view, float offset)
    {
        if (!ReferenceEquals(root, view) || _hitPath is not { } path || path.Count < 2)
            return offset;
        var visibleDepth = _selecting ? path.Count : _confirmedDepth;
        for (var i = path.IndexOf(view) + 1; i < visibleDepth; i++)
            if (path[i].ScrollEnabled)
                offset = (float)Math.Min(float.MaxValue, offset + (double)path[i].ScrollOffset);
        return offset;
    }

    internal readonly struct Tracking : IDisposable
    {
        private readonly UiImmediateContext? _ui;
        private readonly UiVerticalScrollRoute _route;
        private readonly UiImmediateContext.VerticalScrollTracking _inherited;

        internal Tracking(UiVerticalScrollRoute route, UiImmediateContext ui, bool selecting)
        {
            _ui = ui;
            _route = route;
            route.Begin(selecting, ui.VerticalScrollRoute);
            _inherited = ui.SetVerticalScrollRoute(route);
        }

        public void Dispose()
        {
            if (_ui is null)
                return;
            try { _route.End(); }
            finally { _ui.RestoreVerticalScrollRoute(_inherited); }
        }
    }
}

public sealed partial class UiImmediateContext
{
    internal readonly record struct VerticalScrollTracking(UiVerticalScrollRoute? Route, int PopupTier, int TransformDepth);

    private VerticalScrollTracking _verticalScrollTracking;

    internal UiVerticalScrollRoute? VerticalScrollRoute => _verticalScrollTracking.PopupTier == _popupTierDepth &&
        _verticalScrollTracking.TransformDepth == _widgetTransformDepth ? _verticalScrollTracking.Route : null;

    internal VerticalScrollTracking SetVerticalScrollRoute(UiVerticalScrollRoute route)
    {
        var inherited = _verticalScrollTracking;
        _verticalScrollTracking = new(route, _popupTierDepth, _widgetTransformDepth);
        return inherited;
    }

    internal void RestoreVerticalScrollRoute(VerticalScrollTracking inherited) => _verticalScrollTracking = inherited;
}
