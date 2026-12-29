using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Duxel.Core;

namespace Duxel.Platform.Windows;

// IRawElementProviderAdviseEvents is implemented by the fragment root.
// UIA can register a single client for several properties in one call.
[GeneratedComInterface, Guid("a407b27b-0f6d-4427-9292-473c7bf93258")]
internal partial interface IUiaAdviseEvents
{
    [PreserveSig] int AdviseEventAdded(int eventId, nint propertyIds);
    [PreserveSig] int AdviseEventRemoved(int eventId, nint propertyIds);
}

internal sealed partial class UiaRootProvider : IUiaAdviseEvents
{
    public int AdviseEventAdded(int eventId, nint propertyIds) =>
        Host.AdviseScrollGeometry(eventId, propertyIds, 1);

    public int AdviseEventRemoved(int eventId, nint propertyIds) =>
        Host.AdviseScrollGeometry(eventId, propertyIds, -1);
}

internal sealed partial class WindowsAccessibility
{
    private const int PropertyChangedEvent = 20004;
    private const int LayoutInvalidatedEvent = 20008;
    private const int BulkLayoutThreshold = 25;
    private const int BoundingRectangleProperty = 30001;
    private const int IsOffscreenProperty = 30022;

    [Flags]
    private enum Geometry { None = 0, Bounds = 1, Offscreen = 2, Layout = 4, Both = Bounds | Offscreen }

    private readonly object _geometryGate = new();
    private int _boundsListeners, _offscreenListeners, _layoutListeners;

    private readonly Action? _requestScrollFlush;
    private readonly record struct ScrollOrigin(string Id, UiRect Bounds, bool Offscreen);
    private Dictionary<long, ScrollOrigin> _pendingGeometry = [];
    private Dictionary<long, ScrollOrigin> _sendingGeometry = [];
    private readonly Dictionary<string, int> _layoutChanges = new(StringComparer.Ordinal);
    private bool _flushingGeometry;
    private volatile Geometry _geometry;

    // Querying the tree does not subscribe to position changes. Without
    // a matching subscription, avoid even collecting the per-row snapshots.
    internal int AdviseScrollGeometry(int eventId, nint propertyIds, int delta)
    {
        var properties = eventId switch
        {
            PropertyChangedEvent => ReadGeometryProperties(propertyIds),
            LayoutInvalidatedEvent => Geometry.Layout,
            _ => Geometry.None
        };
        if (properties == Geometry.None) return 0;
        lock (_geometryGate)
        {
            if (!Serving) return UiaNative.Unavailable;
            if ((properties & Geometry.Bounds) != 0)
                _boundsListeners = Math.Max(0, _boundsListeners + delta);
            if ((properties & Geometry.Offscreen) != 0)
                _offscreenListeners = Math.Max(0, _offscreenListeners + delta);
            if ((properties & Geometry.Layout) != 0)
                _layoutListeners = Math.Max(0, _layoutListeners + delta);
            var previous = _geometry;
            _geometry = (_boundsListeners > 0 ? Geometry.Bounds : Geometry.None) |
                (_offscreenListeners > 0 ? Geometry.Offscreen : Geometry.None) |
                (_layoutListeners > 0 ? Geometry.Layout : Geometry.None);
            if (previous == Geometry.None && _geometry != Geometry.None)
                Tree.ScrollGeometryChanged += CollectScrollGeometry;
            else if (previous != Geometry.None && _geometry == Geometry.None)
            {
                Tree.ScrollGeometryChanged -= CollectScrollGeometry;
                _pendingGeometry.Clear();
            }
        }
        return 0;
    }

    // One entry per runtime identity. Keep the first origin and read the
    // latest committed rectangle at delivery, never an intermediate frame.
    private void CollectScrollGeometry(UiAccessibilityGeometryChange change)
    {
        if (!Serving || Volatile.Read(ref _registered) == 0) return;
        var properties = _geometry;
        var node = change.Element.Node;
        if (((properties & (Geometry.Bounds | Geometry.Layout)) == 0 || VisibleBounds(change.PreviousBounds) == VisibleBounds(node.Bounds))
            && ((properties & (Geometry.Offscreen | Geometry.Layout)) == 0 || change.WasOffscreen == node.Offscreen))
            return;

        if (_requestScrollFlush is null)
        {
            RaiseScrollGeometryChanged(change);
            return;
        }

        bool schedule;
        lock (_geometryGate)
        {
            if (!Serving || _geometry == Geometry.None) return;
            schedule = _pendingGeometry.Count == 0;
            _pendingGeometry.TryAdd(change.Element.RuntimeId, new(node.Id, change.PreviousBounds, change.WasOffscreen));
        }
        if (schedule) _requestScrollFlush();
    }

