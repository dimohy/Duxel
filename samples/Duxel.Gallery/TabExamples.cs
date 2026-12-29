using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class TabExamples : UiWidget, IGallerySourcePage
{
    private readonly UiState<string?> _selection = new("home");
    private readonly UiWidget _root;
    public IReadOnlyList<IGallerySample> Samples { get; }

    internal TabExamples()
    {
        var homeDefinition = GallerySample.Define("home", () => UiTabIcon.Create<HomeTabIcon, HomeTabFilledIcon>());
        var documentDefinition = GallerySample.Define("document", () => UiTabIcon.Create<DocumentTabIcon, DocumentTabFilledIcon>());
        var settingsDefinition = GallerySample.Define("settings", () => UiTabIcon.Create<SettingsTabIcon, SettingsTabFilledIcon>());
        var home = homeDefinition.Value;
        var document = documentDefinition.Value;
        var settings = settingsDefinition.Value;
        var iconsSource = homeDefinition.Source + "\n" + documentDefinition.Source + "\n" + settingsDefinition.Source;
        var declarations = GalleryPageSource.Declaration("TabExampleIcons");
        var examples = new List<UiWidget>
        {
            Fluent.Divider(GalleryText.Get("Tab styles and icons")),
            Widget.Text(GalleryText.Get("The tab lists share one selection. Use the arrow keys to move focus, then select a tab. Watch its icon switch between outline and filled styles.")),
            Widget.Text(() => GalleryText.Format("Shared selection: {0}", GalleryText.Get(_selection.Value switch
            {
                "home" => "Home", "document" => "Documents", "settings" => "Settings", _ => "None selected"
            })))
        };
        var samples = new List<IGallerySample>();
        foreach (var appearance in Enum.GetValues<UiTabListAppearance>())
        {
            var iconOnly = appearance == UiTabListAppearance.SubtleCircular;
            var size = appearance == UiTabListAppearance.Transparent ? UiTabListSize.Small
                : appearance == UiTabListAppearance.FilledCircular ? UiTabListSize.Large : UiTabListSize.Medium;
            var sample = GallerySample.Create(() => Fluent.TabList(string.Format(GalleryText.Get("Style comparison: {0}"), appearance), _selection.Binding, new UiTabOption[]
            {
                new("home", GalleryText.Get("Home"), Icon : home, IconOnly : iconOnly),
                new("document", GalleryText.Get("Documents"), Icon : document, IconOnly : iconOnly),
                new("settings", GalleryText.Get("Settings"), false, settings, iconOnly)
            }, new(size, Appearance : appearance)));
            var factory = sample.Source;
            sample.BindSource(() => _selection.Value, value => $"var _selection = new UiState<string?>({GallerySample.String(value)});\n"
                + $"var appearance = UiTabListAppearance.{appearance};\nvar size = UiTabListSize.{size};\nbool iconOnly = {GallerySample.Boolean(iconOnly)};\n\n"
                + iconsSource + "\n\n" + factory + "\n\n" + declarations);
            samples.Add(sample);
            examples.Add(Widget.Text($"{appearance} / {size}", UiTextRole.Subtitle));
            examples.Add(sample);
        }
        examples.Add(Widget.Text(GalleryText.Get("Icon-only tabs still have accessible names and share the selected value. The Settings tab is disabled.")));
        var scrollSelection = new UiState<string?>(GalleryText.Get("Documents"));
        var scrollTarget = new UiState<float?>(null);
        var scrollMaximum = new UiState<float>(0);
        var scrolling = GallerySample.Create(() => Dux.Column(new UiFlexOptions(Spacing: 8),
            Dux.SizedBox(Fluent.TabList(GalleryText.Get("Tab styles and icons"),
                [GalleryText.Get("Home"), GalleryText.Get("Documents"), GalleryText.Get("Settings")], scrollSelection.Binding,
                new FluentTabListScrollOptions(EdgePadding: 20, MinimumTabWidth: 104, CenterSelectedTab: true)
                { AnimateSelection = true, AnimatedTarget = scrollTarget.Binding, MaximumOffset = scrollMaximum.Binding }), width: 244),
            Widget.Button(GalleryText.Get("Scroll to end"), () => scrollTarget.Value = scrollMaximum.Value)));
        var scrollFactory = scrolling.Source;
        scrolling.BindSource(() => scrollSelection.Value, value =>
            $"var scrollSelection = new UiState<string?>({GallerySample.String(value)});\n" +
            "var scrollTarget = new UiState<float?>(null);\nvar scrollMaximum = new UiState<float>(0);\n\n" + scrollFactory);
        samples.Add(scrolling);
        examples.Add(scrolling);
        Samples = samples;
        _root = new UiColumn(examples.ToArray(), new(Spacing : 12, MainAxisSize : UiMainAxisSize.Min));
        OwnChild("root", _root);
    }
    protected override IUiView Build(UiBuildContext context) => context.Child("root", () => _root);
}
