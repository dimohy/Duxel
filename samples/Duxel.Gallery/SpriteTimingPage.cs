using System.Diagnostics;
using Duxel.Core;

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
    private UiSprite[]? _stars;
    private UiRect _previous;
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

        if (_stars?.Length != _count || _previous != area)
        {
            _stars = new UiSprite[_count];
            for (int i = 0; i < _stars.Length; i++)
            {
                float scatter = Hash01((uint)i);
                float distance = MathF.Sqrt((i + .5f) / _count);
                float angle = (i % 4) * MathF.PI * .5f + distance * MathF.Tau + (scatter - .5f) * .85f;
                float x = area.X + area.Width * (.5f + .46f * distance * MathF.Cos(angle));
                float y = area.Y + area.Height * (.5f + .44f * distance * MathF.Sin(angle));
                float radius = i % 11 == 0 ? 2.6f : .85f + scatter * .75f;
                var color = i % 11 == 0 ? new UiColor(255, 214, 138) : i % 4 == 1
                    ? new(183, 156, 255, 148) : new(130, 220, 231, 166);
                _stars[i] = new(new(x, y), new(x + radius, y + radius), default, new(1, 1), color);
            }
            _previous = area;
            Restart();
        }
        var draw = ui.GetWindowDrawList();
        var texture = ui.WhiteTextureId;
        bool individual = (_frame & 1) == 0 && _frame < 4 + 2 * Pairs;
        long start = Stopwatch.GetTimestamp();
        if (individual)
            foreach (ref readonly var star in _stars.AsSpan())
                draw.AddImage(texture, star.Min, star.Max, star.UvMin, star.UvMax, star.Tint);
        else
            draw.AddSprites(texture, _stars);
        long elapsed = Stopwatch.GetTimestamp() - start;
        if (_frame < 4 + 2 * Pairs)
        {
            if (_frame >= 4)
            {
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
                _count, individualTime, batchTime, ratio);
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

    private static float Hash01(uint value)
    {
        value = unchecked((value ^ (value >> 16)) * 0x45d9f3bu);
        value = unchecked((value ^ (value >> 16)) * 0x45d9f3bu);
        return ((value ^ (value >> 16)) & 0xffff) / 65535f;
    }
}
