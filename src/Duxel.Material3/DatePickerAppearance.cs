using System.Globalization;
using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Color overrides shared by the calendar and input modes. Unspecified colors come from the active theme.</summary>
[UiDslOptions]
public sealed record Material3DatePickerColors(UiColor? Container = null, UiColor? TitleContent = null,
    UiColor? HeadlineContent = null, UiColor? WeekdayContent = null, UiColor? SubheadContent = null,
    UiColor? NavigationContent = null, UiColor? YearContent = null, UiColor? DisabledYearContent = null,
    UiColor? CurrentYearContent = null, UiColor? SelectedYearContent = null, UiColor? DisabledSelectedYearContent = null,
    UiColor? SelectedYearContainer = null, UiColor? DisabledSelectedYearContainer = null, UiColor? DayContent = null,
    UiColor? DisabledDayContent = null, UiColor? SelectedDayContent = null, UiColor? DisabledSelectedDayContent = null,
    UiColor? SelectedDayContainer = null, UiColor? DisabledSelectedDayContainer = null, UiColor? TodayContent = null,
    UiColor? TodayDateBorder = null, UiColor? DayInSelectionRangeContent = null, UiColor? DayInSelectionRangeContainer = null,
    UiColor? Divider = null, Material3TextFieldColors? DateTextFieldColors = null);

/// <summary>Formats the visible month and date separately from the full date read by accessibility tools.</summary>
/// <remarks>Patterns use .NET date formatting. Overriding these methods does not change the localized numeric editor.</remarks>
[UiDslOptions]
public record Material3DatePickerFormat(string? MonthYearPattern = null, string? SelectedDatePattern = null,
    string? DateDescriptionPattern = null)
{
    public virtual string FormatMonthYear(DateOnly month, CultureInfo culture)
        => UiPickerText.ShapeDigits(month.ToString(MonthYearPattern ?? "Y", culture), culture);

    public virtual string FormatDate(DateOnly date, CultureInfo culture, bool forAccessibility = false)
    {
        var pattern = forAccessibility ? DateDescriptionPattern ?? "D" : SelectedDatePattern ?? DefaultSelectedPattern(culture);
        return UiPickerText.ShapeDigits(date.ToString(pattern, culture), culture);
    }

    internal static string DefaultSelectedPattern(CultureInfo culture)
    {
        var longPattern = culture.DateTimeFormat.GetAllDateTimePatterns('D').FirstOrDefault(
            static pattern => !pattern.Contains("ddd", StringComparison.Ordinal));
        return (longPattern ?? culture.DateTimeFormat.LongDatePattern).Replace("MMMM", "MMM", StringComparison.Ordinal);
    }
}

public static partial class Material
{
    private static readonly Material3DatePickerColors DefaultDatePickerColors = new();

    private static UiColor DateInk(UiTheme theme, UiColor? color, bool variant = true)
    {
        var scheme = Material3Theme.Colors(theme);
        return theme.ForcedColors?.CanvasText ?? color ?? (variant ? scheme.OnSurfaceVariant : null) ?? scheme.OnSurface;
    }

    private static UiCalendarAppearance ResolveDatePickerAppearance(UiTheme theme, Material3DatePickerColors colors)
    {
        var baseline = ResolveCalendarAppearance(theme);
        if (theme.ForcedColors is { } forced)
            return baseline with
            {
                TodayText = forced.CanvasText, DisabledSelectedFill = forced.ButtonFace, DisabledSelectedText = forced.GrayText
            };
        var palette = Material3Theme.Colors(theme);
        return baseline with
        {
            Surface = colors.Container ?? baseline.Surface,
            Text = colors.DayContent ?? baseline.Text,
            DisabledText = colors.DisabledDayContent ?? baseline.DisabledText,
            Selected = colors.SelectedDayContainer ?? baseline.Selected,
            SelectedText = colors.SelectedDayContent ?? baseline.SelectedText,
            Range = colors.DayInSelectionRangeContainer ?? baseline.Range,
            RangeText = colors.DayInSelectionRangeContent ?? baseline.RangeText,
            Today = colors.TodayDateBorder ?? baseline.Today,
            TodayText = colors.TodayContent ?? palette.Primary,
            DisabledSelectedFill = colors.DisabledSelectedDayContainer ?? Material3Theme.WithOpacity(palette.Primary, .38f),
            DisabledSelectedText = colors.DisabledSelectedDayContent ?? Material3Theme.WithOpacity(palette.OnPrimary, .38f),
            DayRadius = 20
        };
    }

