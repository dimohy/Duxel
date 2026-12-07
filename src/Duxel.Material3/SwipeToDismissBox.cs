using Duxel.Core;

namespace Duxel.Material3;

public enum Material3SwipeToDismissValue { EndToStart = -1, Settled = 0, StartToEnd = 1 }

public static partial class Material
{
    /// <summary>Swipes the foreground in an allowed reading direction while exposing the background.</summary>
    public static UiWidget SwipeToDismissBox(UiWidget content, UiWidget background, UiBinding<Material3SwipeToDismissValue> value,
        string label, Action<Material3SwipeToDismissValue>? onDismiss = null, bool enableStartToEnd = true,
        bool enableEndToStart = true, bool gesturesEnabled = true, float positionalThreshold = 56, bool reducedMotion = false,
        UiBinding<float>? displacementFraction = null, string? keyHint = null,
        UiBinding<Material3SwipeToDismissValue>? settledValue = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!float.IsFinite(positionalThreshold) || positionalThreshold <= 0)
            throw new ArgumentOutOfRangeException(nameof(positionalThreshold));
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

    private sealed class DismissViewport(string label, UiWidget content, UiWidget background,
        UiBinding<Material3SwipeToDismissValue> value, Action<Material3SwipeToDismissValue>? onDismiss,
        bool allowStart, bool allowEnd, bool gestures, float threshold, bool reducedMotion,
        UiBinding<float>? displacement, string? hint, UiBinding<Material3SwipeToDismissValue>? settledValue)
        : UiDragViewport(label, [content, background], horizontal: true, coalesceMoves: true)
    {
        private static readonly UiTransitionOptions SettleMotion = new(.3) { Curve = new(.4, 0, .2, 1) };
        private UiFloatTransition _motion;
        private Material3SwipeToDismissValue _settled;
        private float _current, _pressOffset;
        private bool _dragging, _settling;

        private Material3SwipeToDismissValue Target => value.Value switch
        {
            Material3SwipeToDismissValue.StartToEnd when allowStart => Material3SwipeToDismissValue.StartToEnd,
            Material3SwipeToDismissValue.EndToStart when allowEnd => Material3SwipeToDismissValue.EndToStart,
            _ => Material3SwipeToDismissValue.Settled
        };

        protected override bool DragEnabled => gestures && (allowStart || allowEnd) &&
            _settled == Material3SwipeToDismissValue.Settled && (_settling || Target == Material3SwipeToDismissValue.Settled);
        protected override bool StartDragOnPress => _settling;
        protected override bool KeyboardEnabled => gestures && (allowStart || allowEnd);
        protected override string? KeyHint => hint;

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
                if (_settling && Target != Material3SwipeToDismissValue.Settled)
                    value.Value = Material3SwipeToDismissValue.Settled;
                _settling = false;
            }
            var offset = _pressOffset + Logical(drag.Total, rtl);
            if (bounds.Width > 0)
                _current = Math.Clamp(offset, allowEnd ? -bounds.Width : 0, allowStart ? bounds.Width : 0);
            _dragging = drag.Phase is UiDragPhase.Started or UiDragPhase.Moved;
            if (!_dragging)
                _motion.Reset(_current);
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

            var crossedThreshold = (movingOutward ? distance : width - distance) >= threshold;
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
            var direction = Target;
            var target = (int)direction * bounds.Width;
            if (!_dragging)
            {
                _current = ui.AnimateFloat(ref _motion, target,
                    SettleMotion with { ReducedMotion = reducedMotion || ui.HostPrefersReducedMotion });
                _settling = _current != target;
            }
            var physical = Logical(_current, context.RightToLeft);
            if (displacement is not null)
            {
                var progress = bounds.Width == 0 ? 0 : Math.Clamp(_current / bounds.Width, -1, 1);
                if (displacement.Value != progress)
                    displacement.Value = progress;
            }
            if (_current != 0)
            {
                var backgroundHeight = MathF.Max(bounds.Height, MeasureCard(context, background).Y);
                RenderChild(ui, 1, bounds with { Height = backgroundHeight }, bounds, blockPointer: _dragging || _current != target);
            }
            if (MathF.Abs(physical) < bounds.Width)
            {
                var foregroundHeight = MathF.Max(bounds.Height, MeasureCard(context, content).Y);
                RenderChild(ui, 0, bounds with { X = bounds.X + physical, Height = foregroundHeight }, bounds,
                    blockPointer: _dragging || _current != 0);
            }

            if (!_dragging && !_settling)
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
