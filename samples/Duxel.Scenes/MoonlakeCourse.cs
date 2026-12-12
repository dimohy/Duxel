using System.Numerics;
using Duxel.Core;
using static System.MathF;
using static Duxel.Scenes.MoonlakeLandscape;

namespace Duxel.Scenes;

public sealed partial class MoonlakeRegatta
{
    private static readonly UiColor Amber = new(255, 192, 77);
    private static readonly UiColor Mint = new(93, 247, 209);
    private static readonly UiColor Ink = new(8, 31, 58);
    private readonly UiSprite[] _water = new UiSprite[380];

    private void DrawChart(UiDrawListBuilder d, RegattaCamera cam, UiTextureId white)
    {
        var bounds = cam.Bounds;
        float w = bounds.Width, h = bounds.Height;
        float drift = _distance * .068f;
        var surface = new UiColor(24, 116, 143);
        var deep = new UiColor(13, 48, 92);
        d.AddRectFilledMultiColor(bounds, surface, new(26, 142, 153), new(18, 65, 109), deep);
        Halo(d, white, cam.Screen(.71f, .18f), h * .52f, new(169, 213, 179, 74), new(115, 190, 188, 31));

        // A scrolling shelf, foam line and two rows of mossy islands along each bank.
        for (int side = 0; side <= 1; side++)
        {
            float sign = side == 0 ? 1 : -1;
            UiVector2 last = default;
            int first = (int)Floor(-drift * 30) - 1;
            for (int i = first; i < first + 34; i++)
            {
                float t = drift + i / 30f;
                var depth = .049f + .026f * Sin(i * .395f + side * 5) + .014f * Sin(i * .97f) + .016f * Noise(i * 41 + side);
                var p = cam.Screen(side + sign * depth, t);
                if (i != first)
                {
                    float x = bounds.X + w * side;
                    UiVector2 Inland(UiVector2 a) => new(x, a.Y);
                    UiVector2 Shift(UiVector2 a, float amount) => new(a.X + w * amount * sign, a.Y);
                    d.AddQuadFilled(Inland(last), Shift(last, .065f), Shift(p, .065f), Inland(p), new(72, 174, 161, 77));
                    d.AddQuadFilled(Inland(last), Shift(last, .031f), Shift(p, .031f), Inland(p), new(67, 202, 173, 90));
                    d.AddQuadFilled(Inland(last), last, p, Inland(p), new(28, 85, 100));
                    d.AddQuadFilled(Inland(last), Shift(last, -.008f), Shift(p, -.008f), Inland(p), new(18, 60, 72));
                    d.AddLine(Shift(last, .002f), Shift(p, .002f), new(179, 245, 213, 121), h * .004f);
                }
                last = p;
            }
            for (int i = first - 4; i < first + 37; i++)
            {
                float t = drift + i / 30f;
                if (i % 4 == 0)
                {
                    float rockX = side + sign * (.094f + Noise(i * 47 + side) * .033f);
                    var c = cam.Screen(rockX, t);
                    d.AddEllipseFilled(c, new(.016f * h, .025f * h), new(28, 67, 82, 93), 8);
                    d.AddEllipseFilled(new(c.X - 3, c.Y - 3), new(.012f * h, .018f * h), new(146, 194, 161, 64), 6);
                }
                float x = .009f + Noise(i * 37 + side) * .046f;
                var p = cam.Screen(side + sign * x, t);
                var r = (.009f + .032f * Noise(i * 7)) * h;
                d.AddEllipseFilled(new(p.X + r * .3f, p.Y + r * .21f), new(r, r * .8f), new(8, 41, 63, 155), 7);
                d.AddEllipseFilled(p, new(r, r * .89f), new(35, 111, 92), 8);
                d.AddEllipseFilled(new(p.X - r * .21f, p.Y - r * .2f), new(r * .72f, r * .64f), new(45, 146, 109), 7);
                d.AddEllipseFilled(new(p.X - r * .31f, p.Y - r * .44f), new(r * .37f, r * .26f), new(132, 180, 114), 5);
            }
        }
        // Small wakes and specular streaks move with the course, independently of steering.
        for (int i = 0; i < _water.Length; i++)
        {
            var x = .08f + .84f * Noise(i * 5 + 41);
            var y = (Noise(i * 7 + 27) + drift) % 1;
            float edge = Abs(x - .5f) * 2;
            float t = Time * 2.6f + i;
            var p = cam.Screen(x + .005f * Sin(t), y);
            var size = h * (.002f + .026f * Noise(209 + i)) * (.75f + .25f * Cos(t));
            if (i % 7 == 0 && x > .55f && x < .84f)
                _water[i] = new(p, new(p.X + size, p.Y + h * .003f), default, new(1,1), new(255, 229, 158, (byte)(49 + 41 * Sin(t))));
            else
                _water[i] = new(p, new(p.X + size, p.Y + h * .0019f), default, new(1,1),
                    i % 2 == 0 ? new(174, 244, 250, (byte)(41 + 76 * edge)) : new(10, 54, 96, 76));
        }
        d.AddSprites(white, _water);
    }

