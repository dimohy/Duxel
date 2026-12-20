using Duxel.Core;

namespace Duxel.Gallery;

internal interface IObserverNaturalPage
{
    UiWidget MeasureRoot { get; }
    void PrepareContent(UiImmediateContext ui) { }
    void RenderOverlays(UiImmediateContext ui) { }
}

internal interface IObserverPage : IDisposable
{
    string Title { get; }
    string Description { get; }
    void Render(UiImmediateContext ui);
}

internal interface IObserverDocumentPage : IObserverPage
{
    void RenderDocument(UiImmediateContext ui, UiWidget header);
}

internal sealed class WidgetPage(string title, string description, UiWidget content) : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    private readonly UiScrollView _scroll = new(content);
    public bool HasInlineSamples => _scroll.Child is IGallerySourcePage { HasInlineSamples: true };
    public IReadOnlyList<IGallerySample> Samples => (_scroll.Child as IGallerySourcePage)?.Samples ?? [];
    public string Title => title;
    public string Description => description;
    internal UiWidget Body => _scroll.Child;
    UiWidget IObserverNaturalPage.MeasureRoot => Body;
    public void Render(UiImmediateContext ui) => _scroll.Render(ui);
    public void Dispose() => _scroll.Dispose();
}

internal sealed class ImmediateControlsPage : IObserverDocumentPage, IGallerySourcePage
{
    internal SampleScreen Screen { get; } = new() { UseEmbeddedMenuBar = true };
    private readonly List<IGallerySample> _visible = [];
    private readonly Dictionary<ImmediateSampleSection, ImmediateSourceBlock> _sources = [];
    public IReadOnlyList<IGallerySample> Samples => _visible;
    internal IReadOnlyCollection<ImmediateSourceBlock> CreatedSources => _sources.Values;
    public bool SynchronizesOwnSources => true;
    public ImmediateControlsPage() => Screen.ShowSource = RenderSource;
    public string Title => "기존 API";
    public string Description => "Try immediate-mode widgets and see the C# code change as you interact.";
    public void RenderDocument(UiImmediateContext ui, UiWidget header)
    {
        ui.RenderNaturalHeight(header);
        Render(ui);
    }
    public void Render(UiImmediateContext ui)
    {
        _visible.Clear();
        using var style = ui.UseImmediateStyle();
        var available = ui.GetContentRegionAvail();
        if (ui.BeginChild(GalleryText.Get("Live preview"), new(available.X, MathF.Max(120, available.Y - 8)), true, false, false))
            Screen.Render(ui);
        ui.EndChild();
    }
    private void RenderSource(UiImmediateContext ui, ImmediateSampleSection section)
    {
        if (!_sources.TryGetValue(section, out var block))
            _sources.Add(section, block = new(section));
        block.SynchronizeSource();
        _visible.Add(block);
        ui.RenderNaturalHeight(block.Code);
    }
    public void Dispose()
    {
        foreach (var block in _sources.Values) block.Dispose();
        Screen.Dispose();
    }
}

internal sealed class ImmediateSourceBlock : IGallerySample, IDisposable
{
    private readonly ImmediateSampleSection _section;
    private string _original;
    internal ImmediateSourceBlock(ImmediateSampleSection section)
    {
        _section = section;
        _original = section.Source;
        Code = GallerySample.InlineCode(_original);
    }

    internal string Title => _section.Title;
    internal UiCodeView Code { get; }
    public string Source => Code.Code;
    public UiCodeViewMetrics Metrics => Code.Metrics;
    public void SynchronizeSource()
    {
        var source = _section.Source;
        if (source == _original) return;
        _original = source;
        Code.Code = GallerySample.LocalizeSource(source);
    }
    public void Dispose() => Code.Dispose();
}
