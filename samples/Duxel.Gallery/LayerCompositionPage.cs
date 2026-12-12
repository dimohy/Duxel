using Duxel.Core;
using Duxel.Scenes;

namespace Duxel.Gallery;

internal sealed class LayerCompositionPage : RenderLabPage
{
    public override string Title => "Layers and caching";
    public override string Description => "See when moving, reordering or editing a layer requires rebuilding its geometry.";
    protected override string ComparisonSteps =>
        "With Retain geometry on, drag a panel or change the order and watch the built and reused counts. Turn retention off and redraw. Turn it back on, warm the cache, then change the artwork to see the rebuild.";
    protected override string DuxelAdvantage =>
        "Duxel can replay a cached layer after its position, opacity or stacking order changes. Updating the drawing invalidates its content version. The counts show each frame's geometry work and the running number of builds.";
    protected override string ApiSource => "UiImmediateContext.Layers";
    internal override string SceneSource => nameof(LayerCompositionScene);
    protected override string Settings => GalleryText.Format("Cache {0} · reversed {1} · hidden {2} · dimmed {3}",
        OnOff(_retain), OnOff(_reverse), OnOff(_hideFront), OnOff(_dim));
    protected override string ApiNotes => GalleryText.Get("CaptureLeftPointer tracks the drag. Selection changes the submission order of BeginLayer and EndLayer. ContentVersion and TryReplayLayer reuse geometry when order, Translation or Opacity changes.");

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
        Status = GalleryText.Format("{0} layers · {1} objects · selected {2} · this frame built {3}, reused {4} · total builds {5} · manual redraws {6}",
            frame.VisibleLayers, frame.VisibleLayers * LayerCompositionScene.ObjectsPerLayer,
            selected, frame.BuiltLayers, frame.VisibleLayers - frame.BuiltLayers, frame.TotalBuilds, _redraws);
    }
}