    private void DrawBanks(UiDrawListBuilder d, RegattaCamera cam, UiTextureId white)
    {
        // Move through the lake rather than scaling a backdrop. Both banks and their mirrored
        // silhouettes share the course projection, so their screen speed increases at the bow.
        for (int side = -1; side <= 1; side += 2)
        {
            for (int j = 32; j >= -1; j--)
            {
                int i = (int)Floor(_distance / 1.35f) + j;
                float z = 1.35f * i - _distance;
                if (z < -1.1f) continue;
                float x = side * (5.9f + 1.32f * Sin(i * .38f + 3 * side) + 1.1f * Noise(i * 6));
                var foot = cam.Project(x, z);
                var size = cam.Project(x, z, 1).Y - foot.Y;
                if (foot.X < cam.Bounds.X - size * 2 || foot.X > cam.Bounds.X + cam.Bounds.Width + size * 2) continue;
                var rock = new UiColor(22, 50, 74);
                var tree = i % 2 == 0 ? new UiColor(11, 43, 62) : new(13, 52, 69);
                d.AddEllipseFilled(new(foot.X, foot.Y + .04f * size), new(size * 1.1f, size * .13f), new(14, 49, 73, 103), 11);
                d.AddEllipseFilled(foot, new(size, size * .16f), rock, 9);
                d.AddLine(new(foot.X - size, foot.Y + size * .11f), new(foot.X + size, foot.Y + size * .11f),
                    new(175, 206, 206, 98), Max(.7f, size * .023f));
                int count = i % 7 == 0 ? 0 : 1 + (int)(Noise(i * 7 + side) * 3);
                for (int k = 0; k < count; k++)
                {
                    var p = cam.Project(x + side * (.52f * k - .41f), z);
                    float h = (.34f + Noise(i * 47 + k + side) * 1.49f) * size;
                    d.AddTriangleFilled(new(p.X - h * .15f, p.Y), new(p.X, p.Y + h * .56f),
                        new(p.X + h * .15f, p.Y), new(14, 45, 72, 92));
                    int tiers = h > 34 ? 8 : 4;
                    for (int layer = 0; layer < tiers; layer++)
                    {
                        float f = layer / (float)tiers;
                        float y = p.Y - h * (1 - f * .74f);
                        float r = h * (.067f + f * .186f) * (.71f + .31f * Noise(i + 10 * layer));
                        float b = y + h * (.22f + .47f / tiers);
                        d.AddTriangleFilled(new(p.X, y), new(p.X + r, b), new(p.X - r, b), tree);
                        d.AddTriangleFilled(new(p.X, y), new(p.X - side * r, b),
                            new(p.X - r * .27f * side, b - h * .052f), new(39, 78, 97));
                    }
                }
            }
        }
        for (int i = 0; i < _water.Length; i++)
        {
            var z = (Noise(96 + i * 5) * 15 + 48 - _distance) % 15 - 1.3f;
            var p = cam.Project(14 * Noise(i + 88) - 7, z);
            var r = cam.Bounds.Height / (2.8f + z);
            float pulse = .5f + .5f * Cos(Time * 2 + i);
            _water[i] = new(p, new(p.X + r * (.018f + .123f * pulse), p.Y + Max(.65f, r * .009f)), default, new(1,1),
                i % 2 == 0 ? new(129, 221, 233, (byte)(27 + pulse * 61)) : new(5, 42, 74, 96));
        }
        d.AddSprites(white, _water);
    }

