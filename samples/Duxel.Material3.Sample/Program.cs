using Duxel.App;
using Duxel.Core;
using Duxel.Generated.Views;
using Duxel.Material3;
using Duxel.Samples;
using Duxel.Svg;

var dark = args.Contains("--dark", StringComparer.Ordinal);
var useProtectedStorage = args.Contains("--system-autofill", StringComparer.Ordinal);
var showViewport = args.Contains("--scroll-viewport", StringComparer.Ordinal);
var showVerticalViewport = args.Contains("--vertical-scroll-viewport", StringComparer.Ordinal);
var hostArgs = args.Where(argument => argument is not ("--dark" or "--system-autofill" or "--scroll-viewport" or "--vertical-scroll-viewport")).ToArray();
var design = dark ? Material3Theme.Dark : Material3Theme.Light;
if (showVerticalViewport)
{
    using var viewport = CustomVerticalViewportView.Create(requestFrame: DuxelApp.RequestFrame);
    DslHost.Run(DuxelApp.Options(viewport.View, title: "Duxel Custom Vertical Viewport", width: 480, height: 360) with
    {
        Design = design,
        Debug = new() { LogStartupTimings = true },
    }, hostArgs);
    return;
}
if (showViewport)
{
    using var carousel = CustomCarouselViewportView.Create(requestFrame: DuxelApp.RequestFrame);
    DslHost.Run(DuxelApp.Options(carousel.View, title: "Duxel Custom Carousel Viewport", width: 480, height: 450) with
    {
        Design = design,
        Debug = new() { LogStartupTimings = true },
    }, hostArgs);
    return;
}

