using Duxel.Core;
using Duxel.Material3;

namespace Duxel.Gallery;

internal sealed record MaterialWidgetExample(string Name, string Group, string Description, Func<GallerySample<UiWidget>> CreateSample)
{
    internal string Page => "Material 3 / " + Name;
    internal bool IsWidget { get; init; } = true;
    internal string? ApiText { get; init; }
    internal bool AllowsThemeComparison { get; init; }
}

internal sealed class MaterialWidgetPage(MaterialWidgetExample example) : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    private Content? _content;
    private Content PageContent => _content ??= new(example);
    public string Title => example.Page;
    public string Description => example.Description;
    public IReadOnlyList<IGallerySample> Samples => PageContent.Samples;
    public UiWidget MeasureRoot => PageContent.Root;
    internal string Source => PageContent.Samples[0].Source;
    public void Render(UiImmediateContext ui) => MeasureRoot.Render(ui);
    public void Dispose() => _content?.Root.Dispose();

    private sealed class Content
    {
        internal UiWidget Root { get; }
        internal IGallerySample[] Samples { get; }

        internal Content(MaterialWidgetExample example)
        {
            var sample = example.CreateSample();
            var api = Dux.Column(new UiFlexOptions(Spacing: 4, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                Fluent.Caption1(GalleryText.Get("APIs used")),
                new UiInlineText([new(example.ApiText ?? (example.Name == nameof(Material3Theme)
                    ? "Material3Theme.Scope" : "Material." + example.Name))]));
            var layout = new UiFlexOptions(Spacing: 14, CrossAxisAlignment: UiCrossAxisAlignment.Stretch);
            Root = example.AllowsThemeComparison
                ? Dux.Column(layout, ((GalleryMaterialPreview)sample.PreviewLayout).CreateThemeControls(), api, sample)
                : Dux.Column(layout, api, sample);
            Samples = [sample];
        }
    }
}
