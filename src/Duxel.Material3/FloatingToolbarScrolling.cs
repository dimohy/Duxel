using Duxel.Core;

namespace Duxel.Material3;

/// <summary>The edge a floating toolbar moves past. Start and end follow reading direction.</summary>
public enum Material3FloatingToolbarExitDirection { Bottom, Top, Start, End }

/// <summary>Stores the signed offset and consumed scroll for an exit-always floating toolbar.</summary>
public sealed class Material3FloatingToolbarState
{
    public Material3FloatingToolbarState() : this(-float.MaxValue) { }

    public Material3FloatingToolbarState(float initialOffsetLimit, float initialOffset = 0, float initialContentOffset = 0)
        => Position = new(initialOffsetLimit, initialOffset, initialContentOffset);

    /// <summary>The signed limit measured from the toolbar's resting position to the exit edge.</summary>
    public float OffsetLimit => Position.HeightOffsetLimit;

    /// <summary>The current offset in logical units. Setting zero brings the toolbar back.</summary>
    public float Offset
    {
        get => Position.HeightOffset;
        set => Position.HeightOffset = value;
    }

    /// <summary>The signed content movement consumed underneath the toolbar.</summary>
    public float ContentOffset
    {
        get => Position.ContentOffset;
        set => Position.ContentOffset = value;
    }

    internal Material3AppBarState Position { get; }
}

/// <summary>Connects a floating toolbar to the content scrolling underneath it.</summary>
[UiDslOptions]
public sealed record Material3FloatingToolbarScrollOptions(
    float Height = 260, bool ExpandCollapse = true, float ExpandScrollDistance = 40, float CollapseScrollDistance = 40,
    bool ReverseLayout = false, Material3FloatingToolbarExitDirection? ExitDirection = null,
    UiAlignment? Alignment = null, float Inset = 16, Material3AppBarAnimation? Animation = null, bool ReducedMotion = false,
    bool AllowMouseContentDrag = false)
{
    /// <summary>Optionally observe or restore the state of the whole toolbar as it exits.</summary>
    [UiDslOptions] public Material3FloatingToolbarState? State { get; init; }
}

/// <summary>Shares floating toolbar motion with an independently created scroll viewport.</summary>
public sealed class Material3FloatingToolbarScrollBehavior : IUiNestedScrollConnection
{
    private Material.FloatingToolbarScrollState? _attached;

    internal void ValidateAvailable()
    {
        if (_attached is not null)
            throw new InvalidOperationException("The scroll behavior is already attached to a floating toolbar.");
    }

    internal void Attach(Material.FloatingToolbarScrollState state) => _attached = state;
    internal void Detach() => _attached = null;

    double IUiNestedScrollConnection.OnPostScroll(UiScrollAxis axis, UiNestedScrollSource source, double consumed, double available)
    {
        _attached?.OnPostScroll(axis, source, consumed);
        return 0;
    }

    double IUiNestedScrollConnection.OnPostFling(UiScrollAxis axis, double consumedVelocity, double availableVelocity)
        => _attached?.OnPostFling(axis, availableVelocity) ?? 0;
}

public static partial class Material
{
    /// <summary>Places a floating toolbar over a vertical scroll view. The wrapper owns the toolbar and content.</summary>
    public static UiWidget ScrollableFloatingToolbar(UiWidget toolbar, UiWidget content, Material3FloatingToolbarScrollOptions? options = null)
        => CreateFloatingToolbarOverlay(toolbar, content, new(), options, wrapContent: true);

    /// <summary>Creates the standard scroll view for a toolbar that uses an independent scroll behavior.</summary>
    public static UiWidget FloatingToolbarScrollView(UiWidget content, Material3FloatingToolbarScrollBehavior behavior,
        float? width = null, float? height = null, bool allowMouseContentDrag = false, bool reverseVertical = false)
    {
        ArgumentNullException.ThrowIfNull(behavior);
        return new UiScrollView(content, new UiScrollOptions(Width: width, Height: height)
        {
            AllowMouseContentDrag = allowMouseContentDrag,
            ReverseVertical = reverseVertical
        }) { NestedScrollConnection = behavior };
    }

