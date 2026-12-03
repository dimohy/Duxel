using Duxel.Core;

namespace Duxel.Scenes;

public sealed class MoonlakeScene
{
    private readonly UiSprite[] _glints = new UiSprite[96];

    private enum Plane { Sky, DistantRidge, NearRidge, Shoreline, Lake, Reflection, Foreground, Fireflies }
    private static long _nextId;
    private readonly string[] _layers;
    public MoonlakeScene()
    {
        var id = Interlocked.Increment(ref _nextId);
        _layers = Array.ConvertAll(Enum.GetNames<Plane>(), name => $"moonlake-{id}/{name}");
    }

    /// <summary>Draws at the supplied time. Returns false when the host clips the entire scene.</summary>
    public bool Draw(UiImmediateContext ui, UiRect bounds, float seconds)
    {
        var size = new UiVector2(bounds.Width, bounds.Height);
        if (size.X <= 0 || size.Y <= 0) return false;
        var sx = size.X / 1000;
        var sy = size.Y / 560;
        var cameraX = 42 * MathF.Sin(seconds * .17f);
        var cameraY = 3 * MathF.Sin(seconds * .23f);
        var camera = new UiParallaxCamera(bounds, new(cameraX * sx, cameraY * sy)) { Clip = ui.GetWindowDrawList().GetClipRect() };
        var visible = camera.VisibleViewport;
        if (visible.Width <= 0 || visible.Height <= 0) return false;
        var sizeVersion = BitConverter.SingleToInt32Bits(size.X) * (1L << 32)
            | (uint)BitConverter.SingleToInt32Bits(size.Y);
        var white = ui.WhiteTextureId;
        UiVector2 Point(float x, float y) => new(x * sx, y * sy);
        UiRect Rect(float x, float y, float w, float h) => new(x * sx, y * sy, w * sx, h * sy);
        bool Begin(Plane layer, float parallax, float z, bool retained)
        {
            return ui.BeginLayer(_layers[(int)layer], new(false, 1, default)
            {
                Scene3D = camera.Layer(parallax, z),
                ContentVersion = retained ? sizeVersion : null
            });
        }

        if (Begin(Plane.Sky, .06f, .95f, true))
        {
            var draw = ui.GetWindowDrawList();
            var night = new UiColor(12, 17, 46);
            var dusk = new UiColor(241, 156, 133);
            draw.AddRectFilledMultiColor(Rect(-65, -9, 1130, 500), night, night, dusk, dusk);
            for (var i = 0; i < 130; i++)
            {
                var x = Noise(i * 3) * 1080 - 40;
                var y = Noise(i * 3 + 1) * 260;
                draw.AddCircleFilled(Point(x, y), (.45f + Noise(i + 2)) * sx, new UiColor(222, 221, 202, 175), white);
            }
            for (var i = 4; i >= 1; i--)
                draw.AddCircleFilled(Point(655, 155), (33 + 11 * i) * sx, new UiColor(255, 213, 157, 8), white);
            draw.AddCircleFilled(Point(655, 155), 34 * sx, new UiColor(255, 231, 181), white);
        }
        ui.EndLayer();

        Ridge(Plane.DistantRidge, .18f, .82f, 305, 37, new(113, 100, 133), 14);
        Ridge(Plane.NearRidge, .42f, .71f, 343, 32, new(56, 68, 99), 42);
        if (Begin(Plane.Shoreline, .58f, .61f, true))
        {
            var draw = ui.GetWindowDrawList();
            for (var i = -6; i < 111; i++)
            {
                var x = i * 10f;
                var height = 9 + 35 * Noise(i + 21);
                Pine(draw, x, 370, height, new(36, 61, 78));
            }
        }
        ui.EndLayer();
        if (Begin(Plane.Lake, 0, .5f, true))
        {
            var surface = new UiColor(102, 118, 144);
            var deep = new UiColor(16, 40, 61);
            ui.GetWindowDrawList().AddRectFilledMultiColor(Rect(0, 366, 1000, 194), surface, surface, deep, deep);
        }
        ui.EndLayer();
        if (Begin(Plane.Reflection, .09f, .45f, false))
        {
            for (var i = 0; i < _glints.Length; i++)
            {
                var d = Noise(3 * i + 5);
                var pulse = .5f + .5f * MathF.Sin(seconds * 1.9f + i);
                var x = 655 + (Noise(i * 2) - .5f) * (13 + 115 * d) + 3 * MathF.Sin(seconds + i);
                var y = 369 + 117 * d;
                _glints[i] = new(Point(x, y), Point(x + 2 + 13 * pulse, y + .8f + d), default, new(1, 1),
                    new(251, 208, 161, (byte)(26 + 100 * pulse * (1 - d))));
            }
            ui.GetWindowDrawList().AddSprites(white, _glints);
        }
        ui.EndLayer();
        if (Begin(Plane.Foreground, 1f, .28f, true))
        {
            var draw = ui.GetWindowDrawList();
            for (var i = 0; i < 26; i++)
            {
                var left = i < 13;
                var x = left ? -64 + i * 17 : 865 + (i - 13) * 17;
                var edge = left ? (130 - x) / 190 : (x - 865) / 190;
                Pine(draw, x, 565, 78 + 250 * edge + 94 * Noise(i + 300), new(10, 32, 43));
            }
        }
        ui.EndLayer();
        if (Begin(Plane.Fireflies, 1.2f, .13f, false))
        {
            var draw = ui.GetWindowDrawList();
            for (var i = 0; i < 32; i++)
            {
                var x = 1080 * Noise(i + 200) - 40 + 13 * MathF.Sin(seconds * .62f + i * 3);
                var y = 390 + 150 * Noise(i + 71) + 8 * MathF.Sin(seconds * .87f + i);
                var glow = .5f + .5f * MathF.Sin(seconds * 1.23f + i * 2);
                draw.AddCircleFilled(Point(x, y), (3 + 2 * glow) * sx, new UiColor(242, 226, 135, (byte)(24 * glow)), white);
                draw.AddCircleFilled(Point(x, y), 1.55f * sx, new UiColor(255, 244, 166, (byte)(35 + 210 * glow)), white);
            }
        }
        ui.EndLayer();
        return true;

        void Ridge(Plane id, float parallax, float z, float baseY, float amplitude, UiColor color, int seed)
        {
            if (Begin(id, parallax, z, true))
            {
                var draw = ui.GetWindowDrawList();
                float Height(int i) => baseY - amplitude * (MathF.Sin(i * .49f + seed) + .58f * Noise(i + seed));
                for (var i = -3; i < 39; i++)
                    draw.AddQuadFilled(Point(i * 29, Height(i)), Point((i + 1) * 29, Height(i + 1)),
                        Point((i + 1) * 29, 373), Point(i * 29, 373), color, white);
            }
            ui.EndLayer();
        }
        void Pine(UiDrawListBuilder draw, float x, float bottom, float h, UiColor color)
        {
            draw.AddRectFilled(Rect(x - h * .017f, bottom - h * .54f, h * .034f, h * .54f), color, white);
            for (var tier = 0; tier < 4; tier++)
            {
                var top = bottom - h * (1 - tier * .19f);
                var width = h * (.067f + tier * .024f);
                draw.AddTriangleFilled(Point(x, top), Point(x + width, top + h * .36f),
                    Point(x - width, top + h * .36f), color, white);
            }
        }
    }

    /// <summary>Releases the retained layers when removing this instance from a long-lived UI context.</summary>
    public void Remove(UiImmediateContext ui)
    {
        foreach (var layer in _layers) ui.RemoveLayer(layer);
    }

    private static float Noise(int seed)
    {
        var bits = unchecked((uint)seed * 747796405u + 2891336453u);
        bits = ((bits >> (int)((bits >> 28) + 4)) ^ bits) * 277803737u;
        return ((bits >> 22) ^ bits) / (float)uint.MaxValue;
    }
}
