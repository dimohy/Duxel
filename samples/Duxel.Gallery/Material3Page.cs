using Duxel.Core;
using Duxel.Material3;

namespace Duxel.Gallery;

internal sealed class Material3Page : IObserverPage, IObserverNaturalPage
{
    private readonly UiWidget _content;

    public Material3Page()
    {
        var query = new UiState<string>("");
        var downloaded = new UiState<bool>(false);
        var notifications = new UiState<bool>(true);
        var previewMotion = new UiState<bool>(false);
        var motionStatus = new UiState<string>("");
        var maskedInput = new UiState<string>("");
        var threshold = new UiState<float>(.35f);
        var range = new UiState<UiSliderRange>(new(.2f, .8f));
        var chosenDates = new UiState<UiCalendarDateRange?>(null);
        UiCalendarDateRange? appliedDates = null;
        var datesOpen = new UiState<bool>(false);
        var optionsOpen = new UiState<bool>(false);
        var promptOpen = new UiState<bool>(false);
        var navigationOpen = new UiState<bool>(false);
        var selected = new UiState<int>(0);
        var timeValue = new UiState<int>(14 * 60 + 25);
        var snackbars = new Material3SnackbarHostState();
        var status = new UiState<string>(GalleryText.Get("Choose filters before applying."));
        var motion = Material.OutlinedCard(GalleryText.Get("Widget motion"),
            Dux.Column(new UiFlexOptions(Spacing: 8),
                Material.Switch(GalleryText.Get("Move the preview"), previewMotion.Binding),
                Dux.Padding(Dux.Animate(
                    Material.AssistChip(GalleryText.Get("Apply"), () => motionStatus.Value = GalleryText.Get("Changes saved")),
                    previewMotion, from: new(Scale: .92f, Opacity: .65f),
                    to: new(X: 28, Y: 6, Scale: 1.04f, RotationDegrees: -4),
                    transition: new(.48) { Curve = new(.2, 0, 0, 1) }), new UiEdgeInsets(12)),
                Material.Text(() => motionStatus.Value)));
        var filters = Dux.Column(new UiFlexOptions(Spacing: 12),
            Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                Material.TextField(GalleryText.Get("Search filters"), query.Binding, width: 240),
                Material.OutlinedTextField(GalleryText.Get("Search filters"), query.Binding, width: 240)),
            Dux.Wrap(new UiWrapOptions(Spacing: 12, RunSpacing: 8),
                Material.FilterChip(GalleryText.Get("Downloaded only"), downloaded.Binding),
                Material.Switch(GalleryText.Get("Notifications"), notifications.Binding)),
            Material.Slider(GalleryText.Get("Match threshold"), threshold.Binding, 0, 1, .05f),
            Material.RangeSlider(GalleryText.Get("Match range"), range.Binding, 0, 1, .05f,
                GalleryText.Get("Lower value"), GalleryText.Get("Upper value")),
            Dux.Row(new UiFlexOptions(Spacing: 14, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Dux.Expanded(Material.LinearProgressIndicator(() => threshold.Value)),
                Material.CircularProgressIndicator(() => threshold.Value)),
            Dux.Row(new UiFlexOptions(Spacing: 14, CrossAxisAlignment: UiCrossAxisAlignment.Center),
                Dux.Expanded(Material.LinearWavyProgressIndicator(() => threshold.Value)),
                Material.CircularWavyProgressIndicator(() => threshold.Value)),
            Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 8),
                Material.Button(GalleryText.Get("Apply"), () => status.Value =
                    GalleryText.Format("Filters applied at {0:P0}.", threshold.Value)),
                Material.FilledTonalButton(GalleryText.Get("Date range"), () =>
                {
                    chosenDates.Value = appliedDates;
                    datesOpen.Value = true;
                }),
                Material.OutlinedButton(GalleryText.Get("More options"), () => optionsOpen.Value = true)),
            Material.Text(() => status.Value),
            Material.DatePickerDialog(GalleryText.Get("Date range"), datesOpen.Binding,
                Material.DateRangePicker(GalleryText.Get("Date range"), chosenDates.Binding,
                    new UiCalendarOptions(System: GalleryCalendarCulture.Create("gallery"), Labels: GalleryCalendarCulture.CalendarLabels)),
                GalleryText.Get("Apply"), () =>
                {
                    appliedDates = chosenDates.Value;
                    status.Value = appliedDates is { } dates
                        ? $"{dates.Start:d} – {dates.End:d}" : GalleryText.Get("Choose filters before applying.");
                },
                GalleryText.Get("Cancel")),
            Material.BottomSheet(GalleryText.Get("Filter options"), optionsOpen.Binding,
                Dux.Column(new UiFlexOptions(Spacing: 8),
                    Material.Checkbox(GalleryText.Get("Downloaded only"), downloaded.Binding),
                    Material.OutlinedSecureTextField(GalleryText.Get("Masked input"), maskedInput.Binding, width: 240)),
                closeLabel: GalleryText.Get("Close")));
        var buttonStyles = Material.ElevatedCard(GalleryText.Get("Material button styles"),
            Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 6),
                Material.Button(GalleryText.Get("Filled"), () => SelectStyle(GalleryText.Get("Filled"))),
                Material.FilledTonalButton(GalleryText.Get("Tonal"), () => SelectStyle(GalleryText.Get("Tonal"))),
                Material.ElevatedButton(GalleryText.Get("Elevated"), () => SelectStyle(GalleryText.Get("Elevated"))),
                Material.OutlinedButton(GalleryText.Get("Outlined"), () => SelectStyle(GalleryText.Get("Outlined"))),
                Material.TextButton(GalleryText.Get("Text"), () => SelectStyle(GalleryText.Get("Text")))));
        var chipStyles = Material.OutlinedCard(GalleryText.Get("Material chip styles"),
            Dux.Wrap(new UiWrapOptions(Spacing: 8, RunSpacing: 8),
                Material.AssistChip(GalleryText.Get("Apply"), () => SelectStyle(GalleryText.Get("Assist chip"))),
                Material.ElevatedFilterChip(GalleryText.Get("Downloaded only"), downloaded.Binding),
                Material.InputChip(GalleryText.Get("Notifications"), notifications.Binding),
                Material.SuggestionChip(GalleryText.Get("More options"), () => optionsOpen.Value = true)));
        string[] destinations =
        [
            GalleryText.Get("All files"),
            GalleryText.Get("Downloaded only"),
            GalleryText.Get("Recent activity"),
        ];
        UiTabOption[] destinationsWithIcons =
        [
            Material.NavigationBarItem("0", destinations[0], Material3Symbol.Menu),
            Material.NavigationBarItem("1", destinations[1], Material3Symbol.Check),
            Material.NavigationBarItem("2", destinations[2], Material3Symbol.More),
        ];
        var selectedDestination = new UiBinding<string?>(() => destinationsWithIcons[selected.Value].Value,
            key =>
            {
                if (int.TryParse(key, out var index) && (uint)index < (uint)destinations.Length)
                    selected.Value = index;
            });
        var navigation = Material.Card(GalleryText.Get("Material navigation and feedback"),
            Dux.Column(new UiFlexOptions(Spacing: 10),
                Material.PrimaryTabRow(GalleryText.Get("Material tabs"), selected.Binding, destinations),
                Material.NavigationBar(GalleryText.Get("Material destinations"), selectedDestination, destinationsWithIcons),
                Material.Text(() => GalleryText.Format("Selected: {0}", destinations[selected.Value])),
                Material.ButtonGroup(
                [
                    Material.PlainTooltip(Material.OutlinedButton(GalleryText.Get("Show a snackbar"), () =>
                        snackbars.Show(GalleryText.Get("Changes saved"))), GalleryText.Get("Show a timed notification")),
                    Material.FilledTonalButton(GalleryText.Get("Open a dialog"), () => promptOpen.Value = true),
                ]),
                Material.SnackbarHost(snackbars),
                Material.AlertDialog(GalleryText.Get("Confirm changes"), promptOpen.Binding,
                    Material.Text(GalleryText.Get("Apply these filter settings?")), GalleryText.Get("Apply"),
                    () => snackbars.Show(GalleryText.Get("Changes saved")), GalleryText.Get("Cancel"))));
        var toolbar = Material.OutlinedCard(GalleryText.Get("Material app bars and menus"),
            Dux.Column(new UiFlexOptions(Spacing: 8, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                Material.CenterAlignedTopAppBar(GalleryText.Get("Material destinations"),
                    navigation: Material.IconButton(GalleryText.Get("Open navigation"), Material3Symbol.Menu,
                        () => navigationOpen.Value = true),
                    actions: Material.DropdownMenu(GalleryText.Get("Filter options"),
                        [Material.DropdownMenuItem("recent", destinations[2]),
                         Material.CheckableDropdownMenuItem("notifications", GalleryText.Get("Notifications"), notifications.Binding)],
                        item =>
                        {
                            if (item == "recent")
                                selected.Value = 2;
                        })),
                Material.BottomAppBar(
                    Material.HorizontalFloatingToolbar(GalleryText.Get("Filter options"),
                    [Material.BadgedBox(Material.OutlinedIconToggleButton(GalleryText.Get("Notifications"),
                        Material3Symbol.Check, notifications.Binding), Material.Badge(() => notifications.Value ? "1" : "")),
                     Material.IconButton(GalleryText.Get("More options"), Material3Symbol.More, () => optionsOpen.Value = true)]),
                    Material.ExtendedFloatingActionButton(GalleryText.Get("Apply"), Material3Symbol.Add, () =>
                        snackbars.Show(GalleryText.Get("Changes saved")))),
                Material.ModalDrawerSheet(GalleryText.Get("Material destinations"), navigationOpen.Binding,
                    Material.WideNavigationRail(GalleryText.Get("Material destinations"), selected.Binding, destinations),
                    closeLabel: GalleryText.Get("Close"))));
        var timePicker = Material.OutlinedCard(GalleryText.Get("Time selection"),
            Dux.Wrap(new UiWrapOptions(Spacing: 24, RunSpacing: 12),
                Material.TimePicker(timeValue.Binding, hourLabel: GalleryText.Get("Hours"), minuteLabel: GalleryText.Get("Minutes")),
                Dux.Column(new UiFlexOptions(Spacing: 12),
                    Material.TimeInput(timeValue.Binding, hourLabel: GalleryText.Get("Hours"), minuteLabel: GalleryText.Get("Minutes")),
                    Material.TimeScroll(timeValue.Binding, hourLabel: GalleryText.Get("Hours"), minuteLabel: GalleryText.Get("Minutes")))));
        var preview = new GalleryMaterialPreview(Material.Surface(
            Dux.Column(new UiFlexOptions(Spacing: 12, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                motion, Material.Card(GalleryText.Get("Search filters"), filters),
                Material.HorizontalDivider(),
                buttonStyles, chipStyles, toolbar, navigation, timePicker)));
        _content = Dux.Column(new UiFlexOptions(Spacing: 14, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            preview,
            Fluent.Subtitle2(GalleryText.Get("APIs used")),
            Fluent.Body1(GalleryText.Get("Dux.Animate combines movement, scale, rotation, and opacity. Toggle the switch and click the chip while it moves. The YAML example uses the same API.")),
            Fluent.Body1(GalleryText.Get("TextField and OutlinedTextField share the search value. CenterAlignedTopAppBar and BottomAppBar compose the menu, toggle, and floating action button. ModalDrawerSheet opens the navigation rail.")),
            Fluent.Body1(GalleryText.Get("RangeSlider binds both endpoints. DateRangePicker selects a start and end date. OutlinedSecureTextField masks input in the bottom sheet.")),
            Fluent.Body1(GalleryText.Get("Material3Theme supplies the palette and shapes. FilterChip and Checkbox share a binding. BottomSheet uses Duxel's modal drawer for focus, dismissal, and motion.")));

        void SelectStyle(string name) => status.Value = GalleryText.Format("Selected: {0}", name);
    }

    public string Title => "Material 3";
    public string Description => "Drag both range handles and open the date picker, menus, and navigation drawer.";
    public UiWidget MeasureRoot => _content;
    public void Render(UiImmediateContext ui) => _content.Render(ui);
    public void Dispose() => _content.Dispose();
}
