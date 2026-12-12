using Duxel.Core;

namespace Duxel.Material3;

[UiDslOptions]
public sealed record Material3DatePickerLabels(string InputTitle = "Select date", string StartDate = "Start date",
    string EndDate = "End date", string NoSelection = "Selected date", string ShowCalendar = "Switch to calendar input",
    string ShowTextInput = "Switch to text input", string InvalidDate = "Enter a valid date.",
    string OutsideYearRange = "The date is outside the allowed years.", string DateNotAllowed = "This date is unavailable.",
    string InvalidRange = "The end date must be on or after the start date.")
{
    [UiDslOptions]
    public string RangeInputTitle { get; init; } = "Enter dates";
    [UiDslOptions]
    public string NoInputHeadline { get; init; } = "Entered date";
    [UiDslOptions]
    public string InputFormatHint { get; init; } = "Expected format: {0}.";
    [UiDslOptions]
    public string YearRangeHint { get; init; } = "Allowed years: {0}–{1}.";
    [UiDslOptions]
    public string UnavailableDateHint { get; init; } = "Date: {0}.";
    [UiDslOptions]
    public string SelectedDate { get; init; } = "Current selection";
    [UiDslOptions]
    public string EnteredDate { get; init; } = "Entered date";
    [UiDslOptions]
    public string NoDateSelected { get; init; } = "None";
    [UiDslOptions]
    public string NoDateEntered { get; init; } = "None";
    [UiDslOptions]
    public string InRange { get; init; } = "In range";
    [UiDslOptions]
    public string ShowYears { get; init; } = "Switch to year selection";
    [UiDslOptions]
    public string ShowDays { get; init; } = "Switch to day selection";
    [UiDslOptions]
    public string YearSelection { get; init; } = "Year selection";
    [UiDslOptions]
    public string NavigateToYear { get; init; } = "Navigate to year {0}";
    [UiDslOptions]
    public string DisplayedYear { get; init; } = "Displayed year";
    [UiDslOptions]
    public string RangeMonths { get; init; } = "Calendar months";
    [UiDslOptions]
    public string PreviousRangeMonth { get; init; } = "Scroll to show the previous month";
    [UiDslOptions]
    public string NextRangeMonth { get; init; } = "Scroll to show the next month";
}

[UiDslOptions]
public sealed record Material3DatePickerOptions(bool ShowModeToggle = true, bool ShowTitle = true, bool ShowHeadline = true,
    Material3DatePickerLabels? Labels = null, UiCalendarLabels? CalendarLabels = null,
    Material3DatePickerColors? Colors = null, Material3DatePickerFormat? Format = null)
{
    [UiDslOptions]
    public UiWidget? TitleContent { get; init; }

    [UiDslOptions]
    public UiWidget? HeadlineContent { get; init; }

    [UiDslOptions]
    public bool FocusInputOnEntry { get; init; } = true;

    [UiDslOptions]
    public bool MotionEnabled { get; init; } = true;
}

public static partial class Material
{
    private static readonly Material3DatePickerOptions DefaultDatePickerOptions = new();
    private static readonly Material3DatePickerLabels DefaultDatePickerLabels = new();

    public static UiWidget DatePicker(string label, Material3DatePickerState state, Material3DatePickerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateDatePicker(label, state.Model, options ?? DefaultDatePickerOptions);
    }

    public static UiWidget DateRangePicker(string label, Material3DateRangePickerState state, Material3DatePickerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateDatePicker(label, state.Model, options ?? DefaultDatePickerOptions);
    }