    /// <summary>Places a toolbar over caller-supplied content. Attach the same behavior to the viewport that drives the toolbar.</summary>
    public static UiWidget ConnectFloatingToolbar(UiWidget toolbar, UiWidget content, Material3FloatingToolbarScrollBehavior behavior,
        Material3FloatingToolbarScrollOptions? options = null)
        => CreateFloatingToolbarOverlay(toolbar, content, behavior, options, wrapContent: false);

    private static UiWidget CreateFloatingToolbarOverlay(UiWidget toolbar, UiWidget content,
        Material3FloatingToolbarScrollBehavior behavior, Material3FloatingToolbarScrollOptions? options, bool wrapContent)
    {
        ArgumentNullException.ThrowIfNull(toolbar);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(behavior);
        if (ReferenceEquals(toolbar, content))
            throw new ArgumentException("The toolbar and content must be distinct widgets.", nameof(content));
        behavior.ValidateAvailable();
        options ??= new();
        if (!float.IsFinite(options.Height) || options.Height <= 0 || !ValidSurfaceDimension(options.Inset)
            || !ValidSurfaceDimension(options.ExpandScrollDistance) || !ValidSurfaceDimension(options.CollapseScrollDistance)
            || options.ExitDirection is { } direction && !Enum.IsDefined(direction))
            throw new ArgumentOutOfRangeException(nameof(options));
        options.Animation?.Validate();
        options.State?.Position.ValidateAvailable();
        var alignment = (options.Alignment ?? new UiAlignment(0, 1)).Validate();
        if (wrapContent)
            content = FloatingToolbarScrollView(content, behavior, allowMouseContentDrag: options.AllowMouseContentDrag);
        var state = new FloatingToolbarScrollState(options, toolbar);
        if (options.ExitDirection is { } exit)
            toolbar = new FloatingToolbarDragViewport(toolbar, state, exit);
        var layout = new FloatingToolbarScrollLayout(toolbar, content, state, behavior, options, alignment);
        state.Attach(layout.RequestFrame);
        behavior.Attach(state);
        return layout;
    }

