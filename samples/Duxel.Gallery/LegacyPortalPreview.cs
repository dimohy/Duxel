using Duxel.Core;

namespace Duxel.Gallery;

/// <summary>Exercises the compatibility popup API using themed controls under the shared widget transform.</summary>
internal sealed class LegacyPortalPreview : UiControlWidget
{
    private readonly UiWidget _trigger, _content;
    private bool _openRequested, _closeRequested;
    internal LegacyPortalPreview(Action executed)
    {
        _trigger = Dux.SizedBox(Widget.Button(GalleryText.Get("Immediate popup"), () => _openRequested = true),
            width: 140, height: 32);
        _content = Dux.Column(new(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Widget.Text(GalleryText.Get("BeginPopup also opens in screen coordinates.")),
            Widget.Button(GalleryText.Get("Run from the popup"), executed),
            Widget.Button(GalleryText.Get("Close this popup"), () => _closeRequested = true));
        OwnChild("trigger", _trigger);
        OwnChild("content", _content);
    }
    protected override UiVector2 MeasureContent(UiControlContext context) => new(140, 32);
    protected override void RenderControl(UiImmediateContext ui)
    {
        _trigger.Render(ui);
        if (_openRequested)
        {
            _openRequested = false;
            ui.OpenPopup("compatibility-preview");
        }
        if (!ui.BeginPopup("compatibility-preview"))
            return;
        try
        {
            _content.Render(ui);
            if (_closeRequested)
            {
                _closeRequested = false;
                ui.CloseCurrentPopup();
            }
        }
        finally { ui.EndPopup(); }
    }
}
