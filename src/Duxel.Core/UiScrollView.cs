namespace Duxel.Core;

public enum UiScrollAxis
{
    Vertical,
    Horizontal,
    Both
}

public readonly record struct UiScrollOptions(UiScrollAxis Axis = UiScrollAxis.Vertical, float? Width = null, float? Height = null)
{
    public bool RightToLeft { get; init; }
    /// <summary>Starts vertical scrolling at the bottom. The child keeps its layout order.</summary>
    public bool ReverseVertical { get; init; }
    /// <summary>Apply wheel input before laying out the scrolled content and combine compatible
    /// input samples. Use for a single scroll owner, such as a navigation pane. Leave unset
    /// when descendants handle wheel events. A standalone root pane also consumes wheel
    /// samples at the ends of a scrollable axis. Nested routes retain child-first dispatch.</summary>
    public bool OwnsWheelInput { get; init; }
    /// <summary>Allows mouse drags to scroll vertical content, in addition to touch gestures.</summary>
    public bool AllowMouseContentDrag { get; init; }
    /// <summary>Reserve space for each configured scrollbar even when the content fits.
    /// Use this for responsive content whose height can shrink when the viewport narrows.</summary>
    public bool StableScrollbarGutter { get; init; }
    internal bool HideScrollbars { get; init; }
    internal bool Vertical => Axis != UiScrollAxis.Horizontal;
    internal bool Horizontal => Axis != UiScrollAxis.Vertical;

    public UiScrollOptions Validate()
    {
        if (Axis is < UiScrollAxis.Vertical or > UiScrollAxis.Both
            || ReverseVertical && !Vertical
            || Width is { } width && (!float.IsFinite(width) || width < 0)
            || Height is { } height && (!float.IsFinite(height) || height < 0))
            throw new ArgumentOutOfRangeException(nameof(UiScrollOptions));
        return this;
    }
}

internal readonly record struct UiScrollLayout(UiVector2 Size, UiVector2 Content, UiVector2 Viewport, float ScrollbarThickness)
{
    internal UiVector2 MaximumOffset => new(MathF.Max(0, Content.X - Viewport.X), MathF.Max(0, Content.Y - Viewport.Y));
}

// Deltas are positive toward the end of the scroll view.
internal interface IUiVerticalScrollConnection : IUiNestedScrollConnection
{
    void ContentOffsetChanged(float offset);
}

/// <summary>Owns one naturally measured child and a finite, clipped scrolling viewport.</summary>
[UiComponent("ScrollView", UiComponentExposure.Infrastructure)]
public partial class UiScrollView : UiControlWidget, IUiVerticalScrollNode
{
    private UiWidget? _child;
    private UiScrollOptions _options;
    private UiVector2 _offset;
    private UiRetainedLayout<UiScrollLayout>? _retained;
    private readonly UiScrollOwner _owner = new();
    /// <summary>The maximum vertical offset from the latest rendered viewport.</summary>
    public float VerticalScrollRange { get; private set; }
    /// <summary>Observes or consumes movement and release velocity on this view's vertical scroll route.</summary>
    public IUiNestedScrollConnection? NestedScrollConnection { get; init; }
    internal float PhysicalVerticalOffset => MapVerticalOffset(_offset.Y);
    internal float MapVerticalOffset(float offset)
        => _options.ReverseVertical ? VerticalScrollRange - Math.Clamp(offset, 0, VerticalScrollRange) : offset;
    IUiVerticalScrollNode? IUiVerticalScrollNode.ScrollParent { get; set; }
    IUiNestedScrollConnection? IUiVerticalScrollNode.ScrollConnection => NestedScrollConnection;
    bool IUiVerticalScrollNode.ScrollEnabled => !IsDisposed && _options.Vertical;
    double IUiVerticalScrollNode.ScrollRange => VerticalScrollRange;
    double IUiVerticalScrollNode.ScrollOffset
    {
        get => PhysicalVerticalOffset;
        set
        {
            var next = MapVerticalOffset((float)value);
            if (next == _offset.Y)
                return;
            _offset = _offset with { Y = next };
            RequestFrame();
        }
    }

