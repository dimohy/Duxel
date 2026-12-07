namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private ScrollContentViewport? _scrollContentViewport;

    private bool InScrollViewportCoordinates(ScrollContentViewport viewport)
        => viewport.PopupTier == _popupTierDepth && viewport.TransformDepth == _widgetTransformDepth;

    internal (UiRect Bounds, UiScrollAxis Axis)? CurrentScrollContentViewport
        => _scrollContentViewport is { } viewport && InScrollViewportCoordinates(viewport) ? (viewport.Bounds, viewport.Axis) : null;

    private UiScrollOwner? HorizontalDragScrollOwner
        => _scrollContentViewport is { } viewport && InScrollViewportCoordinates(viewport) ? viewport.HorizontalOwner : null;

    internal bool CanRouteHorizontalDrag => HorizontalDragScrollOwner is not null;

    internal double BeforeHorizontalDrag(double available)
        => BeforeHorizontalScroll(HorizontalDragScrollOwner, available, UiNestedScrollSource.Drag);

    internal double BeforeHorizontalFling(double available, out HorizontalFlingRoute route)
    {
        route = default;
        if (available == 0 || HorizontalDragScrollOwner is not { AllowsHorizontalFling: true, HasHorizontalConnection: true } owner)
            return available;
        route = new(owner, owner.BindingRevision);
        return OfferHorizontalFling(owner, available);
    }

    private static double OfferHorizontalFling(UiScrollOwner? owner, double available)
    {
        if (owner is not { AllowsHorizontalFling: true, HasHorizontalConnection: true } || available == 0)
            return available;
        available = OfferHorizontalFling(owner.HorizontalParent, available);
        return available - owner.HorizontalConnection.BeforeFling(UiScrollAxis.Horizontal, available);
    }

    internal double AfterHorizontalFling(HorizontalFlingRoute route, double consumed, double available)
    {
        var first = HorizontalDragScrollOwner;
        if (!MatchesHorizontalFlingRoute(route))
            return available;
        for (var owner = first; owner is { AllowsHorizontalFling: true, HasHorizontalConnection: true }; owner = owner.HorizontalParent)
        {
            var used = owner.HorizontalConnection.AfterFling(UiScrollAxis.Horizontal, consumed, available);
            consumed += used;
            available -= used;
        }
        return available;
    }

    internal bool MatchesHorizontalFlingRoute(HorizontalFlingRoute route)
        => HorizontalDragScrollOwner is { AllowsHorizontalFling: true } owner && ReferenceEquals(owner, route.Owner) &&
            owner.BindingRevision == route.BindingRevision;

    internal readonly record struct HorizontalFlingRoute(UiScrollOwner? Owner, uint BindingRevision);

    internal void RouteHorizontalDrag(double consumed, double remaining)
    {
        if (remaining != 0 || HorizontalDragScrollOwner is { HasHorizontalConnection: true })
            RouteHorizontalPostScroll(consumed, remaining, UiNestedScrollSource.Drag, flingDirection: 0);
    }

    private static double BeforeHorizontalScroll(UiScrollOwner? owner, double available, UiNestedScrollSource source)
    {
        if (owner is not { HasHorizontalConnection: true } || source == UiNestedScrollSource.Fling && !owner.AllowsHorizontalFling)
            return available;
        available = BeforeHorizontalScroll(owner.HorizontalParent, available, source);
        return available - owner.HorizontalConnection.Before(UiScrollAxis.Horizontal, source, available);
    }

    internal void RouteHorizontalFling(UiHorizontalScrollFling fling)
    {
        var now = GetTime();
        var remaining = BeforeHorizontalScroll(HorizontalDragScrollOwner, fling.Advance(now), UiNestedScrollSource.Fling);
        var receiver = RouteHorizontalPostScroll(0, remaining, UiNestedScrollSource.Fling, fling.IsActive ? fling.Direction : 0);
        if (receiver is not null)
        {
            receiver.ContinueHorizontalFling(fling);
            RequestFrameAt(Math.Min(fling.End, now + 1d / 60));
        }
    }

    private UiScrollOwner? RouteHorizontalPostScroll(double consumed, double remaining, UiNestedScrollSource source, int flingDirection)
    {
        UiScrollOwner? receiver = null;
        for (var owner = HorizontalDragScrollOwner; owner is not null; owner = owner.HorizontalParent)
        {
            if (source == UiNestedScrollSource.Fling && !owner.AllowsHorizontalFling)
                break;
            var before = remaining;
            remaining = owner.ConsumeHorizontalDrag(remaining);
            consumed += before - remaining;
            var used = owner.HorizontalConnection.After(UiScrollAxis.Horizontal, source, consumed, remaining);
            consumed += used;
            remaining -= used;
            if (receiver is null && flingDirection != 0 && (owner.HorizontalConnection is not null || owner.CanScrollHorizontally(flingDirection)))
                receiver = owner;
            if (remaining == 0 && (receiver is not null || flingDirection == 0) && owner.HorizontalParent is not { HasHorizontalConnection: true })
                break;
        }
        return receiver;
    }

    internal ScrollContentViewportScope BeginScrollContentViewport(UiRect root, UiRect bounds, UiScrollAxis axis,
        UiScrollOwner owner, double offset, double maximum, bool rightToLeft, bool interruptedFling,
        IUiNestedScrollConnection? connection = null)
    {
        var previous = _scrollContentViewport;
        var parent = HorizontalDragScrollOwner;
        var horizontalOwner = axis != UiScrollAxis.Vertical && (maximum > 0 || connection is not null) && CanContinueViewportDrag ? owner : null;
        if (horizontalOwner is null)
        {
            owner.StopHorizontalFling();
        }
        else
        {
            var allowsFling = !interruptedFling && !HostPrefersReducedMotion && parent is not { AllowsHorizontalFling: false } &&
                !((DragPointer.LeftMousePressed || _mouseWheelHorizontal != 0) && IsControlHovering(root));
            owner.BeginHorizontalDragScroll(offset, maximum, rightToLeft, allowsFling);
            owner.HorizontalParent = parent;
            owner.HorizontalConnection = connection;
            owner.HasHorizontalConnection = connection is not null || parent is { HasHorizontalConnection: true };
        }
        _scrollContentViewport = new(bounds, axis, _popupTierDepth, _widgetTransformDepth, horizontalOwner ?? parent);
        return new(this, previous, horizontalOwner);
    }

    internal readonly record struct ScrollContentViewport(UiRect Bounds, UiScrollAxis Axis, int PopupTier, int TransformDepth,
        UiScrollOwner? HorizontalOwner);

    internal readonly struct ScrollContentViewportScope(UiImmediateContext ui, ScrollContentViewport? previous,
        UiScrollOwner? horizontalOwner) : IDisposable
    {
        internal void AdvanceHorizontalFling() => horizontalOwner?.AdvanceHorizontalFling(ui);

        internal double HorizontalOffsetOr(double offset) => horizontalOwner?.HorizontalDragOffset ?? offset;

        public void Dispose()
        {
            if (horizontalOwner is not null)
            {
                horizontalOwner.HorizontalParent = null;
                horizontalOwner.HorizontalConnection = null;
                horizontalOwner.HasHorizontalConnection = false;
            }
            ui._scrollContentViewport = previous;
        }
    }
}