    private static UiWidget CreateDatePicker(string label, DatePickerModel model, Material3DatePickerOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        var labels = options.Labels ?? DefaultDatePickerLabels;
        var colors = options.Colors ?? DefaultDatePickerColors;
        var format = options.Format ?? new();
        if (format.SelectedDatePattern is null)
            format = format with { SelectedDatePattern = Material3DatePickerFormat.DefaultSelectedPattern(model.Culture) };
        var system = new DatePickerCalendarSystem(new(model.Culture), format);
        var calendarOptions = MaterialCalendarOptions(label, new(System: system, Availability: model.Bounds, CellSize: DateCellExtent,
            Labels: options.CalendarLabels)) with { Appearance = theme => ResolveDatePickerAppearance(theme, colors) };
        var inputTitle = model.SelectsRange ? labels.RangeInputTitle : labels.InputTitle;
        UiWidget? title = options.ShowTitle ? (options.TitleContent is { } customTitle
            ? new DateHeaderContent(customTitle, Material3TextStyle.LabelLarge, colors.TitleContent)
            : new DatePickerText<UiMediumTypeface, LabelLargeScale>(
                () => model.Value.Mode == Material3DatePickerDisplayMode.Input ? inputTitle : label,
                theme => DateInk(theme, colors.TitleContent))) : null;
        UiWidget? headline = options.ShowHeadline ? (options.HeadlineContent is { } customHeadline
            ? new DateHeaderContent(customHeadline, model.SelectsRange ? Material3TextStyle.TitleLarge : Material3TextStyle.HeadlineLarge,
                colors.HeadlineContent)
            : model.SelectsRange
                ? new DateRangeHeadline(RangeHeadline, HeadlineInk, DescribeHeadline)
                : new DatePickerText<UiRegularTypeface, HeadlineLargeScale>(Headline, HeadlineInk, DescribeHeadline, singleLine: true)) : null;
        var modeToggle = options.ShowModeToggle ? Dux.PageSwitch(model.State, static state => (int)state.Mode,
            () => ModeButton(Material3DatePickerDisplayMode.Input, Material3Symbol.Edit, labels.ShowTextInput),
            () => ModeButton(Material3DatePickerDisplayMode.Picker, Material3Symbol.Calendar, labels.ShowCalendar)) : null;
        var entry = new DateEntryHost(model, options, () => Dux.Center(model.SelectsRange
                ? CreateDateRangeCalendar(model, calendarOptions, colors, labels, options.MotionEnabled)
                : new SingleDateCalendar(model, calendarOptions, colors, labels, options.MotionEnabled)),
            () => Dux.Padding(DatePickerInput(label, model, labels, format, colors.DateTextFieldColors), new(24, 10, 24, 16)));
        var content = title is null && headline is null && modeToggle is null ? (UiWidget)entry
            : Dux.Column(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min),
                new DatePickerHeader(model.SelectsRange, title, headline, modeToggle, colors.Divider), Dux.Flexible(entry));
        return new DatePickerSurface(content, colors.Container);

        UiWidget ModeButton(Material3DatePickerDisplayMode mode, Material3Symbol symbol, string name)
            => PlainTooltip(IconButton(name, symbol, () => model.DisplayMode = mode,
                new Material3IconButtonOptions { Vibrant = true, Colors = new(Content: colors.HeadlineContent) }), name);

        UiColor HeadlineInk(UiTheme theme) => DateInk(theme, colors.HeadlineContent);

        string Headline()
        {
            var value = model.Value;
            if (value.Start is { } start)
                return format.FormatDate(start, model.Culture);
            return value.Mode == Material3DatePickerDisplayMode.Input ? labels.NoInputHeadline : labels.NoSelection;
        }

        (string Start, string End) RangeHeadline()
        {
            var value = model.Value;
            return (value.Start is { } start ? format.FormatDate(start, model.Culture) : labels.StartDate,
                value.End is { } end ? format.FormatDate(end, model.Culture) : labels.EndDate);
        }

