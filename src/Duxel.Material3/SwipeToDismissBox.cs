using Duxel.Core;

namespace Duxel.Material3;

public enum Material3SwipeToDismissValue { EndToStart = -1, Settled = 0, StartToEnd = 1 }

public static partial class Material
{
    /// <summary>Swipes one card and gives its owner access to the current anchors and transition commands.</summary>
    public static UiWidget SwipeToDismissBox(UiWidget content, UiWidget background, Material3SwipeToDismissBoxState state,
        string label, Action? onDismiss = null, bool enableStartToEnd = true, bool enableEndToStart = true,
        bool gesturesEnabled = true, float positionalThreshold = 56, bool reducedMotion = false,
        UiBinding<float>? displacementFraction = null, string? keyHint = null,
        string dismissActionLabel = "Dismiss", string restoreActionLabel = "Restore")
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(dismissActionLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(restoreActionLabel);
        ValidateSwipeThreshold(positionalThreshold);
        state.EnsureAvailable();
        var viewport = new DismissViewport(label, content, background, state.Binding,
            onDismiss is null ? null : _ => onDismiss(), enableStartToEnd, enableEndToStart, gesturesEnabled,
            positionalThreshold, reducedMotion, displacementFraction, keyHint, null, state, dismissActionLabel, restoreActionLabel);
        state.Attach(viewport.RequestFrame, enableStartToEnd, enableEndToStart);
        return viewport;
    }

    /// <summary>Swipes the foreground in an allowed reading direction while exposing the background.</summary>
    public static UiWidget SwipeToDismissBox(UiWidget content, UiWidget background, UiBinding<Material3SwipeToDismissValue> value,
        string label, Action<Material3SwipeToDismissValue>? onDismiss = null, bool enableStartToEnd = true,
        bool enableEndToStart = true, bool gesturesEnabled = true, float positionalThreshold = 56, bool reducedMotion = false,
        UiBinding<float>? displacementFraction = null, string? keyHint = null,
        UiBinding<Material3SwipeToDismissValue>? settledValue = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        ValidateSwipeThreshold(positionalThreshold);
        if (ReferenceEquals(value, settledValue))
            throw new ArgumentException("The requested and settled anchors need separate bindings.", nameof(settledValue));
        return new DismissViewport(label, content, background, value, onDismiss, enableStartToEnd, enableEndToStart,
            gesturesEnabled, positionalThreshold, reducedMotion, displacementFraction, keyHint, settledValue);
    }

    /// <summary>Integer binding for YAML. Settled is 0, StartToEnd is 1, and EndToStart is -1.</summary>
    public static UiWidget SwipeToDismissBox(UiWidget content, UiWidget background, UiBinding<int> value, string label,
        Action? onDismiss = null, bool enableStartToEnd = true, bool enableEndToStart = true, bool gesturesEnabled = true,
        float positionalThreshold = 56, bool reducedMotion = false, UiBinding<float>? displacementFraction = null,
        string? keyHint = null, UiBinding<int>? settledValue = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (ReferenceEquals(value, settledValue))
            throw new ArgumentException("The requested and settled anchors need separate bindings.", nameof(settledValue));
        return SwipeToDismissBox(content, background, BindAnchor(value),
            label, onDismiss is null ? null : _ => onDismiss(), enableStartToEnd, enableEndToStart, gesturesEnabled,
            positionalThreshold, reducedMotion, displacementFraction, keyHint, settledValue is null ? null : BindAnchor(settledValue));
    }

    private static UiBinding<Material3SwipeToDismissValue> BindAnchor(UiBinding<int> value)
        => new(() => (Material3SwipeToDismissValue)value.Value, next => value.Value = (int)next);

    private static void ValidateSwipeThreshold(float positionalThreshold)
    {
        if (!float.IsFinite(positionalThreshold) || positionalThreshold <= 0)
            throw new ArgumentOutOfRangeException(nameof(positionalThreshold));
    }

