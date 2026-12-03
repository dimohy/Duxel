using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class LayerCompositionPage : RenderLabPage
{
    public override string Title => "Layers and caching";
    public override string Description => "Overlap two translucent discs. Reverse their order, hide the front layer or repaint the same scene to inspect geometry reuse.";
    protected override string ApiSource => "UiImmediateContext.Layers";
    protected override string ApiNotes => "BeginLayer and EndLayer compose in submission order. ContentVersion keeps geometry until its revision changes; null rebuilds it each frame. UiLayerOptions.Opacity changes the composite without changing the artwork.";
    private bool _reverse, _hideFront, _retain = true, _dim;
    private long _version;
    private int _builds, _redraws, _artwork;
    private UiRect _previous;
    protected override UiWidget[] Controls() =>
        [Switch("Reverse order", () => _reverse, v => _reverse = v),
         Switch("Hide front layer", () => _hideFront, v => _hideFront = v),
         Switch("Retain geometry", () => _retain, v => _retain = v),
         Switch("Dim layers", () => _dim, v => _dim = v),
         Button("Change artwork", () => { _artwork++; _version++; }), Button("Redraw", () => _redraws++)];

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        if (_previous != area) { _previous = area; _version++; }
        int start = _builds;
        for (int z = 0; z < (_hideFront ? 1 : 2); z++)
        {
            bool amber = (z == 0) == _reverse;
            if (ui.BeginLayer(amber ? "render-lab/amber" : "render-lab/jade",
                new UiLayerOptions(false, _dim ? .35f : .84f, default) { ContentVersion = _retain ? _version : null }))
            {
                _builds++;
                var draw = ui.GetWindowDrawList();
                var center = new UiVector2(area.X + area.Width * .5f + (amber ? 31 : -31), area.Y + area.Height * .5f);
                var color = amber ? new UiColor(255, 186, 104) : new UiColor(65, 218, 194);
                draw.AddCircleFilled(center, 60, color, ui.WhiteTextureId);
                for (int i = 0; i < 5; i++)
                {
                    float phase = i * MathF.Tau / 5 + _artwork * .4f;
                    draw.AddCircleFilled(new(center.X + MathF.Cos(phase) * 39, center.Y + MathF.Sin(phase) * 39), 4, new UiColor(255, 250, 224), ui.WhiteTextureId);
                }
            }
            ui.EndLayer();
        }
        Status = GalleryText.Format("Visible layers {0} · built this frame {1} · total builds {2} · redraws {3}", _hideFront ? 1 : 2, _builds - start, _builds, _redraws);
    }
}
