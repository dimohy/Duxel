using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class RadioWidget(string label, UiBinding<bool> selected, Material3RadioButtonOptions options)
        : SelectionToggle<bool, RadioValue, RadioPresentation>(label, selected,
            (options ?? throw new ArgumentNullException(nameof(options))).Interaction)
    {
        private RadioIndicator _indicator;

        internal void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction input, bool selected)
        {
            _indicator.Paint(context, Indicator(context, bounds, layout), input, selected, Feedback, options.Colors);
            PaintSelectionLabel(context, text, textSize, bounds, layout, Material3Theme.Colors(context.Theme));
        }
    }

    // Standalone radios and groups share selection animation, color, ripple and focus.
    private struct RadioIndicator
    {
        private UiFloatSpringAnimation _dot;
        private MaterialColorTransition? _color;

        internal void Paint(UiControlContext context, UiRect indicator, UiButtonInteraction input,
            bool selected, SelectionFeedback feedback, Material3RadioButtonColors? custom = null)
        {
            ref readonly var palette = ref Material3Theme.Colors(context.Theme);
            var target = context.Theme.ForcedColors is { } forced
                ? !context.IsEnabled ? forced.GrayText : selected ? forced.Highlight : forced.CanvasText
                : context.IsEnabled
                    ? selected ? custom?.Selected ?? palette.Primary : custom?.Unselected ?? palette.OnSurfaceVariant ?? palette.OnSurface
                    : (selected ? custom?.DisabledSelected : custom?.DisabledUnselected) ??
                        Material3Theme.WithOpacity(palette.OnSurface, .38f);
            var center = SelectionCenter(indicator);
            var external = feedback.Update(context, input);
            var snap = SnapSelection(context);
            var ink = AnimateSelectionColor(ref _color, context, target, snap || !context.IsEnabled);
            var radius = selected ? 6f : 0f;
            if (context.IsPresentationPass)
            {
                var ui = context.Immediate;
                var now = ui.GetTime();
                radius = _dot.Advance(now, radius, snap,
                    Material3Theme.Spring(context.Theme, Material3SpringRole.FastSpatial));
                if (_dot.IsRunning)
                    ui.RequestFrameAt(now + 1d / 60);
            }
            context.Frame(indicator, default, ink, 10, 2);
            if (radius > 1)
                context.Circle(center, radius - 1, ink);
            feedback.Paint(context, indicator, 10, center, palette.OnSurface, input, external);
        }
    }

    private readonly struct RadioPresentation : IUiTogglePresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiAccessibilityRole AccessibilityRole => UiAccessibilityRole.RadioButton;
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
            => MeasureIndicator(context, textSize, hasLabel, 20, 20, ((RadioWidget)context.PaintOwner!).Feedback.Options.ReadOnly);
        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout.CenterContent(allocatedSize);
        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
            => ((RadioWidget)context.PaintOwner!).Paint(context, text, textSize, bounds, layout, interaction, value == true);
    }
}