        string DescribeHeadline()
        {
            var value = model.Value;
            var input = value.Mode == Material3DatePickerDisplayMode.Input;
            var missing = input ? labels.NoDateEntered : labels.NoDateSelected;
            string Describe(DateOnly? date) => date is { } selected
                ? format.FormatDate(selected, model.Culture, forAccessibility: true) : missing;
            return model.SelectsRange
                ? $"{labels.StartDate}: {Describe(value.Start)}, {labels.EndDate}: {Describe(value.End)}"
                : $"{(input ? labels.EnteredDate : labels.SelectedDate)}: {Describe(value.Start)}";
        }
    }

    private sealed class DatePickerCalendar(DatePickerModel model, UiCalendarOptions options, Material3DatePickerLabels labels, bool motionEnabled,
        DateOnly? fixedMonth = null)
        : UiCalendarView(options, UiWidgetIdentity.Instance)
    {
        private struct DayPaint
        {
            internal int DayNumber;
            internal MaterialColorTransition? Fill, Ink;
        }

        private DayPaint[]? _paint;
        private (ReadOnlyMemory<string> BaseNames, UiCalendarDateRange? Range, DateOnly Today, string TodayLabel) _dayNameKey;
        private string[]? _dayNames;
        internal DateOnly? FixedMonth { get; set; } = fixedMonth;
        private DateOnly DisplayedMonth => FixedMonth ?? model.Value.Month;
        internal override DateOnly InitialFocusDate => model.Value.Start is { } start
            && start.Year == DisplayedMonth.Year && start.Month == DisplayedMonth.Month ? start : DisplayedMonth;
        internal override DateOnly Minimum => FixedMonth ?? base.Minimum;
        internal override DateOnly Maximum => FixedMonth is { } month ? month.AddDays(DateTime.DaysInMonth(month.Year, month.Month) - 1) : base.Maximum;
        internal override bool Multiple => model.SelectsRange;
        internal override bool HasStandaloneChrome => false;
        internal override bool IncludesWeekdayHeader => false;
        internal override bool IncludesAdjacentDates => false;
        internal override float DayFaceInset => 4;
        internal override ReadOnlyMemory<string> FormatAccessibleCellNames(UiCalendarMonth month, ReadOnlyMemory<string> names,
            UiCalendarDateRange? selection)
        {
            var range = Multiple ? selection : null;
            var today = Today;
            var todayLabel = Labels.Today;
            var key = (names, range, today, todayLabel);
            if (_dayNames is not null && _dayNameKey.Equals(key))
                return _dayNames;

            var decorated = _dayNames is { } existing && existing.Length == names.Length ? existing : new string[names.Length];
            for (var index = 0; index < decorated.Length; index++)
            {
                var name = names.Span[index];
                var cell = month.Cells.Span[index];
                if (!cell.IsCurrentMonth || !cell.IsSupported || cell.Date is not { } date)
                {
                    decorated[index] = name;
                    continue;
                }
                var rangeLabel = range switch
                {
                    { Start: var start } when date == start => labels.StartDate,
                    { End: var end } when date == end => labels.EndDate,
                    { } inside when inside.Contains(date) => labels.InRange,
                    _ => null
                };
                if (date == today)
                    name = $"{todayLabel}, {name}";
                decorated[index] = rangeLabel is null ? name : $"{rangeLabel}, {name}";
            }
            _dayNames = decorated;
            _dayNameKey = key;
            return decorated;
        }

        internal override (UiColor Fill, UiColor Ink) ResolveDayPaint(UiControlContext context, int index, DateOnly date,
            UiColor fill, UiColor ink)
        {
            if (!motionEnabled || !context.IsPresentationPass)
                return (fill, ink);
            ref var paint = ref (_paint ??= new DayPaint[42])[index];
            if (paint.DayNumber != date.DayNumber)
                paint = new() { DayNumber = date.DayNumber };
            var snap = SnapSelection(context);
            return (AnimateSelectionColor(ref paint.Fill, context, fill, snap),
                AnimateSelectionColor(ref paint.Ink, context, ink, snap));
        }
        internal override UiControlTypographyScope BeginCalendarText(UiControlContext context)
            => context.BeginTypography<UiRegularTypeface, BodyLargeScale>();
        internal override DateOnly? PendingStart => Multiple && model.Value.End is null ? model.Value.Start : null;
        internal override bool PreviewPendingRange => false;
        internal override UiCalendarDateRange? Selection => model.Value.Start is { } start
            ? new(start, model.Value.End ?? start) : null;
        internal override bool Available(DateOnly date) => model.IsSelectable(date);
        internal override bool Available(UiCalendarDateRange range) => Available(range.Start) && Available(range.End);
        internal override bool CanDisplaySelection(UiCalendarDateRange range)
            => model.Bounds.ContainsDate(range.Start) && model.Bounds.ContainsDate(range.End);
        internal override void OnFocusedDateChanged(DateOnly date)
        {
            if (FixedMonth is null) model.DisplayedMonth = date;
        }
        protected override bool CanRetainMeasurement => false;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            SynchronizeMonth();
            return base.MeasureContent(context);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            SynchronizeMonth();
            base.RenderControl(ui);
        }

        private void SynchronizeMonth()
        {
            var month = DisplayedMonth;
            var focus = FocusedDate;
            if (focus.Year != month.Year || focus.Month != month.Month)
                ShowDate(InitialFocusDate);
        }

        internal override bool Commit(DateOnly date)
        {
            if (!Available(date))
                return false;
            if (PendingStart is { } start && date >= start)
                model.SetSelection(start, date);
            else
                model.SetSelection(date, null);
            return true;
        }

        internal override bool AccessibleSelect(DateOnly date, UiAccessibilityAction action)
        {
            switch (action)
            {
                case UiAccessibilityAction.Select:
                    return Commit(date);
                case UiAccessibilityAction.AddToSelection:
                    return Multiple && Commit(date);
                case UiAccessibilityAction.Deselect when model.Value.Start == date:
                    model.SetSelection(null, null);
                    return true;
                case UiAccessibilityAction.Deselect when model.Value.End == date:
                    model.SetSelection(model.Value.Start, null);
                    return true;
                case UiAccessibilityAction.Deselect:
                    return Selection?.Contains(date) != true;
                default:
                    return false;
            }
        }
    }
}
