using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Capture protection required from the native window hosting the sheet.</summary>
public enum Material3SheetSecurePolicy { Inherit, SecureOn, SecureOff }

/// <summary>Modal sheet options.</summary>
[UiDslOptions]
public sealed partial record Material3ModalBottomSheetOptions(
    bool SkipPartiallyExpanded = false,
    float MaxWidth = 640,
    bool SwipeEnabled = true,
    bool ShowDragHandle = true,
    bool DismissOnEscape = true,
    bool DismissOnOutside = true,
    bool ReducedMotion = false,
    Material3SheetSurfaceOptions? Surface = null,
    UiColor? ScrimColor = null,
    Material3SheetContentInsets? ContentInsets = null)
{
    /// <summary>Allows a back command or an inward edge gesture to collapse or dismiss the sheet.</summary>
    [UiDslOptions] public bool DismissOnBack { get; init; } = true;

    /// <summary>Shows the scrim. A sheet without a scrim still blocks input behind it.</summary>
    [UiDslOptions] public bool ShowScrim { get; init; } = true;

    /// <summary>Accessible name of the dismissible scrim.</summary>
    [UiDslOptions] public string ScrimDismissLabel { get; init; } = "Close sheet";

    /// <summary>Also accepts mouse input for the edge back gesture.</summary>
    [UiDslOptions] public bool AllowMouseBackGesture { get; init; }

    /// <summary>Overrides the default top and bottom window obstructions with explicit distances from the viewport edges.</summary>
    [UiDslOptions] public Material3SheetContentInsets? WindowInsets { get; init; }

    /// <summary>Inherits the host capture mode or uses the sheet's own capture policy on supported platforms.</summary>
    [UiDslOptions] public Material3SheetSecurePolicy SecurePolicy { get; init; }

    /// <summary>Uses the older height-based anchor rule, which omits the partial anchor for short content.</summary>
    [UiDslOptions] public bool LegacyPartialAnchor { get; init; }

    [UiDslOptions] public bool UseFullWidth { get; init; }

    /// <summary>Shows the desktop title and, without a drag handle, a built-in close button.</summary>
    [UiDslOptions] public bool ShowBuiltInHeader { get; init; }

    [UiDslOptions] public bool AllowHidden { get; init; } = true;
    [UiDslOptions] public Material3SheetGestureThresholds? GestureThresholds { get; init; }
    [UiDslOptions] public string CollapseLabel { get; init; } = "Collapse sheet";
    /// <summary>Help text above the handle. Null disables the tooltip.</summary>
    [UiDslOptions] public string? DragHandleTooltip { get; init; } = Material.DefaultSheetDragHandleTooltip;
}

public static partial class Material
{
    private static UiEdgeInsets ModalSheetWindowInsets(UiImmediateContext ui)
    {
        var safe = ui.WindowInsets.SafeDrawing;
        return new(0, safe.Top, 0, safe.Bottom);
    }

    /// <summary>Shows a modal sheet in the requested position with a content-measured expanded height.</summary>
    /// <remarks>On user dismissal, <c>onDismiss</c> runs after the exit transition. Reopening the sheet cancels that notification.</remarks>
    public static UiWidget ModalBottomSheet(string title, UiBinding<Material3SheetValue> state, UiWidget content,
        Material3ModalBottomSheetOptions? options = null, Action? onDismiss = null,
        string closeLabel = "Close", string expandLabel = "Expand sheet", UiWidget? dragHandle = null)
        => CreateModalBottomSheet(title, state, content, options, onDismiss, closeLabel, expandLabel, dragHandle, null);

    /// <summary>Shows a modal sheet whose motion and positions are observable through its state.</summary>
    public static UiWidget ModalBottomSheet(string title, Material3SheetState state, UiWidget content,
        Material3ModalBottomSheetOptions? options = null, Action? onDismiss = null,
        string closeLabel = "Close", string expandLabel = "Expand sheet", UiWidget? dragHandle = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateModalBottomSheet(title, state.Binding, content, (options ?? new()) with
        {
            AllowHidden = state.Allows(Material3SheetValue.Hidden),
            SkipPartiallyExpanded = !state.Allows(Material3SheetValue.PartiallyExpanded),
            GestureThresholds = state.GestureThresholds ?? options?.GestureThresholds
        }, onDismiss, closeLabel, expandLabel, dragHandle, state);
    }