    private sealed class DismissViewport(string label, UiWidget content, UiWidget background,
        UiBinding<Material3SwipeToDismissValue> value, Action<Material3SwipeToDismissValue>? onDismiss,
        bool allowStart, bool allowEnd, bool gestures, float threshold, bool reducedMotion,
        UiBinding<float>? displacement, string? hint, UiBinding<Material3SwipeToDismissValue>? settledValue,
        Material3SwipeToDismissBoxState? state = null, string? dismissActionLabel = null, string? restoreActionLabel = null)
        : UiDragViewport(label, [content, background], horizontal: true, coalesceMoves: true)
    {
        private static readonly UiTransitionOptions SettleMotion = new(.3) { Curve = new(.4, 0, .2, 1) };
        private UiFloatTransition _motion;
        private Material3SwipeToDismissValue _settled;
        private float _current, _pressOffset, _viewportWidth;
        private bool _dragging, _settling;

        private Material3SwipeToDismissValue Target => value.Value switch
        {
            Material3SwipeToDismissValue.StartToEnd when allowStart => Material3SwipeToDismissValue.StartToEnd,
            Material3SwipeToDismissValue.EndToStart when allowEnd => Material3SwipeToDismissValue.EndToStart,
            _ => Material3SwipeToDismissValue.Settled
        };

        protected override bool DragEnabled => gestures && (allowStart || allowEnd) &&
            _settled == Material3SwipeToDismissValue.Settled && (StartDragOnPress || Target == Material3SwipeToDismissValue.Settled);
        protected override bool StartDragOnPress => _settling || state?.IsPaused == true;
        protected override bool KeyboardEnabled => gestures && (allowStart || allowEnd);
        protected override string? KeyHint => hint;
        protected override bool UpdateWhenClipped => state is not null && (_settling || state.HasPendingCommand);
        protected override string? AccessibilityInvokeLabel => !KeyboardEnabled || _dragging || _settling || state?.HasPendingCommand == true
            ? null : Target == Material3SwipeToDismissValue.Settled ? dismissActionLabel : restoreActionLabel;

        protected override void OnAccessibilityInvoke()
        {
            value.Value = Target == Material3SwipeToDismissValue.Settled
                ? allowStart ? Material3SwipeToDismissValue.StartToEnd : Material3SwipeToDismissValue.EndToStart
                : Material3SwipeToDismissValue.Settled;
        }

        protected override void OnDispose()
        {
            state?.Detach();
            base.OnDispose();
        }

        protected override UiVector2 MeasureContent(UiControlContext context) => context.ConstrainToLayout(MeasureCard(context, content));

        private static UiVector2 MeasureCard(UiControlContext context, UiWidget card)
            => context.MeasureConstrained(card, context.LayoutConstraints with { MinHeight = 0, MaxHeight = float.PositiveInfinity });

        protected override bool CanStartDrag(float movement, bool rightToLeft)
            => Logical(movement, rightToLeft) > 0 ? allowStart : allowEnd;

        protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rtl)
        {
            if (drag.Phase == UiDragPhase.Started)
            {
                _pressOffset = _current;
                var interrupted = StartDragOnPress;
                state?.BeginDrag();
                if (interrupted && Target != Material3SwipeToDismissValue.Settled)
                    value.Value = Material3SwipeToDismissValue.Settled;
                _settling = false;
            }
            var offset = _pressOffset + Logical(drag.Total, rtl);
            if (bounds.Width > 0)
                _current = Math.Clamp(offset, allowEnd ? -bounds.Width : 0, allowStart ? bounds.Width : 0);
            _dragging = drag.Phase is UiDragPhase.Started or UiDragPhase.Moved;
            if (!_dragging)
            {
                state?.EndDrag();
                _motion.Reset(_current);
            }
            if (drag.Phase == UiDragPhase.Released)
            {
                var anchor = ReleaseAnchor(_current, Logical(drag.Velocity, rtl), bounds.Width);
                if (value.Value != anchor)
                    value.Value = anchor;
            }
        }

