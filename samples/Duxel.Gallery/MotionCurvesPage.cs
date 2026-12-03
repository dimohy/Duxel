using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class MotionCurvesPage : RenderLabPage
{
    public override string Title => "Motion and easing";
    public override string Description => "Send three lights across the tracks. Reverse them mid-flight to compare linear, sine and cubic easing.";
    protected override string ApiSource => "UiImmediateContext.Animation";
    protected override string ApiNotes => "AnimateFloat interpolates toward a target using UiAnimationEasing. Each track has its own ID. The same value controls position, radius and opacity; the animation schedules frames until it settles.";
    private bool _right, _pulse = true;
    protected override UiWidget[] Controls() =>
        [Button("Reverse direction", () => _right = !_right),
         Switch("Animate size and opacity", () => _pulse, v => _pulse = v)];

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        var draw = ui.GetWindowDrawList();
        float target = _right ? 1 : 0;
        Track("render-lab/linear", UiAnimationEasing.Linear, new(102, 219, 204), 0);
        Track("render-lab/sine", UiAnimationEasing.InOutSine, new(252, 198, 128), 1);
        Track("render-lab/cubic", UiAnimationEasing.OutCubic, new(189, 163, 248), 2);
        Status = GalleryText.Get("Top to bottom · Linear / InOutSine / OutCubic");

        void Track(string id, UiAnimationEasing easing, UiColor color, int row)
        {
            float t = ui.AnimateFloat(id, target, 1.4f, easing);
            float y = area.Y + 30 + row * 52;
            float from = area.X + 24, length = MathF.Max(0, area.Width - 48);
            draw.AddLine(new(from, y), new(from + length, y), new(93, 126, 150), 1.5f, ui.WhiteTextureId);
            var center = new UiVector2(from + t * length, y);
            float pulse = _pulse ? MathF.Sin(t * MathF.PI) : 0;
            draw.AddCircleFilled(center, 15 + 8 * pulse, new UiColor((color.Rgba & 0x00ffffffu) | (uint)(55 + 80 * pulse) << 24), ui.WhiteTextureId);
            draw.AddCircleFilled(center, 9 + 3 * pulse, color, ui.WhiteTextureId);
        }
    }
}
