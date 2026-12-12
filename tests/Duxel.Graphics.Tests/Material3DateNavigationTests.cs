using System.Globalization;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3DateNavigationTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(2, false, PresentationTestPlatform.Create(500, 640));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var culture = CultureInfo.GetCultureInfo("en-US");
        var month = new DateOnly(2024, 2, 1);
        var leap = month.AddDays(28);
        var dayFill = new UiColor(111, 45, 175);
        var yearFill = new UiColor(19, 111, 203);
        var single = new Material3DatePickerState(leap, minimumYear: 2022, maximumYear: 2030,
            selectableDates: new(IsSelectableYear: year => year != 2025), culture: culture);
        var range = new Material3DateRangePickerState(leap, leap.AddDays(4), culture: culture);
        var options = new Material3DatePickerOptions(ShowTitle: false, ShowHeadline: false, ShowModeToggle: false,
            Colors: new(SelectedDayContainer: dayFill, SelectedYearContainer: yearFill));
        using var singleView = WithNeighbors(Material.DatePicker("Single calendar", single, options));
        using var rangeView = WithNeighbors(Material.DateRangePicker("Range calendar", range, options));
        UiWidget active = singleView;
        var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        UiWidget WithNeighbors(UiWidget picker) => Dux.Column(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min),
            Material.Button("Before dates", static () => { }), picker, Material.Button("After dates", static () => { }));

        Frame();
        var bottom = Find("After dates").Node.Bounds.Y;
        check(Find("February 2024").Node is { SupportsExpand: true, SupportsCollapse: false }
            && Find("February 2024").Node.GetHelpText() == "Switch to year selection",
            "The month heading exposes its collapse state and the year selection action");
        Send("February 2024", UiAccessibilityRole.Button, UiAccessibilityAction.Expand);
        var opening = Frame(.035f);
        check(opening.Groups > 0 && Find("After dates").Node.Bounds.Y == bottom
            && Elements().All(e => e.Node.Role != UiAccessibilityRole.Grid),
            "The year pane expands and fades over the calendar without shifting neighboring controls or exposing underlying dates");
        Frame(.45f);
        Frame();
        check(Find("February 2024").Node is { SupportsExpand: false, SupportsCollapse: true }
            && Find("February 2024").Node.GetHelpText() == "Switch to day selection"
            && Find("Year selection", UiAccessibilityRole.Pane).Node.Enabled,
            "Expanding the heading exposes the named year viewport and the action to return to days");
        check(FindYear(2024).Node.Focused && !FindYear(2025).Node.Enabled && Find("After dates").Node.Bounds.Y == bottom,
            "The open year pane focuses the displayed year and preserves its location");
        Key(UiKey.RightArrow);
        check(FindYear(2026).Node.Focused, "Right arrow moves through the year grid past an unavailable year");
        Key(UiKey.DownArrow);
        check(FindYear(2029).Node.Focused, "Down arrow moves to the same column of the next year row");
        Key(UiKey.Tab, KeyModifiers.Shift);
        check(Find("February 2024").Node.Focused, "Shift+Tab from any year returns to the month heading");
        Key(UiKey.Tab);
        check(FindYear(2024).Node.Focused, "Tab from the expanded heading re-enters at the displayed year");
        Key(UiKey.Tab);
        check(Find("After dates").Node.Focused, "Tab from the displayed year exits the grid in one step");
        Key(UiKey.Tab, KeyModifiers.Shift);
        check(FindYear(2024).Node.Focused, "Shift+Tab from below the pane enters at the displayed year");

        single.DisplayedMonth = month.AddYears(2);
        Frame();
        var midYear = Frame(.03f, FindYear(2026).Node.Bounds);
        var settledYear = Frame(.45f, FindYear(2026).Node.Bounds);
        check(midYear.Fill != default && midYear.Fill != yearFill && settledYear.Fill == yearFill,
            "A newly selected year transitions to its configured color");
        Send(FindYear(2026).Node.Name, UiAccessibilityRole.Button, UiAccessibilityAction.Invoke);
        var closing = Frame(.035f);
        check(closing.Groups > 0 && Elements().Any(e => e.Node.Role == UiAccessibilityRole.Grid)
            && Elements().All(e => !e.Node.Name.StartsWith("Navigate to year ", StringComparison.Ordinal))
            && Find("After dates").Node.Bounds.Y == bottom,
            "The closing pane shrinks with paint only and the calendar immediately returns to the accessibility tree");
        Frame(.45f);
        Frame();
        check(single.DisplayedMonth == month.AddYears(2) && single.SelectedDate == leap,
            "Choosing the year keeps both the month of year and the selected date");
        var firstDate = month.AddYears(2);
        Send(firstDate.ToString("D", culture), UiAccessibilityRole.GridCell, UiAccessibilityAction.Focus);
        Key(UiKey.Tab, KeyModifiers.Shift);
        check(Find("Next month").Node.Focused, "Shift+Tab from the single day grid goes to the next-month arrow");
        Key(UiKey.Tab);
        check(Elements().Any(e => e.Node.Role == UiAccessibilityRole.GridCell && e.Node.Focused),
            "Tab from the next-month arrow enters the active day grid");
        Key(UiKey.Tab);
        check(Find("After dates").Node.Focused, "Tab exits the single calendar without a second stop on the month viewport");

        var day = Find(firstDate.ToString("D", culture), UiAccessibilityRole.GridCell).Node.Bounds;
        single.SelectedDate = firstDate;
        Frame();
        var midDay = Frame(.03f, day);
        var settledDay = Frame(.45f, day);
        check(midDay.Fill != default && midDay.Fill != dayFill && settledDay.Fill == dayFill,
            "A newly selected day transitions to its configured color without changing the displayed month");
        single.SelectedDate = firstDate.AddDays(1);
        var instantDay = Frame(cell: Find(single.SelectedDate.Value.ToString("D", culture), UiAccessibilityRole.GridCell).Node.Bounds,
            reduced: true);
        check(instantDay.Fill == dayFill && instantDay.Groups == 0, "Reduced motion applies the selected day color immediately");
        Send("February 2026", UiAccessibilityRole.Button, UiAccessibilityAction.Expand);
        Send("February 2026", UiAccessibilityRole.Button, UiAccessibilityAction.Collapse);
        check(Find("February 2026").Node is { Focused: true, SupportsExpand: true }
            && Elements().Any(e => e.Node.Role == UiAccessibilityRole.Grid),
            "Collapsing through accessibility restores the days with focus on the month heading");

        active = rangeView;
        Frame();
        Send($"Start date, {leap.ToString("D", culture)}", UiAccessibilityRole.GridCell, UiAccessibilityAction.Focus);
        Key(UiKey.Tab);
        check(Find("After dates").Node.Focused, "Tab exits the date range even when multiple months have focusable day grids");
        Key(UiKey.Tab, KeyModifiers.Shift);
        check(Elements().Any(e => e.Node.Role == UiAccessibilityRole.GridCell && e.Node.Focused),
            "Shift+Tab into the date range lands in a visible day grid");
        Key(UiKey.Tab, KeyModifiers.Shift);
        check(Find("Before dates").Node.Focused, "Shift+Tab exits the range calendar in one step");
        range.DisplayMode = Material3DatePickerDisplayMode.Input;
        Frame();
        Frame(.045f);
        Send("End date", UiAccessibilityRole.Edit, UiAccessibilityAction.Focus);
        Frame(.25f);
        Frame();
        check(Find("End date", UiAccessibilityRole.Edit).Node.Focused,
            "Delayed initial focus leaves a date editor alone after the user focuses it during the transition");

        UiAccessibilityElement[] Elements() => tree.CaptureSnapshot().Elements.ToArray();
        UiAccessibilityElement Find(string name, UiAccessibilityRole role = UiAccessibilityRole.Button)
            => Elements().Single(e => e.Node.Name == name && e.Node.Role == role && !e.Node.Offscreen);
        UiAccessibilityElement FindYear(int year) => Find($"Navigate to year {year}" +
            (year == single.DisplayedMonth.Year ? ", Displayed year" : string.Empty));
        void Send(string name, UiAccessibilityRole role, UiAccessibilityAction action)
        {
            var element = Find(name, role);
            if (tree.RequestAction(element.Node.Id, element.RuntimeId, action, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Could not request {action} for {name}.");
            Frame();
            Frame();
        }
        void Key(UiKey key, KeyModifiers modifiers = KeyModifiers.None)
        {
            Frame(input: idle with { KeyEvents = [new(key, true, modifiers)] });
            Frame(input: idle with { KeyEvents = [new(key, false, modifiers)] });
            Frame();
        }
        (int Groups, UiColor Fill) Frame(float delta = 1f / 60, UiRect? cell = null, bool reduced = false, UiInputState? input = null)
        {
            using var draw = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                active.Render(ui);
            }, input, prefersReducedMotion: reduced, deltaTime: delta);
            var fill = default(UiColor);
            if (cell is { } box)
                foreach (var list in draw.DrawLists)
                    if (list.RectFilledPrimitives is { } frames)
                        foreach (var rect in frames)
                            if (rect.CornerRadius >= 18 && rect.BorderThickness == 0 && (rect.Color.Rgba >> 24) != 0
                                && rect.Rect.X >= box.X && rect.Rect.Y >= box.Y
                                && rect.Rect.X + rect.Rect.Width <= box.X + box.Width
                                && rect.Rect.Y + rect.Rect.Height <= box.Y + box.Height)
                                fill = rect.Color;
            return (draw.TextureUpdates.Count(update => update.Kind == UiTextureUpdateKind.RenderPaintGroup), fill);
        }
    }
}
