using Duxel.Core;

namespace Duxel.Material3;

public enum Material3TimePickerStyle { Standard, Vibrant }
public enum Material3TimePickerLayout { Auto, Vertical, Horizontal }

[UiDslOptions]
public sealed record Material3TimePickerColors(
    UiColor? ClockDial = null, UiColor? ClockDialSelectedContent = null, UiColor? ClockDialContent = null, UiColor? Selector = null,
    UiColor? PeriodSelectorBorder = null, UiColor? PeriodSelectorSelectedContainer = null, UiColor? PeriodSelectorContainer = null,
    UiColor? PeriodSelectorSelectedContent = null, UiColor? PeriodSelectorContent = null,
    UiColor? TimeSelectorSelectedContainer = null, UiColor? TimeSelectorContainer = null,
    UiColor? TimeSelectorSelectedContent = null, UiColor? TimeSelectorContent = null);

[UiDslOptions]
public sealed record Material3TimePickerShapes(Material3SurfaceCorners? TimeField = null,
    Material3SurfaceCorners? PeriodSelector = null);

[UiDslOptions]
public sealed record Material3TimePickerOptions(Material3TimePickerStyle Style = Material3TimePickerStyle.Standard,
    Material3TimePickerLayout Layout = Material3TimePickerLayout.Auto, Material3TimePickerColors? Colors = null,
    Material3TimePickerShapes? Shapes = null, bool ReducedMotion = false)
{
    internal bool Vibrant => Style == Material3TimePickerStyle.Vibrant;

    internal Material3TimePickerOptions Validate()
    {
        if (!Enum.IsDefined(Style) || !Enum.IsDefined(Layout))
            throw new ArgumentOutOfRangeException(nameof(Material3TimePickerOptions));
        Shapes?.TimeField?.Validate();
        Shapes?.PeriodSelector?.Validate();
        return this;
    }
}
