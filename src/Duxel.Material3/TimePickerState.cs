using System.Globalization;
using System.Reflection;
using Duxel.Core;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Material.TimePickerState", "Duxel.Material3.Material3TimePickerState")]

namespace Duxel.Material3;

public enum Material3TimePickerSelection { Hour, Minute }

/// <summary>Shares a valid time and the current input drafts across Material time picker modes.</summary>
public sealed class Material3TimePickerState
{
    internal readonly record struct TimeValues(int Hour, int Minute, bool Is24Hour, Material3TimePickerSelection Selection,
        int HourInput, int MinuteInput, string? HourDraft = null, string? MinuteDraft = null)
    {
        internal bool IsValidHour(int value) => Is24Hour ? (uint)value < 24 : Hour >= 12 ? value is >= 12 and < 24 : (uint)value < 12;
    }

    internal UiState<TimeValues> Values { get; }
    internal UiBinding<int> MinutesSinceMidnight { get; }
    internal UiBinding<int> ActivePart { get; }

    public Material3TimePickerState(int initialHour = 0, int initialMinute = 0, bool? is24Hour = null,
        Material3TimePickerSelection initialSelection = Material3TimePickerSelection.Hour)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)initialHour, 23u, nameof(initialHour));
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)initialMinute, 59u, nameof(initialMinute));
        ValidateSelection(initialSelection);
        var use24Hour = is24Hour ?? !UiPickerText.HasToken(CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern, 'h');
        Values = new(new(initialHour, initialMinute, use24Hour, initialSelection, initialHour, initialMinute));
        MinutesSinceMidnight = new(() => Hour * 60 + Minute, value =>
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)value, 1439u, nameof(value));
            Time = new(value / 60, value % 60);
        });
        ActivePart = new(() => (int)Selection, value => Selection = (Material3TimePickerSelection)value);
    }

    public TimeOnly Time
    {
        get => new(Hour, Minute);
        set => Values.Value = Values.Value with
        {
            Hour = value.Hour, Minute = value.Minute, HourInput = value.Hour, MinuteInput = value.Minute,
            HourDraft = null, MinuteDraft = null
        };
    }

    public int Hour
    {
        get => Values.Value.Hour;
        set
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)value, 23u, nameof(value));
            Values.Value = Values.Value with { Hour = value, HourInput = value, HourDraft = null };
        }
    }

    public int Minute
    {
        get => Values.Value.Minute;
        set
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)value, 59u, nameof(value));
            Values.Value = Values.Value with { Minute = value, MinuteInput = value, MinuteDraft = null };
        }
    }

    public bool Is24Hour
    {
        get => Values.Value.Is24Hour;
        set
        {
            var current = Values.Value;
            if (current.Is24Hour != value)
                Values.Value = current with { Is24Hour = value, HourInput = current.Hour, HourDraft = null };
        }
    }

    public Material3TimePickerSelection Selection
    {
        get => Values.Value.Selection;
        set
        {
            ValidateSelection(value);
            Values.Value = Values.Value with { Selection = value };
        }
    }

    public bool IsPm => Hour >= 12;
    public bool IsHourInputValid => Values.Value.IsValidHour(HourInput);
    public bool IsMinuteInputValid => (uint)MinuteInput < 60;
    public bool IsInputValid => IsHourInputValid && IsMinuteInputValid;

    /// <summary>Hour input on the 24-hour scale, including out-of-range input while typing.</summary>
    public int HourInput
    {
        get => Values.Value.HourInput;
        set => SetHourInput(value, null);
    }

    /// <summary>Minute input, including out-of-range input while typing.</summary>
    public int MinuteInput
    {
        get => Values.Value.MinuteInput;
        set => SetMinuteInput(value, null);
    }

    internal string GetHourText()
    {
        var current = Values.Value;
        var display = !current.Is24Hour && current.IsValidHour(current.HourInput)
            ? (current.Hour + 11) % 12 + 1 : current.HourInput;
        return current.HourDraft ?? FormatDigits(display);
    }

    internal string GetMinuteText() => Values.Value.MinuteDraft ?? FormatDigits(MinuteInput);

    internal void EditHour(string text, int number)
    {
        var hour = Is24Hour ? number : (number == 12 ? 0 : number) + (IsPm ? 12 : 0);
        SetHourInput(hour, text);
    }

    internal void EditMinute(string text, int number) => SetMinuteInput(number, text);

    private void SetHourInput(int value, string? draft)
    {
        var current = Values.Value;
        Values.Value = current with { HourInput = value, Hour = current.IsValidHour(value) ? value : current.Hour, HourDraft = draft };
    }

    private void SetMinuteInput(int value, string? draft)
    {
        var current = Values.Value;
        Values.Value = current with { MinuteInput = value, Minute = (uint)value < 60 ? value : current.Minute, MinuteDraft = draft };
    }

    private static string FormatDigits(int value)
        => UiPickerText.ShapeDigits(value.ToString("D2", CultureInfo.InvariantCulture), CultureInfo.CurrentCulture);

    private static void ValidateSelection(Material3TimePickerSelection value)
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(nameof(value));
    }
}
