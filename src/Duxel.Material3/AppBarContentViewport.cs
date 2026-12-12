using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class AppBarContentViewport(UiScrollView scroll, AppBarScrollState state, bool allowMouse,
        UiBinding<float>? position)
        : UiDragViewport("App bar content", [scroll], horizontal: false)
    {
        private readonly UiVerticalScrollRoute _route = new(scroll);
        private UiVerticalScrollFling _fling;
        private float? _lastPosition;

        protected override bool DragEnabled => true;
        protected override bool KeyboardEnabled => false;
        protected override bool CanRetainMeasurement => ChildrenRetainMeasurement;
        protected override bool AcceptsPointerPress(bool touchContact) => touchContact || allowMouse;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            state.ObserveTouchExploration(context.Immediate);
            return context.MeasureConstrained(scroll, context.LayoutConstraints);
        }

        protected override void OnDragPointerPressed()
        {
            _fling = default;
            state.BeginContentDrag();
        }

        protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft)
        {
            if (drag.Phase != UiDragPhase.Cancelled && drag.Delta != 0)
                _route.Scroll(-drag.Delta);
            if (drag.Phase is not (UiDragPhase.Released or UiDragPhase.Cancelled))
                return;

            _fling = _route.FinishDrag(drag.Phase, -drag.Velocity, state.ReducedMotion);
        }

        protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
        {
            if (position is { } binding)
            {
                var requested = binding.Value;
                if (!float.IsFinite(requested) || requested < 0)
                    throw new ArgumentOutOfRangeException(nameof(position), "A scroll position must be finite and nonnegative.");
                if (requested != _lastPosition && requested != scroll.Offset.Y)
                {
                    _fling = default;
                    scroll.Offset = scroll.Offset with { Y = requested };
                }
            }
            if (_fling.IsActive)
                _fling.Advance(ui, _route, state.ReducedMotion, out _);
            using var route = _route.Track(ui, bounds, AcceptsPointerPress(ui.IsTouchContact));
            RenderChild(ui, 0, bounds, bounds);
            if (position is { } current)
            {
                _lastPosition = scroll.Offset.Y;
                if (current.Value != _lastPosition)
                    current.Value = _lastPosition.Value;
            }
        }
    }
}
