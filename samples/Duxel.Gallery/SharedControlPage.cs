using System.Runtime.CompilerServices;
using Duxel.Core;

namespace Duxel.Gallery;

/// <summary>Each example builds its state and widget once. The active package supplies the presentation.</summary>
internal sealed class SharedControlPage : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    internal const string Prefix = "Widget.";
    internal const string Usage = "Try the control, then use the Widget theme menu above the example.";
    private readonly GallerySample<UiWidget> _example;

    private SharedControlPage(string name, Func<UiWidget> create,
        [CallerArgumentExpression(nameof(create))] string expression = "")
    {
        Title = Prefix + name;
        _example = GallerySample.Example(create, expression, previewHost: GallerySample.WidgetPreview);
    }

    public string Title { get; }
    public string Description => Usage;
    public IReadOnlyList<IGallerySample> Samples => [_example];
    public UiWidget MeasureRoot => _example;
    public void Render(UiImmediateContext ui) => _example.Render(ui);
    public void Dispose() => _example.Dispose();

    internal static SharedControlPage[] Create() =>
    [
        new(nameof(Widget.Button), () =>
        {
            var count = new UiState<int>(0);
            return Dux.Wrap(new(Spacing: 12, RunSpacing: 8, CrossAlignment: UiWrapCrossAlignment.Center),
                Widget.Button(GalleryText.Get("Reset"), () => count.Value = 0),
                Widget.Button(GalleryText.Get("Apply"), () => count.Value++, UiButtonRole.Primary),
                Widget.Text(() => string.Format(GalleryText.Get("Applied {0} times"), count.Value)));
        }),
        new(nameof(Widget.Checkbox), () =>
        {
            var sound = new UiState<bool>(true);
            return Widget.Checkbox(GalleryText.Get("Play a sound"), sound.Binding);
        }),
        new(nameof(Widget.Switch), () =>
        {
            var alerts = new UiState<bool>(true);
            return Widget.Switch(GalleryText.Get("Allow notifications"), alerts.Binding);
        }),
        new(nameof(Widget.TextField), () =>
        {
            var name = new UiState<string>("Duxel");
            return Widget.TextField(GalleryText.Get("Display name"), name.Binding, maxLength: 40);
        }),
        new(nameof(Widget.Select), () =>
        {
            var frequency = new UiState<string?>("daily");
            return Widget.Select(GalleryText.Get("Frequency"), frequency.Binding,
            [
                new("instant", GalleryText.Get("Immediately")),
                new("daily", GalleryText.Get("Once a day")),
                new("weekly", GalleryText.Get("Once a week"))
            ]);
        }),
        new(nameof(Widget.RadioGroup), () =>
        {
            var layout = new UiState<string?>("list");
            return Widget.RadioGroup(GalleryText.Get("Layout"), layout.Binding,
            [
                new("list", GalleryText.Get("List")),
                new("grid", GalleryText.Get("Grid")),
                new("detail", GalleryText.Get("Details"), Enabled: false)
            ]);
        }),
        new(nameof(Widget.SegmentedControl), () =>
        {
            var layout = new UiState<string?>("list");
            return Widget.SegmentedControl(GalleryText.Get("Layout"), layout.Binding,
            [
                new("list", GalleryText.Get("List")),
                new("grid", GalleryText.Get("Grid")),
                new("detail", GalleryText.Get("Details"))
            ], width: 398);
        }),
        new(nameof(Widget.Slider), () =>
        {
            var volume = new UiState<float>(65);
            return Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                Widget.Text(() => string.Format(GalleryText.Get("Volume {0}%"), (int)volume.Value)),
                Widget.Slider(GalleryText.Get("Notification volume"), volume.Binding, step: 1));
        }),
        new(nameof(Widget.ProgressBar), () =>
        {
            var level = new UiState<float>(65);
            return Dux.Column(new(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
                Widget.ProgressBar(GalleryText.Get("Current level"), () => level.Value / 100),
                Widget.Slider(GalleryText.Get("Notification volume"), level.Binding, step: 1));
        }),
        new(nameof(Widget.Text), () =>
        {
            var name = new UiState<string>("Duxel");
            return Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                Widget.Text(GalleryText.Get("Profile name")),
                Widget.Text(() => name.Value),
                Widget.TextField(GalleryText.Get("Display name"), name.Binding, maxLength: 40));
        })
    ];
}
