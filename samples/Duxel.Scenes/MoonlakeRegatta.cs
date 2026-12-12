#nullable enable
using static System.MathF;
using Duxel.Core;

namespace Duxel.Scenes;

public enum RegattaView { Chart, Chase }

/// <summary>Steer through eight illuminated gates. Keep one instance per player or view.</summary>
public sealed partial class MoonlakeRegatta
{
    public const int GateCount = 8;
    private const float Spacing = 5f;
    private const float Speed = 2.8f;
    private static readonly float[] Course = [0, -.52f, .46f, .18f, -.62f, .54f, -.34f, 0];
    private static long _nextId;
    private readonly string[] _gates;
    private readonly MoonlakeScene _landscape = new();
    private const float GateHalfWidth = .28f;
    private const float TrailHz = 60;
    private readonly float[] _trail = new float[80];
    private int _trailHead;
    private float _position, _velocity, _distance, _flash;
    private float Time => _distance / Speed;
    public float Position => _position;
    private int _crossed;
    private bool _hit;
    private readonly bool[] _results = new bool[GateCount];
    public int Score { get; private set; }
    public int GatesPassed => _crossed;
    public bool Finished => _crossed == GateCount;
    public float NextGateCenter => Finished ? 0 : Course[_crossed];

    public bool PassedGate(int index) => (uint)index < (uint)_crossed
        ? _results[index] : throw new ArgumentOutOfRangeException(nameof(index));

    public MoonlakeRegatta()
    {
        long id = Interlocked.Increment(ref _nextId);
        _gates = new string[GateCount];
        for (int i = 0; i < GateCount; i++) _gates[i] = $"regatta-{id}/gate-{i}";
    }

    public void Restart()
    {
        _position = _velocity = _distance = _flash = 0;
        _trailHead = 0;
        Array.Clear(_trail);
        Score = _crossed = 0;
        Array.Clear(_results, 0, _results.Length);
    }

    /// <summary>Advances the boat toward a lateral target in [-1,1]. Multiple draws can share one simulation.</summary>
    public void Advance(float elapsedSeconds, float steeringTarget)
    {
        if (Finished || !float.IsFinite(elapsedSeconds) || elapsedSeconds <= 0 || !float.IsFinite(steeringTarget)) return;
        float target = Math.Clamp(steeringTarget, -1, 1);
        // Split at each gate so collision results are independent of how a host divides elapsed time.
        while (elapsedSeconds > 0 && !Finished)
        {
            float gate = (_crossed + 1) * Spacing;
            float untilGate = (gate - _distance) / Speed;
            float step = MathF.Min(elapsedSeconds, untilGate);
            Steer(step, target);
            _flash = MathF.Max(0, _flash - step);
            elapsedSeconds -= step;
            if (step < untilGate) { _distance += Speed * step; break; }
            _distance = gate;
            _hit = MathF.Abs(_position - Course[_crossed]) <= GateHalfWidth;
            _results[_crossed++] = _hit;
            if (_hit) Score++;
            _flash = .45f;
        }
    }

    // Exact solution of a critically damped spring. Sampling at fixed times gives the wake
    // the same curvature at different frame rates without storing one entry per frame.
    private void Steer(float seconds, float target)
    {
        const float omega = 7.4f;
        float displacement = _position - target;
        float slope = _velocity + omega * displacement;
        float At(float t) => target + (displacement + slope * t) * Exp(-omega * t);
        float now = Time;
        while ((_trailHead + 1) / TrailHz <= now + seconds)
        {
            _trailHead++;
            _trail[_trailHead % _trail.Length] = At(_trailHead / TrailHz - now);
        }
        _position = At(seconds);
        _velocity = (_velocity - omega * slope * seconds) * Exp(-omega * seconds);
    }

    private float Trail(float secondsAgo)
    {
        var sample = Math.Clamp((Time - secondsAgo) * TrailHz, 0, _trailHead);
        int i = (int)sample;
        float a = _trail[i % _trail.Length];
        float b = i == _trailHead ? _position : _trail[(i + 1) % _trail.Length];
        return a + (b - a) * (sample - i);
    }

    /// <summary>Reads the pointer inside the viewport and advances and draws one frame.</summary>
    public bool Play(UiImmediateContext ui, UiRect bounds, float elapsedSeconds, RegattaView view)
        => Play(ui, bounds, elapsedSeconds, view, null);

    /// <summary>Supplies the time and steering target to an optional fixed-step simulation before drawing.</summary>
    public bool Play(UiImmediateContext ui, UiRect bounds, float elapsedSeconds, RegattaView view, Action<float, float>? simulate)
    {
        if (!ui.IsPresentationPass || bounds.Width <= 0 || bounds.Height <= 0) return false;
        var draw = ui.GetWindowDrawList();
        var visible = new UiParallaxCamera(bounds, default) { Clip = draw.GetClipRect() }.VisibleViewport;
        if (visible.Width <= 0 || visible.Height <= 0) return false;
        var mouse = ui.GetMousePos();
        bool inside = mouse.X >= visible.X && mouse.X < visible.X + visible.Width
            && mouse.Y >= visible.Y && mouse.Y < visible.Y + visible.Height;
        float target = inside ? (mouse.X - bounds.X) / bounds.Width * 2 - 1 : _position;
        if (simulate is null) Advance(elapsedSeconds, target);
        else simulate(elapsedSeconds, target);
        Draw(ui, bounds, visible, view);
        return true;
    }

    private void Draw(UiImmediateContext ui, UiRect bounds, UiRect clip, RegattaView view)
    {
        bool chase = view == RegattaView.Chase;
        var camera = new RegattaCamera(bounds, chase, _position, _velocity);
        if (chase) _landscape.Draw(ui, bounds, Time, _position, _distance);

        var draw = ui.GetWindowDrawList();
        draw.PushClipRect(clip);
        try
        {
            if (chase) DrawBanks(draw, camera, ui.WhiteTextureId);
            else DrawChart(draw, camera, ui.WhiteTextureId);
            DrawRoute(draw, camera, ui.WhiteTextureId);
        }
        finally { draw.PopClipRect(); }

        if (chase) DrawGates(ui, bounds, clip, camera);
        draw = ui.GetWindowDrawList();
        draw.PushClipRect(clip);
        try
        {
            DrawWake(draw, camera, ui.WhiteTextureId);
            DrawBoat(draw, camera, ui.WhiteTextureId);
            DrawInstruments(draw, camera, ui.WhiteTextureId);
        }
        finally { draw.PopClipRect(); }
    }

    public void Remove(UiImmediateContext ui)
    {
        _landscape.Remove(ui);
        foreach (string gate in _gates) ui.RemoveLayer(gate);
    }
}
