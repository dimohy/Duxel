using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class ParticleSimulationPage : RenderLabPage
{
    public override string Title => "GPU particle simulation";
    public override string Description => GalleryText.Get("Click the swarm to play or pause. Step through the simulation or add particles with the controls.");
    protected override string ApiNotes => GalleryText.Get("UiGpuParticleSystem owns the seeds. Append preserves existing particles. AddGpuParticles submits a UiGpuParticleFrame with bounds and a time step; Vulkan updates the positions without copying them back to the CPU.");
    protected override string ApiSource => "UiGpuParticles";
    private UiGpuParticleSystem? _system;
    private bool _playing;
    private int _count = 64, _steps;
    private double? _previous;

    protected override UiWidget[] Controls() =>
        [Switch(GalleryText.Get("Run simulation"), () => _playing, value => { _playing = value; _previous = null; }),
         Button(GalleryText.Get("Single step"), () => { _playing = false; _steps++; }),
         Button(GalleryText.Get("Add 64 particles"), () => _count = Math.Min(512, _count + 64)),
         Button(GalleryText.Get("Reset simulation"), Reset)];

    private void Reset()
    {
        _system?.Dispose();
        _system = null;
        _count = 64;
        _playing = false;
        _steps = 0;
        _previous = null;
    }

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        if (area.Width < 10 || area.Height < 10) return;
        if (PressedScene(ui, area))
        {
            _playing = !_playing;
            _previous = null;
        }
        if (!ui.IsPresentationPass) return;

        int previousCount = _system?.Count ?? 0;
        if (previousCount < _count)
        {
            var seeds = new UiGpuParticle[_count - previousCount];
            for (int j = 0; j < seeds.Length; j++)
            {
                int i = previousCount + j;
                float x = ((i * 131 + 41) % 521) / 521f, y = ((i * 73 + 19) % 509) / 509f;
                float angle = i * 2.4f;
                seeds[j] = new()
                {
                    Position = new(area.X + 5 + x * (area.Width - 10), area.Y + 5 + y * (area.Height - 10)),
                    Direction = new(MathF.Cos(angle), MathF.Sin(angle)), SpeedScale = 1,
                    SizeScale = 1, AngularSpeed = .7f, SideOffset = i % 3,
                    Color = (i % 3 == 0 ? new UiColor(251, 194, 104) : new UiColor(90, 213, 196)).Rgba
                };
            }
            if (_system is null) _system = new(seeds);
            else _system.Append(seeds);
        }
        var now = ui.GetTime();
        float dt = _steps > 0 ? .04f : _playing && _previous.HasValue ? (float)Math.Clamp(now - _previous.Value, 0, .05) : 0;
        if (_steps > 0) _steps--;
        _previous = now;
        ui.GetWindowDrawList().AddGpuParticles(new(_system!, area, dt, Radius: 4, Speed: 110));
        Status = GalleryText.Format("Particles {0}/512 · step {1:F1} ms", _count, dt * 1000);
        if (_playing || _steps > 0) ui.RequestFrameAt(now + 1d / 60);
    }

    public override void Dispose() { _system?.Dispose(); base.Dispose(); }
}