var provider = new SampleCredentialProvider(useProtectedStorage);
using var artworkStore = new SvgStore();
var artwork = artworkStore.Load(Path.Combine(AppContext.BaseDirectory, "Assets", "Artwork.svg"));
UiTextAutofillSaveSession credentialSave = null!;
var notesWrapping = Material.ParagraphWrapping(new(Material3LineBreakPreset.Paragraph, Locale: "en-GB"), Material3Hyphens.Auto);
var previewFont = Path.Combine(AppContext.BaseDirectory, "Assets", "NotoSansThai", "NotoSansThai.ttf");
using var filters = MaterialFiltersView.Create(
    inputPreviewFont: new(previewFont, previewFont, previewFont),
    inputReferenceCodeStyling: static display => display.Length >= 4
        ? [new(0, 4, new(Weight: UiTextWeight.Bold) { Decoration = UiTextDecoration.Underline })] : [],
    inputNotesParagraph: display => [new(0, display.Length, new(LineHeight: 28)
    {
        Wrapping = notesWrapping,
        TextDirection = UiTextParagraphDirection.Content,
        IncludeFontPadding = true,
    })],
    inputArtwork: artwork,
    inputDate: new Material3DatePickerState(),
    inputDateRange: new Material3DateRangePickerState(),
    inputDialogDate: new Material3DatePickerState(),
    onOpenDateDialog: state =>
    {
        state.DialogDate.SelectedDate = state.Date.SelectedDate;
        state.DialogDate.DisplayedMonth = state.Date.DisplayedMonth;
        state.DialogDate.DisplayMode = Material3DatePickerDisplayMode.Picker;
        state.DateDialogOpen.Value = true;
    },
    onApplyDialogDate: state =>
    {
        if (state.DialogDate.SelectedDate is not { } date) return;
        state.Date.SelectedDate = date;
        state.Date.DisplayedMonth = date;
        state.DateDialogOpen.Value = false;
    },
    onCloseDateDialog: state => state.DateDialogOpen.Value = false,
    onOpenAlert: state => state.AlertOpen.Value = true,
    onCloseAlert: state => state.AlertOpen.Value = false,
    onOpenBasicAlert: state => state.BasicAlertOpen.Value = true,
    onCloseBasicAlert: state => state.BasicAlertOpen.Value = false,
    inputGalleryHero: new Material3CarouselState(1, initialItemOffsetFraction: .25f),
    inputGalleryHeroItems: new Material3CarouselItems(3, index => index switch
    {
        0 => Material.Card("All files", Material.Text("Browse the library")),
        1 => Material.CarouselItem(Material.ElevatedCard("Downloads", Material.Text("Available offline")),
            border: new(2), corners: new(TopStart: new(Radius: 26), BottomEnd: new(Radius: 26))),
        _ => Material.CarouselItem(Material.Card("Recent", Material.Text("Opened recently")), border: new(2), polygon: new(sides: 6))
    }),
    inputMatchRange: new Material3RangeSliderState(.2f, .8f, steps: 19),
    inputTime: new Material3TimePickerState(14, 25, is24Hour: false),
    inputDialogTime: new Material3TimePickerState(is24Hour: false),
    onOpenTimeDialog: state =>
    {
        state.DialogTime.Time = state.Time.Time;
        state.TimeDialogMode.Value = 0;
        state.TimeDialogOpen.Value = true;
    },
    onOpenVibrantTimeDialog: state =>
    {
        state.DialogTime.Time = state.Time.Time;
        state.TimeDialogMode.Value = 0;
        state.VibrantTimeDialogOpen.Value = true;
    },
    onEditDialogTime: state => state.TimeDialogMode.Value = 1,
    onPickDialogTime: state => state.TimeDialogMode.Value = 0,
    onApplyDialogTime: state =>
    {
        if (!state.DialogTime.IsInputValid)
            return;
        state.Time.Time = state.DialogTime.Time;
        state.TimeDialogOpen.Value = state.VibrantTimeDialogOpen.Value = false;
    },
    onCloseTimeDialogs: state => state.TimeDialogOpen.Value = state.VibrantTimeDialogOpen.Value = false,
    inputReminderMinutes: new Material3ScrollFieldState(60, 59),
    inputReminderItems: new Material3ScrollFieldItems(item =>
        Material.Text(() => item.Selected ? $"{item.Index:00} min" : $"{item.Index:00}", Material3TextStyle.TitleLarge)),
    onResetReminder: state => state.ReminderMinutes.AnimateScrollToOption(0),
    onShowFilterHelp: state => state.FilterHelp.Show(),
    onHideFilterHelp: state => state.FilterHelp.Dismiss(),
    onScrollTabsToStart: state => state.TabScrollOffset.Value = 0,
    onScrollTabsToEnd: state => state.TabScrollTarget.Value = state.TabScrollMaximum.Value,
    onJumpToGalleryStart: state => state.GalleryHero.ScrollToItem(0),
    onAnimateToGalleryEnd: state => state.GalleryHero.AnimateScrollToItem(2, new(Material3CarouselSnap.Tween, DurationSeconds: .36f)),
    onScrollGalleryByPixels: state => state.GalleryHero.DispatchRawDelta(48),
    onSelectDirectAll: state => { state.DirectAllSelected.Value = true; state.DirectRecentSelected.Value = false; },
    onSelectDirectRecent: state => { state.DirectAllSelected.Value = false; state.DirectRecentSelected.Value = true; },
    onSelectPrimaryTab: state => { state.PrimaryTabSelected.Value = true; state.LeadingTabSelected.Value = false; },
    onSelectLeadingTab: state => { state.PrimaryTabSelected.Value = false; state.LeadingTabSelected.Value = true; },
    onApply: state =>
    {
        state.Status.Value = $"Applied to view {state.ActiveSection.Value + 1}: {state.Query.Value} · {state.Threshold.Value:P0}";
        state.StandardSheetState.SnackbarHostState.ShowSnackbar("Filters are ready. You can reopen the filter sheet to review them.",
            actionLabel: "Review", onAction: () => state.StandardSheetState.BottomSheetState.TryShow(),
            dismissLabel: "Close notification", actionOnNewLine: true);
    },
    onReset: state =>
    {
        state.Query.Value = "";
        state.Downloaded.Value = false;
        state.Threshold.Value = .35f;
        state.Notifications.Value = true;
        state.ActiveSection.Value = 0;
        state.Status.Value = "Filters reset.";
    },
    onClearSearch: state => state.Query.Value = "",
    onReportTonalLayout: state => state.TonalLayoutSummary.Value = $"Visual lines: {state.TonalTextLayout.Result?.Lines.Count ?? 0}",
    onReportSampleParagraph: state =>
    {
        if (state.SampleParagraphLayout.Result is { } result)
            state.SampleParagraphSummary.Value = $"Visual lines: {result.Lines.Count} · First baseline: {result.FirstBaseline:0.0}";
    },
    onLoadReferenceCode: state => state.SearchReferenceCode.Value = "AB123456",
    onClearReferenceCode: state => state.SearchReferenceCode.Value = "",
    onSubmitMultilineQuery: state => state.Status.Value = state.SubmittedMultilineQuery.Value,
    onScrollMultilineQueryToEnd: state => state.MultilineSearchScroll.ScrollTo(state.MultilineSearchScroll.MaximumOffset),
    onToggleSearchPreview: state => state.SearchPreviewOpen.Value = !state.SearchPreviewOpen.Value,
    onUseDockedSuggestion: state =>
    {
        state.Query.Value = "Recent activity";
        state.DockedSearchTransition.Collapse();
    },
    onClearNotes: state => state.Notes.Value = "",
    onUseCredentialSamples: state => { state.DemoUsername.Value = "duxel-demo"; state.DemoPassword.Value = "DEMO-4278"; },
    onClearCredentials: state => { state.DemoUsername.Value = ""; state.DemoPassword.Value = ""; },
    onSubmitCredentials: state =>
    {
        if (HasCredentials(state) && credentialSave.Commit())
            state.CredentialSheet.Value = (int)Material3SheetValue.Expanded;
    },
    onConfirmCredentialSave: async state =>
    {
        var saved = credentialSave.ConfirmAsync();
        state.CredentialSheet.Value = (int)Material3SheetValue.Hidden;
        try { await saved; }
        catch (Exception) { Console.Error.WriteLine("Could not save the demo autofill values."); }
    },
    onCancelCredentialSave: state =>
    {
        credentialSave.Cancel();
        state.CredentialSheet.Value = (int)Material3SheetValue.Hidden;
    },
    onForgetCredentials: async _ =>
    {
        try { await provider.ForgetAsync(); }
        catch (Exception) { Console.Error.WriteLine("Could not remove the demo autofill values."); }
    },
    onShowOptions: state => state.OptionsOpen.Value = true,
    onToggleCustomPreset: state => state.CustomPresetOpen.Value = !state.CustomPresetOpen.Value,
    onChangeArtworkTint: state => state.ArtworkTint.Value = state.ArtworkTint.Value == new UiColor(52, 102, 86)
        ? new UiColor(135, 66, 37) : new UiColor(52, 102, 86),
    onTogglePresetMenu: state => state.PresetMenuOpen.Value = !state.PresetMenuOpen.Value,
    onDismissPresetMenu: state => state.PresetMenuOpen.Value = false,
    onDismissPresetList: state => state.PresetExpanded.Value = false,
    onScrollToLastPreset: state =>
    {
        state.PresetScrollTarget.Value = float.MaxValue;
        state.PresetExpanded.Value = true;
    },
    onDismissSuggestion: state => state.Status.Value = "Suggestion dismissed.",
    onRestoreSuggestion: state => _ = state.SwipePreviewState.ResetAsync(),
    onRefreshFilters: state => state.Refreshing.Value = true,
    onFinishRefresh: state => state.Refreshing.Value = false,
    inputStandardSheetState: new Material3BottomSheetScaffoldState(),
    inputInlineSheetState: new Material3SheetState(),
    inputModalSheetState: new Material3SheetState(gestureThresholds: new(Position: 72, Velocity: 160)),
    onShowScaffoldSnackbar: state => _ = state.ScaffoldNotifications.ShowSnackbarAsync(
        new Material3SnackbarVisuals("Filter added.", WithDismissAction: true, DismissLabel: "Close notification")),
    onShowStandardSheet: state => state.StandardSheetState.BottomSheetState.TryShow(),
    onShowInlineSheet: state => state.InlineSheetState.TryShow(),
    onUseInlineSheetBackground: state => state.Status.Value = "The background action ran.",
    onReportInlineSheetDismiss: state => state.Status.Value = "The in-page sheet closed.",
    onShowModalSheet: state => state.ModalSheetState.TryShow(),
    onReportModalSheetDismiss: state => state.Status.Value = "Modal sheet closed.",
    onOpenSurfaceSummary: state => state.Status.Value = "Folder summary opened.",
    onSelectSurfaceFolder: state => state.SurfaceSelected.Value = true,
    onSelectDownloadsRow: state => state.DownloadsRowSelected.Value = true,
    onHoldReportRow: state => state.Status.Value = "Report row held.",
    requestFrame: DuxelApp.RequestFrame);