    public UiScrollView(UiWidget child, UiScrollOptions options = default, UiWidgetIdentity identity = UiWidgetIdentity.Instance) : base(identity)
    {
        ArgumentNullException.ThrowIfNull(child);
        options.Validate();
        OwnChild("content", child);
        _child = child;
        _options = options;
    }

    public UiWidget Child
    {
        get
        {
            ThrowIfDisposed();
            return _child!;
        }
    }

    public UiScrollOptions Options
    {
        get => _options;
        set
        {
            ThrowIfDisposed();
            value.Validate();
            if (_options == value)
                return;
            ThrowIfBuilding();
            if (_options.Axis != value.Axis || _options.RightToLeft != value.RightToLeft ||
                _options.ReverseVertical != value.ReverseVertical)
            {
                _owner.Release();
                _verticalContent = null;
            }
            _options = value;
            RequestRebuild();
        }
    }

    /// <summary>Requested content offset from the logical start. Rendering clamps it to the current content range.</summary>
    public UiVector2 Offset
    {
        get
        {
            ThrowIfDisposed();
            return _offset;
        }
        set
        {
            ThrowIfDisposed();
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || value.X < 0 || value.Y < 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_offset == value)
                return;
            ThrowIfBuilding();
            if (_offset.X != value.X)
                _owner.StopHorizontalFling();
            if (_offset.Y != value.Y && _verticalContent is { } content)
                content.Fling = default;
            _offset = value;
            RequestRebuild();
        }
    }

    protected override bool CanRetainMeasurement => _retained is { IsValid: true };
    internal override void InvalidateRetainedMeasurement()
    {
        // A sibling (e.g. a search box) can replace the scroll child after the parent measured
        // this frame. Keep the assigned viewport, but never constrain the new tree to the
        // previous content extent, even when the viewport itself has exactly the same size.
        _retained?.Invalidate();
        _retained?.Clear();
    }

    private UiScrollLayout GetLayout(UiControlContext context, bool render = false)
    {
        var allowed = context.CanRetainLayoutMeasurement && Child.RetainsMeasurement;
        if (_retained is { } cached && cached.TryGet(context, render, out var previous, allowed)
            && (_options.HideScrollbars || previous.ScrollbarThickness == context.ScrollViewScrollbarThickness))
            return previous;
        _retained?.Clear();
        var cache = _retained ??= new();
        var attempt = cache.Begin(context);
        var layout = context.MeasureScrollView(Child, _options);
        cache.Commit(context, attempt, layout, layout.Size, allowed);
        return layout;
    }

    protected override UiVector2 MeasureContent(UiControlContext context) => GetLayout(context).Size;

    protected override void RenderControl(UiImmediateContext ui)
    {
        var layout = GetLayout(new(ui), render : true);
        var range = layout.MaximumOffset.Y;
        // A larger range can appear as a toolbar reveals. Keep an already reached top edge in view.
        if (_options.ReverseVertical && VerticalScrollRange > 0 && _offset.Y == VerticalScrollRange)
            _offset = _offset with { Y = range };
        VerticalScrollRange = range;
        _offset = ui.RenderScrollView(this, PrimaryInputId("ScrollView"), Child, layout, _offset, _owner,
            _options.RightToLeft || ui.RightToLeft, NestedScrollConnection as IUiVerticalScrollConnection);
    }

    private protected override void ReleaseOwnedResources()
    {
        _owner.Release();
        _verticalContent?.Cancel();
        _verticalContent = null;
        _child = null;
        _retained = null;
        base.ReleaseOwnedResources();
    }
}

internal sealed class UiScrollOwner
{
    private readonly WeakReference<UiImmediateContext> _context = new(null!);
    private string? _id;
    private string? _verticalContentDragId;
    private byte _axes;
    internal string VerticalId { get; private set; } = string.Empty;
    internal string VerticalContentDragId => _verticalContentDragId ??= _id + "##content-drag-v";
    internal string HorizontalId { get; private set; } = string.Empty;
    internal UiScrollOwner? HorizontalParent { get; set; }
    internal IUiNestedScrollConnection? HorizontalConnection { get; set; }
    internal bool HasHorizontalConnection { get; set; }
    internal double HorizontalDragOffset { get; private set; }
    internal bool AllowsHorizontalFling { get; private set; }
    internal uint BindingRevision { get; private set; }
    private double _horizontalDragLimit;
    private bool _horizontalRightToLeft;
    private UiHorizontalScrollFling? _horizontalFling;
    private UiVerticalContentScroll? _virtualVerticalDrag;

