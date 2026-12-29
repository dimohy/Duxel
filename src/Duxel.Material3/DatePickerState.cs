using System.Globalization;
using System.Reflection;
using Duxel.Core;

[assembly: AssemblyMetadata("Duxel.Dsl.Input.Material.DatePickerState", "Duxel.Material3.Material3DatePickerState")]
[assembly: AssemblyMetadata("Duxel.Dsl.Input.Material.DateRangePickerState", "Duxel.Material3.Material3DateRangePickerState")]

namespace Duxel.Material3;

public enum Material3DatePickerDisplayMode { Picker, Input }

/// <summary>Controls which days and years can be selected through a date picker.</summary>
public sealed record Material3SelectableDates(Func<DateOnly, bool>? IsSelectableDate = null, Func<int, bool>? IsSelectableYear = null);

public sealed class Material3DatePickerState
{
    internal DatePickerModel Model { get; }

    public Material3DatePickerState(DateOnly? initialSelectedDate = null, DateOnly? initialDisplayedMonth = null,
        int minimumYear = 1900, int maximumYear = 2100, Material3DatePickerDisplayMode initialDisplayMode = Material3DatePickerDisplayMode.Picker,
        Material3SelectableDates? selectableDates = null, CultureInfo? culture = null)
        => Model = new(initialSelectedDate, null, initialDisplayedMonth, minimumYear, maximumYear,
            initialDisplayMode, selectableDates, culture, selectsRange: false);

    public DateOnly? SelectedDate { get => Model.Value.Start; set => Model.SetSelection(value, null); }
    public DateOnly DisplayedMonth { get => Model.Value.Month; set => Model.DisplayedMonth = value; }
    public Material3DatePickerDisplayMode DisplayMode { get => Model.Value.Mode; set => Model.DisplayMode = value; }
    public int MinimumYear => Model.Bounds.Minimum.Year;
    public int MaximumYear => Model.Bounds.Maximum.Year;
    public CultureInfo Culture => Model.Culture;
    public Material3SelectableDates SelectableDates => Model.SelectableDates;
}

public sealed class Material3DateRangePickerState
{
    internal DatePickerModel Model { get; }

    public Material3DateRangePickerState(DateOnly? initialStartDate = null, DateOnly? initialEndDate = null,
        DateOnly? initialDisplayedMonth = null, int minimumYear = 1900, int maximumYear = 2100,
        Material3DatePickerDisplayMode initialDisplayMode = Material3DatePickerDisplayMode.Picker,
        Material3SelectableDates? selectableDates = null, CultureInfo? culture = null)
        => Model = new(initialStartDate, initialEndDate, initialDisplayedMonth, minimumYear, maximumYear,
            initialDisplayMode, selectableDates, culture, selectsRange: true);

    public DateOnly? SelectedStartDate => Model.Value.Start;
    public DateOnly? SelectedEndDate => Model.Value.End;
    public DateOnly DisplayedMonth { get => Model.Value.Month; set => Model.DisplayedMonth = value; }
    public Material3DatePickerDisplayMode DisplayMode { get => Model.Value.Mode; set => Model.DisplayMode = value; }
    public int MinimumYear => Model.Bounds.Minimum.Year;
    public int MaximumYear => Model.Bounds.Maximum.Year;
    public CultureInfo Culture => Model.Culture;
    public Material3SelectableDates SelectableDates => Model.SelectableDates;

    public void SetSelection(DateOnly? start, DateOnly? end) => Model.SetSelection(start, end);
}

internal sealed class DatePickerModel
{
    internal readonly record struct Snapshot(DateOnly? Start, DateOnly? End, DateOnly Month, Material3DatePickerDisplayMode Mode);

    internal UiState<Snapshot> State { get; }
    internal Snapshot Value => State.Value;
    internal UiCalendarAvailability Bounds { get; }
    internal CultureInfo Culture { get; }
    internal Material3SelectableDates SelectableDates { get; }
    internal bool SelectsRange { get; }
    internal int SelectionRevision { get; private set; }

    internal DatePickerModel(DateOnly? start, DateOnly? end, DateOnly? month, int minimumYear, int maximumYear,
        Material3DatePickerDisplayMode mode, Material3SelectableDates? selectableDates, CultureInfo? culture, bool selectsRange)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumYear, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumYear, 9999);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumYear, minimumYear);
        ValidateMode(mode);
        Bounds = new(new DateOnly(minimumYear, 1, 1), new DateOnly(maximumYear, 12, 31));
        var snapshot = (CultureInfo)(culture ?? CultureInfo.CurrentCulture).Clone();
        snapshot.DateTimeFormat.Calendar = new GregorianCalendar();
        Culture = CultureInfo.ReadOnly(snapshot);
        SelectableDates = selectableDates ?? new();
        SelectsRange = selectsRange;
        var today = DateOnly.FromDateTime(UiLocalTime.Today);
        var initial = Bound(month ?? start) ?? (today < Bounds.Minimum ? Bounds.Minimum : today > Bounds.Maximum ? Bounds.Maximum : today);
        State = new(new(null, null, FirstOfMonth(initial), mode));
        SetSelection(start, end);
    }

    internal DateOnly DisplayedMonth
    {
        set
        {
            if (Bound(value) is { } date)
                State.Value = Value with { Month = FirstOfMonth(date) };
        }
    }

    internal Material3DatePickerDisplayMode DisplayMode
    {
        set
        {
            ValidateMode(value);
            var previous = Value;
            if (previous.Mode == value)
                return;
            State.Value = previous with { Mode = value, Month = previous.Start is { } start ? FirstOfMonth(start) : previous.Month };
        }
    }

    internal void SetSelection(DateOnly? start, DateOnly? end)
    {
        start = Bound(start);
        end = Bound(end);
        if (start is null || start > end)
            (start, end) = (null, null);
        if (Value.Start == start && Value.End == end)
            return;
        SelectionRevision++;
        State.Value = Value with { Start = start, End = end };
    }

    internal bool IsSelectable(DateOnly date) => Bounds.ContainsDate(date)
        && SelectableDates.IsSelectableYear?.Invoke(date.Year) != false
        && SelectableDates.IsSelectableDate?.Invoke(date) != false;

    private DateOnly? Bound(DateOnly? value) => value is { } date && Bounds.ContainsDate(date) ? date : null;
    private static DateOnly FirstOfMonth(DateOnly value) => new(value.Year, value.Month, 1);
    private static void ValidateMode(Material3DatePickerDisplayMode value)
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(nameof(value));
    }
}
