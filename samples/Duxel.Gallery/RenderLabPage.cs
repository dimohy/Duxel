using Duxel.Core;

namespace Duxel.Gallery;

internal abstract class RenderLabPage : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    public abstract string Title { get; }
    public abstract string Description { get; }
    protected abstract string ComparisonSteps { get; }
    protected abstract string DuxelAdvantage { get; }
    protected abstract string ApiNotes { get; }
    protected abstract UiWidget[] Controls();
    protected abstract void Draw(UiImmediateContext ui, UiRect area);
    protected virtual string? ApiSource => null;
    internal virtual string? SceneSource => null;
    protected string Status { get; set; } = string.Empty;
    internal string Observation => Status;
    private GallerySample<UiWidget>? _sample;
    private IGallerySample[]? _samples;
    private string? _source;
    private UiSizedBox? _previewBox;
    private float _sceneHeight = 220;

    void IObserverNaturalPage.PrepareContent(UiImmediateContext ui)
    {
        _sceneHeight = MathF.Max(180, MathF.Round((ui.GetContentRegionAvail().Y - 360) * .4f));
        if (_previewBox is { } box && box.Options.Height != _sceneHeight)
            box.Options = box.Options with { Height = _sceneHeight };
    }

    protected static bool OverScene(UiImmediateContext ui, UiRect area) =>
        ui.IsMouseHoveringRect(new(area.X, area.Y), new(area.X + area.Width, area.Y + area.Height));

    protected static bool PressedScene(UiImmediateContext ui, UiRect area) =>
        ui.IsMouseClicked(0) && OverScene(ui, area);
    private GallerySample<UiWidget> Sample => _sample ??= CreateSample();
    public IReadOnlyList<IGallerySample> Samples => _samples ??= [Sample];
    UiWidget IObserverNaturalPage.MeasureRoot => Sample;

    protected static UiFluentButton Button(string label, Action action) => Fluent.Button(label, action);
    protected static UiWidget Switch(string label, Func<bool> read, Action<bool> write) =>
        Fluent.Switch(label, new UiBinding<bool>(read, write));

    private GallerySample<UiWidget> CreateSample()
    {
        var example = GetType().Name;
        _source = example;
        var preview = new UiViewHost(new UiView(Paint)) { AccessibleName = GalleryText.Format("{0} preview", GalleryText.Get(Title)) };
        _previewBox = Dux.SizedBox(preview, height: _sceneHeight);
        var children = new List<UiWidget>
        {
            Fluent.Subtitle2(GalleryText.Get("How to compare")),
            new UiInlineText([new(GalleryText.Get(ComparisonSteps))]),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 6), Controls()),
            _previewBox,
            Fluent.Body1(() => Status),
            Fluent.Subtitle2(GalleryText.Get("What Duxel provides")),
            new UiInlineText([new(GalleryText.Get(DuxelAdvantage))]),
            Fluent.Subtitle2(GalleryText.Get("APIs used")),
            new UiInlineText([new(ApiNotes)]),
            Fluent.Subtitle2(GalleryText.Get("C# source"))
        };
        if (ApiSource is { } api)
        {
            var sources = new List<UiWidget> { SourceButton(example) };
            if (SceneSource is { } scene) sources.Add(SourceButton(scene));
            sources.Add(SourceButton(api));
            children.Add(Dux.Wrap(new(Spacing: 8), sources.ToArray()));
        }
        UiWidget SourceButton(string file) => Fluent.Button(file + ".cs", () => _source = file);
        return GallerySample.Create<UiWidget>(() => Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            children.ToArray())).BindSource(() => _source!, GalleryPageSource.ReadRaw);
    }

    private void Paint(UiImmediateContext ui)
    {
        var pos = ui.GetCursorScreenPos();
        var area = new UiRect(pos.X, pos.Y, MathF.Max(0, ui.GetContentRegionAvail().X), _sceneHeight);
        if (area.Width > 0)
        {
            var draw = ui.GetWindowDrawList();
            var clip = draw.GetClipRect();
            if (area.X < clip.X + clip.Width && area.X + area.Width > clip.X &&
                area.Y < clip.Y + clip.Height && area.Y + area.Height > clip.Y)
            {
                ui.PushClipRect(area, true);
                try
                {
                    // Ordered input steps can precede the frame that submits the preview.
                    if (ui.IsPresentationPass)
                        draw.AddRectFilledMultiColor(area, new(14, 29, 54), new(32, 48, 81), new(20, 55, 73), new(11, 39, 52));
                    Draw(ui, area);
                }
                finally { ui.PopClipRect(); }
            }
        }
        ui.Dummy(new(area.Width, area.Height));
    }
    public void Render(UiImmediateContext ui) => Sample.Render(ui);
    public virtual void Dispose() => _sample?.Dispose();
}
