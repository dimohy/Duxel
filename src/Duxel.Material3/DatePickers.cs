using System.Globalization;
using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    public static UiWidget DatePicker(string label, UiBinding<DateOnly?> selected, UiCalendarOptions? options = null)
        => new MaterialCalendar(selected, MaterialCalendarOptions(label, options));

    /// <summary>Binds an ISO date (yyyy-MM-dd) or an empty string for no selection.</summary>
    public static UiWidget DatePicker(string label, UiBinding<string> selected)
    {
        ArgumentNullException.ThrowIfNull(selected);
        var dates = new UiBinding<DateOnly?>(() =>
        {
            var text = selected.Value;
            return text.Length == 0 ? null : ParseIsoDate(text);
        }, date => selected.Value = date is { } day ? FormatIsoDate(day) : "");
        return DatePicker(label, dates);
    }

    public static UiWidget DateRangePicker(string label, UiBinding<UiCalendarDateRange?> selected, UiCalendarOptions? options = null)
        => new MaterialRangeCalendar(selected, MaterialCalendarOptions(label, options));

    /// <summary>Binds two ISO dates separated by a slash, or the empty string.</summary>
    public static UiWidget DateRangePicker(string label, UiBinding<string> selected)
    {
        ArgumentNullException.ThrowIfNull(selected);
        var dates = new UiBinding<UiCalendarDateRange?>(() =>
        {
            var text = selected.Value.AsSpan();
            if (text.IsEmpty)
                return null;
            if (text.Length != 21 || text[10] != '/')
                throw new FormatException("Use yyyy-MM-dd/yyyy-MM-dd for the date range.");
            return new(ParseIsoDate(text[..10]), ParseIsoDate(text[11..]));
        }, range => selected.Value = range is { } value ? $"{FormatIsoDate(value.Start)}/{FormatIsoDate(value.End)}" : "");
        return DateRangePicker(label, dates);
    }

    private static DateOnly ParseIsoDate(ReadOnlySpan<char> text)
        => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string FormatIsoDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private sealed class MaterialCalendar(UiBinding<DateOnly?> selected, UiCalendarOptions options) : UiCalendarWidget(selected, options)
    {
        internal override UiControlTypographyScope BeginCalendarText(UiControlContext context)
            => context.BeginTypography<UiRegularTypeface, BodyLargeScale>();
    }

    private sealed class MaterialRangeCalendar(UiBinding<UiCalendarDateRange?> selected, UiCalendarOptions options)
        : UiRangeCalendarWidget(selected, options)
    {
        internal override UiControlTypographyScope BeginCalendarText(UiControlContext context)
            => context.BeginTypography<UiRegularTypeface, BodyLargeScale>();
    }

    private static UiCalendarOptions MaterialCalendarOptions(string label, UiCalendarOptions? options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        return (options ?? new()) with
        {
            AccessibleLabel = label,
            DayColors = options?.DayColors ?? new(Enabled: false),
            Appearance = ResolveCalendarAppearance,
        };
    }

    private static UiCalendarAppearance ResolveCalendarAppearance(UiTheme theme)
    {
        if (theme.ForcedColors is { } forced)
            return new(forced.Canvas, forced.CanvasText, forced.GrayText, forced.ButtonFace, forced.Highlight,
                forced.HighlightText, forced.Highlight, forced.HighlightText, forced.Highlight, 28, 24, forced.CanvasText);
        var palette = Material3Theme.Colors(theme);
        return new(palette.SurfaceContainerHigh ?? palette.SurfaceContainer, palette.OnSurface,
            Material3Theme.WithOpacity(palette.OnSurface, .38f), Material3Theme.WithOpacity(palette.OnSurface, .08f),
            palette.Primary, palette.OnPrimary, palette.SecondaryContainer ?? palette.PrimaryContainer,
            palette.OnSecondaryContainer ?? palette.OnPrimaryContainer, palette.Primary, 28, 24);
    }
}
