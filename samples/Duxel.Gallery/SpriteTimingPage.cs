using System.Diagnostics;
using Duxel.Core;
using Duxel.Scenes;

namespace Duxel.Gallery;

internal sealed class SpriteTimingPage : RenderLabPage
{
    public override string Title => "Sprite throughput";
    public override string Description => "Compare the CPU cost of building a draw list for the same sprite scene.";
    protected override string ComparisonSteps =>
        "Select 512, 4,096 or 16,384 sprites, then run the comparison. Gold is one AddImage call per sprite and cyan is one AddSprites call for the same scene. Compare the time and ratio after all 30 pairs complete.";
    protected override string DuxelAdvantage =>
        "AddSprites takes an ordered span with one texture and clip. It removes per-sprite API calls without changing draw order. The measured ratio is local to this run and covers CPU draw-list construction only.";
    protected override string ApiNotes => GalleryText.Get("AddImage appends one quad per call. AddSprites accepts an ordered span with the same texture and clip. The charts show CPU draw-list construction time. Gold shows AddImage and cyan shows AddSprites. Both methods draw the same stars.");
    protected override string ApiSource => "UiDrawListBuilder.Sprites";
    internal override string SceneSource => nameof(SpriteField);
    protected override string Settings => GalleryText.Get("CPU draw-list time · alternating paths");
    private SpriteField? _field;
    private readonly long[] _single = new long[Pairs], _batch = new long[Pairs];
    private int _count = 512;
    private const int Pairs = 30;
    private int _frame;
    private int _reportedFrame = -1;
    private long _individualTicks, _batchTicks;
    internal int StarCount => _count;
    internal int SamplePairs => Math.Clamp((_frame - 4) / 2, 0, Pairs);

    protected override UiWidget[] Controls() =>
        [Button(GalleryText.Get("512 sprites"), () => SetCount(512)), Button(GalleryText.Get("4,096 sprites"), () => SetCount(4096)),
         Button(GalleryText.Get("16,384 sprites"), () => SetCount(16384)), Button(GalleryText.Get("Run comparison"), Restart)];

    private void SetCount(int count) { _count = count; Restart(); }
    private void Restart() { _frame = 0; _reportedFrame = -1; _individualTicks = _batchTicks = 0; }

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
        bool individual = (_frame & 1) == 0 && _frame < 4 + 2 * Pairs;
        long start = Stopwatch.GetTimestamp();
        _field.Submit(draw, texture, batch: !individual);
        long elapsed = Stopwatch.GetTimestamp() - start;
        if (_frame < 4 + 2 * Pairs)
        {
            if (_frame >= 4)
            {
                (individual ? _single : _batch)[(_frame - 4) / 2] = elapsed;
                if (individual) _individualTicks += elapsed;
                else _batchTicks += elapsed;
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
            double scale = 1_000_000d / Stopwatch.Frequency / Pairs;
            var individualTime = _individualTicks * scale;
            var batchTime = _batchTicks * scale;
            var ratio = _batchTicks > 0
                ? GalleryText.Format("{0:F2}×", (double)_individualTicks / _batchTicks) : "—";
            Status = GalleryText.Format("{0} sprites · 30 paired samples · AddImage {1:F1} µs · AddSprites {2:F1} µs · time ratio {3}",
                _count, individualTime, batchTime, ratio) + "\n" +
                GalleryText.Format("Median / P95 · AddImage {0} µs · AddSprites {1} µs", Distribution(_single), Distribution(_batch));
        }
        else
            Status = GalleryText.Format("{0} sprites · sampling {1}/30", _count, SamplePairs);
    }

    private void PaintComparison(UiDrawListBuilder draw, UiTextureId texture, UiRect area)
    {
        var panel = new UiRect(area.X + 15, area.Y + 15, MathF.Min(170, area.Width * .3f), 41);
        draw.AddRectFilled(panel, new(9, 20, 36, 226), texture);
        double maximum = Math.Max(1, Math.Max(_individualTicks, _batchTicks));
        float width = panel.Width - 18;
        draw.AddRectFilled(new(panel.X + 9, panel.Y + 9, MathF.Max(1, width * (float)(_individualTicks / maximum)), 8), new(255, 198, 109), texture);
        draw.AddRectFilled(new(panel.X + 9, panel.Y + 24, MathF.Max(1, width * (float)(_batchTicks / maximum)), 8), new(102, 219, 221), texture);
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
