using Duxel.Core;
using Duxel.Scenes;

namespace Duxel.Gallery;

internal sealed class MoonlakePage : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    private readonly MoonlakeScene _scene = new();
    private GallerySample<UiWidget>? _sample;
    private IGallerySample[]? _samples;
    private bool _playing = true;
    private double _time;
    private MoonlakeRegatta? _game;
    private RegattaView? _view;
    private double? _lastDraw;
    private string _sourceFile = nameof(MoonlakeScene);

    public string Title => "Moonlake";
    public string Description => "A moonlit lake composed with eight camera layers.";
    public IReadOnlyList<IGallerySample> Samples => _samples ??= [Sample];
    UiWidget IObserverNaturalPage.MeasureRoot => Sample;

    private GallerySample<UiWidget> Sample => _sample ??= CreateSample();

    private GallerySample<UiWidget> CreateSample()
    {
        var playback = Fluent.Button(GalleryText.Get("Pause animation"));
        playback.Activated = () =>
        {
            _playing = !_playing;
            _lastDraw = null;
            playback.Label = GalleryText.Get(_playing ? "Pause animation" : "Play animation");
        };
        void Select(RegattaView? mode)
        {
            _view = mode;
            _lastDraw = null;
            _playing = true;
            playback.Label = GalleryText.Get("Pause animation");
            if (mode.HasValue) (_game ??= new()).Restart();
            _sourceFile = mode.HasValue ? nameof(MoonlakeRegatta) : nameof(MoonlakeScene);
        }
        var view = new UiViewHost(new UiView(Paint)) { AccessibleName = GalleryText.Get("Moonlake preview") };
        var sample = GallerySample.Create<UiWidget>(() => Dux.Column(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 6),
                Fluent.Button(GalleryText.Get("Lake panorama"), () => Select(null)),
                Fluent.Button(GalleryText.Get("2D regatta"), () => Select(RegattaView.Chart)),
                Fluent.Button(GalleryText.Get("3D regatta"), () => Select(RegattaView.Chase)), playback),
            Dux.SizedBox(view, height: 300),
            Fluent.Body1(GalleryText.Get("Steer with the pointer and sail between the eight pairs of buoys. Select a race to restart.")),
            Fluent.Subtitle2(GalleryText.Get("APIs used")),
            Fluent.Body1(GalleryText.Get("UiParallaxCamera.Layer moves the distant hills and nearby trees at different speeds.")),
            Fluent.Body1(GalleryText.Get("BeginLayer and ContentVersion reuse the landscape geometry. AddSprites draws the moving reflections in order.")),
            Fluent.Body1(GalleryText.Get("AddCircleFilled draws fireflies. RequestFrameAt schedules the next animation frame.")),
            Fluent.Body1(GalleryText.Get("MoonlakeRegatta.Play reads the pointer, scores each crossing and draws the course. UiLayer3D projects the gates in chase view.")),
            Fluent.Subtitle2(GalleryText.Get("C# source")),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 6),
                SourceButton(nameof(MoonlakeScene)), SourceButton(nameof(MoonlakeRegatta)), SourceButton(nameof(UiParallaxCamera)),
                SourceButton("UiDrawListBuilder.Sprites"), SourceButton(nameof(MoonlakePage)))));
        sample.BindSource(() => _sourceFile, GalleryPageSource.ReadRaw);
        return sample;
    }

    private UiWidget SourceButton(string name) => Fluent.Button(name + ".cs", () => _sourceFile = name);

    private void Paint(UiImmediateContext ui)
    {
        var origin = ui.GetCursorScreenPos();
        var available = ui.GetContentRegionAvail();
        var bounds = new UiRect(origin.X, origin.Y, available.X, 300);
        if (ui.IsPresentationPass)
        {
            var now = ui.GetTime();
            var delta = _playing && _lastDraw is { } previous ? Math.Clamp(now - previous, 0, .1) : 0;
            _time += delta;
            _lastDraw = now;
            var visible = _view is { } mode ? _game!.Play(ui, bounds, (float)delta, mode) : _scene.Draw(ui, bounds, (float)_time);
            if (_playing && visible && (_view is null || !_game!.Finished)) ui.RequestFrameAt(now + 1d / 60);
        }
        ui.Dummy(new(bounds.Width, bounds.Height));
    }

    public void Render(UiImmediateContext ui) => Sample.Render(ui);
    public void Dispose() => _sample?.Dispose();
}
