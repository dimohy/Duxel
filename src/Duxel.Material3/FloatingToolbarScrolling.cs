using Duxel.Core;

namespace Duxel.Material3;

/// <summary>The edge a floating toolbar moves past. Start and end follow reading direction.</summary>
public enum Material3FloatingToolbarExitDirection { Bottom, Top, Start, End }

/// <summary>Connects a floating toolbar to the content scrolling underneath it.</summary>
[UiDslOptions]
public sealed record Material3FloatingToolbarScrollOptions(
    float Height = 260, bool ExpandCollapse = true, float ExpandScrollDistance = 40, float CollapseScrollDistance = 40,
    bool ReverseLayout = false, Material3FloatingToolbarExitDirection? ExitDirection = null,
    UiAlignment? Alignment = null, float Inset = 12, Material3AppBarAnimation? Animation = null, bool ReducedMotion = false,
    bool AllowMouseContentDrag = false);

public static partial class Material
{
    /// <summary>Places a floating toolbar over a vertical scroll view. The wrapper owns the toolbar and content.</summary>
    public static UiWidget ScrollableFloatingToolbar(UiWidget toolbar, UiWidget content, Material3FloatingToolbarScrollOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(toolbar);
        ArgumentNullException.ThrowIfNull(content);
        if (ReferenceEquals(toolbar, content))
            throw new ArgumentException("The toolbar and scrolling content must be distinct widgets.", nameof(content));
        options ??= new();
        if (!float.IsFinite(options.Height) || options.Height <= 0 || !ValidSurfaceDimension(options.Inset)
            || !ValidSurfaceDimension(options.ExpandScrollDistance) || !ValidSurfaceDimension(options.CollapseScrollDistance)
            || options.ExitDirection is { } direction && !Enum.IsDefined(direction))
            throw new ArgumentOutOfRangeException(nameof(options));
        options.Animation?.Validate();
        var alignment = (options.Alignment ?? new UiAlignment(0, 1)).Validate();
        var adaptive = toolbar as AdaptiveFloatingToolbar;
        var expansion = options.ExpandCollapse ? adaptive?.ScrollExpansion : null;
        var state = new FloatingToolbarScrollState(options, adaptive, expansion);
        var body = new UiScrollView(content, new UiScrollOptions { AllowMouseContentDrag = options.AllowMouseContentDrag })
            { VerticalScrollConnection = state };
        if (options.ExitDirection is { } exit)
            toolbar = new FloatingToolbarDragViewport(toolbar, state, exit);
        return new FloatingToolbarScrollLayout(toolbar, body, state, options, alignment);
    }

    private sealed class FloatingToolbarScrollLayout(UiWidget toolbar, UiScrollView body, FloatingToolbarScrollState state,
        Material3FloatingToolbarScrollOptions options, UiAlignment alignment) : UiMultiChildWidget([body, toolbar])
    {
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
            => ui.RenderParentDataChild(toolbar, null, bounds, context.ClipRect, clipToAllocation: false);
    }

    private sealed class FloatingToolbarScrollState(Material3FloatingToolbarScrollOptions options,
        AdaptiveFloatingToolbar? toolbar, UiBinding<bool>? expanded) : IUiVerticalScrollConnection
    {
        private const double WheelIdleSeconds = .1;
        private AppBarMotionState _slide;
        private double _contentOffset, _threshold;
        private bool? _observedExpansion;
        private double? _wheelDeadline;
        private bool _reduced;

        internal int Revision { get; private set; }
        internal float Hidden => _slide.Hidden;
        internal bool CanExit => options.ExitDirection.HasValue && toolbar?.TouchExploration != true && _slide.Limit > 0;

        internal void Prepare(UiImmediateContext ui, UiTheme theme, float limit)
        {
            _reduced = options.ReducedMotion || ui.HostPrefersReducedMotion || theme.ForcedColors.HasValue;
            SynchronizeExpansion();
            if (toolbar?.TouchExploration == true)
                limit = 0;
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
                _slide.Sample(ui, _reduced, options.Animation?.Snap);
        }

        double IUiNestedScrollConnection.OnPostScroll(UiScrollAxis axis, UiNestedScrollSource source, double consumed, double available)
        {
            if (axis != UiScrollAxis.Vertical || consumed == 0)
                return 0;
            TrackExpansion(options.ReverseLayout ? -consumed : consumed);
            if (CanExit)
            {
                MoveToolbar((float)consumed);
                if (source == UiNestedScrollSource.Wheel)
                    _wheelDeadline = 0;
            }
            return 0;
        }

        double IUiNestedScrollConnection.OnPostFling(UiScrollAxis axis, double consumedVelocity, double availableVelocity)
        {
            if (axis != UiScrollAxis.Vertical || !CanExit)
                return 0;
            Settle((float)availableVelocity);
            return _slide.IsFlinging ? availableVelocity : 0;
        }

        // Expansion and exit follow consumed nested deltas, including movement inside nested scroll views.
        void IUiVerticalScrollConnection.ContentOffsetChanged(float offset) { }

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
                Settle(drag.Phase == UiDragPhase.Released ? sign * drag.Velocity : 0);
        }

        private void MoveToolbar(float amount)
        {
            StopExitMotion();
            var previous = _slide.Hidden;
            _slide.MoveTo(previous + amount);
            if (previous != _slide.Hidden)
                Revision++;
        }

        private void Settle(float velocity)
        {
            _wheelDeadline = null;
            if (_slide.Settle(_reduced ? 0 : velocity, Material3AppBarMotion.FlingAndSnap, options.Animation))
                Revision++;
        }

        private void SynchronizeExpansion()
        {
            if (expanded is null || expanded.Value == _observedExpansion)
                return;
            _observedExpansion = expanded.Value;
            _threshold = _contentOffset + (expanded.Value ? options.CollapseScrollDistance : -options.ExpandScrollDistance);
        }

        private void TrackExpansion(double delta)
        {
            if (expanded is null)
                return;
            SynchronizeExpansion();
            _contentOffset += delta;
            var collapse = delta > 0;
            if (collapse ? _contentOffset < _threshold : _contentOffset > _threshold)
                return;
            var target = !collapse;
            _threshold = _contentOffset + (target ? options.CollapseScrollDistance : -options.ExpandScrollDistance);
            if (_observedExpansion != target)
            {
                expanded.Value = target;
                _observedExpansion = target;
                Revision++;
            }
        }
    }
}
