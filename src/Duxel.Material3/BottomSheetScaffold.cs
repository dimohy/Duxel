using System.Numerics;
using System.Reflection;
using Duxel.Core;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Material.BottomSheetScaffoldState", "Duxel.Material3.Material3BottomSheetScaffoldState")]

namespace Duxel.Material3;

/// <summary>Holds the state of a standard sheet and the queue of snackbars in its scaffold.</summary>
public sealed class Material3BottomSheetScaffoldState
{
    public Material3BottomSheetScaffoldState() : this(new(Material3SheetValue.PartiallyExpanded,
        Material3SheetValues.PartiallyExpanded | Material3SheetValues.Expanded)) { }

    public Material3BottomSheetScaffoldState(Material3SheetState bottomSheetState, Material3SnackbarHostState? snackbarHostState = null)
    {
        BottomSheetState = bottomSheetState ?? throw new ArgumentNullException(nameof(bottomSheetState));
        SnackbarHostState = snackbarHostState ?? new();
    }

    public Material3SheetState BottomSheetState { get; }
    public Material3SnackbarHostState SnackbarHostState { get; }
}

public static partial class Material
{
    /// <summary>Displays a non-modal sheet over a scaffold with collapsed and expanded positions.</summary>
    public static UiWidget BottomSheetScaffold(UiWidget content, UiWidget sheetContent, UiBinding<bool> expanded,
        UiWidget? topBar = null, UiWidget? snackbarHost = null, float height = 440, float sheetPeekHeight = 56,
        float sheetExpandedHeight = 320, float sheetMaxWidth = 640, bool sheetSwipeEnabled = true,
        bool showDragHandle = true, bool reducedMotion = false, string expandLabel = "Expand sheet", string collapseLabel = "Collapse sheet")
    {
        ArgumentNullException.ThrowIfNull(expanded);
        return BottomSheetScaffold(content, sheetContent,
            expanded.Map(static open => open ? Material3SheetValue.Expanded : Material3SheetValue.PartiallyExpanded,
                static (_, next) => next == Material3SheetValue.Expanded),
            topBar, snackbarHost, new(height, sheetPeekHeight, sheetExpandedHeight, sheetMaxWidth,
                SwipeEnabled: sheetSwipeEnabled, ShowDragHandle: showDragHandle, ReducedMotion: reducedMotion),
            expandLabel, collapseLabel, hideLabel: collapseLabel);
    }

    /// <summary>Displays a standard sheet whose expanded height follows its content unless explicitly set.</summary>
    public static UiWidget BottomSheetScaffold(UiWidget content, UiWidget sheetContent, UiBinding<Material3SheetValue> state,
        UiWidget? topBar = null, UiWidget? snackbarHost = null, Material3BottomSheetOptions? options = null,
        string expandLabel = "Expand sheet", string collapseLabel = "Collapse sheet", string hideLabel = "Hide sheet",
        UiWidget? dragHandle = null)
        => CreateBottomSheetScaffold(PadScaffoldBody(content), sheetContent, state, topBar, snackbarHost, options,
            expandLabel, collapseLabel, hideLabel, dragHandle, null);

    /// <summary>Shows a standard sheet whose motion and positions are observable through its state.</summary>
    public static UiWidget BottomSheetScaffold(UiWidget content, UiWidget sheetContent, Material3SheetState state,
        UiWidget? topBar = null, UiWidget? snackbarHost = null, Material3BottomSheetOptions? options = null,
        string expandLabel = "Expand sheet", string collapseLabel = "Collapse sheet", string hideLabel = "Hide sheet",
        UiWidget? dragHandle = null)
        => CreateBottomSheetScaffold(PadScaffoldBody(content), sheetContent, state, topBar, snackbarHost, options,
            expandLabel, collapseLabel, hideLabel, dragHandle);

    /// <summary>Uses the supplied sheet and snackbar state, with a standard snackbar host by default.</summary>
    public static UiWidget BottomSheetScaffold(UiWidget content, UiWidget sheetContent, Material3BottomSheetScaffoldState scaffoldState,
        UiWidget? topBar = null, UiWidget? snackbarHost = null, Material3BottomSheetOptions? options = null,
        string expandLabel = "Expand sheet", string collapseLabel = "Collapse sheet", string hideLabel = "Hide sheet",
        UiWidget? dragHandle = null)
        => BottomSheetScaffold(PadScaffoldBody(content), sheetContent, scaffoldState, topBar, snackbarHost, options,
            expandLabel, collapseLabel, hideLabel, dragHandle);