    private sealed class FloatingToolbarScrollLayout(UiWidget toolbar, UiWidget body, FloatingToolbarScrollState state,
        Material3FloatingToolbarScrollBehavior behavior,
        Material3FloatingToolbarScrollOptions options, UiAlignment alignment) : UiMultiChildWidget([body, toolbar])
    {
        protected override void OnDispose()
        {
            behavior.Detach();
            state.Position.Detach();
            base.OnDispose();
        }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var width = context.LayoutConstraints.MaxWidth;
            return context.ConstrainToLayout(new(float.IsFinite(width) ? width : 320, options.Height));
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
            var insetX = MathF.Min(size.X * .5f, options.Inset);
            var insetY = MathF.Min(size.Y * .5f, options.Inset);
            var innerWidth = size.X - 2 * insetX;
            var innerHeight = size.Y - 2 * insetY;
            var toolbarSize = context.MeasureConstrained(toolbar, new(0, innerWidth, 0, innerHeight));
            var rtl = context.RightToLeft;
            var x = insetX + (innerWidth - toolbarSize.X) * (1 + (rtl ? -alignment.X : alignment.X)) * .5f;
            var y = insetY + (innerHeight - toolbarSize.Y) * (1 + alignment.Y) * .5f;
            var direction = PhysicalExit(options.ExitDirection, rtl);
            var limit = direction switch
            {
                Material3FloatingToolbarExitDirection.Start => x + toolbarSize.X,
                Material3FloatingToolbarExitDirection.End => size.X - x,
                Material3FloatingToolbarExitDirection.Top => y + toolbarSize.Y,
                Material3FloatingToolbarExitDirection.Bottom => size.Y - y,
                _ => 0
            };
            state.Prepare(ui, context.Theme, limit);
            var revision = state.Revision;
            var hidden = state.Hidden;
            var target = new UiRect(
                origin.X + x + (direction == Material3FloatingToolbarExitDirection.Start ? -hidden :
                    direction == Material3FloatingToolbarExitDirection.End ? hidden : 0),
                origin.Y + y + (direction == Material3FloatingToolbarExitDirection.Top ? -hidden :
                    direction == Material3FloatingToolbarExitDirection.Bottom ? hidden : 0),
                toolbarSize.X, toolbarSize.Y);
            using (context.Clip(bounds))
            {
                var toolbarVisible = hidden < limit || hidden == 0;
                ui.RenderParentDataChild(body, null, bounds, bounds, toolbarVisible && ui.IsControlHovering(target));
                if (toolbarVisible || toolbar is FloatingToolbarDragViewport { Dragging: true })
                    ui.RenderParentDataChild(toolbar, null, target, bounds, clipToAllocation: false);
            }
            if (revision != state.Revision)
                ui.RequestFrameAt(ui.GetTime());
            ui.FinishLayoutBox(origin, size);
        }
    }

    private static Material3FloatingToolbarExitDirection? PhysicalExit(Material3FloatingToolbarExitDirection? direction, bool rtl)
        => rtl ? direction switch
        {
            Material3FloatingToolbarExitDirection.Start => Material3FloatingToolbarExitDirection.End,
            Material3FloatingToolbarExitDirection.End => Material3FloatingToolbarExitDirection.Start,
            _ => direction
        } : direction;

    private sealed class FloatingToolbarDragViewport(UiWidget toolbar, FloatingToolbarScrollState state,
        Material3FloatingToolbarExitDirection direction)
        : UiDragViewport("floating-toolbar-motion", [toolbar],
            horizontal: direction is Material3FloatingToolbarExitDirection.Start or Material3FloatingToolbarExitDirection.End,
            coalesceMoves: true)
    {
        internal bool Dragging => HasActiveDrag;
        protected override bool DragEnabled => state.CanExit;
        protected override bool KeyboardEnabled => false;
        protected override bool ClipPaintToViewport => false;
        protected override UiVector2 MeasureContent(UiControlContext context) => context.MeasureConstrained(toolbar, context.LayoutConstraints);
        protected override void OnDragPointerPressed() => state.StopExitMotion();
        protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft)
        {
            var sign = PhysicalExit(direction, rightToLeft) is Material3FloatingToolbarExitDirection.Start or
                Material3FloatingToolbarExitDirection.Top ? -1 : 1;
            state.Drag(drag, sign);
        }
        protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
        {
            using var keyboard = state.SuppressKeyboardFocus ? new UiImmediateContext.PopupKeyboardScope(ui) : default;
            ui.RenderParentDataChild(toolbar, null, bounds, context.ClipRect, clipToAllocation: false);
        }
    }

    internal sealed class FloatingToolbarScrollState
    {
        private const double WheelIdleSeconds = .1;
        private readonly Material3FloatingToolbarScrollOptions _options;
        private readonly AdaptiveFloatingToolbar? _toolbar;
        private readonly UiBinding<bool>? _expanded;
        private readonly AppBarMotionState _slide;
        private double _contentOffset, _threshold;
        private bool? _observedExpansion;
        private double? _wheelDeadline;
        private Action? _requestFrame;
        private UiImmediateContext? _preparedContext;
        private bool _forcedColors, _keepAccessible;

        internal FloatingToolbarScrollState(Material3FloatingToolbarScrollOptions options, UiWidget toolbar)
        {
            _options = options;
            _toolbar = toolbar as AdaptiveFloatingToolbar;
            _expanded = options.ExpandCollapse ? _toolbar?.ScrollExpansion : null;
            _slide = new(options.State?.Position ?? new Material3AppBarState(0));
        }

        internal void Attach(Action requestFrame)
        {
            _requestFrame = requestFrame;
            Position.Attach(requestFrame);
        }

        internal int Revision { get; private set; }
        internal Material3AppBarState Position => _slide.Position;
        internal float Hidden => _keepAccessible ? 0 : _slide.Hidden;
        internal bool CanExit => _preparedContext is not null && _options.ExitDirection.HasValue && !_keepAccessible && _slide.Limit > 0;
        internal bool SuppressKeyboardFocus => Hidden > 0 && _toolbar?.HasFab == false;
        private bool ReducedMotion => _options.ReducedMotion || _forcedColors || _preparedContext?.HostPrefersReducedMotion == true;

        internal void Prepare(UiImmediateContext ui, UiTheme theme, float limit)
        {
            _forcedColors = theme.ForcedColors.HasValue;
            _preparedContext = ui;
            ObserveTouchExploration(ui);
            if (_slide.ApplyExternalHeight())
                _wheelDeadline = null;
            SynchronizeExpansion();
            if (limit != _slide.Limit)
            {
                var fullyHidden = _slide.Limit > 0 && _slide.Hidden == _slide.Limit;
                _slide.Configure(limit);
                if (fullyHidden)
                    _slide.MoveTo(limit);
            }
            if (_wheelDeadline is { } deadline)
            {
                // The wheel has no release callback. Wait until the burst ends before snapping.
                if (deadline == 0)
                    _wheelDeadline = deadline = ui.GetTime() + WheelIdleSeconds;
                if (ui.GetTime() >= deadline)
                    Settle(0);
                else
                    ui.RequestFrameAt(deadline);
            }
            if (CanExit)
                _slide.Sample(ui, ReducedMotion, _options.Animation?.Snap,
                    Material3Theme.Spring(theme, Material3SpringRole.DefaultEffects));
        }

        private void ObserveTouchExploration(UiImmediateContext ui)
        {
            var keepAccessible = _toolbar?.ExploreByTouch(ui) ?? ui.HostScreenReaderEnabled;
            if (keepAccessible == _keepAccessible)
                return;
            _keepAccessible = keepAccessible;
            StopExitMotion();
        }

        internal void OnPostScroll(UiScrollAxis axis, UiNestedScrollSource source, double consumed)
        {
            if (_preparedContext is not { } ui || axis != UiScrollAxis.Vertical || consumed == 0)
                return;
            // An independent viewport may handle input before the toolbar is laid out for this frame.
            ObserveTouchExploration(ui);
            if (_keepAccessible)
                return;
            TrackExpansion(_options.ReverseLayout ? -consumed : consumed);
            if (CanExit)
            {
                Position.AccumulateContent(-consumed);
                MoveToolbar((float)consumed);
                if (source == UiNestedScrollSource.Wheel)
                    _wheelDeadline = 0;
            }
        }

        internal double OnPostFling(UiScrollAxis axis, double availableVelocity)
        {
            if (_preparedContext is not { } ui || axis != UiScrollAxis.Vertical)
                return 0;
            ObserveTouchExploration(ui);
            if (!CanExit)
                return 0;
            if (availableVelocity < 0 && _slide.AtEndpoint)
                Position.ContentOffset = 0;
            Settle((float)availableVelocity);
            return _slide.IsFlinging ? availableVelocity : 0;
        }

        internal void StopExitMotion()
        {
            _slide.Stop();
            _wheelDeadline = null;
        }

        internal void Drag(UiAxisDrag drag, int sign)
        {
            if (drag.Phase != UiDragPhase.Cancelled)
                MoveToolbar(sign * drag.Delta);
            if (drag.Phase is UiDragPhase.Cancelled or UiDragPhase.Released)
            {
                // AndroidX adds the raw axis velocity to the signed offset on release.
                // The edge and reading direction only transform movement during the drag.
                Settle(drag.Phase == UiDragPhase.Released ? -drag.Velocity : 0);
            }
        }

        private void MoveToolbar(float amount)
        {
            StopExitMotion();
            var previous = _slide.Hidden;
            _slide.MoveTo(previous + amount);
            if (previous != _slide.Hidden)
                Invalidate();
        }

        private void Settle(float velocity)
        {
            _wheelDeadline = null;
            if (_slide.Settle(ReducedMotion ? 0 : velocity, Material3AppBarMotion.FlingAndSnap, _options.Animation))
                Invalidate();
        }

        private void Invalidate()
        {
            Revision++;
            _requestFrame?.Invoke();
        }

        private void SynchronizeExpansion()
        {
            if (_expanded is null || _expanded.Value == _observedExpansion)
                return;
            _observedExpansion = _expanded.Value;
            _threshold = _contentOffset + (_expanded.Value ? _options.CollapseScrollDistance : -_options.ExpandScrollDistance);
        }

        private void TrackExpansion(double delta)
        {
            if (_expanded is null)
                return;
            SynchronizeExpansion();
            _contentOffset += delta;
            var collapse = delta > 0;
            if (collapse ? _contentOffset < _threshold : _contentOffset > _threshold)
                return;
            var target = !collapse;
            _threshold = _contentOffset + (target ? _options.CollapseScrollDistance : -_options.ExpandScrollDistance);
            if (_observedExpansion != target)
            {
                _expanded.Value = target;
                _observedExpansion = target;
                Invalidate();
            }
        }
    }
}
