using Duxel.Core;

namespace Duxel.Gallery;

/// <summary>One retained control tree, independent of the host navigation and the selected widget package.</summary>
internal sealed class SharedWidgetsPage : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    internal const string PageTitle = "Widget themes";
    private readonly UiColumn _body;
    private readonly GallerySample<UiWidget> _sample;

    public string Title => PageTitle;
    public string Description => "Edit the settings, then switch themes. The same controls keep your changes.";
    public IReadOnlyList<IGallerySample> Samples => [_sample];
    public UiWidget MeasureRoot => _body;
    public void Render(UiImmediateContext ui) => _body.Render(ui);
    public void Dispose() => _body.Dispose();

    internal static UiWidget ThemePicker(UiBinding<string?> selected) =>
        Widget.Select(GalleryText.Get("Widget theme"), selected,
            Widget.Themes.Select(theme => new UiSelectOption(theme.Name, theme.Name)).ToArray(), width: 158);

    internal SharedWidgetsPage(UiBinding<string?> selected)
    {
        var picker = Widget.SegmentedControl(GalleryText.Get("Compare widget themes"), selected,
            Widget.Themes.Select(theme => new UiSegmentOption(theme.Name, theme.Name)).ToArray(), width: 440);

        _sample = GallerySample.Example(() =>
        {
            var name = new UiState<string>("Duxel");
            var alerts = new UiState<bool>(true);
            var sound = new UiState<bool>(true);
            var frequency = new UiState<string?>("daily");
            var volume = new UiState<float>(65);
            var layout = new UiState<string?>("list");
            var saves = new UiState<int>(0);

            void Reset()
            {
                name.Value = "Duxel";
                alerts.Value = sound.Value = true;
                frequency.Value = "daily";
                volume.Value = 65;
                layout.Value = "list";
                saves.Value = 0;
            }

            var stack = new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min,
                CrossAxisAlignment: UiCrossAxisAlignment.Start);
            return Dux.Column(stack,
                Dux.Wrap(new(Spacing: 36, RunSpacing: 20, CrossAlignment: UiWrapCrossAlignment.Start),
                    Dux.Column(stack,
                        Widget.Text(GalleryText.Get("Profile name")),
                        Widget.TextField(GalleryText.Get("Display name"), name.Binding, maxLength: 40),
                        Widget.Text(GalleryText.Get("Delivery schedule")),
                        Widget.Select(GalleryText.Get("Frequency"), frequency.Binding,
                        [
                            new("instant", GalleryText.Get("Immediately")),
                            new("daily", GalleryText.Get("Once a day")),
                            new("weekly", GalleryText.Get("Once a week"))
                        ]),
                        Widget.Switch(GalleryText.Get("Allow notifications"), alerts.Binding),
                        Widget.Checkbox(GalleryText.Get("Play a sound"), sound.Binding)),
                    Dux.Column(stack,
                        Widget.Text(GalleryText.Get("View mode")),
                        Widget.SegmentedControl(GalleryText.Get("Layout"), layout.Binding,
                        [
                            new("list", GalleryText.Get("List")),
                            new("grid", GalleryText.Get("Grid")),
                            new("detail", GalleryText.Get("Details"))
                        ], width: 398),
                        Widget.Text(() => string.Format(GalleryText.Get("Volume {0}%"), (int)volume.Value)),
                        Widget.Slider(GalleryText.Get("Notification volume"), volume.Binding, step: 1, width: 280),
                        Widget.ProgressBar(GalleryText.Get("Current level"), () => volume.Value / 100, width: 280))),
                Dux.Wrap(new(Spacing: 10, RunSpacing: 8, CrossAlignment: UiWrapCrossAlignment.Center),
                    Widget.Button(GalleryText.Get("Reset"), Reset),
                    Widget.Button(GalleryText.Get("Apply"), () => saves.Value++, UiButtonRole.Primary),
                    Widget.Text(() => string.Format(GalleryText.Get("Applied {0} times"), saves.Value))));
        }, previewHost: GallerySample.WidgetPreview);
        _body = Dux.Column(new(Spacing: 20, MainAxisSize: UiMainAxisSize.Min,
            CrossAxisAlignment: UiCrossAxisAlignment.Stretch), Dux.Wrap(new(), picker), _sample);
    }
}
