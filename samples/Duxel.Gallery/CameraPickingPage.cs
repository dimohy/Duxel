using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class CameraPickingPage : RenderLabPage
{
    public override string Title => "Camera and picking";
    public override string Description => GalleryText.Get("Drag to pan in any direction. Wheel down to zoom out or up to zoom in around the pointer. Click a beacon to select it.");
    protected override string ApiNotes => GalleryText.Get("PanByScreenDelta moves the scene, and WithZoomAt keeps the world point under the pointer fixed. ConsumeMouseWheel claims wheel input inside the scene. WorldToScreen draws each beacon, ScreenToWorld locates clicks, and GetVisibleWorld gives the bounds for culling.");
    protected override string ApiSource => nameof(UiCamera2D);
    private const int Columns = 41, Rows = 9;
    private const float SpacingX = 46, SpacingY = 36, Radius = 10;
    private UiVector2 _center, _press, _centerAtPress;
    private float _zoom = 1;
    private bool _dragged;
    private bool _cull = true;
    private int _selected = -1;
    protected override UiWidget[] Controls() =>
        [Button(GalleryText.Get("Pan left"), () => _center = _center with { X = _center.X - 120 }), Button(GalleryText.Get("Pan right"), () => _center = _center with { X = _center.X + 120 }),
         Button(GalleryText.Get("Zoom in"), () => _zoom = MathF.Min(4, _zoom * 2)), Button(GalleryText.Get("Zoom out"), () => _zoom = MathF.Max(.25f, _zoom / 2)),
         Switch(GalleryText.Get("Cull offscreen objects"), () => _cull, v => _cull = v), Button(GalleryText.Get("Reset camera"), () => { _center = default; _zoom = 1; _selected = -1; })];

    private static UiVector2 BeaconPosition(int index) =>
        new((index % Columns - Columns / 2) * SpacingX, (index / Columns - Rows / 2) * SpacingY);

    private static int PickBeacon(UiVector2 point)
    {
        int column = (int)MathF.Round(point.X / SpacingX) + Columns / 2;
        int row = (int)MathF.Round(point.Y / SpacingY) + Rows / 2;
        if ((uint)column >= Columns || (uint)row >= Rows) return -1;
        int index = row * Columns + column;
        var center = BeaconPosition(index);
        float dx = point.X - center.X, dy = point.Y - center.Y;
        return dx * dx + dy * dy <= Radius * Radius ? index : -1;
    }

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        var camera = new UiCamera2D(area, _center, _zoom);
        var mouse = ui.GetMousePos();
        var gesture = ui.CaptureLeftPointer("camera-scene", area, coalesceMoves: _dragged);
        if (gesture.Pressed)
        {
            _dragged = false;
            _press = mouse;
            _centerAtPress = _center;
        }
        if (gesture.Held || gesture.Released)
        {
            float dx = mouse.X - _press.X, dy = mouse.Y - _press.Y;
            _dragged |= MathF.Abs(dx) >= 4 || MathF.Abs(dy) >= 4;
            if (_dragged)
                camera = new UiCamera2D(area, _centerAtPress, _zoom).PanByScreenDelta(new(dx, dy));
        }
        bool releasedClick = gesture.Released && !_dragged;
        if (!gesture.Held) _dragged = false;
        var wheel = ui.ConsumeMouseWheel(area);
        if (wheel != 0)
        {
            camera = camera.WithZoomAt(mouse, Math.Clamp(camera.Zoom * MathF.Pow(1.25f, wheel), .25f, 4));
            _press = mouse;
            _centerAtPress = camera.Center;
        }
        _center = camera.Center;
        _zoom = camera.Zoom;
        var draw = ui.GetWindowDrawList();
        var visible = camera.GetVisibleWorld(draw.GetClipRect());
        var pointer = camera.ScreenToWorld(ui.GetMousePos());
        bool pick = releasedClick && pointer.X >= visible.X && pointer.X < visible.X + visible.Width
            && pointer.Y >= visible.Y && pointer.Y < visible.Y + visible.Height;
        if (pick) _selected = PickBeacon(pointer);
        if (!ui.IsPresentationPass) return;

        int submitted = 0;

        for (int i = 0; i < Columns * Rows; i++)
        {
            var world = BeaconPosition(i);
            if (_cull && (world.X + Radius < visible.X || world.X - Radius > visible.X + visible.Width ||
                world.Y + Radius < visible.Y || world.Y - Radius > visible.Y + visible.Height)) continue;
            var screen = camera.WorldToScreen(world);
            var color = i == _selected ? new UiColor(255, 215, 115) :
                i % 7 == 0 ? new UiColor(224, 148, 124) : new UiColor(65, 163, 179);
            draw.AddCircleFilled(screen, Radius * _zoom, color, ui.WhiteTextureId);
            draw.AddCircleFilled(screen, Radius * _zoom * .35f, new UiColor(245, 249, 219), ui.WhiteTextureId);
            submitted++;
        }
        Status = GalleryText.Format("Zoom {0}× · submitted {1}/{2} · selected {3}", _zoom, submitted, Columns * Rows,
            _selected < 0 ? "—" : _selected.ToString());
    }
}
