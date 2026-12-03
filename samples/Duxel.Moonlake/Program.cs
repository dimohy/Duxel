using Duxel.App;
using Duxel.Core;
using Duxel.Windows.App;
using Duxel.Scenes;

DuxelWindowsApp.Run(new DuxelAppOptions
{
    Window = new() { Title = "Moonlake", Width = 1120, Height = 630, VSync = true },
    Renderer = new() { MsaaSamples = 4 },
    Screen = new MoonlakeScreen()
});

internal sealed class MoonlakeScreen : UiScreen
{
    private readonly MoonlakeScene _scene = new();
    public override void Render(UiImmediateContext ui)
    {
        var size = ui.GetMainViewport().Size;
        _scene.Draw(ui, new(0, 0, size.X, size.Y), (float)ui.GetTime());
        DuxelApp.RequestFrame();
    }
}
