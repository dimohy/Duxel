using System.Diagnostics;
using Duxel.Core;
using Duxel.Scenes;

namespace Duxel.Gallery;

internal sealed class SpriteTimingPage : RenderLabPage
{
    public override string Title => "Sprite throughput";
    public override string Description => "Compare the CPU cost of building a draw list for the same sprite scene.";
    protected override string ComparisonSteps =>
        "Pick a star count. Gold shows AddImage and cyan shows AddSprites. Turn on GPU instancing to compare AddSprites (gold) with AddSpriteInstances (cyan).";
    protected override string DuxelAdvantage =>
        "AddSprites builds quads on the CPU. AddSpriteInstances sends the corners, UVs and tint for each star and builds the triangles on the GPU. Both preserve order and clipping.";
    protected override string ApiNotes => GalleryText.Get("Each pair measures CPU time to build the same draw list. The ratio divides the gold time by the cyan time. GPU execution and display waits are excluded.");
    protected override string ApiSource => "UiDrawListBuilder.Sprites";
    internal override string SceneSource => nameof(SpriteField);
    protected override string Settings => GalleryText.Get("CPU draw-list time · alternating paths");
    private SpriteField? _field;
    private readonly long[] _gold = new long[Pairs], _cyan = new long[Pairs];
    private int _count = 512;
    private bool _instancing;
    private const int Pairs = 30;
    private int _frame;
    private int _reportedFrame = -1;
    private long _goldTicks, _cyanTicks;
    internal int StarCount => _count;
    internal int SamplePairs => Math.Clamp((_frame - 4) / 2, 0, Pairs);

    protected override UiWidget[] Controls() =>
        [Button(GalleryText.Get("512 sprites"), () => SetCount(512)), Button(GalleryText.Get("4,096 sprites"), () => SetCount(4096)),
         Button(GalleryText.Get("16,384 sprites"), () => SetCount(16384)), Button(GalleryText.Get("Run comparison"), Restart),
         Switch(GalleryText.Get("GPU instancing"), () => _instancing, value => { _instancing = value; Restart(); })];

    private void SetCount(int count) { _count = count; Restart(); }
    private void Restart() { _frame = 0; _reportedFrame = -1; _goldTicks = _cyanTicks = 0; }

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        if (PressedScene(ui, area)) Restart();
        if (!ui.IsPresentationPass) return;

        if (_field is null || _field.Count != _count || _field.Area != area)
        {
            _field = new(area, _count);
            Restart();
        }
        var draw = ui.GetWindowDrawList();
        var texture = ui.WhiteTextureId;
        bool gold = (_frame & 1) == 0 && _frame < 4 + 2 * Pairs;
        long start = Stopwatch.GetTimestamp();
        if (_instancing && !gold)
            _field.SubmitInstances(draw, texture);
        else
            _field.Submit(draw, texture, batch: _instancing || !gold);
        long elapsed = Stopwatch.GetTimestamp() - start;
        if (_frame < 4 + 2 * Pairs)
        {
            if (_frame >= 4)
            {
                (gold ? _gold : _cyan)[(_frame - 4) / 2] = elapsed;
                if (gold) _goldTicks += elapsed;
                else _cyanTicks += elapsed;
            }
            _frame++;
            ui.RequestFrameAt(ui.GetTime() + 1d / 60);
        }
        if (SamplePairs == Pairs)
            PaintComparison(draw, texture, area);
        if (_reportedFrame == _frame) return;
        _reportedFrame = _frame;
        if (SamplePairs == Pairs)
        {
            var first = _instancing ? "AddSprites" : "AddImage";
            var second = _instancing ? "AddSpriteInstances" : "AddSprites";
            double scale = 1_000_000d / Stopwatch.Frequency / Pairs;
            var goldTime = _goldTicks * scale;
            var cyanTime = _cyanTicks * scale;
            var ratio = _cyanTicks > 0
                ? GalleryText.Format("{0:F2}×", (double)_goldTicks / _cyanTicks) : "—";
            Status = GalleryText.Format("{0} sprites · 30 pairs · {1} {2:F1} µs · {3} {4:F1} µs · ratio {5}",
                _count, first, goldTime, second, cyanTime, ratio) + "\n" +
                GalleryText.Format("Median / P95 · {0} {1} µs · {2} {3} µs", first, Distribution(_gold), second, Distribution(_cyan));
        }
        else
            Status = GalleryText.Format("{0} sprites · sampling {1}/30", _count, SamplePairs);
    }

    private void PaintComparison(UiDrawListBuilder draw, UiTextureId texture, UiRect area)
    {
        var panel = new UiRect(area.X + 15, area.Y + 15, MathF.Min(170, area.Width * .3f), 41);
        draw.AddRectFilled(panel, new(9, 20, 36, 226), texture);
        double maximum = Math.Max(1, Math.Max(_goldTicks, _cyanTicks));
        float width = panel.Width - 18;
        draw.AddRectFilled(new(panel.X + 9, panel.Y + 9, MathF.Max(1, width * (float)(_goldTicks / maximum)), 8), new(255, 198, 109), texture);
        draw.AddRectFilled(new(panel.X + 9, panel.Y + 24, MathF.Max(1, width * (float)(_cyanTicks / maximum)), 8), new(102, 219, 221), texture);
    }

    private static string Distribution(long[] samples)
    {
        Span<long> ordered = stackalloc long[Pairs];
        samples.CopyTo(ordered);
        ordered.Sort();
        var us = 1_000_000d / Stopwatch.Frequency;
        var median = (ordered[Pairs / 2 - 1] + ordered[Pairs / 2]) * .5 * us;
        return GalleryText.Format("{0:F1} / {1:F1}", median, ordered[(int)Math.Ceiling(.95 * Pairs) - 1] * us);
    }
}
