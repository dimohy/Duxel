using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class CameraPickingPage : RenderLabPage
{
    public override string Title => "Camera and picking";
    public override string Description => "Pan and zoom across a field of beacons. Click a beacon to select it. Compare the submitted count with culling on and off.";
    protected override string ApiNotes => "UiCamera2D.WorldToScreen positions each beacon. ScreenToWorld maps a click back into the world. GetVisibleWorld intersects the camera with the host clip so offscreen objects can be skipped before drawing.";
    protected override string ApiSource => nameof(UiCamera2D);
    private float _center, _zoom = 1;
    private bool _cull = true;
    private int _selected = -1;
    protected override UiWidget[] Controls() =>
        [Button("Pan left", () => _center -= 120), Button("Pan right", () => _center += 120),
         Button("Zoom in", () => _zoom = MathF.Min(4, _zoom * 2)), Button("Zoom out", () => _zoom = MathF.Max(.25f, _zoom / 2)),
         Switch("Cull offscreen objects", () => _cull, v => _cull = v), Button("Reset camera", () => { _center = 0; _zoom = 1; _selected = -1; })];

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        var camera = new UiCamera2D(area, new(_center, 0), _zoom);
        var draw = ui.GetWindowDrawList();
        var visible = camera.GetVisibleWorld(draw.GetClipRect());
        var pointer = camera.ScreenToWorld(ui.GetMousePos());
        bool pick = ui.IsMouseClicked(0) && pointer.X >= visible.X && pointer.X < visible.X + visible.Width
            && pointer.Y >= visible.Y && pointer.Y < visible.Y + visible.Height;
        int submitted = 0;
        if (pick) _selected = -1;
        const int columns = 41, rows = 9;
        for (int i = 0; i < columns * rows; i++)
        {
            float x = (i % columns - 20) * 46, y = (i / columns - 4) * 36;
            const float radius = 10;
            if (_cull && (x + radius < visible.X || x - radius > visible.X + visible.Width ||
                y + radius < visible.Y || y - radius > visible.Y + visible.Height)) continue;
            float dx = pointer.X - x, dy = pointer.Y - y;
            if (pick && dx * dx + dy * dy <= radius * radius) _selected = i;
            var screen = camera.WorldToScreen(new(x, y));
            var color = i == _selected ? new UiColor(255, 215, 115) :
                i % 7 == 0 ? new UiColor(224, 148, 124) : new UiColor(65, 163, 179);
            draw.AddCircleFilled(screen, radius * _zoom, color, ui.WhiteTextureId);
            draw.AddCircleFilled(screen, radius * _zoom * .35f, new UiColor(245, 249, 219), ui.WhiteTextureId);
            submitted++;
        }
        Status = GalleryText.Format("Zoom {0}× · submitted {1}/{2} · selected {3}", _zoom, submitted, columns * rows,
            _selected < 0 ? "—" : _selected.ToString());
    }
}
