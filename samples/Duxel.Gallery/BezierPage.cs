using Duxel.Core;
using Duxel.Scenes;

namespace Duxel.Gallery;

internal sealed class BezierPage : RenderLabPage
{
    internal const string PageTitle = "Bézier curves";
    public override string Title => PageTitle;
    public override string Description => "Compare uniformly spaced parameter values with adaptive subdivision on the same cubic curve.";
    protected override string ComparisonSteps =>
        "Drag a large dot in either panel. Gold uses a fixed segment count. Teal subdivides bends until the handles are close enough to the chord. Save a baseline and compare with a straight line.";
    protected override string DuxelAdvantage =>
        "AddBezierCubic draws a curve with a fixed cost in segments. AddPolyline accepts the points you choose. The error shown is the largest distance to the polyline at 257 samples along the curve.";
    protected override string ApiNotes => GalleryText.Get("CaptureLeftPointer tracks a control point across the divider. The scene reuses point buffers and recalculates distances only when the curve, size or settings change.");
    internal override string SceneSource => nameof(BezierComparison);
    protected override string Settings => GalleryText.Format("Tolerance {0:F2} DIP · handles ({1:F2}, {2:F2}), ({3:F2}, {4:F2})",
        Tolerance, _first.X, _first.Y, _second.X, _second.Y);
    private UiVector2 _first = new(.79f, .02f), _second = new(.21f, .98f);
    private int _segments = 4;
    private bool _fine = true, _vertices = true;
    private int _active;
    private bool _right;
    private float Tolerance => _fine ? .35f : 2f;
    internal BezierComparison Comparison { get; } = new();
    private (BezierComparison.Reading, BezierComparison.Reading, float)? _reported;

    protected override UiWidget[] Controls() =>
        [Button(GalleryText.Get("4 segments"), () => _segments = 4),
         Button(GalleryText.Get("12 segments"), () => _segments = 12),
         Button(GalleryText.Get("32 segments"), () => _segments = 32),
         Switch(GalleryText.Get("Fine tolerance"), () => _fine, v => _fine = v),
         Switch(GalleryText.Get("Show vertices"), () => _vertices, v => _vertices = v),
         Button(GalleryText.Get("Straight line"), () => { _first = new(.25f, .65f); _second = new(.75f, .35f); }),
         Button(GalleryText.Get("Reset curve"), () =>
         {
             _first = new(.79f, .02f);
             _second = new(.21f, .98f);
             _fine = _vertices = true;
             _segments = 4;
         })];

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        var half = area.Width * .5f;
        if (half < 52 || area.Height < 50) return;
        var size = new UiVector2(half - 40, area.Height - 40);
        UiVector2 Origin(bool right) => new(area.X + 20 + (right ? half : 0), area.Y + 20);
        UiVector2 Local(UiVector2 p) => new(p.X * size.X, p.Y * size.Y);

        var drag = ui.CaptureLeftPointer("curve-handles", area, coalesceMoves: true);
        if (drag.Pressed || drag.Held || drag.Released)
        {
            var mouse = ui.GetMousePos();
            if (drag.Pressed) _right = mouse.X >= area.X + half;
            var start = Origin(_right);
            var p = new UiVector2(Math.Clamp((mouse.X - start.X) / size.X, 0, 1),
                Math.Clamp((mouse.Y - start.Y) / size.Y, 0, 1));
            if (drag.Pressed)
            {
                float Distance(UiVector2 a)
                {
                    var x = (p.X - a.X) * size.X;
                    var y = (p.Y - a.Y) * size.Y;
                    return x * x + y * y;
                }
                _active = Distance(_first) <= Distance(_second) ? 1 : 2;
            }
            if (_active == 1) _first = p;
            if (_active == 2) _second = p;
            if (drag.Released) _active = 0;
            ui.SetMouseCursor(UiMouseCursor.Hand);
        }
        if (!ui.IsPresentationPass) return;
        var curve = new BezierComparison.Curve(Local(new(0, .8f)), Local(_first), Local(_second), Local(new(1, .2f)));
        Comparison.Update(curve, _segments, Tolerance);
        var draw = ui.GetWindowDrawList();
        var white = ui.WhiteTextureId;
        draw.AddLine(new(area.X + half, area.Y + 6), new(area.X + half, area.Y + area.Height - 6), new(114, 152, 183), 1);
        Panel(false, new(255, 198, 100));
        Panel(true, new(88, 228, 206));
        var uniform = Comparison.Fixed;
        var adaptive = Comparison.Adaptive;
        if (_reported == (uniform, adaptive, Tolerance)) return;
        _reported = (uniform, adaptive, Tolerance);
        Status = GalleryText.Format("Fixed · {0} segments, error {1:F2} DIP     Adaptive · {2} segments, error {3:F2} DIP     Tolerance {4:F2} DIP",
            uniform.Segments, uniform.SampledError, adaptive.Segments, adaptive.SampledError, Tolerance);

        void Panel(bool right, UiColor color)
        {
            var offset = Origin(right);
            UiVector2 At(UiVector2 p) => new(offset.X + p.X, offset.Y + p.Y);
            UiColor grid = new(148, 195, 213, 32);
            for (int i = 0; i <= 10; i++)
            {
                var x = offset.X + size.X * i / 10;
                draw.AddLine(new(x, offset.Y), new(x, offset.Y + size.Y), grid, 1);
            }
            for (int i = 0; i <= 4; i++)
            {
                var y = offset.Y + size.Y * i / 4;
                draw.AddLine(new(offset.X, y), new(offset.X + size.X, y), grid, 1);
            }
            // A high-resolution reference makes coarse chords visible under the colored path.
            draw.AddBezierCubic(At(curve.Start), At(curve.First), At(curve.Second), At(curve.End), new(222, 236, 247, 155), 1.4f, 128);
            Handle(curve.Start, curve.First);
            Handle(curve.End, curve.Second);
            Comparison.Paint(draw, white, offset, right, color, _vertices);

            void Handle(UiVector2 from, UiVector2 to)
            {
                draw.AddLine(At(from), At(to), new(186, 212, 239, 158), 1.2f);
                draw.AddCircleFilled(At(to), 12, new(8, 20, 43, 166), white, 24);
                draw.AddCircleFilled(At(to), 7, color, white, 20);
                draw.AddCircleFilled(At(to), 3, new(255, 255, 255), white);
            }
        }
    }
}
