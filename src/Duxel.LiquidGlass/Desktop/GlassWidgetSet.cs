using Duxel.Core;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassWidgetSet : IUiWidgetSet
{
    internal static GlassWidgetSet Instance { get; } = new();

    public UiWidget Button(string label, Action onClick, UiButtonRole role) =>
        Glass.Button(label, onClick, new GlassButtonOptions
        {
            Style = role switch
            {
                UiButtonRole.Normal => GlassButtonStyle.Standard,
                UiButtonRole.Primary => GlassButtonStyle.Primary,
                UiButtonRole.Danger => GlassButtonStyle.Destructive,
                _ => throw new ArgumentOutOfRangeException(nameof(role))
            }
        });

    public UiWidget Text(string text) => Glass.Text(text);
    public UiWidget Text(string text, UiTextRole role) => Glass.RoleText(text, role);
    public UiWidget Text(Func<string> text) => Glass.Text(text);
    public UiWidget Checkbox(string label, UiBinding<bool> value) => Glass.Checkbox(label, value);
    public UiWidget Switch(string label, UiBinding<bool> value) => Glass.Switch(label, value);
    public UiWidget TextField(string label, UiBinding<string> value, int maxLength, float width) =>
        Glass.Input(label, value, new(Width: width, Placeholder: label, MaxLength: maxLength, Clearable: false));

    public UiSliderControl Slider(string label, UiBinding<float> value, float minimum, float maximum, float? step, float width) =>
        Glass.CreateSlider(label, value, minimum, maximum, step, width);

    public UiWidget Select(string label, UiBinding<string?> selection, UiSelectOption[] items, float width) =>
        Glass.PopUpButton(label, selection, items, width, placeholder: label);

    public UiWidget RadioGroup(string label, UiBinding<string?> selection, UiRadioOption[] items, float width) =>
        string.IsNullOrEmpty(label) ? Glass.RadioGroup(label, selection, items, width) :
            Dux.Column(new(Spacing: 6, MainAxisSize: UiMainAxisSize.Min),
                Glass.Text(label), Glass.RadioGroup(label, selection, items, width));

    public UiWidget SegmentedControl(string label, UiBinding<string?> selection, UiSegmentOption[] items, float width) =>
        Glass.SegmentedControl(label, selection, items, width);

    public UiWidget ProgressBar(string label, Func<float> progress, float width) => Glass.ProgressBar(label, progress, width);
}
