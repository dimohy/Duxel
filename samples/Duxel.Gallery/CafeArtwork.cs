using Duxel.Core;
using static System.MathF;

namespace Duxel.Gallery;

internal enum CafeItem { Coffee, Latte, Donut }

// Top-down café illustrations, drawn at the destination scale with no external assets.
internal static class CafeArtwork
{
    internal static void Paint(UiImmediateContext ui, CafeItem item, UiColor accent, UiColor paper)
    {
        var draw = ui.GetWindowDrawList();
        var origin = ui.GetCursorScreenPos();
        var size = ui.GetContentRegionAvail();
        var scale = Min(size.X / 130, size.Y / 88);
        if (scale <= 0) return;
        var white = ui.WhiteTextureId;
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        draw.AddRectFilledRounded(bounds, paper, white, 12, bounds);
        UiVector2 P(float x, float y) => new(origin.X + size.X * .5f + x * scale, origin.Y + size.Y * .5f + y * scale);
        void Dot(float x, float y, float radius, UiColor color) => draw.AddCircleFilled(P(x, y), radius * scale, color, white);
        void Stroke(float x, float y, float u, float v, float width, UiColor color) => draw.AddLine(P(x, y), P(u, v), color, scale * width);
        var cream = new UiColor(255, 249, 227);
        var porcelain = new UiColor(250, 246, 242);
        var shade = new UiColor(99, 53, 47, 40);
        for (int i = 4; i >= 1; i--) Dot(i, i * 1.5f, 37, shade);
        Dot(0, 0, 37, porcelain);
        Dot(0, 0, 32, new(224, 214, 205));
        Dot(0, 1.4f, 31, new(246, 239, 228));
        if (item != CafeItem.Donut)
        {
            Stroke(44, 25, 54, -15, 4, shade);
            Stroke(43, 24, 53, -16, 4, new(154, 143, 143));
            Stroke(42, 24, 52, -16, 1.5f, porcelain);
            Dot(54, -19, 6, new(151, 141, 140));
            Dot(53, -20, 5, new(222, 220, 215));
            Dot(2, 3, 27, shade);
            Dot(23, 11, 9, porcelain);
            Dot(23, 11, 4, shade);
            Dot(0, 0, 25, new(225, 216, 200));
            Dot(-1, -1, 24.5f, new(255, 255, 253));
            Dot(-1, -1, 21, new(215, 168, 102));
            Dot(-1, -1, 19.8f, accent);
            if (item == CafeItem.Latte)
            {
                for (var i = 0; i < 4; i++)
                {
                    var r = 8.9f - i * 1.46f;
                    var y = -6f + i * 4.4f;
                    Dot(-1 - r * .61f, y, r, cream);
                    Dot(-1 + r * .61f, y, r, cream);
                    Dot(-1, y + r * .57f, r, accent);
                }
                Stroke(-1, -10, -1, 15, 1.6f, cream);
            }
            else
            {
                Dot(-12, -12, 1.7f, new(237, 181, 98));
                Dot(-9, -15, 1.2f, new(237, 181, 98));
                Dot(-14, -9, .7f, cream);
                Stroke(8, 12, 14, 6, 1.3f, new(255, 249, 227, 175));
            }
            for (int i = 0; i < 3; i++)
            {
                var x = i == 1 ? -56 : -46;
                var y = 6 - i * 11;
                Dot(x, y, 4.5f, new(107, 59, 42));
                Dot(x + 2, y - 2, 4.5f, new(121, 69, 49));
                Stroke(x - 2, y + 2, x + 4, y - 4, 1.2f, new(65, 39, 29));
            }
        }
        else
        {
            Dot(2, 4, 28, shade);
            Dot(0, 1, 28, new(184, 99, 43));
            Dot(0, -1, 27.5f, new(238, 167, 86));
            Dot(0, -2, 24, accent);
            for (var i = 0; i < 24; i++)
            {
                var angle = i * Tau / 24;
                Dot(21 * Cos(angle), 21 * Sin(angle) - 2, 4.2f + Sin(i * 2.6f), accent);
            }
            Dot(0, -1, 8, new(164, 78, 30));
            Dot(0, 1, 6.5f, new(233, 219, 206));
            for (var i = 0; i < 34; i++)
            {
                var angle = i * 2.4f;
                var r = i % 3 * 4.6f + 11.2f;
                var x = r * Cos(angle);
                var y = r * Sin(angle) - 1;
                UiColor color = (i % 4) switch
                {
                    0 => new(105, 226, 199), 1 => new(254, 244, 163), 2 => new(255, 144, 175), _ => cream
                };
                Stroke(x - Cos(i) * 1.8f, y - Sin(i) * 1.8f, x + Cos(i) * 1.8f, y + Sin(i) * 1.8f, 1.7f, color);
            }
            for (var i = 0; i < 8; i++)
                Dot((i % 2 == 0 ? 1 : -1) * (42 + 13 * Abs(Sin(i))), Cos(i * 3.8f) * 16, 1.2f + i % 3 * .6f, accent);
        }
    }
}