        private Material3SwipeToDismissValue ReleaseAnchor(float offset, float velocity, float width)
        {
            if (width <= 0 || offset == 0)
                return Material3SwipeToDismissValue.Settled;

            var side = offset > 0 ? Material3SwipeToDismissValue.StartToEnd : Material3SwipeToDismissValue.EndToStart;
            var distance = MathF.Abs(offset);
            if (distance >= width)
                return side;
            if (velocity == 0)
                return distance >= width / 2 ? side : Material3SwipeToDismissValue.Settled;

            var movingOutward = MathF.Sign(offset) == MathF.Sign(velocity);
            if (MathF.Abs(velocity) >= 125)
                return movingOutward ? side : Material3SwipeToDismissValue.Settled;

            var positionThreshold = state?.PositionalThreshold?.Invoke(width) ?? threshold;
            ValidateSwipeThreshold(positionThreshold);
            var crossedThreshold = (movingOutward ? distance : width - distance) >= positionThreshold;
            return movingOutward == crossedThreshold ? side : Material3SwipeToDismissValue.Settled;
        }

        protected override void OnKeyboard(UiImmediateContext ui, UiRect bounds, bool rtl)
        {
            if (ui.IsKeyPressed(UiKey.Escape, repeat: false) && Target != Material3SwipeToDismissValue.Settled)
                value.Value = Material3SwipeToDismissValue.Settled;
            else if (DragEnabled && ui.GetKeyModifiers() == KeyModifiers.None)
            {
                if (allowStart && ui.IsKeyPressed(rtl ? UiKey.LeftArrow : UiKey.RightArrow, repeat: false))
                    value.Value = Material3SwipeToDismissValue.StartToEnd;
                else if (allowEnd && ui.IsKeyPressed(rtl ? UiKey.RightArrow : UiKey.LeftArrow, repeat: false))
                    value.Value = Material3SwipeToDismissValue.EndToStart;
            }
        }

        protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
        {
            if (bounds.Width <= 0)
                return;
            var snap = state?.ReadSnapRequest() == true;
            var paused = state?.IsPaused == true;
            var direction = Target;
            var target = (int)direction * bounds.Width;
            if (_viewportWidth != bounds.Width)
            {
                if (!_dragging && !_settling && !paused)
                {
                    var previousAnchor = _viewportWidth == 0 ? state?.SettledValue ?? direction : _settled;
                    _motion.Reset((int)previousAnchor * bounds.Width);
                }
                _viewportWidth = bounds.Width;
            }
            if (!_dragging)
            {
                if (paused)
                    _motion.Reset(_current);
                else
                    _current = ui.AnimateFloat(ref _motion, target,
                        SettleMotion with { ReducedMotion = snap || reducedMotion || ui.HostPrefersReducedMotion });
                _settling = !paused && _current != target;
            }
            state?.Observe(_current, bounds.Width, direction, _dragging, _settling);
            var physical = Logical(_current, context.RightToLeft);
            if (displacement is not null)
            {
                var progress = Math.Clamp(_current / bounds.Width, -1, 1);
                if (displacement.Value != progress)
                    displacement.Value = progress;
            }
            var foregroundVisible = MathF.Abs(physical) < bounds.Width;
            if (foregroundVisible || _dragging || _settling || paused)
                ui.RenderLayoutDecoration(background, bounds, clipOverflow: true);
            else
                ui.RenderClippedLayoutChild(background, bounds, bounds);

            if (foregroundVisible)
            {
                var foregroundHeight = MathF.Max(bounds.Height, MeasureCard(context, content).Y);
                RenderChild(ui, 0, bounds with { X = bounds.X + physical, Height = foregroundHeight }, bounds,
                    blockPointer: _dragging || _current != 0);
            }

            if (!_dragging && !_settling && !paused)
            {
                var changed = direction != _settled;
                _settled = direction;
                if (settledValue is not null && settledValue.Value != direction)
                    settledValue.Value = direction;
                if (changed && direction != Material3SwipeToDismissValue.Settled)
                    onDismiss?.Invoke(direction);
            }
        }

        private static float Logical(float delta, bool rightToLeft) => rightToLeft ? -delta : delta;
    }
}
