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
    FluentDslHost.Run(DuxelApp.Options(viewport.View, title: "Duxel Custom Vertical Viewport", width: 480, height: 360) with
    {
        Design = design,
        Debug = new() { LogStartupTimings = true },
    }, hostArgs);
    return;
}
if (showViewport)
{
    using var carousel = CustomCarouselViewportView.Create(requestFrame: DuxelApp.RequestFrame);
    FluentDslHost.Run(DuxelApp.Options(carousel.View, title: "Duxel Custom Carousel Viewport", width: 480, height: 450) with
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
using var filters = MaterialFiltersView.Create(
    inputArtwork: artwork,
    onShowFilterHelp: state => state.FilterHelp.Show(),
    onHideFilterHelp: state => state.FilterHelp.Dismiss(),
    onApply: state =>
    {
        state.Status.Value = $"Applied to view {state.ActiveSection.Value + 1}: {state.Query.Value} · {state.Threshold.Value:P0}";
        state.FilterNotifications.ShowSnackbar("Filters are ready. You can reopen the filter sheet to review them.",
            actionLabel: "Review", onAction: () => state.StandardSheetState.Value = (int)Material3SheetValue.PartiallyExpanded,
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
    onLoadReferenceCode: state => state.SearchReferenceCode.Value = "AB123456",
    onClearReferenceCode: state => state.SearchReferenceCode.Value = "",
    onSubmitMultilineQuery: state => state.Status.Value = state.MultilineQuery.Value,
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
    onTogglePresetMenu: state => state.PresetMenuOpen.Value = !state.PresetMenuOpen.Value,
    onScrollToLastPreset: state =>
    {
        state.PresetScrollTarget.Value = float.MaxValue;
        state.PresetExpanded.Value = true;
    },
    onDismissSuggestion: state => state.Status.Value = "Suggestion dismissed.",
    onRefreshFilters: state => state.Refreshing.Value = true,
    onFinishRefresh: state => state.Refreshing.Value = false,
    onShowStandardSheet: state => state.StandardSheetState.Value = (int)Material3SheetValue.PartiallyExpanded,
    onShowInlineSheet: state => state.InlineSheetState.Value = (int)Material3SheetValue.PartiallyExpanded,
    onUseInlineSheetBackground: state => state.Status.Value = "The background action ran.",
    onReportInlineSheetDismiss: state => state.Status.Value = "The in-page sheet closed.",
    onShowModalSheet: state => state.ModalSheetState.Value = (int)Material3SheetValue.PartiallyExpanded,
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
using var saveSession = new UiTextAutofillSaveSession(DemoTextAutofill.FormId, provider,
    new(new(DemoTextAutofill.UsernameHint, false), filters.State.DemoUsername.Binding),
    new(new(DemoTextAutofill.PasswordHint, true), filters.State.DemoPassword.Binding));
credentialSave = saveSession;
saveSession.TrackNavigation(filters.State.CredentialPage, 0,
    () => filters.State.CredentialSheet.Value = (int)Material3SheetValue.Expanded, () => HasCredentials(filters.State));
if (useProtectedStorage)
    filters.State.CredentialStorageText.Value = "The operating system stores demo values for the next run of this app.";

var options = DuxelApp.Options(filters.View, title: "Duxel Material 3", width: 480, height: 580);
FluentDslHost.Run(options with
{
    Design = design,
    TextAutofillProvider = provider,
    Debug = new() { LogStartupTimings = true },
}, hostArgs);

static bool HasCredentials(MaterialFiltersState state) => state.DemoUsername.Value.Length > 0 && state.DemoPassword.Value.Length > 0;