filters.State.FilterHelpPlacement.Calculate = request =>
{
    var placement = UiPopupPlacement.Arrange(request.Anchor, request.PopupSize, request.Viewport, request.Options);
    var x = Math.Clamp(placement.Bounds.X + 12, request.Viewport.X, request.Viewport.X + request.Viewport.Width - request.PopupSize.X);
    return new(new(x, placement.Bounds.Y), placement.Position);
};
filters.State.FilterTabIndicator.Calculate = request =>
{
    var tab = request.GetTabPosition(request.SelectedIndex);
    return request.DefaultBounds with { X = tab.Start + 10, Width = MathF.Max(0, tab.Width - 20) };
};
filters.State.FilterTabIndicator.Animate = true;
using var saveSession = new UiTextAutofillSaveSession(DemoTextAutofill.FormId, provider,
    new(new(DemoTextAutofill.UsernameHint, false), filters.State.DemoUsername.Binding),
    new(new(DemoTextAutofill.PasswordHint, true), filters.State.DemoPassword.Binding));
credentialSave = saveSession;
saveSession.TrackNavigation(filters.State.CredentialPage, 0,
    () => filters.State.CredentialSheet.Value = (int)Material3SheetValue.Expanded, () => HasCredentials(filters.State));
if (useProtectedStorage)
    filters.State.CredentialStorageText.Value = "The operating system stores demo values for the next run of this app.";