    private void DrawRoute(UiDrawListBuilder d, RegattaCamera cam, UiTextureId white)
    {
        float h = cam.Bounds.Height;
        for (int i = GateCount - 1; i >= Max(0, _crossed - 1); i--)
        {
            float z = (i + 1) * Spacing - _distance;
            if (z < (cam.Chase ? -1.12f : -4) || z > (cam.Chase ? 31 : 12)) continue;
            bool active = i == _crossed;
            var center = Course[i] * 3;
            var a = cam.Project(center - GateHalfWidth * 3, z);
            var b = cam.Project(center + GateHalfWidth * 3, z);
            var span = b.X - a.X;
            var r = cam.Chase ? span * .075f : h * .026f;
            if (active && !cam.Chase && i + 1 < GateCount)
            {
                // Dotted sailing line follows the next pair of buoys.
                for (int j = 1; j < 15; j++)
                {
                    var t = j / 15f;
                    var x = center + (Course[i + 1] * 3 - center) * t * t * (3 - 2 * t);
                    d.AddCircleFilled(cam.Project(x, z + t * Spacing), Max(1, h * .003f), new(219, 255, 249, 120), white);
                }
            }
            if (active || i == GateCount - 1)
            {
                var light = i == GateCount - 1 ? new UiColor(255, 214, 118) : new UiColor(204, 252, 243);
                d.AddLine(a, b, new(91, 253, 224, 69), Max(2, r * .7f));
                for (int j = 0; j < 18; j++)
                {
                    var l = Mix(a, b, j / 18f);
                    var end = Mix(a, b, (j + .55f) / 18);
                    d.AddLine(l, end, light, Max(1, r * .18f));
                }
            }
            else d.AddLine(a, b, new(146, 225, 237, 80), Max(1, r * .127f));
            for (int side = -1; side <= 1; side += 2)
            {
                var p = side == -1 ? a : b;
                var color = side == -1 ? Amber : Mint;
                var shadow = side == -1 ? new UiColor(191, 84, 50) : new UiColor(28, 134, 129);
                float wave = .5f + .5f * Sin(i + Time * 3);
                var glow = new UiColor((color.Rgba & 0xffffff) | (uint)(active ? 128 : 69) << 24);
                Halo(d, white, p, (active ? 4.8f : 2.8f) * r, glow, new((color.Rgba & 0xffffff) | 0x32000000));
                d.AddEllipse(p, new(r * (1.44f + .48f * wave), r * (cam.Chase ? .51f : 1.15f)),
                    new(159, 237, 241, 121), 22, Max(.8f, r * .09f));
                if (cam.Chase)
                {
                    for (int j = 1; j < 16; j++)
                    {
                        var offset = r * .36f * Sin(j + 3.7f * Time);
                        var y = p.Y + .35f * r * j;
                        float half = r * (1 - j * .046f) * (.64f + .34f * Sin(j * 5 + Time));
                        d.AddLine(new(p.X + offset - half, y), new(p.X + offset + half, y),
                            new((color.Rgba & 0xffffff) | (uint)(156 - j * 9) << 24), Max(.85f, r * .15f));
                    }
                    continue;
                }
                d.AddCircleFilled(new(p.X + r * .18f, p.Y + r * .32f), r * 1.05f, new(8, 34, 67, 155), white);
                d.AddCircleFilled(p, r, shadow, white);
                d.AddCircleFilled(new(p.X, p.Y - r * .18f), r * .91f, color, white);
                d.AddCircle(p, r * .61f, new(255, 253, 214), 20, Max(1, r * .20f));
                d.AddLine(p, new(p.X, p.Y - r * 1.56f), Ink, Max(1, r * .19f));
                d.AddTriangleFilled(new(p.X, p.Y - r * 1.7f), new(p.X + side * r * 1.72f, p.Y - r * (1.5f - .36f * wave)),
                    new(p.X, p.Y - r * .83f), color);
            }
        }
    }

