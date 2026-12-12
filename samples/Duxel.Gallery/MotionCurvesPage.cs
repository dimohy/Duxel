using Duxel.Core;
using Duxel.Scenes;

namespace Duxel.Gallery;

internal sealed class MotionCurvesPage : RenderLabPage
{
    public override string Title => "Motion and easing";
    public override string Description => "Compare three easing curves that move to the same destination in the same time.";
    protected override string ComparisonSteps =>
        "Turn on Slow motion, then choose a distant target or reverse direction. Read the three track positions from top to bottom and watch how early each light covers the same distance.";
    protected override string DuxelAdvantage =>
        "AnimateFloat keeps each animation independent and requests frames until it settles. The same normalized value drives position, size and opacity. You can change the easing without rewriting the drawing.";
    protected override string ApiSource => "UiImmediateContext.Animation";
    protected override string ApiNotes => GalleryText.Get("AnimateFloat interpolates toward the pointer using a separate UiAnimationEasing for each track. Changing the duration makes the three responses easier to compare. The animation schedules frames until it settles.");
    private float _target;
    private bool _pulse = true, _slow;
    internal override string SceneSource => nameof(EasingTracks);
    protected override string Settings => _progress.HasValue ? GalleryText.Format("Elapsed time · {0:P0}", _progress.Value)
        : GalleryText.Format("Duration {0:F1} s · pulse {1}", Duration, OnOff(_pulse));
    private readonly EasingTracks _tracks = new("render-lab");
    private float? _progress;
    private float Duration => _slow ? 3.5f : 1.4f;
    internal EasingTracks.Positions? LastPositions { get; private set; }
    internal float Target => _target;
    protected override UiWidget[] Controls() =>
        [Button(GalleryText.Get("Reverse direction"), () => { _progress = null; _target = _target < .5f ? 1 : 0; }),
         Button(GalleryText.Get("At 25%"), () => _progress = .25f),
         Button(GalleryText.Get("At 50%"), () => _progress = .5f),
         Button(GalleryText.Get("At 75%"), () => _progress = .75f),
         Switch(GalleryText.Get("Animate size and opacity"), () => _pulse, v => _pulse = v),
         Switch(GalleryText.Get("Slow motion"), () => _slow, v => _slow = v)];

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        float from = area.X + 24, length = MathF.Max(1, area.Width - 48);
        var drag = ui.CaptureLeftPointer("easing-target", area, coalesceMoves: true);
        if (drag.Pressed || drag.Held || drag.Released)
        {
            _progress = null;
            _target = Math.Clamp((ui.GetMousePos().X - from) / length, 0, 1);
            ui.SetMouseCursor(UiMouseCursor.Hand);
        }
        if (!ui.IsPresentationPass) return;

        var positions = _tracks.Draw(ui, area, _target, Duration, _pulse, _progress);
        if (positions == LastPositions) return;
        LastPositions = positions;
        Status = GalleryText.Format("Track position · Linear {0}% · InOutSine {1}% · OutCubic {2}% · target {3}%",
            positions.Linear, positions.Sine, positions.Cubic, positions.Target);
    }
}