var options = DuxelApp.Options(filters.View, title: "Duxel Material 3", width: 480, height: 580);
#if !DUXEL_SAMPLE_WINDOWS
var cjkFont = Path.Combine(AppContext.BaseDirectory, "Assets", "NotoSansCJK", "NotoSansCJKsc-Regular.otf");
options = options with
{
    Font = options.Font with
    {
        SecondaryFontPath = cjkFont,
        Typography = options.Font.Typography with
        {
            SecondaryRegular = cjkFont,
            SecondarySemibold = cjkFont,
            SecondaryBold = cjkFont,
        },
    },
};
#endif
DslHost.Run(options with
{
    Design = design,
    TextAutofillProvider = provider,
    TextProcessingActions = [new("Count selected characters", request =>
        filters.State.ProcessedSelection.Value = $"Selected characters: {new System.Globalization.StringInfo(request.Text).LengthInTextElements}")],
    SmartTextSelectionProvider = new DemoTextClassification(
        new("Show meeting place", request => filters.State.ProcessedSelection.Value = $"Meeting place: {request.Text}"),
        new("Count words in address", request => filters.State.ProcessedSelection.Value =
            $"Address words: {request.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length}")),
    Debug = new() { LogStartupTimings = true },
}, hostArgs);

static bool HasCredentials(MaterialFiltersState state) => state.DemoUsername.Value.Length > 0 && state.DemoPassword.Value.Length > 0;
