using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class CameraPickingPage : RenderLabPage
{
    public override string Title => "Camera and picking";
    public override string Description => "Check that picking and visible-world calculations stay in sync as the camera moves.";
    protected override string ComparisonSteps =>
        "Drag to pan, roll the wheel over a beacon to zoom around that point, and click to select it. Toggle offscreen culling at the same camera position. Compare candidate counts while looking for any change in the visible scene.";
    protected override string DuxelAdvantage =>
        "UiCamera2D converts screen positions to world coordinates for selection and uses the same transform for the visible area and minimap. Culling leaves offscreen beacons out of the draw list, and layer replay can reuse an unchanged beacon batch.";
    protected override string ApiNotes => GalleryText.Get("PanByScreenDelta moves the camera and WithZoomAt zooms around the pointer. ScreenToWorld locates beacons. GetVisibleWorld supplies both the culling range and the minimap outline, while TryReplayLayer keeps the beacon geometry.");
    protected override string ApiSource => nameof(UiCamera2D);
    private const int Columns = 41, Rows = 9;
    private const float SpacingX = 46, SpacingY = 36, Radius = 10;
    private UiVector2 _center, _press, _centerAtPress;
    private float _zoom = 1;
    private bool _dragged;
    private bool _cull = true;
    private int _selected = -1;
    private (BeaconRange Range, float Zoom, int Selected) _geometryKey;
    private (int Submitted, float Zoom, int Selected) _lastStatus;
    private long _geometryVersion;
    internal int GeometryBuilds { get; private set; }
    internal UiRect MinimapBounds { get; private set; }
    internal UiVector2 CameraCenter => _center;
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
        MinimapBounds = Minimap(area);
        var mapDrag = MinimapBounds.Width > 0
            ? ui.CaptureLeftPointer("camera-minimap", MinimapBounds, coalesceMoves: true) : default;
        if (mapDrag.Pressed || mapDrag.Held || mapDrag.Released)
        {
            var map = MinimapBounds;
            var center = new UiVector2(
                (Math.Clamp((mouse.X - map.X) / map.Width, 0, 1) - .5f) * Columns * SpacingX,
                (Math.Clamp((mouse.Y - map.Y) / map.Height, 0, 1) - .5f) * Rows * SpacingY);
            camera = new UiCamera2D(area, center, _zoom);
            ui.SetMouseCursor(UiMouseCursor.Hand);
        }
        var gesture = mapDrag.Pressed || mapDrag.Held || mapDrag.Released ? default
            : ui.CaptureLeftPointer("camera-scene", area, coalesceMoves: _dragged);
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

        var range = _cull ? VisibleBeacons(visible) : new BeaconRange(0, Columns, 0, Rows);
        var key = (range, _zoom, _selected);
        if (key != _geometryKey)
        {
            _geometryKey = key;
            _geometryVersion++;
        }
        const string layer = "render-lab/beacons";
        var options = new UiLayerOptions(false, 1, camera.WorldToScreen(default))
        {
            ContentVersion = _geometryVersion,
            FontAtlasIndependent = true
        };
        if (range.Count != 0 && !ui.TryReplayLayer(layer, options))
        {
            if (ui.BeginLayer(layer, options))
            {
                GeometryBuilds++;
                draw = ui.GetWindowDrawList();
                float radius = Radius * _zoom;
                for (int row = range.Top; row < range.Bottom; row++)
                for (int column = range.Left; column < range.Right; column++)
                {
                    int i = row * Columns + column;
                    var world = BeaconPosition(i);
                    var local = new UiVector2(world.X * _zoom, world.Y * _zoom);
                    var color = i == _selected ? new UiColor(255, 215, 115) :
                        i % 7 == 0 ? new UiColor(224, 148, 124) : new UiColor(65, 163, 179);
                    draw.AddCircleFilled(local, radius, color, ui.WhiteTextureId);
                    draw.AddCircleFilled(local, radius * .35f, new UiColor(245, 249, 219), ui.WhiteTextureId);
                }
            }
            ui.EndLayer();
        }

        if (MinimapBounds.Width > 0)
            PaintMinimap(ui, MinimapBounds, visible);

        var status = (range.Count, _zoom, _selected);
        if (status != _lastStatus)
        {
            _lastStatus = status;
            Status = GalleryText.Format("Zoom {0}× · draw candidates {1}/{2} · outside view skipped {3} · selected {4}",
                _zoom, range.Count, Columns * Rows, Columns * Rows - range.Count,
                _selected < 0 ? "—" : _selected.ToString());
        }
    }

    private static UiRect Minimap(UiRect area)
    {
        if (area.Width < 240 || area.Height < 110) return default;
        float width = Math.Clamp(area.Width * .20f, 125, 222);
        return new(area.X + area.Width - width - 14, area.Y + 14, width, 66);
    }

    private void PaintMinimap(UiImmediateContext ui, UiRect map, UiRect visible)
    {
        var draw = ui.GetWindowDrawList();
        var texture = ui.WhiteTextureId;
        draw.AddRectFilled(map, new(8, 22, 37, 238), texture);
        ui.PushClipRect(map, true);
        try
        {
            UiVector2 OnMap(float x, float y) => new(
                map.X + (.5f + x / (Columns * SpacingX)) * map.Width,
                map.Y + (.5f + y / (Rows * SpacingY)) * map.Height);

            for (int row = 0; row < Rows; row += 2)
            for (int col = 0; col < Columns; col += 4)
            {
                var p = BeaconPosition(row * Columns + col);
                draw.AddCircleFilled(OnMap(p.X, p.Y), 1.1f, new(111, 183, 201), texture);
            }
            var from = OnMap(visible.X, visible.Y);
            var to = OnMap(visible.X + visible.Width, visible.Y + visible.Height);
            var viewport = new UiRect(from.X, from.Y, to.X - from.X, to.Y - from.Y);
            draw.AddRectFilled(viewport, new(105, 224, 214, 38), texture);
            draw.AddRect(viewport, new(154, 253, 238), thickness: 1.3f);
            if (_selected >= 0)
            {
                var beacon = BeaconPosition(_selected);
                draw.AddCircleFilled(OnMap(beacon.X, beacon.Y), 2.7f, new(255, 215, 115), texture);
            }
        }
        finally { ui.PopClipRect(); }
        draw.AddRect(map, new(120, 221, 214, 190));
    }

    private static BeaconRange VisibleBeacons(UiRect view)
    {
        if (view.Width <= 0 || view.Height <= 0)
            return default;

        static int First(float start, float spacing, int count) =>
            (int)Math.Clamp(MathF.Ceiling((start - Radius) / spacing + count / 2), 0, count);
        static int End(float end, float spacing, int count) =>
            (int)Math.Clamp(MathF.Floor((end + Radius) / spacing + count / 2) + 1, 0, count);

        return new(First(view.X, SpacingX, Columns), End(view.X + view.Width, SpacingX, Columns),
            First(view.Y, SpacingY, Rows), End(view.Y + view.Height, SpacingY, Rows));
    }

    private readonly record struct BeaconRange(int Left, int Right, int Top, int Bottom)
    {
        internal int Count => (Right - Left) * (Bottom - Top);
    }
}