    private static UiWidget CreateModalBottomSheet(string title, UiBinding<Material3SheetValue> state, UiWidget content,
        Material3ModalBottomSheetOptions? options, Action? onDismiss, string closeLabel, string expandLabel,
        UiWidget? dragHandle, Material3SheetState? observed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(closeLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(expandLabel);
        options ??= new();
        ArgumentException.ThrowIfNullOrWhiteSpace(options.CollapseLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ScrimDismissLabel);
        ValidateSheetSurface(options.Surface);
        ValidateSheetGrip(options.ShowDragHandle, dragHandle, options.DragHandleTooltip);
        options.GestureThresholds?.Validate();
        if (!Enum.IsDefined(options.SecurePolicy))
            throw new ArgumentOutOfRangeException(nameof(options), "The sheet secure policy is invalid.");
        if (!float.IsFinite(options.MaxWidth) || options.MaxWidth <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "The sheet width must be finite and positive.");
        observed?.EnsureAvailable();
        return new AnchoredModalSheet(title, content, new(state, options, onDismiss, closeLabel, expandLabel, dragHandle, observed));
    }

    /// <summary>Integer binding for YAML. Hidden is 0, PartiallyExpanded is 1, and Expanded is 2.</summary>
    /// <remarks>On user dismissal, <c>onDismiss</c> runs after the exit transition. Reopening the sheet cancels that notification.</remarks>
    public static UiWidget ModalBottomSheet(string title, UiBinding<int> state, UiWidget content,
        Material3ModalBottomSheetOptions? options = null, Action? onDismiss = null,
        string closeLabel = "Close", string expandLabel = "Expand sheet", UiWidget? dragHandle = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return ModalBottomSheet(title, state.Map(static value => (Material3SheetValue)value, static (_, next) => (int)next),
            content, options, onDismiss, closeLabel, expandLabel, dragHandle);
    }

    private sealed class AnchoredModalSheet : UiDrawer<UiReleaseButtonBehavior, BottomSheetPresentation>
    {
        private readonly ModalSheetPosition _position;
        private UiEdgeInsets _consumedWindowInsets;
        private bool IsOpening => Options.MotionEnabled && (!Input.Open || Input.MotionNextAt.HasValue);
        internal override UiEdgeInsets? ConsumedBodyWindowInsets => _consumedWindowInsets;
        internal override bool ShowHeaderTitle => _position.Options.ShowBuiltInHeader;
        internal override bool RetainModalInputDuringExit => true;
        internal override UiDialogMetrics GetDrawerMetrics() => ShowHeaderTitle ? BottomSheetPresentation.Metrics : default;

        internal AnchoredModalSheet(string title, UiWidget content, ModalSheetPosition position)
            : base(new UiDrawerHeader(title) { Navigation = position.Grip is { } grip
                ? Dux.Center(WithSheetGripTooltip(grip, position.Options.DragHandleTooltip)) : null }, content,
                null, new UiDrawerOptions(Position: UiDrawerPosition.Bottom,
                    LightDismiss: position.Options.ShowScrim && position.Options.DismissOnOutside && position.Options.AllowHidden,
                    ShowCloseButton: position.Options.ShowBuiltInHeader && position.Options.AllowHidden && position.Grip is null,
                    CloseLabel: position.CloseLabel, StickyHeaderFooter: false,
                    MotionEnabled: !position.Options.ReducedMotion),
                UiWidgetIdentity.Instance, UiDrawerType.Overlay, scroll => new MaterialSheetViewport(position, scroll, position.Options.SwipeEnabled))
        {
            _position = position;
            Input.EndsTextInputOnClose = true;
            position.RequestClose = CloseSheet;
            position.Invalidate = RequestRebuild;
            Open = new(() => position.IsRequestedOpen, visible => { if (!visible) position.Dismiss(); });
            OpenChanged = visible =>
            {
                if (!visible && position.EndInteraction() is { } onCompleted &&
                    Input.Context?.TrySetOverlayExitCompletion(Input, onCompleted) != true)
                    onCompleted();
            };
            position.Attach(RequestRebuild);
        }

        protected override void OnDispose() => _position.Detach();

        private void CloseSheet((float Top, float Velocity)? release)
        {
            var initial = Input.LastMotion;
            if (release is { } drag)
            {
                Input.LastMotion = initial with
                {
                    Translation = new(0, drag.Top - Input.NaturalBounds.Y),
                    TranslationVelocity = new(0, drag.Velocity),
                    SettlingGesture = true
                };
            }
            if (!Close() && release.HasValue)
                Input.LastMotion = initial;
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            Input.RequestedCapturePolicy = UiOwnedPopupCapturePolicy.Inherit;
            if (_position.IsRequestedOpen)
            {
                var requested = _position.Options.SecurePolicy switch
                {
                    Material3SheetSecurePolicy.SecureOn => UiOwnedPopupCapturePolicy.Exclude,
                    Material3SheetSecurePolicy.SecureOff => UiOwnedPopupCapturePolicy.Allow,
                    _ => UiOwnedPopupCapturePolicy.Inherit
                };
                Input.RequestedCapturePolicy = ui.ResolveOwnedCapturePolicy(requested, "a secure modal bottom sheet");
            }
            Options = Options with { MotionEnabled = !_position.MotionReduced(ui) };
            var wasOpening = IsOpening;
            using var tonal = ui.BeginSurfaceTonalScope(AddSurfaceElevation(ui, _position.Options.Surface?.TonalElevation ?? 0));
            base.RenderControl(ui);
            _position.Observe(ui, Input);
            if (wasOpening && Input.Open && !IsOpening)
                RequestRebuild();
        }

        internal override UiRect ArrangeOverlay(UiImmediateContext ui, UiRect viewport, UiRect bounds)
        {
            var metrics = GetDrawerMetrics();
            var padding = metrics.Padding + metrics.BorderWidth;
            var width = _position.Options.UseFullWidth ? viewport.Width : MathF.Min(viewport.Width, _position.Options.MaxWidth);
            var contentInsets = _position.Insets;
            var window = _position.WindowInsets ?? ModalSheetWindowInsets(ui);
            var (left, right) = HorizontalBodyInsets(window, width);
            var windowTop = MathF.Min(window.Top, viewport.Height);
            var windowBottom = MathF.Min(window.Bottom, viewport.Height);
            var innerWidth = MathF.Max(0, width - 2 * padding - left - right);
            Body.Configure(false, true, Options.ShowCloseButton, Options.CloseLabel, viewport.Height,
                rightToLeft: new UiControlContext(ui).RightToLeft, actionsStart: true, autoStackActions: true,
                metrics: metrics, showTitle: ShowHeaderTitle);
            UiVector2 measured;
            using (ui.BeginOverlayWindowInsets(window))
                measured = Body.MeasureConstrained(ui, new(innerWidth, innerWidth, 0, float.PositiveInfinity));
            var desiredHeight = (double)measured.Y + 2 * padding + contentInsets.Top + contentInsets.Bottom + windowBottom;
            // At the expanded anchor, either the sheet begins below the top inset or it fills the viewport.
            var expandedHeight = desiredHeight > viewport.Height - windowTop ? viewport.Height : (float)desiredHeight;
            return _position.Arrange(ui, viewport, width, expandedHeight, IsOpening);
        }

        internal override UiEdgeInsets GetOverlayBodyInsets(UiControlContext context, UiRect viewport, UiRect bounds, float slideY)
        {
            var window = _position.WindowInsets ?? ModalSheetWindowInsets(context.Immediate);
            var contentInsets = _position.Insets;
            var (left, right) = HorizontalBodyInsets(window, bounds.Width);
            var offset = bounds.Y - viewport.Y;
            var shownOffset = MathF.Max(0, offset + slideY);
            _consumedWindowInsets = window with { Top = MathF.Max(window.Top, shownOffset) };
            var windowTop = MathF.Min(window.Top, viewport.Height);
            var top = (float)Math.Min(bounds.Height, contentInsets.Top + (double)MathF.Max(0, windowTop - shownOffset));
            // A partially expanded sheet extends below the viewport. Keep its scrollable body above the obstruction.
            var windowBottom = MathF.Min(window.Bottom, viewport.Height);
            var belowViewport = windowBottom > 0 ? MathF.Max(0, MathF.Max(0, offset) + bounds.Height - viewport.Height) : 0;
            var bottom = (float)Math.Min(bounds.Height, (double)contentInsets.Bottom + windowBottom + belowViewport);
            return new(left, top, right, bottom);
        }

        private (float Left, float Right) HorizontalBodyInsets(UiEdgeInsets window, float width) =>
            ((float)Math.Min(width, (double)_position.Insets.Left + window.Left),
             (float)Math.Min(width, (double)_position.Insets.Right + window.Right));

        internal override bool ShouldCloseOnEscape() => _position.Options.DismissOnEscape && StepBackOrClose();
        internal override bool ShapeDefinesOverlayHitTarget => true;
        internal override UiWindowBarAppearance? WindowBars(UiColor color) => _position.Options.BarAppearance(color);
        internal override string? BackdropDismissLabel => Options.LightDismiss ? _position.Options.ScrimDismissLabel : null;
        internal override bool IsAdditionalDismissKey(UiKeyEvent key) => UiDrawerBackGesture.IsBackKey(key);
        internal override bool KeyboardBackTakesPriority => true;
        internal override bool ShouldCloseOnBack() => _position.Options.DismissOnBack && StepBackOrClose();
        private bool StepBackOrClose() => IsOpening ? _position.Options.AllowHidden : _position.StepBack();
        internal override UiDrawerBackMotion? PredictiveBackMotion => _position.Options.DismissOnBack &&
            (IsOpening ? _position.Options.AllowHidden : _position.CanStepBack)
            ? MaterialSheetMotion.PredictiveBack(_position.Options.AllowMouseBackGesture) : null;
        internal override UiAccessibilitySurfaceActions? SurfaceActions => IsOpening
            ? default(UiAccessibilitySurfaceActions) : _position.AccessibilityActions;
        internal override UiAccessibilityResult ApplySurfaceAction(UiAccessibilityAction action) => _position.ApplyAccessibilityAction(action);
        internal override UiRoundedSurfaceStyle? GetSurfaceStyle(UiControlContext context, UiRect bounds)
        {
            var style = ResolveSheetSurface(context, bounds, _position.Options.Surface, context.SurfaceTonalState, defaultShadow: 0,
                scrim: _position.Options.ScrimColor);
            return _position.Options.ShowScrim ? style : style with { Backdrop = default };
        }

        internal override IUiOverlayMotion GetOverlayMotion(UiControlContext context) =>
            Material3Theme.ModalSheetMotion(context.Theme);

        internal override UiVector2 OverlayClosedOffset(UiRect viewport, UiRect natural, UiVector2 fallback)
            => new(0, MathF.Max(0, viewport.Y + viewport.Height - natural.Y));

        internal override float OverlaySurfaceScaleY(UiRect viewport, UiRect bounds, UiVector2 translation)
        {
            var expandedTop = viewport.Y + viewport.Height - bounds.Height;
            var overflow = MathF.Max(0, expandedTop - (bounds.Y + translation.Y));
            return SheetSurfaceScale(bounds.Height, bounds.Height + overflow);
        }
    }

    private sealed class ModalSheetPosition : IMaterialSheetDrag
    {
        private readonly UiBinding<Material3SheetValue> _state;
        private readonly Material3SheetState? _observed;
        private readonly Action? _onDismiss;
        private readonly string _expandLabel;
        private readonly Material3SheetGestureThresholds _thresholds;
        private Material3SheetAnchors _anchors;
        private Material3SheetValue _target;
        private MaterialSheetMotion _motion;
        private float _visibleHeight;
        private UiRect _viewport;
        private float? _draggedHeight;
        private bool _dismissRequested;

        internal ModalSheetPosition(UiBinding<Material3SheetValue> state, Material3ModalBottomSheetOptions options,
            Action? onDismiss, string closeLabel, string expandLabel, UiWidget? dragHandle, Material3SheetState? observed)
        {
            _state = state;
            _observed = observed;
            _onDismiss = onDismiss;
            _expandLabel = expandLabel;
            _thresholds = options.GestureThresholds ?? Material3SheetGestureThresholds.Default;
            Options = options;
            Insets = options.ContentInsets?.ToLayoutInsets() ?? default;
            WindowInsets = options.WindowInsets?.ToLayoutInsets();
            CloseLabel = closeLabel;
            if (options.ShowDragHandle)
                Grip = new(this, options.SwipeEnabled, expandLabel, () => Commit(GripDestination), dragHandle);
        }

        internal void Attach(Action invalidate) => _observed?.Attach(invalidate);
        internal void Detach() => _observed?.Detach();

        internal Material3ModalBottomSheetOptions Options { get; }
        internal string CloseLabel { get; }
        internal UiEdgeInsets Insets { get; }
        internal UiEdgeInsets? WindowInsets { get; }
        internal SheetGrip? Grip { get; }
        internal Action<(float Top, float Velocity)?>? RequestClose { private get; set; }
        internal Action? Invalidate { private get; set; }
        internal bool IsRequestedOpen => _state.Value != Material3SheetValue.Hidden;
        internal bool CanStepBack => Options.AllowHidden || _anchors.StepDown(ActionAnchor) != ActionAnchor;
        public float CurrentHeight => _draggedHeight ?? _visibleHeight;
        public float ExpandedHeight => _anchors.ExpandedHeight;
        internal UiAccessibilitySurfaceActions AccessibilityActions =>
            _anchors.GetAccessibilityActions(ActionAnchor, Options.SwipeEnabled, CloseLabel);

        internal UiAccessibilityResult ApplyAccessibilityAction(UiAccessibilityAction action)
        {
            var target = Material3SheetAnchors.AccessibilityTarget(action);
            Commit(target);
            return _state.Value == target ? UiAccessibilityResult.Success : UiAccessibilityResult.InvalidOperation;
        }

        internal UiRect Arrange(UiImmediateContext ui, UiRect viewport, float width, float expandedHeight, bool opening)
        {
            _viewport = viewport;
            var anchors = Material3SheetAnchors.FromContent(viewport.Height, expandedHeight, Options.SkipPartiallyExpanded, Options.AllowHidden,
                deterministic: !Options.LegacyPartialAnchor);
            if (!Options.LegacyPartialAnchor && anchors.ShouldPromoteFrom(_anchors, _state.Value))
            {
                if (_observed is { } observed)
                    observed.PromoteToExpanded();
                else
                    _state.Value = Material3SheetValue.Expanded;
            }
            _anchors = anchors;
            _target = _anchors.Resolve(_state.Value);
            if (_draggedHeight is { } dragged)
                _draggedHeight = Math.Clamp(dragged, MinimumHeight, expandedHeight);
            var height = _draggedHeight ?? _motion.Update(ui, _anchors.HeightOf(_target), _target, MotionReduced(ui));
            _visibleHeight = Math.Clamp(height, 0, expandedHeight);
            if (Grip is not null)
            {
                var destination = GripDestination;
                Grip.CanChangeAnchor = !opening && destination != ActionAnchor;
                Grip.HasDragRange = !opening && MinimumHeight < expandedHeight;
                Grip.Label = destination switch
                {
                    Material3SheetValue.Hidden => CloseLabel,
                    Material3SheetValue.PartiallyExpanded => Options.CollapseLabel,
                    _ => _expandLabel
                };
            }
            return new(viewport.X + (viewport.Width - width) * .5f, viewport.Y + viewport.Height - MathF.Max(0, height),
                width, expandedHeight);
        }

        internal void Observe(UiImmediateContext ui, UiDrawerInputState input)
        {
            if (_observed is not { } state)
                return;
            if (input.Open)
            {
                var dragHeight = _draggedHeight;
                var target = dragHeight is { } height ? _anchors.Settle(height, 0, _thresholds) : _target;
                var offset = input.NaturalBounds.Y - _viewport.Y + input.LastMotion.Translation.Y;
                state.Observe(_anchors, target, offset, offset < _viewport.Height,
                    animating: !dragHeight.HasValue && (input.MotionNextAt.HasValue || !_motion.Settled),
                    dragging: dragHeight.HasValue);
            }
            else if (ui.SampleOverlayExitPlacement(input) is { } exit)
            {
                var offset = exit.Body.Y - _viewport.Y + exit.Translation.Y;
                state.Observe(_anchors, Material3SheetValue.Hidden, offset, offset < _viewport.Height, animating: true);
            }
        }

        public bool MotionReduced(UiImmediateContext ui)
            => Options.ReducedMotion || ui.HostPrefersReducedMotion || ui.ButtonTheme.ForcedColors.HasValue;

        internal bool StepBack()
        {
            var next = _anchors.StepDown(ActionAnchor);
            if (next == Material3SheetValue.Hidden)
                return Options.AllowHidden;
            Commit(next);
            return false;
        }

        internal Action? EndInteraction()
        {
            _draggedHeight = null;
            _motion = default;
            var notify = _dismissRequested;
            _dismissRequested = false;
            return _observed is not null || notify && _onDismiss is not null ? () => CompleteExit(notify) : null;
        }

        private void CompleteExit(bool notify)
        {
            if (IsRequestedOpen)
                return;
            _observed?.Observe(_anchors, Material3SheetValue.Hidden, _viewport.Height, visible: false, animating: false);
            if (notify)
                _onDismiss?.Invoke();
        }

        internal void Dismiss()
        {
            if (!Options.AllowHidden)
                return;
            _state.Value = Material3SheetValue.Hidden;
            _dismissRequested = _state.Value == Material3SheetValue.Hidden;
        }

        private float MinimumHeight => _anchors.HeightOf(_anchors.Minimum);

        private Material3SheetValue ActionAnchor => _motion.IsInitialized ? _anchors.Resolve(_motion.SettledAnchor) : _target;

        private Material3SheetValue GripDestination => ActionAnchor switch
        {
            Material3SheetValue.PartiallyExpanded => Material3SheetValue.Expanded,
            Material3SheetValue.Expanded when Options.AllowHidden => Material3SheetValue.Hidden,
            Material3SheetValue.Expanded => _anchors.StepDown(Material3SheetValue.Expanded),
            _ => _anchors.Resolve(Material3SheetValue.PartiallyExpanded)
        };

        private void Commit(Material3SheetValue value, (float Top, float Velocity)? release = null)
        {
            if (value == _target)
                return;
            if (value == Material3SheetValue.Hidden)
                RequestClose?.Invoke(release);
            else
            {
                _state.Value = value;
                Invalidate?.Invoke();
            }
        }

        public float MoveSheet(float delta)
        {
            var from = CurrentHeight;
            var to = Math.Clamp(from + delta, MinimumHeight, ExpandedHeight);
            if (from == to)
                return delta;
            _observed?.CancelTransition();
            _draggedHeight = to;
            Invalidate?.Invoke();
            return delta - (to - from);
        }

        public void EndDrag(bool released, float velocity)
        {
            if (!_draggedHeight.HasValue && (!released || velocity == 0 || _motion.Settled))
                return;
            var height = _draggedHeight ?? _visibleHeight;
            var releaseVelocity = released ? _anchors.DampenRelease(height, velocity, _thresholds) : 0;
            _motion.Release(height, releaseVelocity);
            _draggedHeight = null;
            if (released)
                Commit(_anchors.Settle(height, releaseVelocity, _thresholds),
                    (_viewport.Y + _viewport.Height - height, -releaseVelocity));
            Invalidate?.Invoke();
        }
    }
}
