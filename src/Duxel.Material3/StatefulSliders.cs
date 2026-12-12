using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget Slider(Material3SliderState state, string label, Material3ValueLabel valueLabel = Material3ValueLabel.None,
        Material3SliderAppearance? appearance = null, Action? onValueChangeFinished = null)
        => StatefulSingleSlider(state, label, vertical: false, reversed: false, valueLabel, appearance, onValueChangeFinished, null);

    public static UiWidget Slider(Material3SliderState state, string label, Action<float> onValueChange,
        Material3ValueLabel valueLabel = Material3ValueLabel.None, Material3SliderAppearance? appearance = null,
        Action? onValueChangeFinished = null)
        => StatefulSingleSlider(state, label, vertical: false, reversed: false, valueLabel, appearance, onValueChangeFinished, onValueChange);

    public static UiWidget VerticalSlider(Material3SliderState state, string label,
        Material3ValueLabel valueLabel = Material3ValueLabel.None, bool topToBottom = true,
        Material3SliderAppearance? appearance = null, Action? onValueChangeFinished = null)
        => StatefulSingleSlider(state, label, vertical: true, reversed: topToBottom, valueLabel, appearance, onValueChangeFinished, null);

    public static UiWidget VerticalSlider(Material3SliderState state, string label, Action<float> onValueChange,
        Material3ValueLabel valueLabel = Material3ValueLabel.None, bool topToBottom = true,
        Material3SliderAppearance? appearance = null, Action? onValueChangeFinished = null)
        => StatefulSingleSlider(state, label, vertical: true, reversed: topToBottom, valueLabel, appearance, onValueChangeFinished, onValueChange);

    public static UiWidget RangeSlider(Material3RangeSliderState state, string label,
        Material3ValueLabel valueLabel = Material3ValueLabel.None, string lowerLabel = "Lower value", string upperLabel = "Upper value",
        Material3SliderAppearance? appearance = null, Action? onValueChangeFinished = null)
        => StatefulRange(state, label, valueLabel, lowerLabel, upperLabel, appearance, onValueChangeFinished, null);

    public static UiWidget RangeSlider(Material3RangeSliderState state, string label, Action<UiSliderRange> onValueChange,
        Material3ValueLabel valueLabel = Material3ValueLabel.None, string lowerLabel = "Lower value", string upperLabel = "Upper value",
        Material3SliderAppearance? appearance = null, Action? onValueChangeFinished = null)
        => StatefulRange(state, label, valueLabel, lowerLabel, upperLabel, appearance, onValueChangeFinished, onValueChange);

    private static UiWidget StatefulSingleSlider(Material3SliderState state, string label, bool vertical, bool reversed,
        Material3ValueLabel valueLabel, Material3SliderAppearance? appearance, Action? onValueChangeFinished, Action<float>? onValueChange)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateSlider(label, state.BindChanges(onValueChange), state.Minimum, state.Maximum, null, vertical, valueLabel,
            reversed, onValueChangeFinished, appearance, state);
    }

    private static UiWidget StatefulRange(Material3RangeSliderState state, string label, Material3ValueLabel valueLabel,
        string lowerLabel, string upperLabel, Material3SliderAppearance? appearance, Action? onValueChangeFinished,
        Action<UiSliderRange>? onValueChange)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateRangeSlider(label, state.BindChanges(onValueChange), state.Minimum, state.Maximum, null, valueLabel,
            lowerLabel, upperLabel, onValueChangeFinished, appearance, state);
    }

    private sealed class StatefulSlider : UiSlider<MaterialSliderBehavior, MaterialSliderPresentation>
    {
        private readonly Material3SliderState _state;
        private bool _pointerDragging;

        internal StatefulSlider(string label, UiBinding<float> value, Material3SliderState state, bool vertical, UiInteractionSource? source)
            : base(label, value, state.Minimum, state.Maximum)
        {
            _state = state;
            _state.Changed += RequestFrame;
            OnSliderLayout = layout => _state.ObserveLayout(this, layout, vertical);
            AttachInteractionSource(source ?? new UiInteractionSource(), UpdatePointerDrag);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var options = Options;
            var continuous = options.HasDiscreteTicks && !_state.ShouldAutoSnap;
            if (options.ContinuousKeyboardValues != continuous)
                Options = options with { ContinuousKeyboardValues = continuous };
            base.RenderControl(ui);
        }

        private void UpdatePointerDrag(UiInteraction local)
        {
            var dragging = (local & UiInteraction.Drag) != 0;
            if (dragging == _pointerDragging)
                return;
            _pointerDragging = dragging;
            _state.PointerDragChanged(dragging);
        }

        protected override void OnDispose()
        {
            _state.Changed -= RequestFrame;
            _state.ReleaseLayout(this);
            base.OnDispose();
        }
    }

    private sealed class StatefulRangeSlider : UiRangeSlider<MaterialSliderPresentation>
    {
        private readonly Material3RangeSliderState _state;

        internal StatefulRangeSlider(UiBinding<UiSliderRange> value, Material3RangeSliderState state, string lowerLabel, string upperLabel)
            : base(value, state.Options, lowerLabel, upperLabel)
        {
            _state = state;
            _state.Changed += RequestFrame;
        }

        protected override void OnDispose()
        {
            _state.Changed -= RequestFrame;
            base.OnDispose();
        }
    }
}
