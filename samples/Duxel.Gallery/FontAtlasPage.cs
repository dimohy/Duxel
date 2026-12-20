using Duxel.Core;
using Duxel.Samples;

namespace Duxel.Gallery;

internal sealed class FontAtlasPage : RenderLabPage
{
    internal const string PageTitle = "Font atlas";
    public override string Title => PageTitle;
    public override string Description => "Inspect glyphs and compare the pixel data before and after caching.";
    protected override string ComparisonSteps =>
        "Choose a glyph below the preview. Toggle the grid to compare coverage with the filtered texture. The bars cover the entire atlas.";
    protected override string DuxelAdvantage =>
        "Duxel stores grayscale coverage in one channel and preserves subpixel color when needed. Its lossless cache omits trailing zeros and can pack sparse color pixels.";
    protected override string ApiNotes => GalleryText.Get(
        "GetFont supplies the live atlas. Direct-text hosts can use the built-in sample. AddImage samples the glyph directly. MeasureCachePixels counts pixel data and any mask, excluding metrics and file headers.");
    internal override string SceneSource => nameof(FontAtlasInspector);
    protected override string Settings => GalleryText.Format("Pixel grid {0}", OnOff(_grid));

    private readonly FontAtlasInspector _inspector = new();
    private bool _grid = true;
    private int _index;
    private int _lastCode = -1;
    private string _dimensions = "";
    internal int Selected => _inspector.Letters.Length == 0 ? -1 : _inspector.Letters[_index];
    internal int PixelBytes => _inspector.PixelBytes;
    internal int CachedBytes => _inspector.CachedBytes;

    internal void Release(UiImmediateContext ui) => _inspector.Release(ui);

    protected override UiWidget[] Controls() =>
        [Button(GalleryText.Get("Previous glyph"), () => Step(-1)),
         Button(GalleryText.Get("Next glyph"), () => Step(1)),
         Switch(GalleryText.Get("Pixel grid"), () => _grid, v => _grid = v)];

    private void Step(int delta)
    {
        int count = _inspector.Letters.Length;
        if (count > 0) _index = (_index + count + delta) % count;
    }

    protected override void Draw(UiImmediateContext ui, UiRect area)
    {
        if (ui.IsPresentationPass && _inspector.Bind(ui))
        {
            _index = 0;
            _lastCode = -1;
            var atlas = _inspector.Atlas;
            string format = atlas.Format == UiTextureFormat.Rgba8Unorm ? "RGBA8" : "R8";
            _dimensions = $"{atlas.Width} × {atlas.Height} · {format}";
        }
        var letters = _inspector.Letters;
        if (letters.Length == 0)
        {
            Status = GalleryText.Get("This font has no bitmap glyphs.");
            return;
        }
        float split = area.Width * .46f;
        float step = MathF.Min(38, (area.Width - 12) / letters.Length);
        if (step < 2) return;
        float start = area.X + (area.Width - step * letters.Length) / 2;
        float y = area.Y + area.Height - 36;
        var draw = ui.GetWindowDrawList();
        for (int i = 0; i < letters.Length; i++)
        {
            var cell = new UiRect(start + i * step, y, step - 2, 30);
            if (PressedScene(ui, cell)) _index = i;
            if (!ui.IsPresentationPass) continue;
            draw.AddRectFilled(cell, i == _index ? new(19, 130, 128) :
                OverScene(ui, cell) ? new(55, 94, 122) : new(43, 70, 98));
            _inspector.Draw(ui, new(cell.X + 5, cell.Y + 6, cell.Width - 10, 18), letters[i], false);
        }
        if (!ui.IsPresentationPass) return;
        var font = _inspector.Atlas;
        _inspector.Draw(ui, new(area.X + 8, area.Y + 12, split - 16, area.Height - 60), Selected, _grid);
        float width = MathF.Min(360, area.Width - split - 20);
        float left = area.X + split + (area.Width - split - width) / 2;
        bool oneChannel = font.Format is UiTextureFormat.R8GlyphAlpha or UiTextureFormat.R8CoverageUnorm;
        int reference = oneChannel ? checked(PixelBytes * 4) : PixelBytes;
        float top = area.Y + (area.Height - (oneChannel ? 168 : 136)) / 2;
        ui.DrawTextAligned(new(left, top, width, 22), _dimensions, new(231, 242, 255));
        if (oneChannel)
        {
            DrawBar(ui, new(left, top + 23, width, 30), GalleryText.Get("RGBA8 reference"), reference, reference, false);
            top += 34;
        }
        DrawBar(ui, new(left, top + 23, width, 30), GalleryText.Get("Atlas pixels"), PixelBytes, reference, false);
        DrawBar(ui, new(left, top + 57, width, 30), GalleryText.Get("Cached pixels"), CachedBytes, reference, true);
        if (_lastCode == Selected) return;
        _lastCode = Selected;
        var glyph = font.Glyphs[Selected];
        Status = (_inspector.BuiltIn ? GalleryText.Get("Built-in sample") + " · " : "") + GalleryText.Format("U+{0:X4} · {1} × {2} px · {3:N0} glyphs · cache saves {4:F1}%",
            Selected, glyph.Width, glyph.Height, font.Glyphs.Count, 100d * (1 - CachedBytes / (double)Math.Max(1, PixelBytes)));
    }
}