    private void DrawGates(UiImmediateContext ui, UiRect bounds, UiRect clip, RegattaCamera cam)
    {
        // The layer system supplies NDC for the clipped viewport. Convert to local meters
        // before applying the boat camera and crop the camera image, preserving its field of view.
        var crop = Matrix4x4.CreateScale(bounds.Width / clip.Width, bounds.Height / clip.Height, 1)
            * Matrix4x4.CreateTranslation((2 * (bounds.X - clip.X) + bounds.Width) / clip.Width - 1,
                (2 * (bounds.Y - clip.Y) + bounds.Height) / clip.Height - 1, 0);
        var local = Matrix4x4.CreateScale(clip.Width / 2, clip.Height / 2, 1)
            * Matrix4x4.CreateTranslation(clip.X + clip.Width / 2, clip.Y + clip.Height / 2, 0);
        for (int i = GateCount - 1; i >= Max(0, _crossed - 1); i--)
        {
            float z = (i + 1) * Spacing - _distance;
            if (z > 31 || z < -1.12f) continue;
            var model = Matrix4x4.CreateScale(.01f) * Matrix4x4.CreateTranslation(Course[i] * 3, 0, z);
            var layer = new UiLayer3D(local * model * cam.Projection * crop, WriteDepth: false) { Viewport = clip };
            if (ui.BeginLayer(_gates[i], new(false, 1, default) { Scene3D = layer, ContentVersion = 1 }))
            {
                var d = ui.GetWindowDrawList();
                var white = ui.WhiteTextureId;
                d.PushClipRect(new(-134, -104, 268, 124), false);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * GateHalfWidth * 300;
                    var light = side < 0 ? Amber : Mint;
                    var lower = side < 0 ? new UiColor(219, 81, 44) : new UiColor(20, 140, 136);
                    var pearl = new UiColor(251, 245, 213);
                    d.AddQuadFilled(new(x - 12, 0), new(x + 12, 0), new(x + 6, -32), new(x - 6, -32), lower);
                    d.AddQuadFilled(new(x - 3, 0), new(x + 12, 0), new(x + 6, -32), new(x - 2, -32), light);
                    d.AddRectFilled(new(x - 10, -15, 20, 6), pearl, white);
                    d.AddRectFilled(new(x - 13, -5, 26, 5), Ink, white);
                    d.AddRectFilled(new(x - 2, -78, 4, 46), Ink, white);
                    d.AddRectFilled(new(x - 1, -78, 2, 46), pearl, white);
                    d.AddRectFilled(new(x - 5, -39, 10, 10), light, white);
                    var edge = x + side * 29;
                    d.AddTriangleFilled(new(x, -75), new(edge, -68), new(x, -52), light);
                    d.AddTriangleFilled(new(x, -56), new(edge, -68), new(x, -52), lower);
                    d.AddTriangleFilled(new(x, -72), new(x + 11 * side, -67), new(x, -61), pearl);
                    d.AddCircleFilled(new(x, -81), 15, new((light.Rgba & 0xffffff) | 0x17000000), white);
                    d.AddCircleFilled(new(x, -81), 8, new((light.Rgba & 0xffffff) | 0x57000000), white);
                    d.AddCircleFilled(new(x, -81), 3.4f, pearl, white);
                }
                d.PopClipRect();
            }
            ui.EndLayer();
        }
    }

    private void DrawInstruments(UiDrawListBuilder d, RegattaCamera cam, UiTextureId white)
    {
        var h = cam.Bounds.Height;
        var s = Math.Clamp(Min(h / 460, cam.Bounds.Width / 660), .67f, 1.38f);
        var corner = new UiVector2(cam.Bounds.X + 14 * s, cam.Bounds.Y + 14 * s);
        UiVector2 P(float x, float y) => new(corner.X + s * x, corner.Y + s * y);
        var track = new UiRect(corner.X, corner.Y, 199 * s, 35 * s);
        var panel = new UiColor(5, 24, 49, 173);
        d.AddRectFilledRounded(track, panel, white, 17 * s, d.GetClipRect());
        var head = P(16, 8);
        d.AddLine(head, P(16, 25), new(210, 244, 244), 1.7f * s);
        for (int i = 0; i < 8; i++)
        {
            var p = P(17 + i % 4 * 3, 8 + i / 4 * 4);
            d.AddRectFilled(new(p.X, p.Y, 3 * s, 4 * s), (i + i / 4) % 2 == 1 ? Ink : new(238, 254, 247), white);
        }
        for (int i = 0; i < GateCount; i++)
        {
            var p = P(45 + i * 19.8f, 17);
            var result = _results[i] ? Mint : new UiColor(255, 118, 101);
            if (i >= _crossed)
            {
                d.AddCircle(p, (i == _crossed ? 6 : 4) * s, i == _crossed ? Amber : new(151, 182, 202), 16, 1.7f * s);
                if (i == _crossed) d.AddCircleFilled(p, 2 * s, Amber, white);
            }
            else
            {
                d.AddCircleFilled(p, 7.5f * s, result, white);
                var c = P(45 + i * 19.8f, 17);
                if (_results[i])
                {
                    d.AddLine(new(c.X - 4*s, c.Y), new(c.X - s, c.Y + 3*s), Ink, 2*s);
                    d.AddLine(new(c.X - s, c.Y + 3*s), new(c.X + 4*s, c.Y - 3*s), Ink, 2*s);
                }
                else
                {
                    d.AddLine(new(c.X - 3*s, c.Y - 3*s), new(c.X + 3*s, c.Y + 3*s), Ink, 2*s);
                    d.AddLine(new(c.X - 3*s, c.Y + 3*s), new(c.X + 3*s, c.Y - 3*s), Ink, 2*s);
                }
            }
        }
        if (Finished || cam.Bounds.Width < 312 * s) return;
        // Bearing to the next gate. The ring fills as the boat approaches it.
        var origin = new UiVector2(cam.Bounds.X + cam.Bounds.Width - 37 * s, cam.Bounds.Y + 37 * s);
        float gap = NextGateCenter - _position;
        float angle = Atan(gap * 2.85f);
        var color = Abs(gap) <= GateHalfWidth ? Mint : Amber;
        UiVector2 Bearing(float x, float y) =>
            new(origin.X + s * (x * Cos(angle) - y * Sin(angle)), origin.Y + s * (x * Sin(angle) + y * Cos(angle)));
        d.AddCircleFilled(origin, 23 * s, panel, white);
        d.AddCircle(origin, 18 * s, new(129, 174, 191, 141), 32, 1.5f * s);
        var progress = _distance / Spacing - _crossed;
        for (int i = 0; i < 36 * progress; i++)
        {
            float a = Tau * i / 36, b = Tau * (i + 1) / 36;
            d.AddLine(new(origin.X + 18*s*Sin(a), origin.Y - 18*s*Cos(a)),
                new(origin.X + 18*s*Sin(b), origin.Y - 18*s*Cos(b)), color, 2.5f*s);
        }
        d.AddTriangleFilled(Bearing(0, -12), Bearing(-8, 9), Bearing(0, 5), color);
        d.AddTriangleFilled(Bearing(0, -12), Bearing(8, 9), Bearing(0, 5), new(243, 249, 233));
    }
}
