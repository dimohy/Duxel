using Duxel.App;
using Duxel.Core;
using Duxel.Windows.App;
using Duxel.Scenes;

RegattaView? mode = args switch
{
    [] => null,
    ["--2d"] => RegattaView.Chart,
    ["--3d"] => RegattaView.Chase,
    _ => throw new ArgumentException("Use --2d, --3d, or no arguments for the panorama.")
};
DuxelWindowsApp.Run(new DuxelAppOptions
{
    Window = new() { Title = "Moonlake", Width = 1120, Height = 630, VSync = true },
    Renderer = new() { MsaaSamples = 4 },
    Screen = new MoonlakeScreen(mode)
});

internal sealed class MoonlakeScreen(RegattaView? mode) : UiScreen
{
    private readonly MoonlakeScene _scene = new();
    private readonly MoonlakeRegatta _game = new();
    private double? _previous;
    public override void Render(UiImmediateContext ui)
    {
        if (!ui.IsPresentationPass) return;
        var size = ui.GetMainViewport().Size;
        var area = new UiRect(0, 0, size.X, size.Y);
        var now = ui.GetTime();
        if (mode is { } view)
        {
            if (_game.Finished && ui.IsMouseClicked(0)) _game.Restart();
            _game.Play(ui, area, (float)Math.Clamp(now - (_previous ?? now), 0, .1), view);
        }
        else _scene.Draw(ui, area, (float)now);
        _previous = now;
        if (mode is null || !_game.Finished) DuxelApp.RequestFrame();
    }
}
