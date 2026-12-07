using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Positions and dismissal behavior of a state-bound modal bottom sheet.</summary>
[UiDslOptions]
public sealed record Material3ModalBottomSheetOptions(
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

    /// <summary>Also accepts mouse input for the edge back gesture.</summary>
    [UiDslOptions] public bool AllowMouseBackGesture { get; init; }

    /// <summary>Overrides the default top and bottom window obstructions with explicit distances from the viewport edges.</summary>
    [UiDslOptions] public Material3SheetContentInsets? WindowInsets { get; init; }
}

public static partial class Material
{
    /// <summary>Shows a modal sheet in the requested position with a content-measured expanded height.</summary>
    /// <remarks>On user dismissal, <c>onDismiss</c> runs after the exit transition. Reopening the sheet cancels that notification.</remarks>
    public static UiWidget ModalBottomSheet(string title, UiBinding<Material3SheetValue> state, UiWidget content,
        Material3ModalBottomSheetOptions? options = null, Action? onDismiss = null,
        string closeLabel = "Close", string expandLabel = "Expand sheet", UiWidget? dragHandle = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(closeLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(expandLabel);
        options ??= new();
        ValidateSheetSurface(options.Surface);
        ValidateSheetGrip(options.ShowDragHandle, dragHandle);
        if (!float.IsFinite(options.MaxWidth) || options.MaxWidth <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "The sheet width must be finite and positive.");
        return new AnchoredModalSheet(title, content, new(state, options, onDismiss, closeLabel, expandLabel, dragHandle));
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
        private UiEdgeInsets _bodyInsets;
        private Material3ExpressiveMotion? _customMotion;
        private MaterialModalSheetMotion? _customOverlay;
        internal override UiEdgeInsets GetBodyInsets(UiControlContext context) => _bodyInsets;

        internal AnchoredModalSheet(string title, UiWidget content, ModalSheetPosition position)
            : base(new UiDrawerHeader(title) { Navigation = position.Grip is { } grip ? Dux.Center(grip) : null }, content,
                null, new UiDrawerOptions(Position: UiDrawerPosition.Bottom, LightDismiss: position.Options.DismissOnOutside,
                    ShowCloseButton: position.Grip is null, CloseLabel: position.CloseLabel, StickyHeaderFooter: false,
                    MotionEnabled: !position.Options.ReducedMotion),
                UiWidgetIdentity.Instance, UiDrawerType.Overlay, scroll => new MaterialSheetViewport(position, scroll, position.Options.SwipeEnabled))
        {
            _position = position;
            position.RequestClose = () => Close();
            position.Invalidate = RequestRebuild;
            Open = new(() => position.IsRequestedOpen, visible => { if (!visible) position.Dismiss(); });
            OpenChanged = visible =>
            {
                if (!visible && position.EndInteraction() is { } onCompleted &&
                    Input.Context?.TrySetOverlayExitCompletion(Input, onCompleted) != true)
                    onCompleted();
            };
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            Options = Options with { MotionEnabled = !_position.MotionReduced(ui) };
            using var tonal = ui.BeginSurfaceTonalScope(AddSurfaceElevation(ui, _position.Options.Surface?.TonalElevation ?? 0));
            base.RenderControl(ui);
        }

        internal override UiRect ArrangeOverlay(UiImmediateContext ui, UiRect viewport, UiRect bounds)
        {
            var metrics = BottomSheetPresentation.Metrics;
            var padding = metrics.Padding + metrics.BorderWidth;
            var width = MathF.Min(viewport.Width, _position.Options.MaxWidth);
            var contentInsets = _position.Insets;
            var safeDrawing = ui.WindowInsets.SafeDrawing;
            var window = _position.WindowInsets ?? new UiEdgeInsets(0, safeDrawing.Top, 0, safeDrawing.Bottom);
            var left = (float)Math.Min(width, (double)contentInsets.Left + window.Left);
            var right = (float)Math.Min(width, (double)contentInsets.Right + window.Right);
            var windowTop = MathF.Min(window.Top, viewport.Height);
            var windowBottom = MathF.Min(window.Bottom, viewport.Height);
            var innerWidth = MathF.Max(0, width - 2 * padding - left - right);
            Body.Configure(false, true, Options.ShowCloseButton, Options.CloseLabel, viewport.Height,
                rightToLeft: new UiControlContext(ui).RightToLeft, actionsStart: true, autoStackActions: true);
            var measured = Body.MeasureConstrained(ui, new(innerWidth, innerWidth, 0, float.PositiveInfinity));
            var desiredHeight = (double)measured.Y + 2 * padding + contentInsets.Top + contentInsets.Bottom + windowBottom;
            // At the expanded anchor, either the sheet begins below the top inset or it fills the viewport.
            var expandedHeight = desiredHeight > viewport.Height - windowTop ? viewport.Height : (float)desiredHeight;
            var surface = _position.Arrange(ui, viewport, width, expandedHeight);
            var offset = MathF.Max(0, surface.Y - viewport.Y);
            var top = (float)Math.Min(expandedHeight, contentInsets.Top + (double)MathF.Max(0, windowTop - offset));
            // A partially expanded sheet extends below the viewport. Keep its scrollable body above the obstruction.
            var belowViewport = windowBottom > 0 ? MathF.Max(0, offset + expandedHeight - viewport.Height) : 0;
            var bottom = (float)Math.Min(expandedHeight, (double)contentInsets.Bottom + windowBottom + belowViewport);
            _bodyInsets = new(left, top, right, bottom);
            return surface;
        }

        internal override bool ShouldCloseOnEscape() => _position.Options.DismissOnEscape && _position.StepBack();
        internal override bool IsAdditionalDismissKey(UiKeyEvent key) => _position.Options.DismissOnBack && UiDrawerBackGesture.IsBackKey(key);
        internal override bool ShouldCloseOnBack() => _position.StepBack();
        internal override UiDrawerBackMotion? PredictiveBackMotion => _position.Options.DismissOnBack
            ? new(0, 48, 24, _position.Options.AllowMouseBackGesture) : null;
        internal override UiAccessibilitySurfaceActions? SurfaceActions => _position.AccessibilityActions;
        internal override UiAccessibilityResult ApplySurfaceAction(UiAccessibilityAction action) => _position.ApplyAccessibilityAction(action);
        internal override UiRoundedSurfaceStyle? GetSurfaceStyle(UiControlContext context, UiRect bounds)
            => ResolveSheetSurface(context, _position.Options.Surface, context.SurfaceTonalState, defaultShadow: 0,
                scrim: _position.Options.ScrimColor);

        internal override IUiOverlayMotion GetOverlayMotion(UiControlContext context)
        {
            if (Material3Theme.CustomSheetMotion(context.Theme) is not { } custom)
                return Material3Theme.IsExpressive(context.Theme) ? MaterialModalSheetMotion.Expressive : MaterialModalSheetMotion.Standard;
            if (_customMotion != custom)
            {
                _customMotion = custom;
                _customOverlay = new(true, custom);
            }
            return _customOverlay!;
        }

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
        private readonly Action? _onDismiss;
        private readonly string _expandLabel;
        private Material3SheetAnchors _anchors;
        private Material3SheetValue _target;
        private MaterialSheetMotion _motion;
        private float _visibleHeight;
        private float? _draggedHeight;
        private bool _dismissRequested;

        internal ModalSheetPosition(UiBinding<Material3SheetValue> state, Material3ModalBottomSheetOptions options,
            Action? onDismiss, string closeLabel, string expandLabel, UiWidget? dragHandle)
        {
            _state = state;
            _onDismiss = onDismiss;
            _expandLabel = expandLabel;
            Options = options;
            Insets = options.ContentInsets?.ToLayoutInsets() ?? default;
            WindowInsets = options.WindowInsets?.ToLayoutInsets();
            CloseLabel = closeLabel;
            if (options.ShowDragHandle)
                Grip = new(this, options.SwipeEnabled, expandLabel, () => Commit(_target == Material3SheetValue.PartiallyExpanded
                    ? Material3SheetValue.Expanded : Material3SheetValue.Hidden), dragHandle);
        }

        internal Material3ModalBottomSheetOptions Options { get; }
        internal string CloseLabel { get; }
        internal UiEdgeInsets Insets { get; }
        internal UiEdgeInsets? WindowInsets { get; }
        internal SheetGrip? Grip { get; }
        internal Action? RequestClose { private get; set; }
        internal Action? Invalidate { private get; set; }
        internal bool IsRequestedOpen => _state.Value != Material3SheetValue.Hidden;
        public float CurrentHeight => _draggedHeight ?? _visibleHeight;
        public float ExpandedHeight => _anchors.ExpandedHeight;
        internal UiAccessibilitySurfaceActions AccessibilityActions =>
            _anchors.GetAccessibilityActions(_target, Options.SwipeEnabled, CloseLabel);

        internal UiAccessibilityResult ApplyAccessibilityAction(UiAccessibilityAction action)
        {
            var target = Material3SheetAnchors.AccessibilityTarget(action);
            Commit(target);
            return _state.Value == target ? UiAccessibilityResult.Success : UiAccessibilityResult.InvalidOperation;
        }

        internal UiRect Arrange(UiImmediateContext ui, UiRect viewport, float width, float expandedHeight)
        {
            var half = viewport.Height * .5f;
            var partial = !Options.SkipPartiallyExpanded && expandedHeight > half ? half : (float?)null;
            _anchors = new(expandedHeight, partial, HasHidden: true);
            _target = _anchors.Resolve(_state.Value);
            if (_draggedHeight is { } dragged)
                _draggedHeight = Math.Clamp(dragged, 0, expandedHeight);
            var height = _draggedHeight ?? _motion.Update(ui, _anchors.HeightOf(_target), _target, MotionReduced(ui));
            _visibleHeight = Math.Clamp(height, 0, expandedHeight);
            if (Grip is not null)
                Grip.Label = _target == Material3SheetValue.PartiallyExpanded ? _expandLabel : CloseLabel;
            return new(viewport.X + (viewport.Width - width) * .5f, viewport.Y + viewport.Height - MathF.Max(0, height),
                width, expandedHeight);
        }

        public bool MotionReduced(UiImmediateContext ui)
            => Options.ReducedMotion || ui.HostPrefersReducedMotion || ui.ButtonTheme.ForcedColors.HasValue;

        internal bool StepBack()
        {
            if (_target != Material3SheetValue.Expanded || !_anchors.PartialHeight.HasValue)
                return true;
            Commit(Material3SheetValue.PartiallyExpanded);
            return false;
        }

        internal Action? EndInteraction()
        {
            _draggedHeight = null;
            _motion = default;
            var notify = _dismissRequested;
            _dismissRequested = false;
            return notify && _onDismiss is not null ? NotifyDismissed : null;
        }

        private void NotifyDismissed()
        {
            if (!IsRequestedOpen)
                _onDismiss?.Invoke();
        }

        internal void Dismiss()
        {
            _state.Value = Material3SheetValue.Hidden;
            _dismissRequested = _state.Value == Material3SheetValue.Hidden;
        }

        private void Commit(Material3SheetValue value)
        {
            if (value == _target)
                return;
            if (value == Material3SheetValue.Hidden)
                RequestClose?.Invoke();
            else
            {
                _state.Value = value;
                Invalidate?.Invoke();
            }
        }

        public float MoveSheet(float delta)
        {
            var from = CurrentHeight;
            var to = Math.Clamp(from + delta, 0, ExpandedHeight);
            if (from == to)
                return delta;
            _draggedHeight = to;
            Invalidate?.Invoke();
            return delta - (to - from);
        }

        public void EndDrag(bool released, float velocity)
        {
            if (_draggedHeight is not { } height)
                return;
            _motion.Release(height, released ? velocity : 0);
            _draggedHeight = null;
            if (released)
                Commit(_anchors.Settle(_target, height, velocity));
            Invalidate?.Invoke();
        }

        public void SettleFromContent(float velocity)
        {
            if (_draggedHeight is null && velocity < -Material3SheetAnchors.VelocityThreshold)
                Commit(_anchors.StepDown(_target));
            EndDrag(released: true, velocity);
        }
    }
}
