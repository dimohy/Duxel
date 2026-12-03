using System.Diagnostics;
using Duxel.Core;

namespace Duxel.Gallery;

internal sealed class SpriteTimingPage : RenderLabPage
{
    public override string Title => "Sprite throughput";
    public override string Description => GalleryText.Get("Click the star field to time both drawing methods again. Use the buttons to change the number of sprites.");
    protected override string ApiNotes => GalleryText.Get("AddImage appends one quad per call. AddSprites accepts an ordered span with the same texture and clip. The timer covers CPU draw-list construction only; sprite preparation, Vulkan submission and display waits are excluded.");
    protected override string ApiSource => "UiDrawListBuilder.Sprites";
    private UiSprite[]? _stars;
    private UiRect _previous;
    private int _count = 512;
    private const int Pairs = 30;
    private int _frame;
    private long _individualTicks, _batchTicks;
    internal int SamplePairs => Math.Clamp((_frame - 4) / 2, 0, Pairs);

    protected override UiWidget[] Controls() =>
        [Button(GalleryText.Get("512 sprites"), () => SetCount(512)), Button(GalleryText.Get("4,096 sprites"), () => SetCount(4096)), Button(GalleryText.Get("Run comparison"), Restart)];

    private void SetCount(int count) { _count = count; Restart(); }
    private void Restart() { _frame = 0; _individualTicks = _batchTicks = 0; }

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        if (PressedScene(ui, area)) Restart();
        if (!ui.IsPresentationPass) return;

        if (_stars?.Length != _count || _previous != area)
        {
            _stars = new UiSprite[_count];
            for (int i = 0; i < _stars.Length; i++)
            {
                float x = area.X + ((i * 137 + 47) % 4093) / 4093f * area.Width;
                float y = area.Y + ((i * 331 + 81) % 4091) / 4091f * area.Height;
                float radius = i % 9 == 0 ? 2.8f : 1.1f;
                _stars[i] = new(new(x, y), new(x + radius, y + radius), default, new(1, 1),
                    i % 9 == 0 ? new(255, 214, 138) : new(133, 208, 220, 160));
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
        {
            double scale = 1_000_000d / Stopwatch.Frequency / Pairs;
            Status = GalleryText.Format("{0} sprites · mean of 30 runs · AddImage {1:F1} µs · AddSprites {2:F1} µs", _count, _individualTicks * scale, _batchTicks * scale);
        }
        else
            Status = GalleryText.Format("{0} sprites · sampling {1}/30", _count, SamplePairs);
    }
}
