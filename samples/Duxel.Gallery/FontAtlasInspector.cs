using Duxel.Core;

namespace Duxel.Samples;

// Read the glyph already used for rendering. No rasterization or second atlas upload is needed.
internal sealed class FontAtlasInspector
{
    private UiFontAtlas? _font;
    private UiFontAtlas? _sample;
    private UiTextureId _texture;
    internal UiFontAtlas Atlas => _font ?? throw new InvalidOperationException();
    internal bool BuiltIn => ReferenceEquals(_sample, Atlas);
    internal int PixelBytes { get; private set; }
    internal int CachedBytes { get; private set; }
    internal int[] Letters { get; private set; } = [];

    internal bool Bind(UiImmediateContext ui)
    {
        var font = ui.GetFont();
        // Direct-text hosts such as browsers have no bitmap atlas. Give the example
        // its own embedded 5×7 sample without changing the host font or its texture.
        if (font.Glyphs.Count == 0) font = _sample ??= UiFontAtlasBuilder.CreateBuiltInAscii5x7();
        if (ReferenceEquals(font, _font)) return false;
        Release(ui);
        _font = font;
        if (BuiltIn)
        {
            _texture = ui.AllocateOwnedTextureId();
            ui.QueueTextureUpdate(new(UiTextureUpdateKind.Create, _texture, font.Format, font.Width, font.Height, font.Pixels));
        }
        (PixelBytes, CachedBytes) = UiFontAtlasBuilder.MeasureCachePixels(font);
        Letters = "한글Duxel8가람あ日語中文한빛B0Q29@"
            .Select(c => (int)c).Concat(font.Glyphs.Keys.Order())
            .Distinct().Where(c => font.Glyphs.TryGetValue(c, out var glyph) && glyph.Width > 0 && glyph.Height > 0)
            .Take(8).ToArray();
        return true;
    }

    internal void Release(UiImmediateContext ui)
    {
        if (_texture == default) return;
        ui.QueueTextureUpdate(new(UiTextureUpdateKind.Destroy, _texture, Atlas.Format, 0, 0, default));
        _texture = default;
        _font = null;
    }

    internal void Draw(UiImmediateContext ui, UiRect bounds, int codepoint, bool grid)
    {
        var atlas = Atlas;
        var glyph = atlas.Glyphs[codepoint];
        var uv = glyph.UvRect;
        var draw = ui.GetWindowDrawList();
        int width = (int)MathF.Round(uv.Width * atlas.Width);
        int height = (int)MathF.Round(uv.Height * atlas.Height);
        if (width < 1 || height < 1 || bounds.Width < 1 || bounds.Height < 1) return;
        float scale = MathF.Min(bounds.Width / width, bounds.Height / height);
        if (grid && scale >= 3) scale = MathF.Floor(scale);
        float x = MathF.Round(bounds.X + (bounds.Width - scale * width) * .5f);
        float y = MathF.Round(bounds.Y + (bounds.Height - scale * height) * .5f);
        if (!grid || scale < 3)
        {
            draw.AddImage(BuiltIn ? _texture : ui.FontTextureId, new(x, y), new(x + width * scale, y + height * scale),
                new(uv.X, uv.Y), new(uv.X + uv.Width, uv.Y + uv.Height), new(255, 255, 255));
            return;
        }

        // Inspect coverage, including the alpha component of subpixel glyphs.
        int x0 = (int)MathF.Round(uv.X * atlas.Width);
        int y0 = (int)MathF.Round(uv.Y * atlas.Height);
        int stride = atlas.Format.BlockBytes();
        for (int row = 0; row < height; row++)
        for (int col = 0; col < width; col++)
        {
            int index = ((y0 + row) * atlas.Width + x0 + col + 1) * stride - 1;
            byte alpha = atlas.Pixels[index];
            draw.AddRectFilled(new(x + scale * col, y + scale * row, scale - 1, scale - 1),
                new(136, 238, 220, (byte)(14 + 241 * alpha / 255)));
        }
    }
}
