using Duxel.Core;
using Duxel.Game;
using Duxel.Scenes;

namespace Duxel.Gallery;

internal sealed class MoonlakePage : IObserverPage, IObserverNaturalPage, IGallerySourcePage
{
    private readonly MoonlakeScene _scene = new();
    private GallerySample<UiWidget>? _sample;
    private IGallerySample[]? _samples;
    private bool _playing = true;
    private double _time;
    private readonly RegattaRace _race = new();
    private readonly GameInputMap _controls = new();
    private readonly UiState<string> _score = new(string.Empty);
    private Action? _onFinish;
    private UiSizedBox? _viewport;
    private bool _large;
    private float _height = 300;
    private RegattaView? _view;
    private double? _lastDraw;
    private string _sourceFile = nameof(MoonlakeScene);

    public string Title => "Moonlake";
    public string Description => "Explore the eight-layer lake, then steer a sailboat and replay your race from two viewpoints.";
    public IReadOnlyList<IGallerySample> Samples => _samples ??= [Sample];
    UiWidget IObserverNaturalPage.MeasureRoot => Sample;

    private GallerySample<UiWidget> Sample => _sample ??= CreateSample();

    private GallerySample<UiWidget> CreateSample()
    {
        var playback = Widget.Button(GalleryText.Get("Pause animation"));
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
            _sourceFile = mode.HasValue ? nameof(MoonlakeRegatta) : nameof(MoonlakeScene);
            ShowScore();
        }
        void Start(RaceMode mode)
        {
            _race.Start(mode);
            _playing = true;
            playback.Label = GalleryText.Get("Pause animation");
            Select(_view ?? RegattaView.Chart);
        }
        var ghost = Widget.Button(GalleryText.Get("Watch a perfect run"),
            () => Start(_race.HasRecording ? RaceMode.Replay : RaceMode.Training));
        _onFinish = () =>
        {
            if (_race.HasRecording)
                ghost.Label = GalleryText.Get("Replay last race");
        };
        ShowScore();
        var view = new UiViewHost(new UiView(Paint)) { AccessibleName = GalleryText.Get("Moonlake preview") };
        _viewport = Dux.SizedBox(view, height: _height);
        var expand = Widget.Button(GalleryText.Get("Enlarge scene"));
        expand.Activated = () =>
        {
            _large = !_large;
            expand.Label = GalleryText.Get(_large ? "Restore scene size" : "Enlarge scene");
        };
        var sample = GallerySample.Create<UiWidget>(() => Dux.Column(new(Spacing: 10, MainAxisSize: UiMainAxisSize.Min),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 6),
                Widget.Button(GalleryText.Get("Lake panorama"), () => Select(null)),
                Widget.Button(GalleryText.Get("2D regatta"), () => Select(RegattaView.Chart)),
                Widget.Button(GalleryText.Get("3D regatta"), () => Select(RegattaView.Chase)), playback, expand),
            _viewport,
            Dux.Wrap(new(Spacing: 8, RunSpacing: 6, CrossAlignment: UiWrapCrossAlignment.Center),
                Widget.Button(GalleryText.Get("Start new race"), () => Start(RaceMode.Player)),
                ghost, Widget.Text(() => _score.Value)),
            Paragraph("Use the pointer or A and D to steer. Switch views during the race and replay all eight gates."),
            Widget.Text(GalleryText.Get("APIs used"), UiTextRole.Subtitle),
            Paragraph("UiParallaxCamera.Layer moves the distant hills and nearby trees at different speeds."),
            Paragraph("BeginLayer and ContentVersion reuse the landscape geometry. AddSpriteInstances draws the moving reflections in order on the GPU."),
            Paragraph("AddCircleFilled draws fireflies. RequestFrameAt schedules the next animation frame."),
            Paragraph("RegattaRace.Play reads the pointer, scores each crossing and draws the course. UiLayer3D projects the gates in chase view."),
            Paragraph("Duxel.Game maps controls with GameInputMap. FixedStepClock and InputTape record and replay steering at 120 ticks per second."),
            Widget.Text(GalleryText.Get("C# source"), UiTextRole.Subtitle),
            Dux.Wrap(new(Spacing: 8, RunSpacing: 6),
                SourceButton(nameof(MoonlakeScene)), SourceButton("MoonlakeLandscape"), SourceButton(nameof(MoonlakeRegatta)),
                SourceButton("MoonlakeBoat"), SourceButton("MoonlakeCourse"), SourceButton(nameof(RegattaRace)),
                SourceButton(nameof(GameInput)), SourceButton(nameof(FixedStepClock)), SourceButton(nameof(InputTape<float>)),
                SourceButton(nameof(UiParallaxCamera)),
                SourceButton("UiDrawListBuilder.Sprites"), SourceButton(nameof(MoonlakePage)))));
        sample.BindSource(() => _sourceFile, GalleryPageSource.ReadRaw);
        return sample;
    }

    private static UiWidget Paragraph(string key) => new UiInlineText([new(GalleryText.Get(key))]);

    private UiWidget SourceButton(string name) => Widget.Button(name + ".cs", () => _sourceFile = name);

    private void ShowScore()
    {
        if (_view is null)
        {
            _score.Value = GalleryText.Get("Choose 2D or 3D to steer.");
            return;
        }
        var boat = _race.Boat;
        var mode = GalleryText.Get(_race.Mode switch
        {
            RaceMode.Player => boat.Finished ? "Finish" : "Racing",
            RaceMode.Training => "Demonstration",
            _ => "Replay"
        });
        _score.Value = GalleryText.Format("{0} · Gates {1}/8 · Score {2} · Best {3}", mode, boat.GatesPassed,
            boat.Score, _race.Best?.ToString() ?? "–");
        if (!boat.Finished) return;
        var missed = Enumerable.Range(0, MoonlakeRegatta.GateCount)
            .Where(i => !boat.PassedGate(i)).Select(i => i + 1).ToArray();
        _score.Value += " · " + (missed.Length == 0 ? GalleryText.Get("Perfect run") :
            GalleryText.Format("Missed gates {0}", string.Join(", ", missed)));
    }

    private void Paint(UiImmediateContext ui)
    {
        var origin = ui.GetCursorScreenPos();
        var available = ui.GetContentRegionAvail();
        var bounds = new UiRect(origin.X, origin.Y, available.X, _height);
        var input = _controls.Read(ui, bounds);
        if (ui.IsPresentationPass)
        {
            var now = ui.GetTime();
            var delta = _playing && _lastDraw is { } previous ? Math.Clamp(now - previous, 0, .1) : 0;
            _time += delta;
            _lastDraw = now;
            var crossed = _race.Boat.GatesPassed;
            var visible = _view is { } mode
                ? _race.Play(ui, bounds, delta, mode, input)
                : _scene.Draw(ui, bounds, (float)_time);
            if (_race.Boat.GatesPassed != crossed)
            {
                ShowScore();
                if (_race.Boat.Finished) _onFinish?.Invoke();
                ui.RequestFrameAt(now);
            }
            if (_playing && visible && (_view is null || !_race.Boat.Finished)) ui.RequestFrameAt(now + 1d / 60);
        }
        ui.Dummy(new(bounds.Width, bounds.Height));
    }

    public void PrepareContent(UiImmediateContext ui)
    {
        var area = ui.GetContentRegionAvail();
        _height = _large ? Math.Clamp(area.X * .64f, 360, MathF.Max(360, area.Y - 186)) : 300;
        if (_viewport is not null)
            _viewport.Options = new(Height: _height);
    }

    public void Render(UiImmediateContext ui) => Sample.Render(ui);
    public void Dispose() => _sample?.Dispose();
}
