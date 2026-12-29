using Duxel.Core;

namespace Duxel.Fluent2;

internal sealed class FluentWidgetSet : IUiWidgetSet
{
    internal static FluentWidgetSet Instance { get; } = new();

    public UiWidget Button(string label, Action onClick, UiButtonRole role) => role switch
    {
        UiButtonRole.Normal => Fluent.Button(label, onClick),
        UiButtonRole.Primary => new UiButton<UiReleaseButtonBehavior, UiFluentButtonPresentation<UiFluentPrimaryButtonAppearance>>(label, onClick),
        UiButtonRole.Danger => new UiButton<UiReleaseButtonBehavior, UiFluentButtonPresentation<Danger>>(label, onClick),
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };

    private readonly struct Danger : IUiButtonAppearance
    {
        public static UiColor Paint(UiControlContext c, UiRect b, UiButtonInteraction h)
        {
            if (!c.IsEnabled || c.Theme.ForcedColors.HasValue)
                return UiFluentPrimaryButtonAppearance.Paint(c, b, h);
            var fill = h.Held ? new UiColor(117, 11, 28) : h.Hovered ? new(177, 14, 28) : new(196, 43, 28);
            c.Frame(b, fill, default, 4, 0);
            return new(255, 255, 255);
        }
    }

    public UiWidget Text(Func<string> text) => Fluent.Body1(text);
    public UiWidget Text(string text, UiTextRole role) => role switch
    {
        UiTextRole.Body => Fluent.Body1(text),
        UiTextRole.Title => Fluent.Title2(text),
        UiTextRole.Subtitle => Fluent.Subtitle2(text),
        UiTextRole.Description => new UiInlineText([new(text)]),
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };
    public UiWidget Checkbox(string label, UiBinding<bool> value) => Fluent.Checkbox(label, value);
    public UiWidget Switch(string label, UiBinding<bool> value) => Fluent.Switch(label, value);
    public UiWidget TextField(string label, UiBinding<string> value, int maxLength, float width) =>
        Fluent.Input(label, value, maxLength, width, new UiInputOptions(Placeholder: label));

    public UiSliderControl Slider(string label, UiBinding<float> value, float minimum, float maximum, float? step, float width)
    {
        var slider = Fluent.Slider(label, value, minimum, maximum, step);
        slider.Size = new(width, 0);
        return slider;
    }

    public UiWidget Select(string label, UiBinding<string?> selection, UiSelectOption[] items, float width) =>
        Fluent.Dropdown(label, selection, items, new UiDropdownOptions(Width: width, Placeholder: label));

    public UiWidget RadioGroup(string label, UiBinding<string?> selection, UiRadioOption[] items, float width) =>
        Fluent.RadioGroup(label, selection, items, width);

    public UiWidget SegmentedControl(string label, UiBinding<string?> selection, UiSegmentOption[] items, float width) =>
        Fluent.SegmentedControl(label, selection, items, new UiSegmentedControlOptions(Width: width));

    public UiWidget ProgressBar(string label, Func<float> progress, float width)
    {
        var bar = Fluent.ProgressBar(() => new(progress(), 1));
        bar.AccessibleName = label;
        bar.Size = new(width, 2);
        return bar;
    }
}
