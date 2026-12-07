using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class SvgBrowserPair : UiControlWidget
{
    private const float Spacing = 8;
    private readonly UiFluentImage _reference;
    private readonly UiSvg _vector;
    private readonly float _rasterScale;
    private readonly Func<bool> _includeBackground;
    private readonly bool _scalePreviewForZoom;
    private readonly UiViewHost _host;
    private float _previewScale = 1;
    internal (UiRect Reference, UiRect Vector) Bounds { get; private set; }
    internal SvgBrowserPair(UiFluentImage reference, UiSvg vector, float rasterScale, Func<bool> includeBackground, bool scalePreviewForZoom)
    {
        _reference = reference;
        _vector = vector;
        _rasterScale = rasterScale;
        _includeBackground = includeBackground;
        _scalePreviewForZoom = scalePreviewForZoom;
        _host = new(new UiView(RenderPair));
        OwnChild("reference", reference);
        OwnChild("vector", vector);
        OwnChild("host", _host);
    }
    protected override UiVector2 MeasureContent(UiControlContext context)
    {
        var constraints = new UiBoxConstraints();
        var reference = context.MeasureConstrained(_reference, constraints);
        var vector = context.MeasureConstrained(_vector, constraints);
        return context.LayoutConstraints.Constrain(new(reference.X + Spacing + vector.X, MathF.Max(reference.Y, vector.Y)));
    }
    protected override void RenderControl(UiImmediateContext ui) => _host.Render(ui);
    private void RenderPair(UiImmediateContext ui)
    {
        _vector.Background = _includeBackground() ? new(255, 255, 255) : default;
        var measured = _vector.MeasureConstrained(ui, new UiBoxConstraints());
        var referencePosition = ui.GetCursorScreenPos();
        var referenceSize = _reference.MeasureConstrained(ui, new UiBoxConstraints());
        _reference.Render(ui);
        ui.SameLine(Spacing);
        if (!_vector.UseFixedResolutionPreview)
            _previewScale = 1;
        else if (_scalePreviewForZoom && _vector.Zoom > _previewScale)
            // Keep the larger texture until the gesture settles, even if the slider reverses.
            _previewScale = _vector.Zoom <= 2 ? 2 : 4;
        _vector.RasterScale = _rasterScale * _previewScale / ui.ContentScale;
        var position = ui.GetCursorScreenPos();
        Bounds = (new(referencePosition.X, referencePosition.Y, referenceSize.X, referenceSize.Y),
            new(position.X, position.Y, measured.X, measured.Y));
        ui.GetWindowDrawList().AddRectFilled(Bounds.Vector, new(255, 255, 255), ui.WhiteTextureId);
        _vector.Render(ui);
    }
}
