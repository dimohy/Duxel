using Duxel.Core;
using Duxel.Scenes;

namespace Duxel.Gallery;

internal sealed class LayerCompositionPage : RenderLabPage
{
    public override string Title => "Layers and caching";
    public override string Description => GalleryText.Get("Drag any of the three panels. In an overlap, the top panel moves as a group with all 72 objects. Reverse the order or dim the panels to see what's underneath.");
    protected override string ApiSource => "UiImmediateContext.Layers";
    internal override string SceneSource => nameof(LayerCompositionScene);
    protected override string ApiNotes => GalleryText.Get("CaptureLeftPointer tracks the drag. BeginLayer and EndLayer compose in submission order. ContentVersion and TryReplayLayer reuse the panel geometry. Translation and Opacity can change without rebuilding it.");

    private readonly LayerCompositionScene _scene = new("render-lab/panels");
    private bool _reverse, _hideFront, _retain = true, _dim;
    private int _redraws;
    private (LayerCompositionScene.Frame Frame, int Redraws) _lastStatus;

    internal LayerCompositionScene.Frame SceneFrame { get; private set; }

    protected override UiWidget[] Controls() =>
        [Switch(GalleryText.Get("Reverse order"), () => _reverse, v => _reverse = v),
         Switch(GalleryText.Get("Hide front layer"), () => _hideFront, v => _hideFront = v),
         Switch(GalleryText.Get("Retain geometry"), () => _retain, v => _retain = v),
         Switch(GalleryText.Get("Dim layers"), () => _dim, v => _dim = v),
         Button(GalleryText.Get("Reset panel positions"), _scene.ResetPositions),
         Button(GalleryText.Get("Change artwork"), _scene.ChangeArtwork),
         Button(GalleryText.Get("Redraw"), () => _redraws++)];

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        var frame = _scene.Render(ui, area, _retain, _reverse, _hideFront, _dim ? .52f : 1);
        if (!ui.IsPresentationPass) return;
        SceneFrame = frame;
        var status = (frame, _redraws);
        if (status == _lastStatus) return;

        _lastStatus = status;
        var selected = frame.SelectedLayer switch
        {
            0 => GalleryText.Get("Cyan signals"),
            1 => GalleryText.Get("Violet orbits"),
            2 => GalleryText.Get("Amber relays"),
            _ => "—"
        };
        Status = GalleryText.Format("{0} layers · {1} objects · selected {2} · built {3}/{4} · redraws {5}",
            frame.VisibleLayers, frame.VisibleLayers * LayerCompositionScene.ObjectsPerLayer,
            selected, frame.BuiltLayers, frame.TotalBuilds, _redraws);
    }
}
