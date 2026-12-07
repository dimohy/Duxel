using System.Numerics;
using Duxel.Core;

namespace Duxel.Material3;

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
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(sheetContent);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(expandLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(collapseLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(hideLabel);
        options ??= new();
        ValidateSheetSurface(options.Surface);
        ValidateSheetGrip(options.ShowDragHandle, dragHandle);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.AccessibilityLabel);
        if (!float.IsFinite(options.Height) || options.Height <= 0 ||
            !float.IsFinite(options.PeekHeight) || options.PeekHeight < 0 ||
            !float.IsFinite(options.MaxWidth) || options.MaxWidth <= 0 ||
            options.ExpandedHeight is { } fixedHeight && (!float.IsFinite(fixedHeight) || fixedHeight <= options.PeekHeight))
            throw new ArgumentOutOfRangeException(nameof(options), "Use a positive finite height and width, a nonnegative peek, and an expanded height above the peek.");
        return new SheetPaneWidget(content, sheetContent, topBar, snackbarHost, state, options,
            expandLabel, collapseLabel, hideLabel, dragHandle);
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
        private static readonly UiDrawerBackMotion BackMotion = new(0, 48, 24, false);
        private readonly UiBinding<Material3SheetValue> _state;
        private readonly Material3BottomSheetOptions _options;
        private readonly Material3StandaloneBottomSheetOptions? _standalone;
        private readonly Action? _onDismiss;
        private readonly UiEdgeInsets _contentInsets;
        private readonly UiEdgeInsets? _windowInsetsOverride;
        private readonly UiPositioned _sheet;
        private readonly SheetSurfaceWidget _surface;
        private readonly UiWidget _sheetContent;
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
        private bool _wasCoincident;

        internal SheetPaneWidget(UiWidget? content, UiWidget sheetContent, UiWidget? topBar, UiWidget? snackbarHost,
            UiBinding<Material3SheetValue> state, Material3BottomSheetOptions options,
            string expandLabel, string collapseLabel, string hideLabel, UiWidget? dragHandle = null,
            Material3StandaloneBottomSheetOptions? standalone = null, Action? onDismiss = null)
        {
            _state = state;
            _options = options;
            _standalone = standalone;
            _onDismiss = onDismiss;
            _contentInsets = options.ContentInsets?.ToLayoutInsets() ?? default;
            _windowInsetsOverride = standalone?.WindowInsets?.ToLayoutInsets();
            _expandLabel = expandLabel;
            _collapseLabel = collapseLabel;
            _hideLabel = hideLabel;
            _sheetContent = sheetContent;
            var scroll = Dux.ScrollView(sheetContent);
            UiWidget panel = new MaterialSheetViewport(this, scroll, options.SwipeEnabled);
            if (options.ShowDragHandle)
            {
                _grip = new(this, options.SwipeEnabled, expandLabel, () => Commit(GripDestination()), dragHandle);
                var initialGripHeight = MathF.Min(GripHeight, options.ExpandedHeight ?? GripHeight);
                _gripBox = Dux.SizedBox(Dux.Center(_grip), height: initialGripHeight);
                panel = Dux.Column(new UiFlexOptions(CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                    _gripBox, Dux.Expanded(panel));
            }
            if (_contentInsets != default)
                panel = Dux.Padding(panel, _contentInsets);
            _surface = new SheetSurfaceWidget(this, panel);
            // A parent can measure the scaffold before its first render computes the anchors.
            var initialSheetHeight = options.ExpandedHeight ?? (_gripBox is null ? 0 : GripHeight);
            _sheet = Dux.Positioned(_surface, new(Top: options.Height, Width: options.MaxWidth, Height: initialSheetHeight));
            _snackbar = snackbarHost is null ? null : Dux.Positioned(snackbarHost, new(Bottom: 0) { ConstrainUnspecifiedSize = true });
            UiWidget[] children;
            if (content is null)
            {
                children = [_sheet];
            }
            else
            {
                var body = Surface(Dux.Padding(content, new UiEdgeInsets(0, 0, 0, options.PeekHeight)));
                var main = topBar is null ? body : Dux.Column(new UiFlexOptions(CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                    topBar, Dux.Expanded(body));
                children = _snackbar is null ? [main, _sheet] : [main, _sheet, _snackbar];
            }
            _stack = Dux.Stack(new UiStackOptions(UiAlignment.Center, UiStackFit.Expand), children);
            _viewport = Dux.SizedBox(_stack,
                height: standalone is null ? options.Height : null);
            OwnChild("scaffold", _viewport);
        }

        protected override IUiView Build(UiBuildContext context) => context.Child("scaffold", () => _viewport);
        internal override UiWidget? ResolveLayoutRoot(UiImmediateContext ui) =>
            _standalone is null ? base.ResolveLayoutRoot(ui) : this;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var constraints = context.LayoutConstraints;
            var width = float.IsFinite(constraints.MaxWidth) ? constraints.MaxWidth : _options.MaxWidth;
            var height = _standalone is null ? _options.Height : float.IsFinite(constraints.MaxHeight) ? constraints.MaxHeight
                : MeasureExpandedHeight(context, SheetWidth(width), float.MaxValue, _windowInsetsOverride ?? default);
            return constraints.Constrain(new(width, height));
        }

        protected override void RenderContent(UiImmediateContext ui)
        {
            var available = ui.GetContentRegionAvail();
            if (available.X <= 0 || available.Y <= 0)
                return;
            var viewportHeight = _standalone is null ? MathF.Min(_options.Height, available.Y) : available.Y;
            var sheetWidth = SheetWidth(available.X);
            var origin = ui.GetCursorScreenPos();
            _backViewport = new(origin.X, origin.Y, available.X, viewportHeight);
            var windowInsets = ResolveWindowInsets(ui, _backViewport);
            var requested = _state.Value;
            var anchors = MeasureAnchors(new(ui), sheetWidth, viewportHeight, requested, windowInsets);
            var expanded = anchors.ExpandedHeight;
            if (anchors != _anchors)
            {
                _anchors = anchors;
                if (_draggedHeight is { } dragged)
                    _draggedHeight = ClampHeight(dragged);
            }

            _target = ResolveTarget(anchors, requested);
            if (_standalone is not null)
            {
                if (requested == Material3SheetValue.PartiallyExpanded && _target == Material3SheetValue.Expanded &&
                    anchors.PartialHeight.HasValue)
                {
                    _state.Value = _target;
                    _target = anchors.Resolve(_state.Value);
                }
                _wasCoincident = anchors.PartialHeight == expanded;
                if (_target != Material3SheetValue.Hidden)
                {
                    _notifyDismiss = false;
                    _exitBackProgress = 0;
                }
            }
            var reduceMotion = MotionReduced(ui);
            if (_standalone is { DismissOnBack: true } back && _target != Material3SheetValue.Hidden)
            {
                var shownHeight = ClampHeight(_draggedHeight ?? _heightMotion.SamplePosition(ui.GetTime(), anchors.HeightOf(_target), reduceMotion));
                var visible = new UiRect(origin.X + (available.X - sheetWidth) / 2,
                    origin.Y + viewportHeight - shownHeight, sheetWidth, shownHeight);
                if (ui.VisibleDragViewport(visible) && ui.RegisterLayoutBack(this, back.AllowMouseBackGesture, out var progress))
                {
                    Commit(BackDestination(_heightMotion.SettledAnchor));
                    _target = anchors.Resolve(_state.Value);
                    if (_target == Material3SheetValue.Hidden)
                        _exitBackProgress = progress;
                }
            }
            var height = _draggedHeight ?? _heightMotion.Update(ui, anchors.HeightOf(_target), _target, reduceMotion);
            _visibleHeight = ClampHeight(height);
            var displayHeight = MathF.Max(height, _visibleHeight);
            _surfaceScaleY = SheetSurfaceScale(expanded, displayHeight);
            _viewport.Options = _viewport.Options with { Height = viewportHeight, Width = _standalone is null ? null : available.X };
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
                var destination = GripDestination();
                _grip.CanChangeAnchor = destination != _target;
                _grip.Label = destination switch
                {
                    Material3SheetValue.Hidden => _hideLabel,
                    Material3SheetValue.PartiallyExpanded when _target == Material3SheetValue.Expanded => _collapseLabel,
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
            MathF.Min(available, _standalone is { MaxWidth: null } ? available : _options.MaxWidth);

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
            => current == Material3SheetValue.Expanded && _anchors.PartialHeight < _anchors.ExpandedHeight
                ? Material3SheetValue.PartiallyExpanded : Material3SheetValue.Hidden;

        private Material3SheetValue ResolveTarget(Material3SheetAnchors anchors, Material3SheetValue requested)
        {
            var target = anchors.Resolve(requested);
            return _standalone is not null && _wasCoincident && target == Material3SheetValue.PartiallyExpanded &&
                anchors.PartialHeight < anchors.ExpandedHeight ? Material3SheetValue.Expanded : target;
        }

        private static UiEdgeInsets FitWindowPadding(UiEdgeInsets insets, float width, float height, float overflow)
        {
            var left = MathF.Min(width, insets.Left);
            var top = MathF.Min(height, insets.Top);
            return new(left, top, MathF.Min(width - left, insets.Right),
                (float)Math.Min(height - top, (double)insets.Bottom + overflow));
        }

        private Material3SheetAnchors MeasureAnchors(UiControlContext context, float sheetWidth,
            float viewportHeight, Material3SheetValue requested, UiEdgeInsets windowInsets)
        {
            var expanded = _options.ExpandedHeight is { } fixedHeight ? MathF.Min(fixedHeight, viewportHeight)
                : MeasureExpandedHeight(context, sheetWidth, viewportHeight, windowInsets);
            if (_standalone is not null)
                return new(expanded, !_options.SkipPartiallyExpanded && expanded > 0 ? MathF.Min(viewportHeight / 2, expanded) : null, true);
            var peek = MathF.Min(_options.PeekHeight, expanded);
            var distinctPartial = !_options.SkipPartiallyExpanded && peek < expanded &&
                (peek > 0 || requested == Material3SheetValue.PartiallyExpanded);
            return new(expanded, distinctPartial ? peek : null, _options.AllowHidden || _options.PeekHeight == 0 || expanded == 0);
        }

        UiRect IUiStackPointerBounds.GetStackPointerBounds(UiImmediateContext ui, UiRect allocation)
        {
            var width = SheetWidth(allocation.Width);
            var requested = _state.Value;
            var windowInsets = ResolveWindowInsets(ui, allocation);
            var anchors = MeasureAnchors(new(ui), width, allocation.Height, requested, windowInsets);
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

        private Material3SheetValue GripDestination() => _target switch
        {
            Material3SheetValue.Expanded when _options.AllowHidden => Material3SheetValue.Hidden,
            Material3SheetValue.Expanded => _anchors.StepDown(_target),
            Material3SheetValue.Hidden when _anchors.PartialHeight is > 0 => Material3SheetValue.PartiallyExpanded,
            _ => _anchors.Resolve(Material3SheetValue.Expanded)
        };

        private void Commit(Material3SheetValue anchor)
        {
            if (anchor == _target)
                return;
            _state.Value = anchor;
            if (_standalone is not null && anchor == Material3SheetValue.Hidden && _state.Value == anchor)
                _notifyDismiss = true;
            RequestRebuild();
        }

        private void EndDrag(bool released, float velocity)
        {
            if (_draggedHeight is not { } height)
                return;
            if (released)
                Commit(_anchors.Settle(_target, height, velocity));
            _heightMotion.Release(height, released ? velocity : 0);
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
            _draggedHeight = next;
            RequestRebuild();
            return delta - (next - previous);
        }

        void IMaterialSheetDrag.SettleFromContent(float edgeVelocity)
        {
            if (_draggedHeight is null && edgeVelocity < -Material3SheetAnchors.VelocityThreshold)
                Commit(_anchors.StepDown(_target));
            EndDrag(released: true, edgeVelocity);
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
                var style = ResolveSheetSurface(context, surface, tonalState, defaultShadow: _sheet._standalone is null ? 1 : 0);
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
                        var actions = _sheet._anchors.GetAccessibilityActions(_sheet._target,
                            _sheet._options.SwipeEnabled, _sheet._hideLabel);
                        parent = ui.BeginAccessibilityGroup(id, _sheet._options.AccessibilityLabel, bounds,
                            focusable: false, busy: false, hint: null);
                        if (ui.TakeSurfaceAction(id, UiImmediateContext.IntersectRect(ui.ControlClipRect, bounds),
                            ui.CanContinueViewportDrag, actions) is { } request)
                        {
                            var target = Material3SheetAnchors.AccessibilityTarget(request.Action);
                            _sheet.Commit(target);
                            request.Result = _sheet._state.Value == target ? UiAccessibilityResult.Success : UiAccessibilityResult.InvalidOperation;
                            actions = _sheet._anchors.GetAccessibilityActions(_sheet._anchors.Resolve(_sheet._state.Value),
                                _sheet._options.SwipeEnabled, _sheet._hideLabel);
                        }
                        tree.SetSurfaceActions(id, actions);
                    }
                    ui.RenderContainer<UiPlainContainerPresentation>(Child, layout, style, shadow, surfaceScaleY: _sheet._surfaceScaleY,
                        bodyTransform: body);
                    if (_sheet._standalone is { DismissOnEscape: true } && ui.TryTakeFocusedLayoutEscape(firstTabStop))
                        _sheet.Commit(_sheet.BackDestination(_sheet._target));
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
