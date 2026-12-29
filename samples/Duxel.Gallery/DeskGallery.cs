using Duxel.Core;
using Duxel.LiquidGlass;

namespace Duxel.Gallery;

internal sealed record DeskEntry(string Name, string Group, string Description, Func<GallerySample<UiWidget>> Create)
{
    internal string Page => DeskGallery.Prefix + Name;
    internal bool IsWidget => Group != DeskGallery.Settings;
    internal string[] Apis => IsWidget ? ["Glass." + Name] : ["Glass.Provider", "Glass.DynamicProvider", "GlassTheme.Compile"];
}

internal static class DeskGallery
{
    internal const string Prefix = "macOS / ";
    internal const string Settings = "Desktop settings";
    internal const string Surfaces = "Window components";
    private const string Imports = "using Duxel.Core;\nusing Duxel.LiquidGlass;";

    internal static readonly DeskEntry[] All =
    [
        new("Appearance", Settings, "Switch between light, dark and system appearance. Changes apply only to this preview.",
            () => GallerySample.Create<UiWidget>(() => new DeskSettings(), setup: Imports,
                expression: "() => BuildExample()", declarations: GalleryApiCalls.For("Glass.DynamicProvider")!)),
        new(nameof(Glass.Slider), GlassGallery.Fields, "Drag the thumb or use the arrow keys to adjust a value.", () => Sample(() =>
        {
            var intensity = new UiState<float>(60);
            return Glass.Slider(GalleryText.Get("Glass intensity"), intensity.Binding, step: 5, width: 264);
        })),
        new(nameof(Glass.SegmentedControl), GlassGallery.Actions, "Switch views with a shared selection indicator.", () => Sample(() =>
        {
            var view = new UiState<string?>("day");
            return Glass.SegmentedControl(GalleryText.Get("Calendar view"), view.Binding,
                [new("day", GalleryText.Get("Day")), new("week", GalleryText.Get("Week")), new("month", GalleryText.Get("Month"))]);
        })),
        new(nameof(Glass.SearchBox), GlassGallery.Fields, "Type a query and clear it without leaving the search field.", () => Sample(() =>
        {
            var query = new UiState<string>(string.Empty);
            return Glass.SearchBox(GalleryText.Get("Search"), query.Binding, clearLabel: GalleryText.Get("Clear search"));
        })),
        new(nameof(Glass.RadioGroup), GlassGallery.Fields, "Use the arrow keys to select one display mode.", () => Sample(() =>
        {
            var scheme = new UiState<string?>("auto");
            return Glass.RadioGroup(GalleryText.Get("Appearance"), scheme.Binding,
            [
                new("auto", GalleryText.Get("Automatic")),
                new("light", GalleryText.Get("Light mode")),
                new("dark", GalleryText.Get("Dark mode"))
            ]);
        })),
        new(nameof(Glass.Stepper), GlassGallery.Fields, "Type a number or use the arrows to change the number of copies.", () => Sample(() =>
        {
            var copies = new UiState<int>(2);
            return Dux.Wrap(new(Spacing: 12, CrossAlignment: UiWrapCrossAlignment.Center),
                Glass.Text(GalleryText.Get("Copies")),
                Glass.Stepper(GalleryText.Get("Copies"), copies.Binding, minimum: 1, maximum: 99,
                    incrementLabel: GalleryText.Get("Add a copy"), decrementLabel: GalleryText.Get("Remove a copy")));
        })),
        new(nameof(Glass.ComboBox), GlassGallery.Fields, "Type to filter the list or use the arrow to choose a folder.", () => Sample(() =>
        {
            var text = new UiState<string>(string.Empty);
            var folder = new UiState<string?>(null);
            return Glass.ComboBox(GalleryText.Get("Folder"), text.Binding, folder.Binding,
            [
                new("documents", GalleryText.Get("Documents")),
                new("downloads", GalleryText.Get("Downloads")),
                new("desktop", GalleryText.Get("Desktop"))
            ], width: 240, placeholder: GalleryText.Get("Choose a folder"),
                expandLabel: GalleryText.Get("Choose a folder"), emptyText: GalleryText.Get("No matches"));
        })),
        new(nameof(Glass.ProgressBar), GlassGallery.Feedback, "Move the slider to update the progress bar.", () => Sample(() =>
        {
            var fraction = new UiState<float>(.45f);
            return Dux.Column(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min),
                Glass.ProgressBar(GalleryText.Get("Progress"), () => fraction.Value, 264),
                Glass.Slider(GalleryText.Get("Progress value"), fraction.Binding, 0, 1, .01f, 264));
        })),
        new(nameof(Glass.Window), Surfaces, "A document window combines a toolbar and an editable title.", () => Sample(() =>
        {
            var name = new UiState<string>(GalleryText.Get("Untitled"));
            return Glass.Window(Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
                Glass.Toolbar(Glass.Text(() => name.Value)),
                Dux.Padding(Glass.Input(GalleryText.Get("Document title"), name.Binding), new(16))));
        })),
        new(nameof(Glass.Toolbar), Surfaces, "Keep a window title and search field on the same surface.", () => Sample(() =>
        {
            var query = new UiState<string>(string.Empty);
            return Glass.Toolbar(Dux.Wrap(new(Spacing: 32, RunSpacing: 8, CrossAlignment: UiWrapCrossAlignment.Center),
                Glass.Text(GalleryText.Get("Documents"), emphasized: true),
                Glass.SearchBox(GalleryText.Get("Search"), query.Binding, clearLabel: GalleryText.Get("Clear search"))));
        })),
        new(nameof(Glass.Sidebar), Surfaces, "A tinted navigation panel follows the system contrast and transparency settings.", () => Sample(() =>
        {
            var query = new UiState<string>(string.Empty);
            var enabled = new UiState<bool>(true);
            return Glass.Sidebar(Dux.Column(new(Spacing: 14, MainAxisSize: UiMainAxisSize.Min),
                Glass.Text(GalleryText.Get("Favorites"), emphasized: true),
                Glass.SearchBox(GalleryText.Get("Search"), query.Binding, width: 186, clearLabel: GalleryText.Get("Clear search")),
                Glass.Checkbox(GalleryText.Get("Show recent files"), enabled.Binding)), height: 212);
        })),
        new(nameof(Glass.Divider), GlassGallery.Content, "Separate related options with a horizontal line.", () => Sample(() =>
        {
            return Dux.Column(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min),
                Glass.Text(GalleryText.Get("Notifications"), emphasized: true),
                Glass.Divider(260),
                Glass.Text(GalleryText.Get("Play a sound")));
        })),
        new(nameof(Glass.Group), GlassGallery.Content, "Collect related settings on one surface.", () => Sample(() =>
        {
            var enabled = new UiState<bool>(true);
            var sound = new UiState<bool>(false);
            return Glass.Group(Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
                Glass.Text(GalleryText.Get("Notifications"), emphasized: true),
                Glass.Switch(GalleryText.Get("Allow notifications"), enabled.Binding),
                Glass.Divider(260),
                Glass.Checkbox(GalleryText.Get("Play a sound"), sound.Binding)));
        })),
        new(nameof(Glass.Sheet), GlassGallery.Feedback, "Open a modal sheet and dismiss it with a button or Escape.", () => Sample(() =>
        {
            var open = new UiState<bool>(false);
            return Dux.Column(new(MainAxisSize: UiMainAxisSize.Min),
                Glass.Button(GalleryText.Get("Open sheet"), () => open.Value = true),
                Glass.Sheet(GalleryText.Get("Display options"), open.Binding,
                    Glass.Text(GalleryText.Get("The window behind this sheet is inactive until you close it.")),
                    [Glass.Button(GalleryText.Get("Done"), () => open.Value = false, new GlassButtonOptions { Style = GlassButtonStyle.Primary })]));
        })),
        new(nameof(Glass.Text), GlassGallery.Content, "Compare the heading and body text in the desktop theme.", () => Sample(() =>
        {
            return Dux.Column(new(Spacing: 6, MainAxisSize: UiMainAxisSize.Min),
                Glass.Text(GalleryText.Get("Appearance settings"), emphasized: true),
                Glass.Text(GalleryText.Get("Choose a color for selected controls.")));
        }))
    ];

    private static GallerySample<UiWidget> Sample(Func<UiWidget> create,
        [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(create))] string code = "") =>
        // ObserverScreen already scopes this page to the selected light/dark design.
        GallerySample.Example(create, code, Imports, static child => Dux.Padding(child, new(20)));
}

internal sealed class DeskWidgetPage(DeskEntry entry) : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    private GallerySample<UiWidget>? _sample;
    private GallerySample<UiWidget> Sample => _sample ??= entry.Create();
    public string Title => entry.Page;
    public string Description => entry.Description;
    public IReadOnlyList<IGallerySample> Samples => [Sample];
    public UiWidget MeasureRoot => Sample;
    public void PrepareContent(UiImmediateContext ui)
    {
        if (Sample.Preview is DeskSettings settings) settings.Prepare(ui);
    }
    public void Render(UiImmediateContext ui) => Sample.Render(ui);
    public void Dispose() => _sample?.Dispose();
}