    internal UiVerticalContentScroll? GetVirtualVerticalDrag(IUiVerticalScrollNode view, UiImmediateContext ui, bool press)
        => UiVerticalContentScroll.Get(ref _virtualVerticalDrag, view, this, ui, press);

    internal void StopVirtualVerticalFling()
    {
        if (_virtualVerticalDrag is { } drag)
            drag.Fling = default;
    }

    internal void BeginHorizontalDragScroll(double offset, double maximum, bool rightToLeft, bool allowsFling)
    {
        if (!allowsFling || _horizontalRightToLeft != rightToLeft)
            StopHorizontalFling();
        (HorizontalDragOffset, _horizontalDragLimit, _horizontalRightToLeft, AllowsHorizontalFling) =
            (offset, maximum, rightToLeft, allowsFling);
    }

    internal double ConsumeHorizontalDrag(double physicalDelta)
    {
        var delta = _horizontalRightToLeft ? -physicalDelta : physicalDelta;
        var consumed = Math.Clamp(delta, -HorizontalDragOffset, _horizontalDragLimit - HorizontalDragOffset);
        HorizontalDragOffset = Math.Clamp(HorizontalDragOffset + consumed, 0, _horizontalDragLimit);
        var remaining = delta - consumed;
        return _horizontalRightToLeft ? -remaining : remaining;
    }

    internal bool CanScrollHorizontally(int direction)
        => (direction > 0) != _horizontalRightToLeft ? HorizontalDragOffset < _horizontalDragLimit : HorizontalDragOffset > 0;

    internal void ContinueHorizontalFling(UiHorizontalScrollFling fling) => _horizontalFling = fling;

    internal bool HasHorizontalFling => _horizontalFling is not null;

    internal void StopHorizontalFling() => _horizontalFling = null;

    internal void AdvanceHorizontalFling(UiImmediateContext ui)
    {
        if (_horizontalFling is not { } fling)
            return;
        _horizontalFling = null;
        ui.RouteHorizontalFling(fling);
    }

    internal bool IsBoundTo(UiImmediateContext context, string id) =>
        _id == id && _context.TryGetTarget(out var previous) && ReferenceEquals(previous, context);

    internal void ReleaseAuxiliary(string suffix)
    {
        if (_id is not null && _context.TryGetTarget(out var context))
            context.ReleaseOwnedScrollbar(_id + suffix);
    }

    internal void Bind(UiImmediateContext context, string id)
    {
        if (_id == id && _context.TryGetTarget(out var previous) && ReferenceEquals(previous, context))
            return;
        Release();
        _id = id;
        VerticalId = id + "##scroll-v";
        HorizontalId = id + "##scroll-h";
        _context.SetTarget(context);
    }

    internal void Release()
    {
        BindingRevision++;
        StopHorizontalFling();
        _virtualVerticalDrag?.Cancel();
        _virtualVerticalDrag = null;
        if (_verticalContentDragId is { } dragId && _context.TryGetTarget(out var context))
            context.ReleaseViewportDrag(dragId);
        _verticalContentDragId = null;
        ReleaseAxis(horizontal : false);
        ReleaseAxis(horizontal : true);
        _context.SetTarget(null!);
        _id = null;
        VerticalId = string.Empty;
        HorizontalId = string.Empty;
    }

    internal void UseAxis(bool horizontal) => _axes |= (byte)(horizontal ? 2 : 1);

    internal void ReleaseAxis(bool horizontal)
    {
        var mask = (byte)(horizontal ? 2 : 1);
        if ((_axes & mask) == 0)
            return;
        if (_context.TryGetTarget(out var context))
            context.ReleaseOwnedScrollbar(horizontal ? HorizontalId : VerticalId);
        _axes &= (byte)~mask;
    }
}

public static partial class Dux
{
    public static UiScrollView ScrollView(UiWidget child, UiScrollOptions options = default) => new(child, options);
}