    private sealed class DatePickerSurface(UiWidget child, UiColor? container)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(child, new(Width: 360))
    {
        internal UiColor? Container { get; } = container;

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var palette = Material3Theme.Colors(context.Theme);
            var color = Container ?? palette.SurfaceContainerHigh ?? palette.SurfaceContainer;
            var fill = context.Theme.ForcedColors?.Canvas ??
                ElevatedSurfaceColor(palette, color, AddSurfaceElevation(ui, 0));
            ui.RenderContainer<UiPlainContainerPresentation>(Child, GetLayout(context, render: true),
                new UiRoundedSurfaceStyle(fill, DateInk(context.Theme, null, variant: false), 0, default, default));
        }
    }

    private sealed class DatePickerText<TTypeface, TMetrics>(Func<string> text, Func<UiTheme, UiColor> ink,
        Func<string>? accessibleText = null, bool itemScrollHeading = false, bool singleLine = false) : UiControlWidget
        where TTypeface : IUiTypographyTypeface where TMetrics : IMaterialTypeScale
    {
        private string? _accessibilityIdentity;
        protected override UiVector2 MeasureContent(UiControlContext context)
            => singleLine ? context.MeasureText<SingleLineDateText<TTypeface, TMetrics>>(text())
                : context.MeasureText<TypeScalePresentation<TTypeface, TMetrics>>(text());

        protected override void RenderControl(UiImmediateContext ui)
        {
            var color = ink(new UiControlContext(ui).Theme);
            var description = ui.AccessibilityTree is null ? null : accessibleText?.Invoke();
            if (singleLine)
                ui.RenderTextWidget<SingleLineDateText<TTypeface, TMetrics>>(ref _accessibilityIdentity, text(), color, description,
                    announceChanges: accessibleText is not null);
            else
                ui.RenderTextWidget<TypeScalePresentation<TTypeface, TMetrics>>(ref _accessibilityIdentity, text(), color, description,
                    announceChanges: accessibleText is not null, itemScrollHeading: itemScrollHeading);
        }
    }

    private readonly struct SingleLineDateText<TTypeface, TMetrics> : IUiTextPresentation
        where TTypeface : IUiTypographyTypeface where TMetrics : IUiTypographyMetrics
    {
        public static bool CanArrange => true;
        public static UiVector2 Measure(UiControlContext context, string text) =>
            context.MeasureTypography<TTypeface, TMetrics>(FirstLine(text));
        public static void Render(UiControlContext context, string text, UiColor? color) =>
            context.Typography<TTypeface, TMetrics>(FirstLine(text), color);

        private static string FirstLine(string text)
        {
            var newline = text.AsSpan().IndexOfAny('\r', '\n');
            return newline < 0 ? text : text[..newline];
        }
    }

    private sealed class DatePickerCalendarSystem(UiCultureCalendar calendar, Material3DatePickerFormat format)
        : IUiCalendarSystem, IUiCalendarYearNavigation, IUiCalendarWeekendSystem
    {
        public DateOnly MinimumDate => calendar.MinimumDate;
        public DateOnly MaximumDate => calendar.MaximumDate;
        public DayOfWeek FirstDayOfWeek => calendar.FirstDayOfWeek;
        public bool RightToLeft => calendar.RightToLeft;
        public UiCalendarWeekend Weekend => calendar.Weekend;
        public bool TryMoveYear(DateOnly date, int direction, out DateOnly target) => calendar.TryMoveYear(date, direction, out target);
        public UiCalendarDateParts GetParts(DateOnly date) => calendar.GetParts(date);
        public int GetDaysInMonth(DateOnly date) => calendar.GetDaysInMonth(date);
        public string FormatDay(DateOnly date) => calendar.FormatDay(date);
        public string FormatFullDate(DateOnly date) => format.FormatDate(date, calendar.Culture, forAccessibility: true);
        public string FormatMonthHeader(DateOnly first, DateOnly last) => format.FormatMonthYear(first, calendar.Culture);
        public string GetWeekdayName(DayOfWeek day, bool abbreviated) => calendar.GetWeekdayName(day, abbreviated);
    }
}
