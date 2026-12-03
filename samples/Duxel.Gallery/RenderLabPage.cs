using Duxel.Core;

namespace Duxel.Gallery;

internal abstract class RenderLabPage : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    public abstract string Title { get; }
    public abstract string Description { get; }
    protected abstract string ApiNotes { get; }
    protected abstract UiWidget[] Controls();
    protected abstract void Draw(UiImmediateContext ui, UiRect area);
    protected virtual string? ApiSource => null;
    protected string Status { get; set; } = string.Empty;
    internal string Observation => Status;
    private GallerySample<UiWidget>? _sample;
    private IGallerySample[]? _samples;
    private string? _source;
    private GallerySample<UiWidget> Sample => _sample ??= CreateSample();
    public IReadOnlyList<IGallerySample> Samples => _samples ??= [Sample];
    UiWidget IObserverNaturalPage.MeasureRoot => Sample;

    protected static UiFluentButton Button(string label, Action action) => Fluent.Button(GalleryText.Get(label), action);
    protected static UiWidget Switch(string label, Func<bool> read, Action<bool> write) =>
        Fluent.Switch(GalleryText.Get(label), new UiBinding<bool>(read, write));

    private GallerySample<UiWidget> CreateSample()
    {
        var example = GetType().Name;
        _source = example;
        var preview = new UiViewHost(new UiView(Paint)) { AccessibleName = GalleryText.Format("{0} preview", GalleryText.Get(Title)) };
        var children = new List<UiWidget>
        {
            Dux.Wrap(new(Spacing: 8, RunSpacing: 6), Controls()),
            Dux.SizedBox(preview, height: 205),
            Fluent.Subtitle2(GalleryText.Get("APIs used")),
            new UiInlineText([new(GalleryText.Get(ApiNotes))]),
            Fluent.Subtitle2(GalleryText.Get("C# source"))
        };
        if (ApiSource is { } api)
            children.Add(Dux.Wrap(new(Spacing: 8), Fluent.Button(example + ".cs", () => _source = example),
                Fluent.Button(api + ".cs", () => _source = api)));
        return GallerySample.Create<UiWidget>(() => Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            children.ToArray())).BindSource(() => _source!, GalleryPageSource.ReadRaw);
    }

    private void Paint(UiImmediateContext ui)
    {
        var pos = ui.GetCursorScreenPos();
        var area = new UiRect(pos.X, pos.Y, MathF.Max(0, ui.GetContentRegionAvail().X), 166);
        if (ui.IsPresentationPass && area.Width > 0)
        {
            var draw = ui.GetWindowDrawList();
            var clip = draw.GetClipRect();
            if (area.X < clip.X + clip.Width && area.X + area.Width > clip.X &&
                area.Y < clip.Y + clip.Height && area.Y + area.Height > clip.Y)
            {
                ui.PushClipRect(area, true);
                try
                {
                    draw.AddRectFilledMultiColor(area, new(14, 29, 54), new(32, 48, 81), new(20, 55, 73), new(11, 39, 52));
                    Draw(ui, area);
                }
                finally { ui.PopClipRect(); }
            }
        }
        ui.Dummy(new(area.Width, area.Height));
        ui.Text(Status);
    }
    public void Render(UiImmediateContext ui) => Sample.Render(ui);
    public virtual void Dispose() => _sample?.Dispose();
}
