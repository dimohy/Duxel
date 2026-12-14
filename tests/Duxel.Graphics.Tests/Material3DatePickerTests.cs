using System.Globalization;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3DatePickerTests
{
    internal static void Run(Action<bool, string> check)
    {
        VerifyAppearanceAndFormat(check);
        VerifyHeaderAndModeMotion(check);
        VerifyBoundCalendarTypography(check);
        Material3DateNavigationTests.Run(check);
        var english = CultureInfo.GetCultureInfo("en-US");
        var window = new UiVector2(500, 550);
        var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        var announcements = new List<UiAccessibilityAnnouncement>();
        tree.Announcement += announcements.Add;
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);

        var jan = new DateOnly(2024, 1, 1);
        var feb = jan.AddMonths(1);
        var march = feb.AddMonths(1);
        var leap = new DateOnly(2024, 2, 29);
        var blocked = new DateOnly(2024, 2, 10);
        var selectable = new Material3SelectableDates(date => date != blocked, year => year != 2025);
        var single = new Material3DatePickerState(leap, jan.AddDays(19), minimumYear: 2024, maximumYear: 2026,
            selectableDates: selectable, culture: english);
        check(single.SelectedDate == leap && single.DisplayedMonth == jan && single.DisplayMode == Material3DatePickerDisplayMode.Picker,
            "The selected date and canonical displayed month are independent");
        single.DisplayedMonth = jan.AddYears(3);
        check(single.DisplayedMonth == jan, "An out-of-range displayed month leaves the previous month in place");
        single.SelectedDate = jan.AddYears(3);
        check(single.SelectedDate is null, "An out-of-range programmatic single selection clears the selection");
        single.SelectedDate = leap;
        var thai = new Material3DatePickerState(leap, culture: CultureInfo.GetCultureInfo("th-TH"));
        check(thai.DisplayedMonth == feb && thai.Culture.DateTimeFormat.Calendar is GregorianCalendar,
            "The localized picker keeps Gregorian date arithmetic for Thai culture");

        using var singlePicker = Material.DatePicker("Travel date", single);
        var screen = new PickerScreen(singlePicker);
        var formatter = new UiCultureCalendar(english);
        void Frame(UiInputState? input = null)
        {
            context.NewFrame(new UiFrameInfo(1f / 60, window, new(1, 1)) { PrefersReducedMotion = true },
                input ?? idle, new(0, 0, window.X, window.Y), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
            .Single(node => node.Node.Name == name && node.Node.Role == role);
        UiAccessibilityElement Day(DateOnly date) => tree.CaptureSnapshot().Elements.Single(node =>
            node.Node.Role == UiAccessibilityRole.GridCell
            && node.Node.Name.EndsWith(formatter.FormatFullDate(date), StringComparison.Ordinal));
        void Send(UiAccessibilityElement target, UiAccessibilityAction action, string? text = null)
        {
            if (tree.RequestAction(target.Node.Id, target.RuntimeId, action, text, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"The picker did not accept {action} for {target.Node.Name}.");
            Frame();
            Frame();
        }
        void Press(string name) => Send(Find(name, UiAccessibilityRole.Button), UiAccessibilityAction.Invoke);
        void Edit(string name, string digits) => Send(Find(name, UiAccessibilityRole.Edit), UiAccessibilityAction.SetValue, digits);
        void Key(UiKey key, KeyModifiers modifiers = KeyModifiers.None)
        {
            Frame(idle with { KeyEvents = [new(key, true, modifiers)] });
            Frame(idle with { KeyEvents = [new(key, false, modifiers)] });
            Frame();
        }
        void Paste(string text)
        {
            context.SetClipboard(new SingleLineInsertionTests.Clipboard(text));
            Key(UiKey.V, KeyModifiers.Ctrl);
        }
        UiInputState At(UiRect rect, float fraction = .5f)
            => idle with { MousePosition = new(rect.X + rect.Width * fraction, rect.Y + rect.Height / 2) };
        void Drag(UiRect rect, float from, float to)
        {
            var start = At(rect, from);
            var end = At(rect, to);
            Frame(start);
            Frame(start with { LeftMouseDown = true, LeftMousePressed = true });
            Frame(end with { LeftMouseDown = true });
            Frame(end with { LeftMouseReleased = true });
            Frame();
        }

        Frame();
        check(announcements.Count == 0 && Find($"Current selection: {formatter.FormatFullDate(leap)}", UiAccessibilityRole.Label).Node.Name.Length > 0,
            "The selected date is readable on initial display without a live announcement");
        Press("Next month");
        check(single.DisplayedMonth == feb && Day(leap).Node.Selected == true,
            "Calendar navigation updates the shared displayed month and shows the leap-day selection");
        check(announcements is [{ Message: "February 2024", Priority: UiAnnouncementPriority.Polite }],
            "Month navigation announces the new displayed month once");
        check(!Day(blocked).Node.Enabled, "A selectable-date predicate disables an individual day");
        Press(formatter.FormatMonthHeader(feb, leap));
        check(Find("Navigate to year 2024, Displayed year", UiAccessibilityRole.Button).Node.Focused
            && !Find("Navigate to year 2025", UiAccessibilityRole.Button).Node.Enabled,
            "Opening the year grid focuses the displayed year and disables unavailable years");
        Press("Navigate to year 2026");
        var february2026 = feb.AddYears(2);
        check(single.DisplayedMonth == february2026 && single.SelectedDate == leap,
            "Choosing a year preserves the displayed month and leaves the selected day unchanged");
        check(Find(formatter.FormatMonthHeader(february2026, february2026.AddDays(27)), UiAccessibilityRole.Button).Node.Focused,
            "Choosing a year returns keyboard focus to the month heading");
        single.DisplayedMonth = feb.AddYears(1);
        Frame();
        check(!Day(feb.AddYears(1)).Node.Enabled, "A programmatically shown month honors a blocked year");

        announcements.Clear();
        Press("Switch to text input");
        check(single.DisplayMode == Material3DatePickerDisplayMode.Input && single.DisplayedMonth == feb,
            "Switching to input mode returns the shared month to the selected date");
        check(Find("Select date", UiAccessibilityRole.Label).Node.Enabled,
            "The single-date editor uses the Material default input-mode title");
        check(announcements is [{ Priority: UiAnnouncementPriority.Polite } entered]
            && entered.Message == $"Entered date: {formatter.FormatFullDate(leap)}",
            "The input-mode headline announces its new description once");
        announcements.Clear();
        var entry = Find("Travel date", UiAccessibilityRole.Edit);
        check(entry.Node.Value == "02/29/2024", $"The locale's separators appear in the editable date ({entry.Node.Value})");
        check(entry.Node.GetHelpText() == "Expected format: MM/DD/YYYY.",
            "A populated date input exposes its expected format through accessible help");
        var typography = Material3Typography.GetMetrics(Material3TextStyle.BodyLarge);
        var font = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf");
        // The Material editor uses static text motion, including hinted glyph advances.
        const string projectedDate = "02/29/2024";
        var painted = Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance.CreateParagraph(
            new(projectedDate, [new(0, projectedDate.Length, font, null, typography.Size)
                { LetterSpacing = typography.LetterSpacing }]) { UseHintedAdvances = true }, vectorMetrics: true);
        var textLayout = entry.Node.TextLayout ?? throw new InvalidOperationException("Date input lacks projected text geometry.");
        var last = textLayout.Content.CharacterCount;
        var actualAdvance = textLayout.GetRangeExtents(last, last).X - textLayout.GetRangeExtents(0, 0).X;
        var expectedAdvance = painted.Lines.Span[0].Advance;
        check(last == projectedDate.Length && painted.Lines.Length == 1 && MathF.Abs(actualAdvance - expectedAdvance) <= 1,
            $"The date caret is at the end of the spaced, projected glyph run ({actualAdvance:0.##} vs {expectedAdvance:0.##} DIP)");
        Send(entry, UiAccessibilityAction.Focus);
        Key(UiKey.A, KeyModifiers.Ctrl);
        foreach (var (clipboard, reason) in new[] { ("03/12/2024", "separators"), ("031220247", "nine digits"),
            ("0312\r\n2024", "a line break"), ("0312X024", "a letter"), ("0312\t2024", "a tab") })
        {
            Paste(clipboard);
            var candidate = Find("Travel date", UiAccessibilityRole.Edit).Node;
            check(single.SelectedDate == leap && candidate.Value == "02/29/2024" && !candidate.Invalid
                && candidate.TextInfo is { SelectionStartUtf16: 0, SelectionEndUtf16: 10 },
                $"Pasting a date with {reason} leaves the date and selection intact");
        }
        Paste("03122024");
        var pastedDate = Find("Travel date", UiAccessibilityRole.Edit).Node;
        check(single.SelectedDate == march.AddDays(11) && pastedDate.Value == "03/12/2024"
            && pastedDate.TextInfo is { SelectionStartUtf16: 10, SelectionEndUtf16: 10 },
            "Pasting eight digits replaces the date and moves the caret past the projected separators");
        Edit("Travel date", "02292024");
        announcements.Clear();
        Edit("Travel date", "02302024");
        check(single.SelectedDate is null && Find("Travel date", UiAccessibilityRole.Edit).Node is
            { Invalid: true, ValidationMessage: "Enter a valid date. Expected format: MM/DD/YYYY." },
            "An impossible date clears the selection and explains the required format");
        check(announcements is [{ Message: "Entered date: None", Priority: UiAnnouncementPriority.Polite }],
            "Clearing the input date announces the input-specific empty state once");
        Edit("Travel date", "02102024");
        var blockedText = new Material3DatePickerFormat().FormatDate(blocked, english);
        check(Find("Travel date", UiAccessibilityRole.Edit).Node.ValidationMessage == $"This date is unavailable. Date: {blockedText}.",
            "The date input names the date rejected by the calendar's selectable-date predicate");
        Edit("Travel date", "01012023");
        check(Find("Travel date", UiAccessibilityRole.Edit).Node.ValidationMessage ==
            "The date is outside the allowed years. Allowed years: 2024–2026.",
            "The date input includes both configured year bounds");
        Edit("Travel date", "0312");
        check(single.SelectedDate is null && !Find("Travel date", UiAccessibilityRole.Edit).Node.Invalid
            && Find("Travel date", UiAccessibilityRole.Edit).Node.GetHelpText() == "Expected format: MM/DD/YYYY.",
            "A partial date shows format help instead of an error");
        Edit("Travel date", "03122024");
        check(single.SelectedDate == march.AddDays(11), "A complete valid input updates the shared date");
        Press("Switch to calendar input");
        check(single.DisplayedMonth == march && Day(march.AddDays(11)).Node.Selected == true,
            "Calendar mode returns to the date selected through text input");
        var grid = Find("Travel date", UiAccessibilityRole.Grid).Node.Bounds;
        Drag(grid, .84f, .16f);
        check(single.DisplayedMonth == march.AddMonths(1) && single.SelectedDate == march.AddDays(11),
            "Dragging across a day grid snaps to the next month without selecting a date");
        Frame(At(grid) with { MouseWheelHorizontal = -1 });
        Frame();
        check(single.DisplayedMonth == march && Day(march.AddDays(11)).Node.Selected == true,
            "Horizontal wheel input snaps to the previous month and preserves its selected cell");
        Send(Day(march.AddMonths(1).AddDays(-1)), UiAccessibilityAction.Focus);
        Frame(idle with { KeyEvents = [new(UiKey.RightArrow, true, KeyModifiers.None)] });
        Frame();
        check(single.DisplayedMonth == march.AddMonths(1) && Day(march.AddMonths(1)).Node.Focused,
            "Keyboard focus follows the first day of the next month across the page boundary");
        single.DisplayedMonth = jan;
        Frame();
        Drag(grid, .16f, .84f);
        check(single.DisplayedMonth == jan && single.SelectedDate == march.AddDays(11),
            "Dragging before the first supported month stops at the boundary without committing a day");
        screen.RightToLeft = true;
        Frame();
        grid = Find("Travel date", UiAccessibilityRole.Grid).Node.Bounds;
        Drag(grid, .16f, .84f);
        check(single.DisplayedMonth == feb, "A rightward drag advances a month in a right-to-left layout");
        screen.RightToLeft = false;
        Frame();
        Send(Day(feb), UiAccessibilityAction.Focus);
        Frame(idle with { KeyEvents = [new(UiKey.PageDown, true, KeyModifiers.Shift)] });
        Frame();
        check(single.DisplayedMonth == feb.AddYears(1), "The date formatter preserves calendar keyboard year navigation");

        var range = new Material3DateRangePickerState(initialDisplayedMonth: feb, minimumYear: 2024, maximumYear: 2024,
            selectableDates: selectable, culture: english);
        var rangeLabels = new Material3DatePickerLabels { InRange = "During this trip" };
        using var boundRange = Material.DateRangePicker("Travel range", range, new(Labels: rangeLabels));
        screen.Content = boundRange;
        Frame();
        check(Find("Start date: None, End date: None", UiAccessibilityRole.Label).Node.Name.Length > 0,
            "The empty range headline names both unselected endpoints");
        var first = feb.AddDays(14);
        var earlier = feb.AddDays(6);
        Send(Day(first), UiAccessibilityAction.Invoke);
        check(range.SelectedStartDate == first && range.SelectedEndDate is null,
            "The first range tap publishes a start date before an end date is chosen");
        check(Day(first).Node.Name == $"Start date, {formatter.FormatFullDate(first)}"
            && Find($"Start date: {formatter.FormatFullDate(first)}, End date: None", UiAccessibilityRole.Label).Node.Name.Length > 0,
            "A pending range describes only its chosen start date");
        Send(Day(earlier), UiAccessibilityAction.Invoke);
        check(range.SelectedStartDate == earlier && range.SelectedEndDate is null,
            "An earlier range tap restarts the selection from that date");
        check(Day(first).Node.Name == formatter.FormatFullDate(first),
            "Restarting a range removes the previous endpoint announcement from its cell");
        Send(Day(first), UiAccessibilityAction.Invoke);
        check(range.SelectedStartDate == earlier && range.SelectedEndDate == first && Day(blocked).Node.Selected == true,
            "A completed range paints its interior even when one date is individually unavailable");
        check(Day(earlier).Node.Name == $"Start date, {formatter.FormatFullDate(earlier)}"
            && Day(first).Node.Name == $"End date, {formatter.FormatFullDate(first)}"
            && Day(blocked).Node.Name == $"During this trip, {formatter.FormatFullDate(blocked)}" && !Day(blocked).Node.Enabled,
            "A completed range describes both endpoints and uses a customizable name for an unavailable interior day");
        Send(Day(first), UiAccessibilityAction.Invoke);
        check(range.SelectedStartDate == first && range.SelectedEndDate is null, "A tap after a complete range begins a new range");
        Send(Day(first), UiAccessibilityAction.Invoke);
        check(range.SelectedStartDate == first && range.SelectedEndDate == first, "The start and end can be the same day");
        var sameDay = formatter.FormatFullDate(first);
        check(Day(first).Node.Name == $"Start date, {sameDay}"
            && Find($"Start date: {sameDay}, End date: {sameDay}", UiAccessibilityRole.Label).Node.Name.Length > 0,
            "A same-day range uses the start role in the cell and names both endpoints in the headline");

        UiAccessibilityElement MonthHeading(DateOnly date) => Find(formatter.FormatMonthHeader(date, date.AddMonths(1).AddDays(-1)),
            UiAccessibilityRole.Label);
        void Scroll(UiAccessibilityElement item, UiAccessibilityScrollCommand command)
        {
            if (tree.RequestScroll(item.Node.Id, item.RuntimeId, command, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"The range calendar did not accept scrolling from {item.Node.Name}.");
            Frame();
            Frame();
        }
        var months = Find("Travel range, Calendar months", UiAccessibilityRole.Pane);
        var februaryHeading = MonthHeading(feb);
        check(februaryHeading.Node.ItemScrollViewport == months.Node.Id
            && februaryHeading.Node.ItemScroll is { CanGoBack: true, CanGoForward: true },
            "A month heading exposes both scroll directions on its own month viewport");
        var nextMonth = UiAccessibilityScrollCommand.ByAmount(UiAccessibilityScrollAmount.NoAmount, UiAccessibilityScrollAmount.LargeIncrement);
        var previousMonth = UiAccessibilityScrollCommand.ByAmount(UiAccessibilityScrollAmount.NoAmount, UiAccessibilityScrollAmount.SmallDecrement);
        Scroll(februaryHeading, nextMonth);
        check(range.DisplayedMonth == march && range.SelectedStartDate == first && range.SelectedEndDate == first,
            "Scrolling from a month heading goes exactly one month without changing the selected range");
        Scroll(MonthHeading(march), previousMonth);
        check(range.DisplayedMonth == feb && !Day(first).Node.Offscreen,
            "Scrolling from the following heading returns to the original month and selected day");
        var monthScroll = months.Node.Scroll!.Value;
        Scroll(months, UiAccessibilityScrollCommand.ByPercent(-1, 1.5 * monthScroll.VerticalOffset / monthScroll.VerticalMaximum * 100));
        check(range.DisplayedMonth == feb, "The standard scroll percentage can position the range viewport partway through a month");
        Scroll(Find("Travel range, Calendar months", UiAccessibilityRole.Pane), nextMonth);
        check(range.DisplayedMonth == march && MonthHeading(march).Node.Bounds.Y == februaryHeading.Node.Bounds.Y,
            "The native scroll action aligns the next header when the previous month was partly scrolled");
        range.DisplayedMonth = jan;
        Frame();
        check(MonthHeading(jan).Node.ItemScroll is { CanGoBack: false, CanGoForward: true },
            "The earliest month omits its backward action");
        var december = jan.AddMonths(11);
        range.DisplayedMonth = december;
        Frame();
        check(MonthHeading(december).Node.ItemScroll is { CanGoBack: true, CanGoForward: false },
            "The last month omits its forward action");
        range.DisplayedMonth = feb;
        Frame();

        var visibleCell = Day(first).Node.Bounds;
        var pointer = idle with { MousePosition = new(visibleCell.X + visibleCell.Width / 2, visibleCell.Y + visibleCell.Height / 2) };
        Frame(pointer);
        Frame(pointer with { MouseWheel = -16 });
        Frame(pointer);
        check(range.DisplayedMonth > feb && range.SelectedStartDate == first && range.SelectedEndDate == first,
            "The range calendar scrolls vertically to later months without changing either selected endpoint");
        range.DisplayedMonth = feb;
        Frame();
        check(!Day(first).Node.Offscreen && Day(first).Node.Selected == true,
            "An external month change restores the visible range month and selection");

        Press("Switch to text input");
        var startBounds = Find("Start date", UiAccessibilityRole.Edit).Node.Bounds;
        var endBounds = Find("End date", UiAccessibilityRole.Edit).Node.Bounds;
        check(Find("Enter dates", UiAccessibilityRole.Label).Node.Name.Length > 0
            && Find("Start date", UiAccessibilityRole.Edit).Node.GetHelpText() == "Expected format: MM/DD/YYYY."
            && Find("End date", UiAccessibilityRole.Edit).Node.GetHelpText() == "Expected format: MM/DD/YYYY.",
            "Range input uses its own title and gives both endpoints the expected format");
        check(MathF.Abs(endBounds.X - startBounds.X - startBounds.Width - 8) < 1,
            "The range input editors use the AndroidX eight-DIP gap");
        Edit("End date", "02142024");
        check(range.SelectedStartDate == first && range.SelectedEndDate is null
            && Find("End date", UiAccessibilityRole.Edit).Node.ValidationMessage == "The end date must be on or after the start date.",
            "A reversed end-date edit keeps the start and explains the ordering constraint");
        Edit("End date", "03022024");
        check(range.SelectedEndDate == march.AddDays(1), "Range text entry supports endpoints in different months");
        Send(Find("End date", UiAccessibilityRole.Edit), UiAccessibilityAction.Focus);
        Key(UiKey.A, KeyModifiers.Ctrl);
        Paste("0304\n2024");
        check(range.SelectedStartDate == first && range.SelectedEndDate == march.AddDays(1)
            && Find("End date", UiAccessibilityRole.Edit).Node.Value == "03/02/2024",
            "A multiline paste leaves both range endpoints intact");
        range.SetSelection(march, feb);
        check(range.SelectedStartDate is null && range.SelectedEndDate is null, "A reversed programmatic range clears both endpoints atomically");

        var open = new UiState<bool>(true);
        var confirmed = 0;
        var dismissalRequests = 0;
        var acceptDismissal = false;
        void RequestDismissal()
        {
            dismissalRequests++;
            if (acceptDismissal) open.Value = false;
        }
        using var dialog = Material.DatePickerDialog("Choose a travel date", open.Binding,
            Material.DatePicker("Travel dialog date", single),
            Material.TextButton("Apply travel date", () =>
            {
                if (!single.SelectedDate.HasValue) return;
                confirmed++;
                open.Value = false;
            }),
            Material.TextButton("Cancel travel date", () => open.Value = false),
            new(MotionEnabled: false), RequestDismissal);
        screen.Content = dialog;
        Frame();
        UiRect DialogBounds() => Find("Choose a travel date", UiAccessibilityRole.Dialog).Node.Bounds;
        var wide = DialogBounds();
        var applyBounds = Find("Apply travel date", UiAccessibilityRole.Button).Node.Bounds;
        var cancelBounds = Find("Cancel travel date", UiAccessibilityRole.Button).Node.Bounds;
        check(wide.Width == 360 && wide.Height <= 568 && applyBounds.X + applyBounds.Width == wide.X + wide.Width - 6
            && applyBounds.Y + applyBounds.Height == wide.Y + wide.Height - 8 && cancelBounds.X + cancelBounds.Width + 8 == applyBounds.X,
            "The date dialog uses the modal width and aligns its two actions at the logical end");
        screen.RightToLeft = true;
        Frame();
        check(Find("Apply travel date", UiAccessibilityRole.Button).Node.Bounds.X == DialogBounds().X + 6,
            "The date dialog mirrors its logical action end in RTL");
        screen.RightToLeft = false;
        window = new(500, 230);
        Frame();
        check(DialogBounds().Height == 230 && !Find("Apply travel date", UiAccessibilityRole.Button).Node.Offscreen
            && !Find("Cancel travel date", UiAccessibilityRole.Button).Node.Offscreen,
            "A short date dialog scrolls only its content and keeps both actions visible");
        window = new(180, 260);
        Frame();
        applyBounds = Find("Apply travel date", UiAccessibilityRole.Button).Node.Bounds;
        cancelBounds = Find("Cancel travel date", UiAccessibilityRole.Button).Node.Bounds;
        check(applyBounds.Y < cancelBounds.Y && !Find("Cancel travel date", UiAccessibilityRole.Button).Node.Offscreen,
            "A narrow date dialog stacks the confirm action above dismissal");
        window = new(500, 550);
        Frame();
        Press("Switch to text input");
        check(single.DisplayMode == Material3DatePickerDisplayMode.Input && DialogBounds().Height < wide.Height,
            "The date dialog shrinks around its shorter text input");
        Send(Find("Travel dialog date", UiAccessibilityRole.Edit), UiAccessibilityAction.Focus);
        Key(UiKey.Tab);
        check(Find("Cancel travel date", UiAccessibilityRole.Button).Node.Focused, "Tab from the date field focuses Cancel first");
        Key(UiKey.Tab);
        check(Find("Apply travel date", UiAccessibilityRole.Button).Node.Focused, "Tab moves from Cancel to Apply");
        Key(UiKey.Tab);
        check(Find("Switch to calendar input", UiAccessibilityRole.Button).Node.Focused,
            "Tab from Apply wraps to the first control inside the dialog");
        Key(UiKey.Tab, KeyModifiers.Shift);
        check(Find("Apply travel date", UiAccessibilityRole.Button).Node.Focused, "Shift+Tab wraps to Apply inside the dialog");
        Key(UiKey.Tab, KeyModifiers.Shift);
        check(Find("Cancel travel date", UiAccessibilityRole.Button).Node.Focused, "Shift+Tab moves from Apply to Cancel");
        Key(UiKey.Tab, KeyModifiers.Shift);
        check(Find("Travel dialog date", UiAccessibilityRole.Edit).Node.Focused, "Shift+Tab from Cancel returns to the date field");
        Edit("Travel dialog date", "02302024");
        var dialogHelp = Find("Travel dialog date", UiAccessibilityRole.Edit).Node.GetHelpText();
        check(dialogHelp == "Enter a valid date. Expected format: MM/DD/YYYY."
            && !Find("Apply travel date", UiAccessibilityRole.Button).Node.Offscreen,
            $"The date dialog keeps its action visible and exposes the complete error once ({dialogHelp})");
        Press("Apply travel date");
        check(open.Value && confirmed == 0 && dismissalRequests == 0, "The confirm action leaves an invalid date draft in the open dialog");
        Edit("Travel dialog date", "02292024");
        Press("Apply travel date");
        check(!open.Value && confirmed == 1 && dismissalRequests == 0, "Valid confirmation is handled by the caller's button");
        open.Value = true;
        Frame();
        Press("Cancel travel date");
        check(!open.Value && confirmed == 1 && dismissalRequests == 0, "Cancel does not trigger the dismissal request callback");
        open.Value = true;
        Frame();
        Send(Find("Travel dialog date", UiAccessibilityRole.Edit), UiAccessibilityAction.Focus);
        Frame(idle with { KeyEvents = [new(UiKey.Escape, true, KeyModifiers.None)] });
        check(open.Value && dismissalRequests == 1, $"A caller can decline a request to dismiss the date dialog (requests: {dismissalRequests})");
        acceptDismissal = true;
        Frame(idle with { MousePosition = new(2, 2), LeftMouseDown = true, LeftMousePressed = true });
        Frame(idle with { MousePosition = new(2, 2), LeftMouseReleased = true });
        check(!open.Value && dismissalRequests == 2, $"An outside click can dismiss the date dialog through the caller callback (requests: {dismissalRequests})");
    }

    private static void VerifyHeaderAndModeMotion(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(2, false, PresentationTestPlatform.Create(500, 620));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var english = CultureInfo.GetCultureInfo("en-US");
        var date = new DateOnly(2024, 2, 29);
        var single = new Material3DatePickerState(date, culture: english);
        var range = new Material3DateRangePickerState(date, date.AddDays(3), culture: english);
        var fill = new UiColor(226, 217, 239);
        var divider = new UiColor(92, 68, 113);
        var colors = new Material3DatePickerColors(Container: fill, Divider: divider);
        using var singlePicker = Material.DatePicker("Single date", single, new(Colors: colors)
        {
            TitleContent = Material.Text("Header title"),
            HeadlineContent = Material.Text("Header headline")
        });
        using var rangePicker = Material.DateRangePicker("Range dates", range, new(ShowModeToggle: false, Colors: colors));
        using var titleless = Material.DatePicker("Titleless", new Material3DatePickerState(date, culture: english),
            new(ShowTitle: false, ShowHeadline: false, ShowModeToggle: false, Colors: colors));
        UiWidget active = singlePicker;
        var rtl = false;

        var calendar = Frame();
        var title = Node("Header title", UiAccessibilityRole.Label);
        check(calendar.Divider.Y - calendar.Surface.Y == 119 && title.Bounds.X == calendar.Surface.X + 24
            && Node("Header headline", UiAccessibilityRole.Label).Bounds.Y > title.Bounds.Y
            && All().All(node => node is not { Name: "Single date", Role: UiAccessibilityRole.Label }),
            "Custom title and headline use the single-calendar header's 120 DIP and logical start padding");
        rtl = true;
        Frame();
        var mirrored = Node("Header title", UiAccessibilityRole.Label).Bounds;
        check(calendar.Surface.X + calendar.Surface.Width - mirrored.X - mirrored.Width == 24,
            "The date header mirrors the custom title in a right-to-left layout");
        rtl = false;

        single.DisplayMode = Material3DatePickerDisplayMode.Input;
        Frame();
        var middle = Frame(.065f);
        check(middle.Surface.Height < calendar.Surface.Height && middle.Groups >= 1
            && All().All(node => node.Role != UiAccessibilityRole.Grid),
            "Single-date entry animates height and paint while only the incoming page publishes accessibility");
        var settledInput = Frame(.55f);
        Frame();
        var entry = Node("Single date", UiAccessibilityRole.Edit);
        check(middle.Surface.Height > settledInput.Surface.Height && settledInput.Groups == 0
            && entry.Focused && entry.Value == "02/29/2024" && single.SelectedDate == date,
            "The single-date editor retains the date, receives focus after entry and releases transition paint");

        single.DisplayMode = Material3DatePickerDisplayMode.Picker;
        Frame();
        var reopening = Frame(.045f);
        single.DisplayMode = Material3DatePickerDisplayMode.Input;
        Frame();
        Frame(.6f);
        check(reopening.Surface.Height > settledInput.Surface.Height && Node("Single date", UiAccessibilityRole.Edit).Value == "02/29/2024"
            && single.SelectedDate == date, "Reversing a calendar transition preserves the selected date and lands on its text editor");
        single.DisplayMode = Material3DatePickerDisplayMode.Picker;
        var reduced = Frame(reduced: true);
        check(reduced.Surface.Height == calendar.Surface.Height && reduced.Groups == 0
            && All().Any(node => node.Role == UiAccessibilityRole.Grid),
            "Reduced motion switches to the full calendar height without composited transition paint");

        active = rangePicker;
        var rangeCalendar = Frame();
        check(rangeCalendar.Divider.Y - rangeCalendar.Surface.Y == 67
            && Node("Range dates", UiAccessibilityRole.Label).Bounds.X == rangeCalendar.Surface.X + 64,
            "A range date header reserves 68 DIP and starts at the range spec's 64 DIP inset");
        range.DisplayMode = Material3DatePickerDisplayMode.Input;
        Frame();
        var rangeMiddle = Frame(.035f);
        var rangeInput = Frame(.4f);
        check(rangeMiddle.Surface.Height == rangeCalendar.Surface.Height && rangeMiddle.Groups >= 1
            && rangeInput.Surface.Height < rangeCalendar.Surface.Height
            && Node("Start date", UiAccessibilityRole.Edit).Value == "02/29/2024"
            && Node("End date", UiAccessibilityRole.Edit).Value == "03/03/2024",
            "The range picker crossfades at the larger height and preserves both endpoints");

        active = titleless;
        var hiddenHeader = Frame();
        check(hiddenHeader.Divider == default && All().All(node => node.Role != UiAccessibilityRole.Button
            || node.Name != "Switch to text input"), "Hiding all date-header slots removes the header divider and mode button");
        var inputState = new Material3DatePickerState(date, culture: english);
        using var noFocus = Material.DatePicker("No autofocus", inputState, new()
            { FocusInputOnEntry = false, MotionEnabled = false });
        active = noFocus;
        Frame();
        inputState.DisplayMode = Material3DatePickerDisplayMode.Input;
        var immediate = Frame();
        Frame(.3f);
        check(immediate.Groups == 0 && !Node("No autofocus", UiAccessibilityRole.Edit).Focused,
            "Per-picker motion and automatic editor focus can be turned off independently");

        (UiRect Surface, UiRect Divider, int Groups) Frame(float delta = 1f / 60, bool reduced = false)
        {
            using var draw = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                if (rtl)
                {
                    using var direction = ui.BeginFluentProvider(null, direction: UiFlowDirection.RightToLeft);
                    active.Render(ui);
                }
                else active.Render(ui);
            }, null, deltaTime: delta, prefersReducedMotion: reduced);
            UiRect surface = default;
            UiRect line = default;
            foreach (var list in draw.DrawLists)
            {
                if (list.RectFilledPrimitives is not { } frames)
                    continue;
                foreach (var frame in frames)
                {
                    if (frame.Color == fill) surface = frame.Rect;
                    if (frame.Color == divider) line = frame.Rect;
                }
            }
            return (surface, line, draw.TextureUpdates.Count(update => update.Kind == UiTextureUpdateKind.RenderPaintGroup));
        }

        UiAccessibilityNode[] All() => tree.CaptureSnapshot().Elements.Select(element => element.Node).ToArray();
        UiAccessibilityNode Node(string name, UiAccessibilityRole role) => All().Single(node => node.Name == name && node.Role == role);
    }

    private static void VerifyBoundCalendarTypography(Action<bool, string> check)
    {
        const int width = 560, height = 540;
        var day = new DateOnly(2024, 2, 29);
        var dates = new UiCultureCalendar(CultureInfo.GetCultureInfo("en-US"));
        var options = new UiCalendarOptions(System: dates, Today: day.AddDays(-1), AccessibleLabel: "Calendar");
        var ink = new UiColor(182, 32, 51);
        var colors = Material3Theme.LightColors with { OnPrimary = ink };
        Material3ThemeTextRole[] typography = [new(Material3TextStyle.BodyLarge, new(30, 38))];
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);

        (float WeekdayHeight, float DayHeight, int InkHeight, byte[] Pixels) Capture(UiWidget calendar, bool scoped)
        {
            using var content = Material.MaterialTheme(calendar, new(Colors: colors, Typography: scoped ? typography : null));
            var pixels = fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
                content.Render(ui);
            });
            var gridCells = tree.CaptureSnapshot().Elements
                .Select(element => element.Node).Where(node => node.Role == UiAccessibilityRole.GridCell).ToArray();
            var weekday = gridCells.First(node => node.GridItem?.Row == 0).Bounds;
            var selected = gridCells.Single(node => node.Name.EndsWith(dates.FormatFullDate(day), StringComparison.Ordinal)
                && node.Selected == true).Bounds;
            var top = (int)(selected.Y + selected.Height);
            var bottom = (int)selected.Y;
            for (var y = bottom; y < (int)(selected.Y + selected.Height); y++)
            for (var x = (int)selected.X; x < (int)(selected.X + selected.Width); x++)
            {
                var sample = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * width + x) * 4, 4));
                if (sample != ink.Rgba)
                    continue;
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y + 1);
            }
            return (weekday.Height, selected.Height, Math.Max(0, bottom - top), pixels);
        }

        UiWidget Single() => Material.DatePicker("Calendar", new UiState<DateOnly?>(day).Binding, options);
        UiWidget Range() => Material.DateRangePicker("Calendar",
            new UiState<UiCalendarDateRange?>(new(day.AddDays(-2), day)).Binding, options);
        foreach (var (kind, factory) in new (string Kind, Func<UiWidget> Factory)[] { ("single", Single), ("range", Range) })
        {
            var standard = Capture(factory(), scoped: false);
            var themed = Capture(factory(), scoped: true);
            check(standard is { WeekdayHeight: 24, DayHeight: 40, InkHeight: > 0 } &&
                themed.WeekdayHeight == 38 && themed.DayHeight == 50 && themed.InkHeight > standard.InkHeight,
                $"Bound Material {kind} calendar uses BodyLarge for layout and selected-day ink " +
                $"({standard.WeekdayHeight}/{standard.DayHeight}/{standard.InkHeight} to {themed.WeekdayHeight}/{themed.DayHeight}/{themed.InkHeight})");
        }

        UiWidget FluentCalendar() => Dux.Calendar(new UiState<DateOnly?>(day).Binding, options);
        var normal = Capture(FluentCalendar(), scoped: false);
        var inMaterialScope = Capture(FluentCalendar(), scoped: true);
        check(normal.WeekdayHeight == inMaterialScope.WeekdayHeight && normal.DayHeight == inMaterialScope.DayHeight
            && normal.Pixels.AsSpan().SequenceEqual(inMaterialScope.Pixels),
            "The common calendar keeps its Fluent text and pixels inside a Material typography scope");
    }

    private static void VerifyAppearanceAndFormat(Action<bool, string> check)
    {
        const int width = 500;
        const int height = 570;
        // Pixel() below indexes readback rows by this exact width, including on scaled monitors.
        using var fixture = new PresentationReuseTests.Fixture(2, false, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);

        var english = CultureInfo.GetCultureInfo("en-US");
        var today = DateOnly.FromDateTime(DateTime.Today);
        var month = new DateOnly(today.Year, today.Month, 1);
        var selected = today.Day == 8 ? month.AddDays(8) : month.AddDays(7);
        var blocked = today.Day == 12 ? month.AddDays(12) : month.AddDays(11);
        var state = new Material3DatePickerState(selected, month, minimumYear: today.Year - 2, maximumYear: today.Year + 2,
            selectableDates: new(date => date != blocked, year => year != today.Year + 1), culture: english);
        var options = new Material3DatePickerOptions(Colors: new(
            Container: Ink(0), TitleContent: Ink(1), HeadlineContent: Ink(2), WeekdayContent: Ink(3), SubheadContent: Ink(4),
            NavigationContent: Ink(5), YearContent: Ink(6), DisabledYearContent: Ink(7), CurrentYearContent: Ink(8),
            SelectedYearContent: Ink(9), DisabledSelectedYearContent: Ink(10), SelectedYearContainer: Ink(11),
            DisabledSelectedYearContainer: Ink(12), DayContent: Ink(13), DisabledDayContent: Ink(14), SelectedDayContent: Ink(15),
            DisabledSelectedDayContent: Ink(16), SelectedDayContainer: Ink(17), DisabledSelectedDayContainer: Ink(18),
            TodayContent: Ink(19), TodayDateBorder: Ink(20), DayInSelectionRangeContent: Ink(21),
            DayInSelectionRangeContainer: Ink(22), Divider: Ink(23),
            DateTextFieldColors: new(Unfocused: new(Indicator: Ink(24)), Error: new(SupportingText: Ink(25)))),
            Format: new TrackingDateFormat()) { FocusInputOnEntry = false };
        var formatter = (TrackingDateFormat)options.Format!;
        using var picker = Material.DatePicker("Appearance date", state, options);
        UiWidget shown = picker;
        using var initialDraw = fixture.Build(Draw, null, prefersReducedMotion: true);
        var pixels = fixture.Render(initialDraw);
        int[] calendarColors = [0, 1, 2, 3, 5, 13, 14, 15, 17, 23];
        var painted = RasterColors(pixels);
        var missingColors = calendarColors.Where(index => !painted.Contains(Ink(index).Rgba)).ToArray();
        check(missingColors.Length == 0,
            $"The date picker paints its surface, header, navigation, weekday, normal, disabled and selected colors (missing: {string.Join(", ", missingColors)})");
        var todayCell = Find($"Today, {formatter.FormatDate(today, english, true)}", UiAccessibilityRole.GridCell).Node;
        var todayBorder = initialDraw.DrawLists.Any(list => list.RectFilledPrimitives is { } frames
            && frames.Any(frame => frame.BorderColor == Ink(20) && frame.BorderThickness == 1));
        var todayText = initialDraw.DrawLists.Any(list => list.Vertices.Any(vertex => vertex.Color == Ink(19)));
        check(todayCell.Enabled && !todayCell.Offscreen && todayCell.Selected != true && todayText && todayBorder,
            $"The today cell supplies separate text and one-pixel outline colors (text: {todayText}, outline: {todayBorder})");
        var monthLabel = formatter.FormatMonthYear(month, english);
        var description = formatter.FormatDate(selected, english, forAccessibility: true);
        check(formatter.VisibleDateCalls > 0 && Find(monthLabel, UiAccessibilityRole.Button).Node.Enabled
            && Find($"Current selection: {description}", UiAccessibilityRole.Label).Node.Name == $"Current selection: {description}"
            && Find(description, UiAccessibilityRole.GridCell).Node.Selected == true,
            "A custom formatter reaches the visible headline, month button, spoken headline and date cell");

        state.SelectedDate = blocked;
        pixels = Frame();
        check(ColorsPresent(pixels, 16, 18) && !Find(formatter.FormatDate(blocked, english, true), UiAccessibilityRole.GridCell).Node.Enabled,
            "A programmatically selected, unavailable date paints the disabled selected text and fill");

        state.DisplayedMonth = month.AddYears(-1);
        Frame();
        pixels = Send(formatter.FormatMonthYear(state.DisplayedMonth, english), UiAccessibilityRole.Button, UiAccessibilityAction.Invoke);
        check(ColorsPresent(pixels, 6, 7, 8, 9, 11, 20),
            "The year grid paints neutral, disabled, current and selected colors independently");
        state.DisplayedMonth = month.AddYears(1);
        pixels = Frame();
        check(ColorsPresent(pixels, 10, 12), "A displayed unavailable year paints the disabled selected year colors");
        state.SelectedDate = selected;
        state.DisplayMode = Material3DatePickerDisplayMode.Input;
        pixels = Frame();
        var dateEditor = Find("Appearance date", UiAccessibilityRole.Edit);
        check(ColorsPresent(pixels, 24) && dateEditor.Node.Value == selected.ToString("MM/dd/yyyy", english),
            "Date input inherits text-field colors and keeps the locale's numeric editing format");
        pixels = Send("Appearance date", UiAccessibilityRole.Edit, UiAccessibilityAction.SetValue, "02302024");
        check(ColorsPresent(pixels, 25) && Find("Appearance date", UiAccessibilityRole.Edit).Node.Invalid,
            "The date editor uses the caller's supporting text color for validation");

        var range = new Material3DateRangePickerState(month.AddDays(2), month.AddDays(6), culture: english);
        using var rangePicker = Material.DateRangePicker("Appearance range", range, options);
        shown = rangePicker;
        pixels = Frame();
        check(ColorsPresent(pixels, 4, 21, 22) && Find($"Appearance range, {monthLabel}", UiAccessibilityRole.Grid).Node.Bounds.Width > 0,
            "The range picker paints its month heading and range band and exposes the formatted month name");
        range.SetSelection(today, today);
        Frame();
        check(Find($"Start date, Today, {formatter.FormatDate(today, english, true)}", UiAccessibilityRole.GridCell).Node.Selected == true,
            "A range endpoint on the current day announces its role before Today and the custom date");

        var open = new UiState<bool>(true);
        using var dialog = Material.DatePickerDialog("Colored date modal", open.Binding,
            Material.DatePicker("Modal date", new Material3DatePickerState(selected, culture: english), options),
            Material.TextButton("Apply", () => open.Value = false), options: new(MotionEnabled: false));
        shown = dialog;
        pixels = Frame();
        var modal = Find("Colored date modal", UiAccessibilityRole.Dialog).Node.Bounds;
        check(Pixel(pixels, (int)modal.X + 30, (int)(modal.Y + modal.Height) - 16) == Ink(0).Rgba,
            "A date dialog reuses the picker's custom container color under the footer");

        var forced = new UiForcedColorPalette(new(4, 8, 16), new(240, 230, 220), new(110, 120, 130),
            new(10, 90, 180), new(250, 240, 230), new(30, 200, 220), new(20, 30, 40), new(210, 220, 230));
        fixture.Context.SetDesign(Material3Theme.Dark with { Theme = forced.Apply(Material3Theme.Dark.Theme) });
        pixels = Frame();
        check(Pixel(pixels, (int)modal.X + 30, (int)(modal.Y + modal.Height) - 16) == forced.Canvas.Rgba
            && !ColorsPresent(pixels, 0), "Contrast colors override the date picker and dialog container colors together");

        fixture.Context.SetDesign(Material3Theme.Dark);
        using var dark = Material.DatePicker("Default dark date", new Material3DatePickerState(selected, culture: english));
        shown = dark;
        pixels = Frame();
        var darkContainer = Material3Theme.DarkColors.SurfaceContainerHigh ?? Material3Theme.DarkColors.SurfaceContainer;
        check(Pixel(pixels, 12, 12) == darkContainer.Rgba, "The default date picker resolves its dark Material surface role");

        var leap = new DateOnly(2024, 2, 29);
        var typed = new Material3DatePickerState(culture: english, initialDisplayMode: Material3DatePickerDisplayMode.Input);
        using var typedPicker = Material.DatePicker("Date selection", typed, new(Colors: new(
            DateTextFieldColors: new(Cursor: Ink(26)))));
        shown = typedPicker;
        Frame();
        Send("Date selection", UiAccessibilityRole.Edit, UiAccessibilityAction.Focus);
        var keyboard = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var digit in "02292024")
            pixels = Frame(keyboard with { CharEvents = [new(digit)] });
        check(typed.SelectedDate == leap, "Typing eight digits updates the projected date");
        VerifyPaintedCaret(pixels, 10);
        VerifyPaintedCaret(Frame(keyboard with { KeyEvents = [new(UiKey.LeftArrow, true, 0)] }), 9);
        Frame(keyboard with { KeyEvents = [new(UiKey.LeftArrow, false, 0)] });
        Frame(keyboard with { KeyEvents = [new(UiKey.End, true, 0)] });
        VerifyPaintedCaret(Frame(keyboard with { KeyEvents = [new(UiKey.End, false, 0)] }), 10);

        var tallOpen = new UiState<bool>(true);
        var backRequests = 0;
        var modalColor = Material3Theme.DarkColors.Surface;
        using var noTint = Material.DatePickerDialog("Default tone", tallOpen.Binding, Dux.SizedBox(height: 80),
            Material.TextButton("Keep date", () => tallOpen.Value = false),
            options: new(ContainerColor: modalColor, MotionEnabled: false));
        shown = noTint;
        pixels = Frame();
        var noTintBounds = Find("Default tone", UiAccessibilityRole.Dialog).Node.Bounds;
        check(Pixel(pixels, (int)(noTintBounds.X + noTintBounds.Width / 2), (int)(noTintBounds.Y + 3)) == modalColor.Rgba,
            "The default date dialog leaves a custom surface color untinted");

        using var tallDialog = Material.DatePickerDialog("Room for dates", tallOpen.Binding, Dux.SizedBox(height: 700),
            Material.TextButton("Keep date", () => tallOpen.Value = false),
            options: new(Width: 320, DismissOnOutside: false, DismissOnEscape: false, MotionEnabled: false,
                ContainerColor: modalColor, TonalElevation: 12) { Corners = new(TopStart: new(Radius: 42)) },
            onDismissRequest: () =>
            {
                backRequests++;
                tallOpen.Value = false;
            });
        shown = tallDialog;
        pixels = Frame();
        var tallBounds = Find("Room for dates", UiAccessibilityRole.Dialog).Node.Bounds;
        var left = (int)tallBounds.X;
        var top = (int)tallBounds.Y;
        var fill = Pixel(pixels, left + 160, top + 3);
        var startCorner = Pixel(pixels, left + 3, top + 3);
        var endCorner = Pixel(pixels, left + 300, top + 3);
        check(tallBounds is { Width: 320, Height: 568 }, $"The date dialog caps growing content at 568 DIP ({tallBounds})");
        check(fill != modalColor.Rgba && startCorner != fill && endCorner == fill,
            $"The date dialog applies custom tonal elevation and logical corners ({modalColor.Rgba:X8} → {fill:X8}, corners {startCorner:X8} and {endCorner:X8})");
        check(tree.CaptureSnapshot().Elements.Count(node => node.Node.Role == UiAccessibilityRole.Button) == 1,
            "The optional dismissal button leaves a single caller-owned action in the modal");
        var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        Send("Keep date", UiAccessibilityRole.Button, UiAccessibilityAction.Focus);
        Frame(idle with { KeyEvents = [new(UiKey.Escape, true, 0)] });
        Frame(idle with { MousePosition = new(2, 2), LeftMouseDown = true, LeftMousePressed = true });
        Frame(idle with { MousePosition = new(2, 2), LeftMouseReleased = true });
        check(tallOpen.Value && backRequests == 0, "Configured date-dialog properties suppress Escape and backdrop dismissal");
        Frame(idle with { KeyEvents = [new(UiKey.BrowserBack, true, 0)] });
        check(!tallOpen.Value && backRequests == 1, "The platform Back key requests dismissal independently of Escape");

        void VerifyPaintedCaret(byte[] frame, int offset)
        {
            var editor = Find("Date selection", UiAccessibilityRole.Edit).Node;
            var text = editor.TextLayout ?? throw new InvalidOperationException("Date input lacks projected text geometry.");
            var bounds = text.GetRangeExtents(offset, offset);
            var expectedX = (int)MathF.Round(bounds.X);
            var (paintedX, litRows) = Enumerable.Range((int)editor.Bounds.X, (int)editor.Bounds.Width)
                .Select(x => (X: x, Rows: Enumerable.Range((int)bounds.Y, (int)bounds.Height)
                    .Count(y => Pixel(frame, x, y) == Ink(26).Rgba)))
                .MaxBy(column => column.Rows);
            var selection = editor.TextInfo;
            check(selection is { } range && range.SelectionStartUtf16 == offset && range.SelectionEndUtf16 == offset
                && Math.Abs(paintedX - expectedX) <= 1 && litRows >= bounds.Height / 2,
                $"Date caret at boundary {offset} (selection: {selection?.SelectionStartUtf16}–{selection?.SelectionEndUtf16}, " +
                $"expected x: {expectedX}, painted x: {paintedX}, painted rows: {litRows})");
        }

        byte[] Frame(UiInputState? input = null) => fixture.Capture(Draw, input, prefersReducedMotion: true);
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            shown.Render(ui);
        }
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(
            element => element.Node.Name == name && element.Node.Role == role);
        byte[] Send(string name, UiAccessibilityRole role, UiAccessibilityAction action, string? value = null)
        {
            var target = Find(name, role);
            if (tree.RequestAction(target.Node.Id, target.RuntimeId, action, value, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Could not request {action} for {name}.");
            Frame();
            return Frame();
        }

        static UiColor Ink(int index) => new((byte)(200 - index * 5), (byte)(20 + index * 7), (byte)(88 + index * 3));
        static uint Pixel(byte[] pixels, int x, int y)
            => System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * width + x) * 4, 4));
        static bool ColorsPresent(byte[] pixels, params int[] indices)
        {
            var colors = RasterColors(pixels);
            return indices.All(index => colors.Contains(Ink(index).Rgba));
        }
        static HashSet<uint> RasterColors(byte[] pixels)
        {
            var found = new HashSet<uint>();
            for (var index = 0; index < pixels.Length; index += 4)
                found.Add(System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(index, 4)));
            return found;
        }
    }

    private sealed record TrackingDateFormat() : Material3DatePickerFormat("'Month' yyyy-MM", "yyyy-MM-dd", "'Full date' dddd yyyy-MM-dd")
    {
        internal int VisibleDateCalls { get; private set; }

        public override string FormatDate(DateOnly date, CultureInfo culture, bool forAccessibility = false)
        {
            if (!forAccessibility)
                VisibleDateCalls++;
            return base.FormatDate(date, culture, forAccessibility);
        }
    }

    private sealed class PickerScreen(UiWidget content) : UiScreen
    {
        internal UiWidget Content { get; set; } = content;
        internal bool RightToLeft { get; set; }
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            using var direction = ui.BeginFluentProvider(null,
                direction: RightToLeft ? UiFlowDirection.RightToLeft : UiFlowDirection.LeftToRight);
            Content.Render(ui);
        }
    }
}
