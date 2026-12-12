using Duxel.Core;

namespace Duxel.Material3;

[UiDslOptions]
public sealed record Material3TimePeriodColors(UiColor? Container = null, UiColor? SelectedContainer = null,
    UiColor? Content = null, UiColor? SelectedContent = null, UiColor? Border = null)
{
    internal Material3TimePickerColors AsPickerColors() => new(PeriodSelectorBorder: Border,
        PeriodSelectorSelectedContainer: SelectedContainer, PeriodSelectorContainer: Container,
        PeriodSelectorSelectedContent: SelectedContent, PeriodSelectorContent: Content);
}

[UiDslOptions]
public sealed record Material3TimeInputColors(UiColor? Container = null, UiColor? FocusedContainer = null,
    UiColor? Content = null, UiColor? FocusedContent = null, UiColor? Border = null, UiColor? FocusedBorder = null,
    UiColor? ErrorContainer = null, UiColor? ErrorContent = null, UiColor? ErrorBorder = null,
    Material3TimePeriodColors? Period = null);

[UiDslOptions]
public sealed record Material3TimeInputMessages(string Hour24 = "Enter an hour from 0 to 23",
    string Hour12 = "Enter an hour from 1 to 12", string Minute = "Enter a minute from 0 to 59");

[UiDslOptions]
public sealed record Material3TimeInputOptions(Material3TimePickerStyle Style = Material3TimePickerStyle.Standard,
    Material3TimeInputColors? Colors = null, Material3TimePickerShapes? Shapes = null, Material3TimeInputMessages? Messages = null)
{
    internal bool Vibrant => Style == Material3TimePickerStyle.Vibrant;

    internal void Validate()
    {
        if (!Enum.IsDefined(Style))
            throw new ArgumentOutOfRangeException(nameof(Style));
        Shapes?.TimeField?.Validate();
        Shapes?.PeriodSelector?.Validate();
        if (Messages is not { } messages)
            return;
        ArgumentException.ThrowIfNullOrWhiteSpace(messages.Hour24);
        ArgumentException.ThrowIfNullOrWhiteSpace(messages.Hour12);
        ArgumentException.ThrowIfNullOrWhiteSpace(messages.Minute);
    }
}

[UiDslOptions]
public sealed record Material3TimeScrollColors(UiColor? Container = null, UiColor? Content = null,
    UiColor? SelectedContent = null, UiColor? DisabledContainer = null, UiColor? DisabledContent = null,
    UiColor? DisabledSelectedContent = null, Material3TimePeriodColors? Period = null);

[UiDslOptions]
public sealed record Material3TimeScrollOptions(Material3TimeScrollColors? Colors = null, Material3TimePickerShapes? Shapes = null)
{
    internal void Validate()
    {
        Shapes?.TimeField?.Validate();
        Shapes?.PeriodSelector?.Validate();
    }
}