    /// <summary>Lets the body apply the sheet's peek padding where it belongs, including inside a scroll view.</summary>
    public static UiWidget BottomSheetScaffold(Func<Material3ScaffoldPadding, UiWidget> body, UiWidget sheetContent,
        Material3BottomSheetScaffoldState scaffoldState, UiWidget? topBar = null, UiWidget? snackbarHost = null,
        Material3BottomSheetOptions? options = null, string expandLabel = "Expand sheet", string collapseLabel = "Collapse sheet",
        string hideLabel = "Hide sheet", UiWidget? dragHandle = null)
    {
        ArgumentNullException.ThrowIfNull(scaffoldState);
        return CreateBottomSheetScaffold(body, sheetContent, scaffoldState.BottomSheetState, topBar,
            snackbarHost ?? SnackbarHost(scaffoldState.SnackbarHostState, options?.ReducedMotion == true), options,
            expandLabel, collapseLabel, hideLabel, dragHandle);
    }

    private static Func<Material3ScaffoldPadding, UiWidget> PadScaffoldBody(UiWidget content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return padding => padding.Apply(content);
    }

    private static UiWidget CreateBottomSheetScaffold(Func<Material3ScaffoldPadding, UiWidget> content, UiWidget sheetContent,
        Material3SheetState state, UiWidget? topBar, UiWidget? snackbarHost, Material3BottomSheetOptions? options,
        string expandLabel, string collapseLabel, string hideLabel, UiWidget? dragHandle)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateBottomSheetScaffold(content, sheetContent, state.Binding, topBar, snackbarHost, (options ?? new()) with
        {
            AllowHidden = state.Allows(Material3SheetValue.Hidden),
            SkipPartiallyExpanded = !state.Allows(Material3SheetValue.PartiallyExpanded),
            GestureThresholds = state.GestureThresholds ?? options?.GestureThresholds
        }, expandLabel, collapseLabel, hideLabel, dragHandle, state);
    }

    private static UiWidget CreateBottomSheetScaffold(Func<Material3ScaffoldPadding, UiWidget> content, UiWidget sheetContent,
        UiBinding<Material3SheetValue> state,
        UiWidget? topBar, UiWidget? snackbarHost, Material3BottomSheetOptions? options, string expandLabel,
        string collapseLabel, string hideLabel, UiWidget? dragHandle, Material3SheetState? observed)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(sheetContent);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(expandLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(collapseLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(hideLabel);
        options ??= new();
        ValidateSheetSurface(options.Surface);
        ValidateSheetGrip(options.ShowDragHandle, dragHandle, options.DragHandleTooltip);
        options.GestureThresholds?.Validate();
        ArgumentException.ThrowIfNullOrWhiteSpace(options.AccessibilityLabel);
        if (!(options.Height > 0) ||
            !float.IsFinite(options.PeekHeight) || options.PeekHeight < 0 ||
            !float.IsFinite(options.MaxWidth) || options.MaxWidth <= 0 ||
            options.ExpandedHeight is { } fixedHeight && (!float.IsFinite(fixedHeight) || fixedHeight <= options.PeekHeight))
            throw new ArgumentOutOfRangeException(nameof(options), "Use a positive height, a positive finite width, a nonnegative peek, and an expanded height above the peek.");
        observed?.EnsureAvailable();
        var body = content(new Material3ScaffoldPadding(new(Bottom: options.PeekHeight)))
            ?? throw new ArgumentException("The content factory must return a widget.", nameof(content));
        return new SheetPaneWidget(body, sheetContent, topBar, snackbarHost, state, options,
            expandLabel, collapseLabel, hideLabel, dragHandle, observed: observed);
    }

    /// <summary>Integer binding for YAML. Hidden is 0, PartiallyExpanded is 1, and Expanded is 2.</summary>
    public static UiWidget BottomSheetScaffold(UiWidget content, UiWidget sheetContent, UiBinding<int> state,
        UiWidget? topBar = null, UiWidget? snackbarHost = null, Material3BottomSheetOptions? options = null,
        string expandLabel = "Expand sheet", string collapseLabel = "Collapse sheet", string hideLabel = "Hide sheet",
        UiWidget? dragHandle = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return BottomSheetScaffold(content, sheetContent,
            state.Map(static value => (Material3SheetValue)value, static (_, next) => (int)next),
            topBar, snackbarHost, options, expandLabel, collapseLabel, hideLabel, dragHandle);
    }

    private sealed class SheetPaneWidget : UiWidget, IMaterialSheetDrag, IUiStackPointerBounds
    {
        private const float GripHeight = 48;
        private static readonly UiDrawerBackMotion BackMotion = MaterialSheetMotion.PredictiveBack();
        private readonly UiBinding<Material3SheetValue> _state;
        private readonly Material3SheetState? _observed;
        private readonly Material3BottomSheetOptions _options;
        private readonly Material3SheetGestureThresholds _thresholds;
        private readonly Material3StandaloneBottomSheetOptions? _standalone;
        private readonly Action? _onDismiss;
        private readonly UiEdgeInsets _contentInsets;
        private readonly UiEdgeInsets? _windowInsetsOverride;
        private readonly UiPositioned _sheet;
        private readonly SheetSurfaceWidget _surface;
        private readonly UiWidget _sheetContent;
        private readonly UiWidget? _pageBody;
        private readonly UiConstrainedBox? _topBar;
        private readonly UiSizedBox _viewport;
        private readonly UiStack _stack;
        private readonly UiPositioned? _snackbar;
        private readonly SheetGrip? _grip;
        private readonly UiSizedBox? _gripBox;
        private readonly string _expandLabel;
        private readonly string _collapseLabel;
        private readonly string _hideLabel;
        private MaterialSheetMotion _heightMotion;
        private float _visibleHeight;
        private float _surfaceScaleY = 1;
        private float? _draggedHeight;
        private Material3SheetAnchors _anchors;
        private Material3SheetValue _target;
        private UiRect _backViewport;
        private float _exitBackProgress;
        private bool _notifyDismiss;
        private bool PreserveZeroPeek => !_heightMotion.IsInitialized ||
            _heightMotion.Settled && _heightMotion.SettledAnchor == Material3SheetValue.PartiallyExpanded;

        internal SheetPaneWidget(UiWidget? content, UiWidget sheetContent, UiWidget? topBar, UiWidget? snackbarHost,
            UiBinding<Material3SheetValue> state, Material3BottomSheetOptions options,
            string expandLabel, string collapseLabel, string hideLabel, UiWidget? dragHandle = null,
            Material3StandaloneBottomSheetOptions? standalone = null, Action? onDismiss = null, Material3SheetState? observed = null)
        {
            _state = state;
            _options = options;
            _thresholds = options.GestureThresholds ?? Material3SheetGestureThresholds.Default;
            _standalone = standalone;
            _onDismiss = onDismiss;
            _contentInsets = options.ContentInsets?.ToLayoutInsets() ?? default;
            _windowInsetsOverride = standalone?.WindowInsets?.ToLayoutInsets();
            _observed = observed;
            _expandLabel = expandLabel;
            _collapseLabel = collapseLabel;
            _hideLabel = hideLabel;
            _sheetContent = sheetContent;
            var scroll = Dux.ScrollView(sheetContent);
            UiWidget panel = new MaterialSheetViewport(this, scroll, options.SwipeEnabled);
            if (options.ShowDragHandle)
            {
                _grip = new(this, options.SwipeEnabled, expandLabel, () => Commit(GripDestination(ActionAnchor)), dragHandle);
                var initialGripHeight = MathF.Min(GripHeight, options.ExpandedHeight ?? GripHeight);
                _gripBox = Dux.SizedBox(Dux.Center(WithSheetGripTooltip(_grip, options.DragHandleTooltip)), height: initialGripHeight);
                panel = Dux.Column(new UiFlexOptions(CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                    _gripBox, Dux.Expanded(panel));
            }
            if (_contentInsets != default)
                panel = Dux.Padding(panel, _contentInsets);
            _surface = new SheetSurfaceWidget(this, panel);
            // A parent can measure the scaffold before its first render computes the anchors.
            var initialSheetHeight = options.ExpandedHeight ?? (_gripBox is null ? 0 : GripHeight);
            _sheet = Dux.Positioned(_surface, new(Top: 0, Width: options.MaxWidth, Height: initialSheetHeight));
            _snackbar = snackbarHost is null ? null : Dux.Positioned(snackbarHost, new(Bottom: 0) { ConstrainUnspecifiedSize = true });
            UiWidget[] children;
            if (content is null)
            {
                children = [_sheet];
            }
            else
            {
                _pageBody = content;
                _topBar = topBar is null ? null : Dux.ConstrainedBox(topBar, new());
                UiWidget main = _topBar is null ? _pageBody : Dux.Column(new UiFlexOptions(CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                    _topBar, Dux.Expanded(_pageBody));
                children = _snackbar is null ? [main, _sheet] : [main, _sheet, _snackbar];
            }
            _stack = Dux.Stack(new UiStackOptions(UiAlignment.Center, UiStackFit.Expand), children);
            UiWidget viewport = standalone is null ? Surface(_stack,
                new Material3SurfaceOptions(ContainerColor: options.ContainerColor, ContentColor: options.ContentColor)) : _stack;
            _viewport = Dux.SizedBox(viewport);
            OwnChild("scaffold", _viewport);
            observed?.Attach(RequestRebuild);
        }

        protected override IUiView Build(UiBuildContext context) => context.Child("scaffold", () => _viewport);
        protected override void OnDispose() => _observed?.Detach();
        internal override UiWidget? ResolveLayoutRoot(UiImmediateContext ui) =>
            _standalone is null ? base.ResolveLayoutRoot(ui) : this;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var constraints = context.LayoutConstraints;
            var width = float.IsFinite(constraints.MaxWidth) ? constraints.MaxWidth : _options.MaxWidth;
            var height = MathF.Min(_options.Height, constraints.MaxHeight);
            if (float.IsPositiveInfinity(height))
            {
                var sheetHeight = _options.ExpandedHeight ??
                    MeasureExpandedHeight(context, SheetWidth(width), float.MaxValue, _windowInsetsOverride ?? default);
                var vertical = new UiBoxConstraints(width, width, 0, float.PositiveInfinity);
                var body = _pageBody is null ? 0 : context.MeasureConstrained(_pageBody, vertical).Y;
                var topBar = _topBar?.Child is { } bar ? context.MeasureConstrained(bar, vertical).Y : 0;
                height = MathF.Max(sheetHeight, (float)Math.Min(float.MaxValue, (double)body + topBar));
            }
            return constraints.Constrain(new(width, height));
        }

        protected override void RenderContent(UiImmediateContext ui)
        {
            var available = ui.GetContentRegionAvail();
            if (available.X <= 0 || available.Y <= 0)
                return;
            var viewportHeight = MathF.Min(_options.Height, available.Y);
            var sheetWidth = SheetWidth(available.X);
            var origin = ui.GetCursorScreenPos();
            _backViewport = new(origin.X, origin.Y, available.X, viewportHeight);
            var windowInsets = ResolveWindowInsets(ui, _backViewport);
            var requested = _state.Value;
            var anchors = MeasureAnchors(new(ui), sheetWidth, viewportHeight, windowInsets);
            var expanded = anchors.ExpandedHeight;
            _target = ResolveTarget(anchors, requested);
            if (anchors != _anchors)
            {
                _anchors = anchors;
                if (_draggedHeight is { } dragged)
                    _draggedHeight = ClampHeight(dragged);
            }

            if (_standalone is not null)
            {
                if (requested == Material3SheetValue.PartiallyExpanded && _target == Material3SheetValue.Expanded &&
                    anchors.PartialHeight.HasValue)
                {
                    if (_observed is { } observed)
                        observed.PromoteToExpanded();
                    else
                        _state.Value = _target;
                    _target = anchors.Resolve(_state.Value);
                }
                if (_target != Material3SheetValue.Hidden)
                {
                    _notifyDismiss = false;
                    _exitBackProgress = 0;
                }
            }
            var reduceMotion = MotionReduced(ui);
            if (_standalone is { DismissOnBack: true } back && ActionAnchor != Material3SheetValue.Hidden
                && BackDestination(ActionAnchor) != ActionAnchor)
            {
                var shownHeight = ClampHeight(_draggedHeight ?? _heightMotion.SamplePosition(ui.GetTime(), anchors.HeightOf(_target), reduceMotion));
                var visible = new UiRect(origin.X + (available.X - sheetWidth) / 2,
                    origin.Y + viewportHeight - shownHeight, sheetWidth, shownHeight);
                if (ui.VisibleDragViewport(visible) && ui.RegisterLayoutBack(this, back.AllowMouseBackGesture, out var progress))
                {
                    Commit(BackDestination(ActionAnchor));
                    _target = anchors.Resolve(_state.Value);
                    if (_target == Material3SheetValue.Hidden)
                        _exitBackProgress = progress;
                }
            }
            var height = _draggedHeight ?? _heightMotion.Update(ui, anchors.HeightOf(_target), _target, reduceMotion);
            if (anchors.PartialHeight == 0 && !PreserveZeroPeek)
                RequestRebuild();
            _visibleHeight = ClampHeight(height);
            var displayHeight = MathF.Max(height, _visibleHeight);
            if (_observed is { } tracker)
            {
                var dragging = _draggedHeight.HasValue;
                var target = dragging ? anchors.Settle(height, 0, _thresholds) : _target;
                tracker.Observe(anchors, target, viewportHeight - displayHeight, displayHeight > 0,
                    animating: !dragging && !_heightMotion.Settled, dragging: dragging);
            }
            _surfaceScaleY = SheetSurfaceScale(expanded, displayHeight);
            _viewport.Options = _viewport.Options with { Height = viewportHeight, Width = _standalone is null ? null : available.X };
            if (_topBar is { } topBar)
                topBar.Options = topBar.Options with { MaxHeight = viewportHeight };
            // A partial sheet extends past its allocated bottom. Keep the scrollable content above the obstruction.
            var overflow = windowInsets.Bottom > 0 ? MathF.Max(0, expanded - displayHeight) : 0;
            var surfacePadding = FitWindowPadding(windowInsets, sheetWidth, expanded, overflow);
            if (_gripBox is not null)
                _gripBox.Options = _gripBox.Options with
                {
                    Height = MeasureGripHeight(new(ui), InnerWidth(sheetWidth, surfacePadding), InnerHeight(expanded, surfacePadding)),
                };
            var placement = new UiPositionedOptions(Top: viewportHeight - displayHeight, Width: sheetWidth, Height: expanded);
            var placementChanged = _sheet.Options != placement;
            if (placementChanged)
                _sheet.Options = placement;
            if (_surface.Options.Padding != surfacePadding)
            {
                _surface.Options = _surface.Options with { Padding = surfacePadding };
                placementChanged = true;
            }
            if (_snackbar is { } snackbar)
            {
                // SheetState.currentValue in AndroidX is the settled anchor. While the
                // anchor remains partial, the snackbar follows the actual sheet top.
                var next = snackbar.Options with
                {
                    Bottom = _heightMotion.SettledAnchor == Material3SheetValue.PartiallyExpanded ? displayHeight : 0,
                };
                if (snackbar.Options != next)
                {
                    snackbar.Options = next;
                    placementChanged = true;
                }
            }
            if (placementChanged)
                _stack.DiscardPreparedArrangement();
            if (_grip is not null)
            {
                var anchor = ActionAnchor;
                var destination = GripDestination(anchor);
                var canActivate = destination != anchor;
                var canDrag = _options.SwipeEnabled && _anchors.ExpandedHeight > _anchors.HeightOf(_anchors.Minimum);
                _grip.CanChangeAnchor = canActivate;
                _grip.HasDragRange = canDrag;
                _grip.Label = !canActivate && canDrag ? _options.DragHandleTooltip ?? DefaultSheetDragHandleTooltip : destination switch
                {
                    Material3SheetValue.Hidden => _hideLabel,
                    Material3SheetValue.PartiallyExpanded when anchor == Material3SheetValue.Expanded => _collapseLabel,
                    _ => _expandLabel
                };
            }
            if (_standalone is null || _visibleHeight > 0)
                base.RenderContent(ui);
            else
                ui.FinishLayoutBox(ui.AllocateLayoutBox(new(available.X, viewportHeight)), new(available.X, viewportHeight));
            if (_notifyDismiss && _target == Material3SheetValue.Hidden && _heightMotion.Settled)
            {
                _notifyDismiss = false;
                _onDismiss?.Invoke();
            }
        }

        private float SheetWidth(float available) =>
            _standalone is { MaxWidth: null } || _options.UseFullWidth ? available : MathF.Min(available, _options.MaxWidth);

        private UiEdgeInsets ResolveWindowInsets(UiImmediateContext ui, UiRect allocation)
            => _standalone is null ? default : _windowInsetsOverride ?? new(0, 0, 0, ui.GetWindowBottomOverlap(allocation));

        private (Matrix3x2 Surface, Matrix3x2 Body) SampleBack(UiImmediateContext ui, UiRect viewport, UiRect bounds)
        {
            if (_standalone is not { DismissOnBack: true })
                return (Matrix3x2.Identity, Matrix3x2.Identity);
            var animate = !MotionReduced(ui);
            if (_target == Material3SheetValue.Hidden && _exitBackProgress > 0)
                return UiDrawerBackGesture.Transform(BackMotion, viewport, bounds,
                    bottom: true, drawerOnLeft: false, fromLeft: false, animate ? _exitBackProgress : 0);
            return ui.SampleLayoutBack(this, BackMotion, viewport, bounds, animate);
        }

        private Material3SheetValue BackDestination(Material3SheetValue current)
            => _anchors.StepDown(current);

        private Material3SheetValue ResolveTarget(Material3SheetAnchors anchors, Material3SheetValue requested)
        {
            var target = anchors.Resolve(requested);
            return _standalone is not null && anchors.ShouldPromoteFrom(_anchors, requested)
                ? Material3SheetValue.Expanded : target;
        }

        private static UiEdgeInsets FitWindowPadding(UiEdgeInsets insets, float width, float height, float overflow)
        {
            var left = MathF.Min(width, insets.Left);
            var top = MathF.Min(height, insets.Top);
            return new(left, top, MathF.Min(width - left, insets.Right),
                (float)Math.Min(height - top, (double)insets.Bottom + overflow));
        }

        private Material3SheetAnchors MeasureAnchors(UiControlContext context, float sheetWidth,
            float viewportHeight, UiEdgeInsets windowInsets)
        {
            var expanded = _options.ExpandedHeight is { } fixedHeight ? MathF.Min(fixedHeight, viewportHeight)
                : MeasureExpandedHeight(context, sheetWidth, viewportHeight, windowInsets);
            if (_standalone is not null)
                return Material3SheetAnchors.FromContent(viewportHeight, expanded, _options.SkipPartiallyExpanded, _options.AllowHidden);
            var peek = MathF.Min(_options.PeekHeight, expanded);
            // The first layout and a settled peek can have coincident partial and hidden positions.
            var distinctPartial = !_options.SkipPartiallyExpanded && peek < expanded && (peek > 0 || PreserveZeroPeek);
            return new(expanded, distinctPartial ? peek : null, _options.AllowHidden || _options.PeekHeight == 0 || expanded == 0,
                PartialFirst: true);
        }

        UiRect IUiStackPointerBounds.GetStackPointerBounds(UiImmediateContext ui, UiRect allocation)
        {
            var width = SheetWidth(allocation.Width);
            var requested = _state.Value;
            var windowInsets = ResolveWindowInsets(ui, allocation);
            var anchors = MeasureAnchors(new(ui), width, allocation.Height, windowInsets);
            var target = ResolveTarget(anchors, requested);
            var height = _draggedHeight ?? _heightMotion.SamplePosition(ui.GetTime(), anchors.HeightOf(target), MotionReduced(ui));
            height = MathF.Max(anchors.HeightOf(anchors.Minimum), height);
            var visible = new UiRect(allocation.X + (allocation.Width - width) / 2,
                allocation.Y + allocation.Height - height, width, height);
            var back = SampleBack(ui, allocation, visible with { Height = anchors.ExpandedHeight });
            return UiWidgetAffineLayout.MapBounds(visible, back.Surface);
        }

        private float MeasureExpandedHeight(UiControlContext context, float width, float viewportHeight, UiEdgeInsets windowInsets)
        {
            var innerWidth = InnerWidth(width, windowInsets);
            var grip = MeasureGripHeight(context, innerWidth, InnerHeight(viewportHeight, windowInsets));
            var body = context.MeasureConstrained(_sheetContent, new(innerWidth, innerWidth, 0, float.PositiveInfinity)).Y;
            var sheet = Math.Min(viewportHeight, (double)body + grip + _contentInsets.Top + _contentInsets.Bottom +
                windowInsets.Top + windowInsets.Bottom);
            return MathF.Max((float)sheet, MathF.Min(_options.PeekHeight, viewportHeight));
        }

        private float InnerWidth(float width, UiEdgeInsets windowInsets) =>
            (float)Math.Max(0, (double)width - _contentInsets.Left - _contentInsets.Right - windowInsets.Left - windowInsets.Right);
        private float InnerHeight(float height, UiEdgeInsets windowInsets) =>
            (float)Math.Max(0, (double)height - _contentInsets.Top - _contentInsets.Bottom - windowInsets.Top - windowInsets.Bottom);
        private float MeasureGripHeight(UiControlContext context, float width, float height) =>
            _grip is { } grip ? context.MeasureConstrained(grip, new(0, width, 0, height)).Y : 0;

        private float ClampHeight(float height) => Math.Clamp(height, _anchors.HeightOf(_anchors.Minimum), _anchors.ExpandedHeight);

        private bool MotionReduced(UiImmediateContext ui)
            => _options.ReducedMotion || ui.HostPrefersReducedMotion || ui.ButtonTheme.ForcedColors.HasValue;

        private Material3SheetValue ActionAnchor => _heightMotion.IsInitialized ? _anchors.Resolve(_heightMotion.SettledAnchor) : _target;

        private Material3SheetValue GripDestination(Material3SheetValue anchor) => anchor switch
        {
            Material3SheetValue.Expanded when _options.AllowHidden => Material3SheetValue.Hidden,
            Material3SheetValue.Expanded when _anchors.PartialHeight is > 0 => Material3SheetValue.PartiallyExpanded,
            Material3SheetValue.Expanded => anchor,
            Material3SheetValue.Hidden when _anchors.PartialHeight is > 0 => Material3SheetValue.PartiallyExpanded,
            _ => _anchors.Resolve(Material3SheetValue.Expanded)
        };

        private UiAccessibilitySurfaceActions SurfaceActions(Material3SheetValue anchor)
        {
            var actions = _anchors.GetAccessibilityActions(anchor, _options.SwipeEnabled, _hideLabel);
            return _options.AllowHidden ? actions : actions with { DismissLabel = null };
        }

        private void Commit(Material3SheetValue anchor, bool fromDrag = false)
        {
            if (anchor == _target)
                return;
            if (fromDrag && anchor == Material3SheetValue.Hidden && !_options.AllowHidden && _standalone is null &&
                _observed is { } observed)
                observed.TrySettleHidden();
            else
                _state.Value = anchor;
            if (_standalone is not null && anchor == Material3SheetValue.Hidden && _state.Value == anchor)
                _notifyDismiss = true;
            RequestRebuild();
        }

        private void EndDrag(bool released, float velocity)
        {
            if (!_draggedHeight.HasValue && (!released || velocity == 0 || _heightMotion.Settled))
                return;
            var height = _draggedHeight ?? _visibleHeight;
            var releaseVelocity = !released ? 0 : _standalone is null ? velocity : _anchors.DampenRelease(height, velocity, _thresholds);
            if (released)
                Commit(_anchors.Settle(height, releaseVelocity, _thresholds), fromDrag: true);
            _heightMotion.Release(height, releaseVelocity);
            _draggedHeight = null;
            RequestRebuild();
        }

        float IMaterialSheetDrag.CurrentHeight => _draggedHeight ?? _visibleHeight;
        float IMaterialSheetDrag.ExpandedHeight => _anchors.ExpandedHeight;
        bool IMaterialSheetDrag.MotionReduced(UiImmediateContext ui) => MotionReduced(ui);
        void IMaterialSheetDrag.EndDrag(bool released, float velocity) => EndDrag(released, velocity);

        float IMaterialSheetDrag.MoveSheet(float delta)
        {
            var previous = _draggedHeight ?? _visibleHeight;
            var next = ClampHeight(previous + delta);
            if (next == previous)
                return delta;
            _observed?.CancelTransition();
            _draggedHeight = next;
            RequestRebuild();
            return delta - (next - previous);
        }

        private sealed class SheetSurfaceWidget : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>, IUiStackPointerBounds
        {
            private readonly SheetPaneWidget _sheet;
            private UiBoxShadow? _shadow;

            internal SheetSurfaceWidget(SheetPaneWidget sheet, UiWidget content) : base(content)
                => _sheet = sheet;

            internal override bool AllowsVisualOverflow => true;

            UiRect IUiStackPointerBounds.GetStackPointerBounds(UiImmediateContext ui, UiRect allocation)
            {
                var scaled = UiRoundedSurfaceStyle.ScaleVertical(allocation, allocation.Y, _sheet._surfaceScaleY);
                var back = _sheet.SampleBack(ui, _sheet._backViewport, allocation);
                return UiWidgetAffineLayout.MapBounds(scaled, back.Surface);
            }

            protected override void RenderControl(UiImmediateContext ui)
            {
                var context = new UiControlContext(ui);
                var layout = GetLayout(context, render: true);
                var origin = ui.GetCursorScreenPos();
                var bounds = new UiRect(origin.X, origin.Y, layout.Size.X, layout.Size.Y);
                var back = _sheet.SampleBack(ui, _sheet._backViewport, bounds);
                if (back.Surface.IsIdentity)
                    RenderSurface(ui, layout, bounds, back.Body);
                else
                    ui.RenderLayoutAffine(back.Surface, (Widget: this, Ui: ui, Layout: layout, Bounds: bounds, back.Body),
                        static args => args.Widget.RenderSurface(args.Ui, args.Layout, args.Bounds, args.Body));
            }

            private void RenderSurface(UiImmediateContext ui, UiContainerLayoutResult layout, UiRect bounds, Matrix3x2 body)
            {
                var context = new UiControlContext(ui);
                var surface = _sheet._options.Surface;
                var tonalState = AddSurfaceElevation(ui, surface?.TonalElevation ?? 0);
                using var tonal = ui.BeginSurfaceTonalScope(tonalState);
                var style = ResolveSheetSurface(context, bounds, surface, tonalState, defaultShadow: _sheet._standalone is null ? 1 : 0);
                var firstTabStop = ui.LayoutFocusCheckpoint;
                UiBoxShadow? shadow = null;
                if (style.Shadow != default)
                {
                    shadow = _shadow ??= new(style.Shadow);
                    shadow.Options = style.Shadow;
                }
                string? parent = null;
                ui.PushStyleColor(UiStyleColor.Text, style.Foreground);
                try
                {
                    if (ui.AccessibilityTree is { } tree)
                    {
                        bounds = bounds with { Height = bounds.Height * _sheet._surfaceScaleY };
                        var id = ui.ResolveViewportId(PrimaryInputId("BottomSheet"));
                        var actions = _sheet.SurfaceActions(_sheet.ActionAnchor);
                        parent = ui.BeginAccessibilityGroup(id, _sheet._options.AccessibilityLabel, bounds,
                            focusable: false, busy: false, hint: null);
                        if (ui.TakeSurfaceAction(id, UiImmediateContext.IntersectRect(ui.ControlClipRect, bounds),
                            ui.CanContinueViewportDrag, actions) is { } request)
                        {
                            var target = Material3SheetAnchors.AccessibilityTarget(request.Action);
                            _sheet.Commit(target);
                            request.Result = _sheet._state.Value == target ? UiAccessibilityResult.Success : UiAccessibilityResult.InvalidOperation;
                        }
                        tree.SetSurfaceActions(id, actions);
                    }
                    ui.RenderContainer<UiPlainContainerPresentation>(Child, layout, style, shadow, surfaceScaleY: _sheet._surfaceScaleY,
                        bodyTransform: body);
                    if (_sheet._standalone is { DismissOnEscape: true } && ui.TryTakeFocusedLayoutEscape(firstTabStop))
                        _sheet.Commit(_sheet.BackDestination(_sheet.ActionAnchor));
                }
                finally
                {
                    if (parent is not null) ui.EndAccessibilityGroup(parent);
                    ui.PopStyleColor();
                }
            }

            protected override void OnDispose() => _shadow?.Dispose();
        }

    }
}
