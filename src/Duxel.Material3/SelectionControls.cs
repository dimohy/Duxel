using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget Switch(string label, UiBinding<bool> value, bool reducedMotion = false)
        => new UiToggle<bool, UiBooleanToggleValue, UiSpaceButtonBehavior, SwitchPresentation>(label, value)
        {
            ReducedMotion = reducedMotion,
        };

    public static UiWidget Checkbox(string label, UiBinding<bool> value)
        => new UiToggle<bool, UiBooleanToggleValue, UiSpaceButtonBehavior, CheckPresentation>(label, value);

    public static UiWidget TriStateCheckbox(string label, UiBinding<bool?> value)
        => new UiToggle<bool?, UiNullableToggleValue, UiSpaceButtonBehavior, CheckPresentation>(label, value);

    public static UiWidget TriStateCheckbox(string label, UiBinding<int> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return TriStateCheckbox(label, new UiBinding<bool?>(() => value.Value switch
        {
            0 => false,
            1 => true,
            2 => null,
            _ => throw new ArgumentOutOfRangeException(nameof(value), "Expected 0 (off), 1 (on), or 2 (mixed)."),
        }, checkedValue => value.Value = checkedValue.HasValue ? checkedValue.Value ? 1 : 0 : 2));
    }

    public static UiWidget RadioButton(string label, UiBinding<bool> selected)
        => new UiToggle<bool, RadioValue, UiSpaceButtonBehavior, RadioPresentation>(label, selected);

    private readonly struct RadioValue : IUiToggleValue<bool>
    {
        public static bool? Checked(bool value) => value;
        public static bool Activate(bool value) => true;
    }

    private readonly struct CheckPresentation : IUiTogglePresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
            => MeasureIndicator(textSize, hasLabel, 18, 18);

        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout.CenterContent(allocatedSize);

        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
        {
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var selected = value != false;
            var (ink, label) = SelectionInk(context, colors, selected);
            var indicator = Indicator(context, bounds, layout);
            StateLayer(context, indicator, interaction, ink);
            context.Frame(indicator, selected ? ink : default, ink, 2, selected ? 0 : 2);
            if (selected)
            {
                var mark = theme.ForcedColors?.HighlightText ?? colors.OnPrimary;
                var x = indicator.X;
                var y = indicator.Y;
                if (value == true)
                {
                    context.Line(new(x + 4, y + 9), new(x + 7.5f, y + 12.5f), mark, 2);
                    context.Line(new(x + 7.5f, y + 12.5f), new(x + 14, y + 6), mark, 2);
                }
                else
                    context.Line(new(x + 4, y + 9), new(x + 14, y + 9), mark, 2);
            }
            PaintSelectionLabel(context, text, textSize, bounds, layout, label, interaction);
        }
    }

    private readonly struct RadioPresentation : IUiTogglePresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiAccessibilityRole AccessibilityRole => UiAccessibilityRole.RadioButton;
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
            => MeasureIndicator(textSize, hasLabel, 20, 20);

        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout.CenterContent(allocatedSize);

        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
        {
            ref readonly var colors = ref Material3Theme.Colors(context.Theme);
            var (ink, label) = SelectionInk(context, colors, value == true);
            var indicator = Indicator(context, bounds, layout);
            StateLayer(context, indicator, interaction, ink);
            context.Frame(indicator, default, ink, 10, 2);
            var progress = context.AnimateSelection(value == true);
            if (progress > 0)
                context.Circle(new(indicator.X + 10, indicator.Y + 10), 5 * progress, ink);
            PaintSelectionLabel(context, text, textSize, bounds, layout, label, interaction);
        }
    }

    private readonly struct SwitchPresentation : IUiTogglePresentation
    {
        public static bool CanRetainMeasurement => true;
        public static UiAccessibilityRole AccessibilityRole => UiAccessibilityRole.Switch;
        public static UiToggleLayout Measure(UiControlContext context, UiVector2 textSize, bool hasLabel)
            => MeasureIndicator(textSize, hasLabel, 52, 32);

        public static UiToggleLayout Arrange(UiControlContext context, UiToggleLayout layout, UiVector2 allocatedSize)
            => layout.CenterContent(allocatedSize);

        public static void Paint(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
            UiToggleLayout layout, UiButtonInteraction interaction, bool? value)
        {
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var selected = value == true;
            var (ink, label) = SelectionInk(context, colors, selected);
            var track = Indicator(context, bounds, layout);
            var progress = context.AnimateSelection(selected);
            var trackFill = theme.ForcedColors?.ButtonFace ?? colors.SurfaceContainerHighest ?? colors.SurfaceContainer;
            var handle = colors.Outline;
            if (theme.ForcedColors is { } forced)
            {
                trackFill = selected ? forced.Highlight : forced.ButtonFace;
                handle = !context.IsEnabled ? forced.GrayText : selected ? forced.HighlightText : forced.ButtonText;
            }
            else if (!context.IsEnabled)
            {
                trackFill = Material3Theme.WithOpacity(colors.OnSurface, .12f);
                handle = Material3Theme.WithOpacity(colors.OnSurface, .38f);
            }
            else
            {
                trackFill = Material3Theme.Blend(trackFill, colors.Primary, progress);
                handle = Material3Theme.Blend(handle, colors.OnPrimary, progress);
            }
            var diameter = interaction.Held ? 28 : 16 + 8 * progress;
            var offset = (context.RightToLeft ? 1 - progress : progress) * 20;
            var center = new UiVector2(track.X + 16 + offset, track.Y + track.Height / 2);
            StateLayer(context, new UiRect(center.X - 10, center.Y - 10, 20, 20), interaction, ink);
            context.Frame(track, trackFill, ink, 16, selected ? 0 : 2);
            context.Circle(center, diameter / 2, handle);
            PaintSelectionLabel(context, text, textSize, bounds, layout, label, interaction);
        }
    }

    private static UiToggleLayout MeasureIndicator(UiVector2 text, bool hasLabel, float width, float height)
        => new(new(width + 16 + (hasLabel ? text.X + 8 : 0), MathF.Max(48, text.Y + 8)),
            new(8, 0, width, height), new(width + 16, 0));

    private static UiRect Indicator(UiControlContext context, UiRect bounds, UiToggleLayout layout)
        => layout.Indicator with
        {
            X = bounds.X + (context.RightToLeft ? bounds.Width - layout.Indicator.Width - 8 : 8),
            Y = bounds.Y + (bounds.Height - layout.Indicator.Height) / 2,
        };

    private static (UiColor Indicator, UiColor Label) SelectionInk(UiControlContext context, in Material3ColorScheme colors,
        bool selected)
    {
        if (context.Theme.ForcedColors is { } forced)
            return !context.IsEnabled ? (forced.GrayText, forced.GrayText)
                : (selected ? forced.Highlight : forced.CanvasText, forced.CanvasText);
        return !context.IsEnabled ? (Material3Theme.WithOpacity(colors.OnSurface, .38f), Material3Theme.WithOpacity(colors.OnSurface, .38f))
            : (selected ? colors.Primary : colors.OnSurfaceVariant ?? colors.OnSurface, colors.OnSurface);
    }

    private static void StateLayer(UiControlContext context, UiRect indicator, UiButtonInteraction interaction, UiColor ink)
    {
        if (!context.IsEnabled || !(interaction.Held || interaction.Hovered || interaction.FocusVisible))
            return;
        context.Circle(new(indicator.X + indicator.Width / 2, indicator.Y + indicator.Height / 2), 20,
            Material3Theme.WithOpacity(ink, interaction.Held || interaction.FocusVisible ? .1f : .08f));
    }

    private static void PaintSelectionLabel(UiControlContext context, string text, UiVector2 textSize, UiRect bounds,
        UiToggleLayout layout, UiColor label, UiButtonInteraction interaction)
    {
        using var clip = context.Clip(bounds);
        var left = context.RightToLeft ? bounds.Width - layout.LabelOffset.X - textSize.X : layout.LabelOffset.X;
        context.Text(text, new(bounds.X + left, bounds.Y + (bounds.Height - textSize.Y) / 2), label);
        if (interaction.FocusVisible)
            context.FocusOutline(bounds, 8);
    }
}
