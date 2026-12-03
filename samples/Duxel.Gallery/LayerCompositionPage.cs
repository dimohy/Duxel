using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class LayerCompositionPage : RenderLabPage
{
    public override string Title => "Layers and caching";
    public override string Description => GalleryText.Get("Drag either disc to change the overlap. Reverse the stacking order or redraw to see which geometry the cache reuses.");
    protected override string ApiSource => "UiImmediateContext.Layers";
    protected override string ApiNotes => GalleryText.Get("BeginLayer and EndLayer compose in submission order. ContentVersion reuses geometry. UiLayerOptions.Translation moves a cached disc during a drag, and Opacity adjusts its opacity without rebuilding it.");
    private bool _reverse, _hideFront, _retain = true, _dim;
    private long _version;
    private int _builds, _redraws, _artwork;
    private (int Layers, int Built, int Total, int Redraws) _lastStatus;
    private UiRect _previous;
    private UiVector2 _amberOffset, _jadeOffset, _dragStart, _offsetAtPress;
    private bool? _dragAmber;
    protected override UiWidget[] Controls() =>
        [Switch(GalleryText.Get("Reverse order"), () => _reverse, v => _reverse = v),
         Switch(GalleryText.Get("Hide front layer"), () => _hideFront, v => _hideFront = v),
         Switch(GalleryText.Get("Retain geometry"), () => _retain, v => _retain = v),
         Switch(GalleryText.Get("Dim layers"), () => _dim, v => _dim = v),
         Button(GalleryText.Get("Change artwork"), () => { _artwork++; _version++; }), Button(GalleryText.Get("Redraw"), () => _redraws++)];

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        float radius = Math.Clamp(area.Height * .33f, 48, 130);
        var middle = new UiVector2(area.X + area.Width * .5f, area.Y + area.Height * .5f);
        UiVector2 Origin(bool amber) => new(middle.X + (amber ? .52f : -.52f) * radius, middle.Y);
        int visibleCount = _hideFront ? 1 : 2;
        var mouse = ui.GetMousePos();
        var gesture = ui.CaptureLeftPointer("layer-scene", area, coalesceMoves: _dragAmber.HasValue);
        if (gesture.Pressed)
        {
            for (int z = visibleCount - 1; z >= 0; z--)
            {
                bool amber = (z == 0) == _reverse;
                var origin = Origin(amber);
                var offset = amber ? _amberOffset : _jadeOffset;
                float dx = mouse.X - origin.X - offset.X, dy = mouse.Y - origin.Y - offset.Y;
                if (dx * dx + dy * dy > radius * radius) continue;
                _dragAmber = amber;
                _dragStart = mouse;
                _offsetAtPress = offset;
                break;
            }
        }
        if (_dragAmber is { } dragAmber && (gesture.Held || gesture.Released))
        {
            var origin = Origin(dragAmber);
            var offset = new UiVector2(
                Math.Clamp(_offsetAtPress.X + mouse.X - _dragStart.X, area.X - origin.X, area.X + area.Width - origin.X),
                Math.Clamp(_offsetAtPress.Y + mouse.Y - _dragStart.Y, area.Y - origin.Y, area.Y + area.Height - origin.Y));
            if (dragAmber) _amberOffset = offset; else _jadeOffset = offset;
        }
        if (!gesture.Held) _dragAmber = null;
        if (!ui.IsPresentationPass) return;

        if (_previous != area) { _previous = area; _version++; }
        int start = _builds;
        for (int z = 0; z < visibleCount; z++)
        {
            bool amber = (z == 0) == _reverse;
            var id = amber ? "render-lab/amber" : "render-lab/jade";
            var options = new UiLayerOptions(false, _dim ? .35f : .84f, amber ? _amberOffset : _jadeOffset)
            {
                ContentVersion = _retain ? _version : null,
                FontAtlasIndependent = true
            };
            if (_retain && ui.TryReplayLayer(id, options)) continue;
            if (ui.BeginLayer(id, options))
            {
                _builds++;
                var draw = ui.GetWindowDrawList();
                var center = Origin(amber);
                var color = amber ? new UiColor(255, 186, 104) : new UiColor(65, 218, 194);
                draw.AddCircleFilled(center, radius, color, ui.WhiteTextureId);
                for (int i = 0; i < 5; i++)
                {
                    float phase = i * MathF.Tau / 5 + _artwork * .4f;
                    draw.AddCircleFilled(new(center.X + MathF.Cos(phase) * radius * .65f, center.Y + MathF.Sin(phase) * radius * .65f), 4, new UiColor(255, 250, 224), ui.WhiteTextureId);
                }
            }
            ui.EndLayer();
        }
        int built = _builds - start;
        var status = (visibleCount, built, _builds, _redraws);
        if (status != _lastStatus)
        {
            _lastStatus = status;
            Status = GalleryText.Format("Visible layers {0} · built this frame {1} · total builds {2} · redraws {3}", visibleCount, built, _builds, _redraws);
        }
    }
}
