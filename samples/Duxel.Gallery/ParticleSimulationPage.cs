using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class ParticleSimulationPage : RenderLabPage
{
    public override string Title => "GPU particle simulation";
    public override string Description => "Observe a Vulkan compute simulation as its particle count and collision bounds change.";
    protected override string ComparisonSteps =>
        "Start with Single step while paused and watch the update count and particle positions. Fill the arena, start the simulation and drag the gate. Pause again to inspect the new positions and the displayed boundary width.";
    protected override string DuxelAdvantage =>
        "The host sends the initial particles, collision bounds and time step. Vulkan computes positions and draws from the resulting state, so the application does not recalculate and upload every particle's position on every frame.";
    protected override string ApiNotes => GalleryText.Get("Append adds seeds while preserving the particles already in motion. Dragging the gate changes UiGpuParticleFrame.Bounds. AddGpuParticles sends the new bounds and time step to the Vulkan simulation.");
    protected override string ApiSource => "UiGpuParticles";
    private UiGpuParticleSystem? _system;
    private bool _playing;
    private int _count = 64, _steps;
    private int _submittedUpdates;
    private double? _previous;
    private float _gate = .85f;
    private bool _fast;
    internal UiRect GateHandle { get; private set; }
    internal float GatePosition => _gate;

    protected override UiWidget[] Controls() =>
        [Switch(GalleryText.Get("Run simulation"), () => _playing, value => { _playing = value; _previous = null; }),
         Button(GalleryText.Get("Single step"), () => { _playing = false; _steps++; }),
         Button(GalleryText.Get("Add 64 particles"), () => _count = Math.Min(512, _count + 64)),
         Button(GalleryText.Get("Fill arena"), () => _count = 512),
         Switch(GalleryText.Get("Faster particles"), () => _fast, value => _fast = value),
         Button(GalleryText.Get("Reset simulation"), Reset)];

    private void Reset()
    {
        _system?.Dispose();
        _system = null;
        _count = 64;
        _playing = false;
        _steps = 0;
        _submittedUpdates = 0;
        _gate = .85f;
        _previous = null;
    }

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        if (area.Width < 50 || area.Height < 30) return;
        float gateX = area.X + area.Width * _gate;
        GateHandle = new(gateX - 10, area.Y + 10, 20, area.Height - 20);
        var gateDrag = ui.CaptureLeftPointer("particle-gate", GateHandle, coalesceMoves: true);
        if (gateDrag.Pressed || gateDrag.Held || gateDrag.Released)
        {
            float gate = Math.Clamp((ui.GetMousePos().X - area.X) / area.Width, .28f, .96f);
            if (_gate != gate)
            {
                _gate = gate;
                if (!_playing) _steps = Math.Max(_steps, 1);
            }
            ui.SetMouseCursor(UiMouseCursor.Hand);
        }
        else if (PressedScene(ui, area))
        {
            _playing = !_playing;
            _previous = null;
        }
        if (!ui.IsPresentationPass) return;

        var bounds = area with { Width = area.Width * _gate };
        var draw = ui.GetWindowDrawList();
        PaintArena(draw, ui.WhiteTextureId, area, bounds);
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
                    Position = new(bounds.X + 5 + x * (bounds.Width - 10), bounds.Y + 5 + y * (bounds.Height - 10)),
                    Direction = new(MathF.Cos(angle), MathF.Sin(angle)), SpeedScale = .65f + (i % 7) * .11f,
                    SizeScale = .68f + (i % 5) * .11f, AngularSpeed = (i % 2 == 0 ? 1 : -1) * .7f, SideOffset = i % 3,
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
        draw.AddGpuParticles(new(_system!, bounds, dt, Radius: 4, Speed: _fast ? 240 : 110));
        if (dt > 0)
            _submittedUpdates++;
        Status = GalleryText.Format("Particles {0}/512 · update requests {1} · step {2:F1} ms · arena width {3:P0}",
            _count, _submittedUpdates, dt * 1000, _gate);
        if (_playing || _steps > 0) ui.RequestFrameAt(now + 1d / 60);
    }

    private static void PaintArena(UiDrawListBuilder draw, UiTextureId texture, UiRect area, UiRect bounds)
    {
        var cold = new UiColor(48, 151, 185, 56);
        for (int i = 1; i < 7; i++)
        {
            float y = area.Y + area.Height * i / 7;
            draw.AddLine(new(area.X, y), new(area.X + bounds.Width, y), cold, 1, texture);
        }
        float right = bounds.X + bounds.Width;
        draw.AddRectFilled(new(right, area.Y, area.Width - bounds.Width, area.Height), new(8, 19, 32, 205), texture);
        draw.AddRect(bounds, new(112, 218, 239, 130));
        draw.AddLine(new(right, area.Y + 10), new(right, area.Y + area.Height - 10), new(144, 241, 251), 2, texture);
        float yMid = area.Y + area.Height * .5f;
        draw.AddRectFilled(new(right - 7, yMid - 17, 14, 34), new(101, 218, 232), texture);
        for (int i = -1; i <= 1; i++)
            draw.AddLine(new(right - 3, yMid + i * 6), new(right + 3, yMid + i * 6), new(12, 48, 66), 1, texture);
    }

    public override void Dispose() { _system?.Dispose(); base.Dispose(); }
}
