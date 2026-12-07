using System.Globalization;
using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget ScrollField(string label, UiBinding<int> value, int minimum, int maximum, bool wrap = false,
        float width = 84, int visibleRows = 3)
        => Dux.WheelPicker(value, new UiIntegerWheelSequence(minimum, maximum, wrap: wrap),
            new UiWheelOptions(label, width, RowHeight: 48, VisibleRows: visibleRows) { Appearance = TimeWheelAppearance });

    public static UiWidget TimeScroll(UiBinding<TimeOnly> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
        => TimeScroll(MinutesBinding(value), use24Hour, hourLabel, minuteLabel, morningLabel, afternoonLabel);

    /// <summary>The bound value is minutes since midnight, from 0 to 1439.</summary>
    public static UiWidget TimeScroll(UiBinding<int> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
    {
        var (hours, minutes, period) = TimeParts(value, use24Hour);
        return TimeRow(ScrollField(hourLabel, hours, use24Hour ? 0 : 1, use24Hour ? 23 : 12, wrap: true),
            ScrollField(minuteLabel, minutes, 0, 59, wrap: true),
            use24Hour ? null : PeriodButtons(period, morningLabel, afternoonLabel));
    }

    public static UiWidget TimeInput(UiBinding<TimeOnly> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
        => TimeInput(MinutesBinding(value), use24Hour, hourLabel, minuteLabel, morningLabel, afternoonLabel);

    /// <summary>Text entry edits the hour and minute parts of the bound minutes since midnight.</summary>
    public static UiWidget TimeInput(UiBinding<int> value, bool use24Hour = true,
        string hourLabel = "Hours", string minuteLabel = "Minutes", string morningLabel = "AM", string afternoonLabel = "PM")
    {
        var (hours, minutes, period) = TimeParts(value, use24Hour);
        return TimeRow(CreateTimeField(hourLabel, hours, use24Hour ? 0 : 1, use24Hour ? 23 : 12),
            CreateTimeField(minuteLabel, minutes, 0, 59),
            use24Hour ? null : PeriodButtons(period, morningLabel, afternoonLabel));
    }

    public static UiWidget TimePickerDialog(string title, UiBinding<bool> open, UiWidget picker, string confirmLabel,
        Action onConfirm, string dismissLabel = "Cancel", float width = 360)
        => AlertDialog(title, open, picker, confirmLabel, onConfirm, dismissLabel, width);

    public static UiWidget VibrantTimePickerDialog(string title, UiBinding<bool> open, UiWidget picker, string confirmLabel,
        Action onConfirm, string dismissLabel = "Cancel", float width = 360)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(onConfirm);
        return CreateAlert(title, open, picker,
            [OutlinedButton(dismissLabel, () => open.Value = false),
             FilledTonalButton(confirmLabel, () => { onConfirm(); open.Value = false; })], width, lightDismiss: true);
    }

    private static UiBinding<int> MinutesBinding(UiBinding<TimeOnly> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(() => value.Value.Hour * 60 + value.Value.Minute,
            minutes => value.Value = new(minutes / 60, minutes % 60));
    }

    private static (UiBinding<int> Hour, UiBinding<int> Minute, UiBinding<bool> Afternoon) TimeParts(UiBinding<int> value,
        bool use24Hour)
    {
        ArgumentNullException.ThrowIfNull(value);
        int Read()
        {
            var current = value.Value;
            if ((uint)current >= 1440)
                throw new ArgumentOutOfRangeException(nameof(value), "Time must be between 0 and 1439 minutes from midnight.");
            return current;
        }
        var hour = new UiBinding<int>(() =>
        {
            var current = Read() / 60;
            return use24Hour ? current : (current + 11) % 12 + 1;
        }, part =>
        {
            var current = Read();
            var hours = use24Hour ? part : part % 12 + current / 720 * 12;
            value.Value = hours * 60 + current % 60;
        });
        var minute = new UiBinding<int>(() => Read() % 60, part => value.Value = Read() / 60 * 60 + part);
        var afternoon = new UiBinding<bool>(() => Read() >= 720,
            part => value.Value = Read() % 720 + (part ? 720 : 0));
        return (hour, minute, afternoon);
    }

    private static UiWidget PeriodButtons(UiBinding<bool> period, string morningLabel, string afternoonLabel)
        => SingleChoiceSegmentedButtonRow(morningLabel + " / " + afternoonLabel,
            new UiBinding<int>(() => period.Value ? 1 : 0, value => period.Value = value == 1),
            [morningLabel, afternoonLabel], width: 116, reducedMotion: true);

    private static UiWidget TimeRow(UiWidget hours, UiWidget minutes, UiWidget? period)
    {
        var options = new UiFlexOptions(Spacing: 8, CrossAxisAlignment: UiCrossAxisAlignment.Center);
        var separator = Text(":", Material3TextStyle.HeadlineMedium);
        return period is null ? Dux.Row(options, hours, separator, minutes)
            : Dux.Row(options, hours, separator, minutes, period);
    }

    private static UiWidget CreateTimeField(string label, UiBinding<int> part, int minimum, int maximum)
    {
        int? lastTime = null;
        var draft = "";
        UiInput<UiFluentTextInputBehavior, TextFieldPresentation<OutlinedField>> field = null!;
        var text = new UiBinding<string>(() =>
        {
            var current = part.Value;
            if (current != lastTime)
            {
                lastTime = current;
                draft = current.ToString("D2", CultureInfo.InvariantCulture);
            }
            return draft;
        }, next =>
        {
            draft = next;
            var valid = TryReadTimePart(next, out var number) && number >= minimum && number <= maximum;
            if (valid)
            {
                part.Value = number;
                lastTime = part.Value;
            }
            field.Options = field.Options with { Invalid = !valid && next.Length > 0 };
        });
        field = CreateEditableField<OutlinedField>(label, text, 2, 96, null, false, false, false, new(DefaultFieldOptions));
        return field;
    }

    private static bool TryReadTimePart(string text, out int number)
    {
        number = 0;
        if (text.Length is 0 or > 2)
            return false;
        foreach (var character in text)
        {
            var digit = CharUnicodeInfo.GetDecimalDigitValue(character);
            if (digit < 0)
                return false;
            number = number * 10 + digit;
        }
        return true;
    }

    private static UiWheelAppearance TimeWheelAppearance(UiTheme theme)
    {
        if (theme.ForcedColors is { } forced)
            return new(forced.Highlight, forced.HighlightText, forced.CanvasText, 20);
        ref readonly var colors = ref Material3Theme.Colors(theme);
        return new(colors.PrimaryContainer, colors.OnPrimaryContainer, colors.OnSurfaceVariant ?? colors.OnSurface, 20);
    }
}
