using System.Numerics;
using Duxel.Core;

namespace Duxel.Scenes;

public enum RegattaView { Chart, Chase }

/// <summary>Steer through eight illuminated gates. Keep one instance per player or view.</summary>
public sealed class MoonlakeRegatta
{
    public const int GateCount = 8;
    private const float Spacing = 5f;
    private const float Speed = 2.8f;
    private static readonly float[] Course = [0, -.52f, .46f, .18f, -.62f, .54f, -.34f, 0];
    private static long _nextId;
    private readonly string[] _gates;
    private float _position, _distance, _flash;
    private int _crossed;
    private bool _hit;
    private readonly bool[] _results = new bool[GateCount];
    public int Score { get; private set; }
    public int GatesPassed => _crossed;
    public bool Finished => _crossed == GateCount;

    public MoonlakeRegatta()
    {
        long id = Interlocked.Increment(ref _nextId);
        _gates = new string[GateCount];
        for (int i = 0; i < GateCount; i++) _gates[i] = $"regatta-{id}/gate-{i}";
    }

    public void Restart()
    {
        _position = _distance = _flash = 0;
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
            _position += Math.Clamp(target - _position, -1.65f * step, 1.65f * step);
            _flash = MathF.Max(0, _flash - step);
            elapsedSeconds -= step;
            if (step < untilGate) { _distance += Speed * step; break; }
            _distance = gate;
            _hit = MathF.Abs(_position - Course[_crossed]) <= .28f;
            _results[_crossed++] = _hit;
            if (_hit) Score++;
            _flash = .45f;
        }
    }

    /// <summary>Reads the pointer inside the viewport and advances and draws one frame.</summary>
    public bool Play(UiImmediateContext ui, UiRect bounds, float elapsedSeconds, RegattaView view)
    {
        if (!ui.IsPresentationPass || bounds.Width <= 0 || bounds.Height <= 0) return false;
        var draw = ui.GetWindowDrawList();
        var visible = new UiParallaxCamera(bounds, default) { Clip = draw.GetClipRect() }.VisibleViewport;
        if (visible.Width <= 0 || visible.Height <= 0) return false;
        var mouse = ui.GetMousePos();
        bool inside = mouse.X >= visible.X && mouse.X < visible.X + visible.Width
            && mouse.Y >= visible.Y && mouse.Y < visible.Y + visible.Height;
        float target = inside ? (mouse.X - bounds.X) / bounds.Width * 2 - 1 : _position;
        Advance(elapsedSeconds, target);
        Draw(ui, bounds, visible, view);
        return true;
    }

    private void Draw(UiImmediateContext ui, UiRect bounds, UiRect clip, RegattaView view)
    {
        var draw = ui.GetWindowDrawList();
        float w = bounds.Width, h = bounds.Height;
        UiVector2 P(float x, float y) => new(bounds.X + w * x, bounds.Y + h * y);
        var deep = new UiColor(12, 33, 59);
        var teal = new UiColor(40, 110, 126);
        var gold = new UiColor(255, 218, 142);
        var foam = new UiColor(145, 226, 215);
        draw.PushClipRect(clip);
        try
        {
            bool chase = view == RegattaView.Chase;
            if (chase)
            {
                var sky = new UiColor(29, 30, 69);
                var dusk = new UiColor(230, 153, 138);
                draw.AddRectFilledMultiColor(new(bounds.X, bounds.Y, w, h * .46f), sky, sky, dusk, dusk);
                var moon = P(.72f - .035f * _position, .22f);
                draw.AddCircleFilled(moon, h * .093f, new UiColor(255, 221, 170, 24), ui.WhiteTextureId);
                draw.AddCircleFilled(moon, h * .071f, gold, ui.WhiteTextureId);
                for (int i = -1; i < 10; i++)
                {
                    float x = i * .15f - _position * .022f;
                    draw.AddTriangleFilled(P(x - .18f, .46f), P(x, .34f + .048f * MathF.Sin(i * 3)), P(x + .19f, .46f), new(57, 74, 101));
                }
            }
            float horizon = chase ? .46f : 0;
            draw.AddRectFilledMultiColor(new(bounds.X, bounds.Y + horizon * h, w, h * (1 - horizon)), teal, teal, deep, deep);
            Span<UiRect> ripples = stackalloc UiRect[48];
            for (int i = 0; i < ripples.Length; i++)
            {
                float phase = (i * .173f + _distance * .045f) % 1;
                float y = horizon + phase * (1 - horizon);
                float x = (i * .618034f) % 1;
                var left = P(x, y);
                var right = P(x + .008f + .024f * phase, y);
                ripples[i] = new(left.X, left.Y - .5f, right.X - left.X, 1);
            }
            draw.AddFilledRects(ripples, new(132, 208, 209, 70), ui.WhiteTextureId);
            if (!chase)
                for (int i = GateCount - 1; i >= _crossed; i--)
                {
                    float y = .78f - ((i + 1) * Spacing - _distance) * .065f;
                    if (y < -.07f) continue;
                    float x = .5f + Course[i] * .42f;
                    draw.AddLine(P(x - .118f, y), P(x + .118f, y), new(117, 224, 204, 105), 1);
                    foreach (int side in Sides)
                    {
                        var buoy = P(x + side * .118f, y);
                        draw.AddCircleFilled(buoy, h * .025f, new UiColor(109, 245, 211, 50), ui.WhiteTextureId);
                        draw.AddCircleFilled(buoy, h * .014f, side < 0 ? gold : foam, ui.WhiteTextureId);
                    }
                }
        }
        finally { draw.PopClipRect(); }

        if (view == RegattaView.Chase)
            DrawGates(ui, bounds, clip);

        draw = ui.GetWindowDrawList();
        draw.PushClipRect(clip);
        try
        {
            float x = view == RegattaView.Chart ? .5f + _position * .42f : .5f;
            float rx = MathF.Min(h / w * .047f, .041f);
            draw.AddTriangleFilled(P(x, .75f), P(x - rx, .88f), P(x, .86f), foam);
            draw.AddTriangleFilled(P(x, .75f), P(x, .86f), P(x + rx, .88f), gold);
            for (int i = 0; i < 3; i++)
            {
                float spread = rx * (1.15f + i * .42f);
                float y = .89f + i * .025f;
                draw.AddLine(P(x - spread, y), P(x - spread * .55f, y - .014f), new(149, 223, 219, (byte)(145 - i * 32)), 1.6f);
                draw.AddLine(P(x + spread, y), P(x + spread * .55f, y - .014f), new(149, 223, 219, (byte)(145 - i * 32)), 1.6f);
            }
            float radius = Math.Clamp(h * .012f, 2, 6);
            for (int i = 0; i < GateCount; i++)
                draw.AddCircleFilled(new(bounds.X + 15 + i * radius * 3.4f, bounds.Y + 14), radius,
                    i >= _crossed ? new UiColor(104, 133, 150) : _results[i] ? gold : new UiColor(233, 119, 113), ui.WhiteTextureId);
            if (_flash > 0)
            {
                var color = _hit ? new UiColor(255, 221, 154, (byte)(_flash * 180)) : new UiColor(245, 121, 114, (byte)(_flash * 180));
                draw.AddCircle(P(x, .83f), h * (.13f - .15f * _flash), color, 32, 2);
            }
        }
        finally { draw.PopClipRect(); }
    }

    private static readonly int[] Sides = [-1, 1];

    private void DrawGates(UiImmediateContext ui, UiRect bounds, UiRect clip)
    {
        // Crop the projection to the host's clip while preserving the original field of view.
        var camera = Matrix4x4.CreateLookAt(new(_position * 3, -1.15f, _distance - 2),
            new(_position * 3, -.58f, _distance + 5), new(0, -1, 0))
            * Matrix4x4.CreatePerspectiveFieldOfView(.96f, bounds.Width / bounds.Height, .1f, 36) * Matrix4x4.CreateScale(1, -1, 1);
        var crop = Matrix4x4.CreateScale(bounds.Width / clip.Width, bounds.Height / clip.Height, 1)
            * Matrix4x4.CreateTranslation((2 * (bounds.X - clip.X) + bounds.Width) / clip.Width - 1,
                (2 * (bounds.Y - clip.Y) + bounds.Height) / clip.Height - 1, 0);
        // Convert normalized coordinates back into the gate artwork's local coordinates.
        var local = Matrix4x4.CreateScale(clip.Width / 2, clip.Height / 2, 1)
            * Matrix4x4.CreateTranslation(clip.X + clip.Width / 2, clip.Y + clip.Height / 2, 0);
        for (int i = GateCount - 1; i >= _crossed; i--)
        {
            float z = (i + 1) * Spacing;
            if (z - _distance > 32) continue;
            var model = Matrix4x4.CreateScale(.01f) * Matrix4x4.CreateRotationY(.16f * MathF.Sin(i * 2))
                * Matrix4x4.CreateTranslation(Course[i] * 3, 0, z);
            // Gates are sorted far to near. Paint the coplanar light and flag over their post.
            var layer = new UiLayer3D(local * model * camera * crop, WriteDepth: false) { Viewport = clip };
            if (ui.BeginLayer(_gates[i], new(false, 1, default) { Scene3D = layer, ContentVersion = 1 }))
            {
                var d = ui.GetWindowDrawList();
                d.PushClipRect(new(-130, -140, 260, 160), false);
                foreach (int side in Sides)
                {
                    float x = side * 84;
                    var light = side < 0 ? new UiColor(255, 211, 126) : new UiColor(127, 234, 211);
                    d.AddQuadFilled(new(x - 8, 2), new(x + 8, 2), new(x + 6, -120), new(x - 6, -120), new(40, 83, 98));
                    d.AddRectFilled(new(x - 5, -115, 10, 38), light, ui.WhiteTextureId);
                    d.AddTriangleFilled(new(x, -120), new(x + side * 30, -114), new(x, -106), light);
                    d.AddCircleFilled(new(x, -119), 4, new UiColor(255, 241, 196), ui.WhiteTextureId);
                }
                d.PopClipRect();
            }
            ui.EndLayer();
        }
    }

    public void Remove(UiImmediateContext ui)
    {
        foreach (string gate in _gates) ui.RemoveLayer(gate);
    }
}