    internal void FlushScrollGeometry()
    {
        // UIA can reenter the window procedure. The outer call owns its
        // snapshot and leaves the new batch on the next window message.
        if (_flushingGeometry)
        {
            _requestScrollFlush?.Invoke();
            return;
        }
        lock (_geometryGate)
            (_pendingGeometry, _sendingGeometry) = (_sendingGeometry, _pendingGeometry);

        _flushingGeometry = true;
        try
        {
            foreach (var (runtimeId, origin) in _sendingGeometry)
            {
                if (!Serving || Volatile.Read(ref _registered) == 0 || _geometry == Geometry.None) break;
                if (!Tree.TryGet(origin.Id, out var row) || row.RuntimeId != runtimeId) continue;
                var node = row.Node;
                if (VisibleBounds(node.Bounds) == VisibleBounds(origin.Bounds) && node.Offscreen == origin.Offscreen)
                    continue;
                if ((_geometry & Geometry.Layout) != 0)
                    TrackLayout(node.ParentId);
                RaiseScrollGeometryChanged(new(row, origin.Bounds, origin.Offscreen));
            }
        }
        finally
        {
            _sendingGeometry.Clear();
            _layoutChanges.Clear();
            _flushingGeometry = false;
        }
    }

    // UIA recommends a container notification for 25 or more changed rows.
    // Explicit property subscribers still receive each row's final state.
    private void TrackLayout(string parentId)
    {
        while (!string.IsNullOrEmpty(parentId) && Tree.TryGet(parentId, out var parent))
        {
            if (parent.Node.Scroll.HasValue)
            {
                _layoutChanges.TryGetValue(parentId, out var count);
                _layoutChanges[parentId] = ++count;
                if (count == BulkLayoutThreshold && Find(parentId) is { } provider && provider.RuntimeId == parent.RuntimeId)
                    RaiseNativeAutomationEvent(provider, LayoutInvalidatedEvent);
                return;
            }
            parentId = parent.Node.ParentId;
        }
    }

    internal (bool Bounds, bool Offscreen) ScrollNotifications(in UiAccessibilityGeometryChange change)
    {
        var properties = _geometry;
        var node = change.Element.Node;
        return ((properties & Geometry.Bounds) != 0 && VisibleBounds(change.PreviousBounds) != VisibleBounds(node.Bounds),
            (properties & Geometry.Offscreen) != 0 && change.WasOffscreen != node.Offscreen);
    }

    private static unsafe Geometry ReadGeometryProperties(nint ids)
    {
        if (ids == 0) return Geometry.Both;
        if (SafeArrayGetDim(ids) != 1 || SafeArrayGetElemsize(ids) != sizeof(int))
            throw new ArgumentException("Expected a vector of UI Automation property IDs.", nameof(ids));
        Marshal.ThrowExceptionForHR(SafeArrayGetLBound(ids, 1, out var first));
        Marshal.ThrowExceptionForHR(SafeArrayGetUBound(ids, 1, out var last));
        if (last < first) return Geometry.Both;
        Marshal.ThrowExceptionForHR(UiaNative.SafeArrayAccessData(ids, out var data));
        try
        {
            var properties = new ReadOnlySpan<int>((void*)data, checked(last - first + 1));
            Geometry result = Geometry.None;
            if (properties.Contains(BoundingRectangleProperty)) result |= Geometry.Bounds;
            if (properties.Contains(IsOffscreenProperty)) result |= Geometry.Offscreen;
            return result;
        }
        finally { Marshal.ThrowExceptionForHR(UiaNative.SafeArrayUnaccessData(ids)); }
    }

    [LibraryImport("oleaut32.dll")] private static partial uint SafeArrayGetDim(nint ids);
    [LibraryImport("oleaut32.dll")] private static partial uint SafeArrayGetElemsize(nint ids);
    [LibraryImport("oleaut32.dll")] private static partial int SafeArrayGetLBound(nint ids, uint dimension, out int lower);
    [LibraryImport("oleaut32.dll")] private static partial int SafeArrayGetUBound(nint ids, uint dimension, out int upper);
}
