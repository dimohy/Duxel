using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class GlassWidgetPage(GlassGalleryEntry entry) : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    private Content? _content;
    private Content PageContent => _content ??= new(entry);
    public string Title => entry.Page;
    public string Description => entry.Description;
    public IReadOnlyList<IGallerySample> Samples => PageContent.Samples;
    public int DisplayedSourceCount => 1;
    public UiWidget MeasureRoot => PageContent.Root;
    public void Render(UiImmediateContext ui) => MeasureRoot.Render(ui);
    public void Dispose() => _content?.Root.Dispose();

    private sealed class Content
    {
        internal UiWidget Root
        {
            get;
        }
        internal GallerySample<UiWidget>[] Samples
        {
            get;
        }

        internal Content(GlassGalleryEntry entry)
        {
            var demos = entry.Examples();
            Samples = Array.ConvertAll(demos, static demo => demo.Sample);
            if (Samples.Length == 1)
            {
                Root = Samples[0];
                return;
            }
            var tabs = Array.ConvertAll(demos, static demo => new UiTabOption(demo.Caption, GalleryText.Get(demo.Caption)));
            // Keep edits alive while measuring and drawing only the selected example and its code.
            var examples = new GalleryChoice(Samples);
            var picker = Fluent.TabList(GalleryText.Get("Example tabs"),
                new UiBinding<string?>(() => tabs[examples.Active].Value,
                    value => examples.Select(Array.FindIndex(tabs, tab => tab.Value == value))),
                tabs, new()
                {
                    Scroll = new(GalleryText.Get("Previous tabs"), GalleryText.Get("Next tabs"))
                });
            Root = Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                picker, examples);
        }
    }

}
