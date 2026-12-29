using System.Globalization;
using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private const float DateCellExtent = 48;
    private const float DateGridWidth = DateCellExtent * 7 + 16;
    private const float DateGridHeight = DateCellExtent * 6;
    private const float RangeMonthHeadingHeight = 48;
    private const float RangeMonthExtent = RangeMonthHeadingHeight + DateGridHeight;

    private sealed class SingleDateCalendar(DatePickerModel model, UiCalendarOptions options, Material3DatePickerColors colors,
        Material3DatePickerLabels dateLabels, bool motionEnabled) : UiWidget
    {
        private readonly UiState<bool> _showYears = new(false);
        private bool _focusMonth;

        protected override IUiView Build(UiBuildContext context)
        {
            context.Watch(_showYears);
            return context.Child("date-navigation", BuildNavigation);
        }

        private UiWidget BuildNavigation()
        {
            var labels = options.Labels ?? new();
            var days = Dux.Column(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                new DatePickerWeekdays(options.System!, colors.WeekdayContent),
                Dux.Flexible(new DateMonthPager(model, options, dateLabels, motionEnabled)));
            return Dux.Column(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                Dux.Row(new UiFlexOptions(CrossAxisAlignment: UiCrossAxisAlignment.Center),
                    Dux.Flexible(new DateMonthButton(model, options.System!, ToggleYears, FocusMonthButton,
                        () => _showYears.Value, dateLabels, colors.NavigationContent)),
                    Dux.PageSwitch(_showYears, static showing => showing ? 1 : 0, () => Dux.Row(new UiFlexOptions(),
                        new DateMonthArrow(model, labels.PreviousMonth, -1, colors.NavigationContent),
                        new DateMonthArrow(model, labels.NextMonth, 1, colors.NavigationContent)), static () => Dux.SizedBox())),
                Dux.Flexible(new DateYearOverlay(_showYears, days, BuildYears, motionEnabled)));
        }

        private UiWidget BuildYears()
        {
            var source = new DateYearRows(model, PickYear, colors, dateLabels, motionEnabled);
            var grid = new DateYearList(model, source) { AccessibleName = dateLabels.YearSelection };
            grid.Offset = source.InitialOffset;
            return new DatePickerSurface(Dux.Column(
                new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                Dux.Flexible(grid), HorizontalDivider(new Material3DividerOptions(Color: colors.Divider))), colors.Container);
        }

        private void ToggleYears()
        {
            if (_showYears.Value) CloseYears();
            else _showYears.Value = true;
        }

        private void CloseYears()
        {
            _focusMonth = true;
            _showYears.Value = false;
        }

        private bool FocusMonthButton()
        {
            var focus = _focusMonth;
            _focusMonth = false;
            return focus;
        }

        private void PickYear(int year)
        {
            model.DisplayedMonth = new(year, model.Value.Month.Month, 1);
            CloseYears();
        }
    }

    private sealed class DateMonthPager(DatePickerModel model, UiCalendarOptions options, Material3DatePickerLabels labels, bool motionEnabled)
        : UiPagingViewport(options.AccessibleLabel!,
            new(() => (model.Value.Month.Year - model.Bounds.Minimum.Year) * 12 + model.Value.Month.Month - 1,
                index => model.DisplayedMonth = model.Bounds.Minimum.AddMonths(index)),
            [new DatePickerCalendar(model, options, labels, motionEnabled),
                new DatePickerCalendar(model, options, labels, false, model.Bounds.Minimum),
                new DatePickerCalendar(model, options, labels, false, model.Bounds.Minimum)],
            DateGridWidth, DateGridHeight, snap: true, scrollEnabled: true, reducedMotion: !motionEnabled)
    {
        protected override int PageCount => (model.Bounds.Maximum.Year - model.Bounds.Minimum.Year + 1) * 12;
        protected override float PageStride(float viewportWidth) => viewportWidth;
        protected override bool ViewportFocusable => false;

        protected override float AnimatePage(UiImmediateContext ui, float target, bool reduceMotion)
            => base.AnimatePage(ui, target, reduceMotion || MathF.Abs(target - DisplayedPage) > 1);

        protected override void RenderPages(UiImmediateContext ui, UiRect viewport, float page, bool rightToLeft)
        {
            var first = (int)MathF.Floor(page);
            var last = (int)MathF.Ceiling(page);
            var activeMonth = model.Value.Month;
            for (var index = first; index <= last; index++)
            {
                var month = model.Bounds.Minimum.AddMonths(index);
                var bounds = viewport with
                {
                    X = viewport.X + (rightToLeft ? page - index : index - page) * viewport.Width
                };
                if (month == activeMonth)
                {
                    RenderPage(ui, 0, bounds, viewport, 0);
                }
                else
                {
                    var preview = (DatePickerCalendar)Children[1 + index % 2];
                    preview.FixedMonth = month;
                    ui.RenderLayoutDecoration(preview, bounds, clipOverflow: true, paintClip: viewport);
                }
            }
        }
    }

    private static string DateMonthTitle(IUiCalendarSystem system, DateOnly month)
        => system.FormatMonthHeader(month, month.AddDays(DateTime.DaysInMonth(month.Year, month.Month) - 1));

    private sealed class DateMonthButton(DatePickerModel model, IUiCalendarSystem system, Action toggle,
        Func<bool> shouldFocus, Func<bool> showingYears, Material3DatePickerLabels labels, UiColor? contentColor)
        : UiButton<UiReleaseButtonBehavior, DateNavigationPresentation>(string.Empty, toggle)
    {
        internal bool ShowingYears => showingYears();
        internal UiColor? ContentColor { get; } = contentColor;
        protected override bool CanRetainMeasurement => false;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            Label = DateMonthTitle(system, model.Value.Month);
            return base.MeasureContent(context);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            Label = DateMonthTitle(system, model.Value.Month);
            var stop = ui.LayoutFocusCheckpoint;
            base.RenderControl(ui);
            if (model.Value.Mode == Material3DatePickerDisplayMode.Picker
                && ui.AccessibilityTree is { } tree && ui.GetItemID() is { } resolved)
            {
                var id = PrimaryInputId(Label);
                var origin = ui.GetItemRectMin();
                var size = ui.GetItemRectSize();
                if (ui.ApplyAccessibilityExpansion(id, new(origin.X, origin.Y, size.X, size.Y), ShowingYears,
                    labels.ShowYears, labels.ShowDays) is not null)
                    OnActivated();
                tree.QueueLiveLabelChange(resolved);
            }
            if (ui.LayoutFocusCheckpoint > stop && shouldFocus())
                ui.TryFocusLayoutStop(stop, showFocusIndicator: true);
        }
    }

    private sealed class DateMonthArrow(DatePickerModel model, string label, int direction, UiColor? contentColor)
        : UiButton<UiReleaseButtonBehavior, DateNavigationPresentation>(label,
            () => model.DisplayedMonth = model.Value.Month.AddMonths(direction))
    {
        internal int Direction { get; } = direction;
        internal UiColor? ContentColor { get; } = contentColor;
        protected override void RenderControl(UiImmediateContext ui)
        {
            var boundary = Direction < 0 ? model.Bounds.Minimum : model.Bounds.Maximum;
            var month = model.Value.Month;
            ui.BeginDisabled(month.Year == boundary.Year && month.Month == boundary.Month);
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }
        }
    }

    private readonly struct DateNavigationPresentation : IUiButtonPresentation
    {
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => context.BeginTypography<UiRegularTypeface, LabelLargeScale>(hasText);

        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 bounds)
            => new(context.PaintOwner is DateMonthArrow ? DateCellExtent : textSize.X + 48, DateCellExtent);

        public static void Paint(UiControlContext context, string label, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
        {
            var forced = context.Theme.ForcedColors;
            var custom = context.PaintOwner is DateMonthArrow action ? action.ContentColor : ((DateMonthButton)context.PaintOwner!).ContentColor;
            var ink = DateInk(context.Theme, custom);
            if (!context.IsEnabled)
                ink = forced?.GrayText ?? Material3Theme.WithOpacity(ink, .38f);
            var face = new UiRect(bounds.X + 4, bounds.Y + 4, MathF.Max(0, bounds.Width - 8), MathF.Max(0, bounds.Height - 8));
            if (interaction.Hovered || interaction.Held)
                context.Frame(face, Material3Theme.WithOpacity(ink, interaction.Held ? .12f : .08f), default, 20, 0);
            if (interaction.FocusVisible)
                context.FocusOutline(face, 20);
            if (context.PaintOwner is DateMonthArrow arrow)
            {
                var sign = context.RightToLeft ? -arrow.Direction : arrow.Direction;
                var icon = new UiRect(bounds.X + (bounds.Width - 20) / 2, bounds.Y + (bounds.Height - 20) / 2, 20, 20);
                MarkLine(context, icon, ink, .5f - sign * .12f, .25f, .5f + sign * .12f, .5f);
                MarkLine(context, icon, ink, .5f + sign * .12f, .5f, .5f - sign * .12f, .75f);
                return;
            }

            var direction = context.RightToLeft ? -1 : 1;
            var x = direction > 0 ? bounds.X + 12 : bounds.X + bounds.Width - 12 - textSize.X;
            var text = new UiRect(x, bounds.Y, textSize.X + 1, bounds.Height);
            context.TypographyButtonText(label, text, textSize, ink);
            var chevronX = direction > 0 ? text.X + text.Width + 4 : text.X - 20;
            var chevron = new UiRect(chevronX, bounds.Y + (bounds.Height - 16) / 2, 16, 16);
            var up = ((DateMonthButton)context.PaintOwner!).ShowingYears;
            MarkLine(context, chevron, ink, .22f, up ? .64f : .36f, .5f, up ? .36f : .64f);
            MarkLine(context, chevron, ink, .5f, up ? .36f : .64f, .78f, up ? .64f : .36f);
        }
    }

    private sealed class DateYearList : UiVirtualList<DateYearRows>
    {
        private readonly DatePickerModel _model;
        private readonly DateYearRows _rows;

        internal DateYearList(DatePickerModel model, DateYearRows rows)
            : base(rows, (model.Bounds.Maximum.Year - model.Bounds.Minimum.Year + 3) / 3,
                new(DateYearRows.RowExtent, Width: DateGridWidth, Height: DateGridHeight + DateCellExtent - 1,
                    Overscan: 1, MaxRealizedItems: 16) { AllowMouseContentDrag = true })
        {
            _model = model;
            _rows = rows;
        }

        protected override void RenderContent(UiImmediateContext ui)
        {
            var first = ui.LayoutFocusCheckpoint;
            _rows.BeginFrame();
            base.RenderContent(ui);
            ui.CollapseLayoutTabRegion(first, _rows.PreferredStop);
            if (_rows.FocusedYear is not { } focused)
                return;
            var sign = new UiControlContext(ui).RightToLeft ? -1 : 1;
            var step = Pressed(UiKey.LeftArrow) ? -sign : Pressed(UiKey.RightArrow) ? sign
                : Pressed(UiKey.UpArrow) ? -3 : Pressed(UiKey.DownArrow) ? 3 : 0;
            if (step == 0)
                return;
            for (var year = focused + step; year >= _model.Bounds.Minimum.Year && year <= _model.Bounds.Maximum.Year; year += step)
            {
                if (_model.SelectableDates.IsSelectableYear?.Invoke(year) == false)
                    continue;
                if (_rows.TryGetStop(year, out var stop))
                    ui.TryFocusLayoutStop(stop, showFocusIndicator: true);
                else
                {
                    Offset = _rows.OffsetForYear(year);
                    _rows.RequestFocus(year);
                    ui.RequestFrameAt(ui.GetTime());
                }
                break;
            }

            bool Pressed(UiKey key) => ui.IsKeyChordPressed(key, KeyModifiers.None, repeat: true);
        }
    }

    private sealed class DateYearRows(DatePickerModel model, Action<int> choose, Material3DatePickerColors colors,
        Material3DatePickerLabels labels, bool motionEnabled) : IUiVirtualListSource
    {
        internal const float RowExtent = 52;
        private readonly Dictionary<int, int> _stops = [];
        private int? _focusYear = OpeningYear(model);
        internal int? FocusedYear { get; private set; }
        internal int PreferredStop => _stops.TryGetValue(model.Value.Month.Year, out var stop) ? stop : _stops.Values.FirstOrDefault(-1);
        internal double InitialOffset => OffsetForYear(_focusYear ?? model.Value.Month.Year);
        internal void BeginFrame()
        {
            _stops.Clear();
            FocusedYear = null;
        }
        internal bool TryGetStop(int year, out int stop) => _stops.TryGetValue(year, out stop);
        internal void RequestFocus(int year) => _focusYear = year;
        internal double OffsetForYear(int year) => Math.Max(0, (year - model.Bounds.Minimum.Year) / 3 - 1) * RowExtent;
        public string GetKey(int index) => index.ToString(CultureInfo.InvariantCulture);
        public void Bind(UiWidget widget, int index) { }
        public UiWidget Create(int index)
        {
            var first = model.Bounds.Minimum.Year + 3 * index;
            var children = new UiWidget[3];
            for (var column = 0; column < children.Length; column++)
            {
                var year = first + column;
                children[column] = year > model.Bounds.Maximum.Year ? Dux.SizedBox(width: 72, height: 36)
                    : new DateYearButton(model, year, choose, RecordStop, colors, labels, motionEnabled);
            }
            return Dux.Row(new UiFlexOptions(MainAxisAlignment: UiMainAxisAlignment.SpaceEvenly,
                CrossAxisAlignment: UiCrossAxisAlignment.Center) { MirrorInRightToLeft = true }, children);
        }

        private void RecordStop(UiImmediateContext ui, int year, int stop)
        {
            _stops[year] = stop;
            if (_focusYear == year)
            {
                ui.TryFocusLayoutStop(stop, showFocusIndicator: true);
                _focusYear = null;
            }
            if (ui.IsLayoutFocusStopFocused(stop))
                FocusedYear = year;
        }

        private static int? OpeningYear(DatePickerModel model)
        {
            var selected = model.Value.Month.Year;
            var minimum = model.Bounds.Minimum.Year;
            var maximum = model.Bounds.Maximum.Year;
            for (var offset = 0; offset <= Math.Max(selected - minimum, maximum - selected); offset++)
            {
                if (selected + offset <= maximum && model.SelectableDates.IsSelectableYear?.Invoke(selected + offset) != false)
                    return selected + offset;
                if (offset > 0 && selected - offset >= minimum && model.SelectableDates.IsSelectableYear?.Invoke(selected - offset) != false)
                    return selected - offset;
            }
            return null;
        }
    }

    private sealed class DateYearButton(DatePickerModel model, int year, Action<int> choose,
        Action<UiImmediateContext, int, int> recordStop, Material3DatePickerColors colors, Material3DatePickerLabels labels,
        bool motionEnabled)
        : UiButton<UiReleaseButtonBehavior, DateYearPresentation>(
            UiPickerText.ShapeDigits(year.ToString(CultureInfo.InvariantCulture), model.Culture), () => choose(year))
    {
        internal bool Selected => model.Value.Month.Year == year;
        internal bool Current => UiLocalTime.Today.Year == year;
        internal Material3DatePickerColors Colors { get; } = colors;
        private MaterialColorTransition? _fill, _ink;
        private string? _navigateName, _displayedName;

        internal (UiColor Fill, UiColor Ink) AnimateColors(UiControlContext context, UiColor fill, UiColor ink)
        {
            var snap = !motionEnabled || SnapSelection(context);
            return (AnimateSelectionColor(ref _fill, context, fill, snap), AnimateSelectionColor(ref _ink, context, ink, snap));
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            if (ui.AccessibilityTree is not null)
            {
                _navigateName ??= string.Format(model.Culture, labels.NavigateToYear, Label);
                AccessibleName = Selected ? _displayedName ??= $"{_navigateName}, {labels.DisplayedYear}" : _navigateName;
            }
            ui.BeginDisabled(model.SelectableDates.IsSelectableYear?.Invoke(year) == false);
            var stop = ui.LayoutFocusCheckpoint;
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }
            if (ui.LayoutFocusCheckpoint > stop)
                recordStop(ui, year, stop);
        }
    }

    private readonly struct DateYearPresentation : IUiButtonPresentation
    {
        public static UiControlTypographyScope BeginText(UiControlContext context, bool hasText)
            => context.BeginTypography<UiRegularTypeface, BodyLargeScale>(hasText);
        public static UiVector2 Measure(UiControlContext context, UiVector2 textSize, UiVector2 bounds) => new(72, 36);
        public static void Paint(UiControlContext context, string label, UiVector2 textSize, UiRect bounds, UiButtonInteraction interaction)
        {
            var year = (DateYearButton)context.PaintOwner!;
            var colors = Material3Theme.Colors(context.Theme);
            var forced = context.Theme.ForcedColors;
            var overrides = year.Colors;
            var neutral = colors.OnSurfaceVariant ?? colors.OnSurface;
            var ink = (year.Selected, context.IsEnabled) switch
            {
                (true, true) => forced?.HighlightText ?? overrides.SelectedYearContent ?? colors.OnPrimary,
                (true, false) => forced?.GrayText ?? overrides.DisabledSelectedYearContent ?? Material3Theme.WithOpacity(colors.OnPrimary, .38f),
                (false, true) when year.Current => forced?.CanvasText ?? overrides.CurrentYearContent ?? colors.Primary,
                (false, true) => forced?.CanvasText ?? overrides.YearContent ?? neutral,
                _ => forced?.GrayText ?? overrides.DisabledYearContent ?? Material3Theme.WithOpacity(neutral, .38f)
            };
            var fill = !year.Selected ? default : context.IsEnabled
                ? forced?.Highlight ?? overrides.SelectedYearContainer ?? colors.Primary
                : forced?.ButtonFace ?? overrides.DisabledSelectedYearContainer ?? Material3Theme.WithOpacity(colors.Primary, .38f);
            (fill, ink) = year.AnimateColors(context, fill, ink);
            var outline = year.Current && !year.Selected;
            context.Frame(bounds, fill, forced?.CanvasText ?? overrides.TodayDateBorder ?? colors.Primary, 18, outline ? 1 : 0);
            if (interaction.Hovered || interaction.Held)
                context.Frame(bounds, Material3Theme.WithOpacity(ink, interaction.Held ? .12f : .08f), default, 18, 0);
            context.TypographyButtonText(label, bounds, textSize, ink);
            if (interaction.FocusVisible) context.FocusOutline(bounds, 18);
        }
    }

    private static UiWidget CreateDateRangeCalendar(DatePickerModel model, UiCalendarOptions options, Material3DatePickerColors colors,
        Material3DatePickerLabels labels, bool motionEnabled)
        => Dux.Column(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min), new DatePickerWeekdays(options.System!, colors.WeekdayContent),
            Dux.Flexible(new DateRangeMonthList(model, options, colors.SubheadContent, labels, motionEnabled)
            { AccessibleName = $"{options.AccessibleLabel}, {labels.RangeMonths}" }));

    private sealed class DatePickerWeekdays(IUiCalendarSystem system, UiColor? contentColor) : UiControlWidget
    {
        private readonly string?[] _accessibilityIdentities = new string?[7];

        protected override UiVector2 MeasureContent(UiControlContext context)
            => context.ConstrainToLayout(new(DateGridWidth, DateCellExtent));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var start = ui.AllocateLayoutBox(size);
            using var typography = context.BeginTypography<UiRegularTypeface, BodyLargeScale>();
            var ink = DateInk(context.Theme, contentColor, variant: false);
            for (var column = 0; column < 7; column++)
            {
                var day = (DayOfWeek)(((int)system.FirstDayOfWeek + column) % 7);
                var caption = system.GetWeekdayName(day, abbreviated: true);
                var physical = system.RightToLeft ? 6 - column : column;
                var cell = new UiRect(start.X + 8 + physical * DateCellExtent, start.Y, DateCellExtent, size.Y);
                context.TypographyButtonText(caption, cell, context.MeasureText(caption), ink);
                ui.ExposePassiveText(ref _accessibilityIdentities[column], system.GetWeekdayName(day, abbreviated: false), cell);
            }
            ui.FinishLayoutBox(start, size);
        }
    }

    private sealed class DateRangeMonthList(DatePickerModel model, UiCalendarOptions options, UiColor? subheadContent,
        Material3DatePickerLabels labels, bool motionEnabled)
        : UiVirtualList<DateRangeMonths>(new(model, options, subheadContent, labels, motionEnabled), (model.Bounds.Maximum.Year - model.Bounds.Minimum.Year + 1) * 12,
            new(RangeMonthExtent, Width: DateGridWidth, Height: RangeMonthExtent, Overscan: 1, MaxRealizedItems: 8)
            {
                AllowMouseContentDrag = true,
                AccessibilityItemScroll = new(labels.PreviousRangeMonth, labels.NextRangeMonth)
            })
    {
        private DateOnly? _firstMonth;

        protected override void RenderContent(UiImmediateContext ui)
        {
            var month = model.Value.Month;
            if (_firstMonth != month)
                Offset = ((month.Year - model.Bounds.Minimum.Year) * 12 + month.Month - 1) * RangeMonthExtent;
            var firstStop = ui.LayoutFocusCheckpoint;
            base.RenderContent(ui);
            ui.CollapseLayoutTabRegion(firstStop);
            var first = Math.Clamp((int)(Offset / RangeMonthExtent), 0, ItemCount - 1);
            _firstMonth = model.Bounds.Minimum.AddMonths(first);
            model.DisplayedMonth = _firstMonth.Value;
        }
    }

    private sealed class DateRangeMonths(DatePickerModel model, UiCalendarOptions options, UiColor? subheadContent,
        Material3DatePickerLabels labels, bool motionEnabled) : IUiVirtualListSource
    {
        public string GetKey(int index) => index.ToString(CultureInfo.InvariantCulture);
        public void Bind(UiWidget widget, int index) { }
        public UiWidget Create(int index)
        {
            var month = model.Bounds.Minimum.AddMonths(index);
            var heading = DateMonthTitle(options.System!, month);
            var body = new DatePickerCalendar(model, options with { AccessibleLabel = $"{options.AccessibleLabel}, {heading}" },
                labels, motionEnabled, month);
            var title = new DatePickerText<UiMediumTypeface, TitleSmallScale>(() => heading,
                theme => DateInk(theme, subheadContent), itemScrollHeading: true);
            return Dux.Column(new UiFlexOptions(),
                Dux.SizedBox(Dux.Padding(title, new(24, 14, 24, 0)), height: RangeMonthHeadingHeight), body);
        }
    }
}
