using Duxel.Core;
using Duxel.LiquidGlass;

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
    internal void SelectExample(string caption) => PageContent.SelectExample(caption);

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

        private readonly UiTabOption[] _tabs = [];
        private readonly GalleryChoice? _examples;

        internal void SelectExample(string caption)
        {
            int index = Array.FindIndex(_tabs, tab => tab.Value == caption);
            if (_examples is null || index < 0) throw new ArgumentException("Unknown example tab.", nameof(caption));
            _examples.Select(index);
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
            _tabs = Array.ConvertAll(demos, static demo => new UiTabOption(demo.Caption, GalleryText.Get(demo.Caption)));
            // Keep edits alive while measuring and drawing only the selected example and its code.
            _examples = new GalleryChoice(Samples);
            var picker = Glass.TabList(GalleryText.Get("Example tabs"),
                new UiBinding<string?>(() => _tabs[_examples.Active].Value,
                    value => _examples.Select(Array.FindIndex(_tabs, tab => tab.Value == value))),
                _tabs, new UiTabListScrollOptions(GalleryText.Get("Previous tabs"), GalleryText.Get("Next tabs")));
            Root = Dux.Column(new(Spacing: 12, MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                Dux.Wrap(new(), picker), _examples);
        }
    }

}
