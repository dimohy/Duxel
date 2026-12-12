using Duxel.Core;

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
    private (int Linear, int Sine, int Cubic, int Target)? _lastPositions;
    internal float Target => _target;
    protected override UiWidget[] Controls() =>
        [Button(GalleryText.Get("Reverse direction"), () => _target = _target < .5f ? 1 : 0),
         Switch(GalleryText.Get("Animate size and opacity"), () => _pulse, v => _pulse = v),
         Switch(GalleryText.Get("Slow motion"), () => _slow, v => _slow = v)];

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        var draw = ui.GetWindowDrawList();
        float from = area.X + 24, length = MathF.Max(1, area.Width - 48);
        var drag = ui.CaptureLeftPointer("easing-target", area, coalesceMoves: true);
        if (drag.Pressed || drag.Held || drag.Released)
        {
            _target = Math.Clamp((ui.GetMousePos().X - from) / length, 0, 1);
            ui.SetMouseCursor(UiMouseCursor.Hand);
        }
        if (!ui.IsPresentationPass) return;

        float goal = from + _target * length;
        var texture = ui.WhiteTextureId;
        draw.AddLine(new(goal, area.Y + 12), new(goal, area.Y + area.Height - 12), new(209, 224, 248, 112), 1.5f, texture);

        var positions = (
            Linear: Track("render-lab/linear", UiAnimationEasing.Linear, new(102, 219, 204), 0),
            Sine: Track("render-lab/sine", UiAnimationEasing.InOutSine, new(252, 198, 128), 1),
            Cubic: Track("render-lab/cubic", UiAnimationEasing.OutCubic, new(189, 163, 248), 2),
            Target: (int)MathF.Round(_target * 100));
        if (positions != _lastPositions)
        {
            _lastPositions = positions;
            Status = GalleryText.Format("Track position · Linear {0}% · InOutSine {1}% · OutCubic {2}% · target {3}%",
                positions.Linear, positions.Sine, positions.Cubic, positions.Target);
        }

        int Track(string id, UiAnimationEasing easing, UiColor color, int row)
        {
            float t = ui.AnimateFloat(id, _target, _slow ? 3.5f : 1.4f, easing);
            float y = area.Y + (row + .5f) * area.Height / 3;
            draw.AddLine(new(from, y), new(from + length, y), new(78, 113, 144), 1.5f, texture);
            for (int i = 0; i <= 10; i++)
            {
                float x = from + length * i / 10;
                draw.AddLine(new(x, y - 4), new(x, y + 4), new(101, 140, 165, 130), 1, texture);
            }
            draw.AddCircle(new(goal, y), 9, new(209, 224, 248, 130), 20);

            float distance = _target - t;
            if (MathF.Abs(distance) > .01f)
            {
                float direction = MathF.Sign(distance);
                for (int i = 4; i > 0; i--)
                {
                    float previous = Math.Clamp(t - direction * MathF.Min(.025f * i, MathF.Abs(distance) * .7f), 0, 1);
                    draw.AddCircleFilled(new(from + previous * length, y), 4.2f - i * .65f,
                        new UiColor((color.Rgba & 0x00ffffffu) | (uint)(115 - i * 19) << 24), texture);
                }
            }
            var center = new UiVector2(from + t * length, y);
            float pulse = _pulse ? MathF.Sin(t * MathF.PI) : 0;
            draw.AddCircleFilled(center, 15 + 8 * pulse, new UiColor((color.Rgba & 0x00ffffffu) | (uint)(55 + 80 * pulse) << 24), ui.WhiteTextureId);
            draw.AddCircleFilled(center, 9 + 3 * pulse, color, ui.WhiteTextureId);
            return (int)MathF.Round(t * 100);
        }
    }
}
