using Duxel.Core;
using static System.MathF;

namespace Duxel.Scenes;

// All distances are in the same units on both axes, including on a wide Gallery page.
// The panorama and chase camera look across the same mountains and lantern-lit shore.
internal readonly struct MoonlakeLandscape(UiDrawListBuilder draw, UiTextureId white, float scale, float width)
{
    internal const float Horizon = 332;
    private float Moon => width * .652f;
    private float Beacon => width * .243f;
    private float Detail => Math.Clamp(width / 930, .56f, 1.16f);

    internal static float Noise(int seed)
    {
        var bits = unchecked((uint)seed * 747796405u + 2891336453u);
        bits = ((bits >> (int)((bits >> 28) + 4)) ^ bits) * 277803737u;
        return ((bits >> 22) ^ bits) / (float)uint.MaxValue;
    }

    private UiVector2 P(float x, float y) => new(x * scale, y * scale);
    private UiRect R(float x, float y, float w, float h) => new(x * scale, y * scale, w * scale, h * scale);
    private void Rect(float x, float y, float w, float h, UiColor color) =>
        draw.AddRectFilled(R(x, y, w, h), color, white);
    private void Band(float y, float bottom, UiColor topColor, UiColor bottomColor) =>
        draw.AddRectFilledMultiColor(R(-110, y, width + 220, bottom - y), topColor, topColor, bottomColor, bottomColor);
    private void Circle(float x, float y, float radius, UiColor color) =>
        draw.AddCircleFilled(P(x, y), radius * scale, color, white);
    private void Oval(float x, float y, float rx, float ry, UiColor color) =>
        draw.AddEllipseFilled(P(x, y), P(rx, ry), color);
    private void Tri(float x1, float y1, float x2, float y2, float x3, float y3, UiColor color) =>
        draw.AddTriangleFilled(P(x1, y1), P(x2, y2), P(x3, y3), color, white);
    private void Quad(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4, UiColor color) =>
        draw.AddQuadFilled(P(x1, y1), P(x2, y2), P(x3, y3), P(x4, y4), color, white);
    private void Line(float x1, float y1, float x2, float y2, UiColor color, float thickness = 1) =>
        draw.AddLine(P(x1, y1), P(x2, y2), color, Max(.55f, thickness * scale));

    private void Glow(float x, float y, float r, UiColor hot, UiColor middle)
    {
        var radius = r * scale;
        draw.AddRectFilledRadialGradient(R(x - r, y - r, r * 2, r * 2),
            new(P(x, y), radius, hot, middle, new(middle.Rgba & 0xffffff), .42f), white, draw.GetClipRect());
    }

    internal void Sky()
    {
        // Civil twilight fades to a warm strip behind the more distant peaks.
        Band(-12, 103, new(8, 15, 47), new(30, 55, 104));
        Band(103, 184, new(30, 55, 104), new(101, 102, 163));
        Band(184, 255, new(101, 102, 163), new(222, 129, 155));
        Band(255, 348, new(222, 129, 155), new(255, 205, 147));
        var stars = Math.Clamp((int)(width * .34f), 200, 960);
        for (int i = 0; i < stars; i++)
        {
            float x = Noise(i * 5) * (width + 40) - 20, y = Noise(i * 5 + 1) * 211;
            float power = Noise(1000 + i), r = .42f + 1.15f * Pow(power, 6);
            byte alpha = (byte)((62 + 173 * power) * (1 - y / 290));
            Rect(x, y, r, r, new(219, 233, 255, alpha));
            if (i % 37 != 2) continue;
            Glow(x, y, 7, new(133, 201, 255, 92), new(132, 194, 255, 20));
            Line(x - 2, y, x + 2, y, new(214, 240, 255, 160));
            Line(x, y - 3, x, y + 3, new(214, 240, 255, 160));
        }

        float radius = 48 * Detail;
        const float cy = 132;
        Glow(Moon, cy, radius * 4.9f, new(255, 210, 154, 160), new(251, 146, 168, 70));
        Glow(Moon, cy, radius * 1.74f, new(255, 242, 195, 220), new(255, 217, 165, 105));
        Circle(Moon, cy, radius, new(255, 234, 189));
        Circle(Moon - .09f * radius, cy - .07f * radius, radius * .87f, new(255, 246, 206, 210));
        for (int i = 0; i < 37; i++)
        {
            var angle = Noise(i + 84) * Tau;
            var d = Sqrt(Noise(i + 190)) * radius * .83f;
            Circle(Moon + d * Cos(angle), cy + d * Sin(angle), radius * (.018f + .117f * Noise(i + 88)),
                new(233, 163, 115, (byte)(8 + 35 * Noise(i + 59))));
        }
        // Thin, irregular lenticular clouds. Their undersides catch the last peach light.
        for (int i = 0; i < 24; i++)
        {
            float x = Noise(104 + i * 11) * width, y = 124 + Noise(229 + i * 9) * 133;
            float size = 17 + Noise(i + 120) * 98;
            if (Abs(x - Moon) < radius + size && y < cy + radius * .43f) continue;
            for (int j = 0; j < 4; j++)
            {
                float k = Noise(203 + i * 7 + j);
                float l = x - size * k, r = x + size * (.3f + Noise(459 + i + j));
                float h = 1 + (4 - j) * k * 1.5f;
                float b = y + j * 2;
                Quad(l, b, x - size * .16f, b - h, r, b - 1, x + size * .26f, b + 1,
                    new(255, 199, 185, (byte)(15 + 36 * k)));
            }
        }
    }

    internal void Peaks()
    {
        // Successive ridges overlap. On each face a broken snow line follows the actual ridge.
        Peak(.44f, 202, .31f, .23f, 52, false);
        Peak(.775f, 221, .21f, .27f, 45, false);
        Peak(.57f, 248, .16f, .22f, 81, false);
        Peak(.04f, 139, .4f, .32f, 67, true);
        Peak(.275f, 104, .27f, .262f, 28, true);
        Peak(.414f, 195, .185f, .177f, 17, true);
        Peak(.941f, 122, .23f, .42f, 11, true);
        Peak(.824f, 199, .17f, .21f, 41, true);
        Band(182, 338, new(239, 135, 178, 0), new(255, 169, 153, 143));
    }

    private void Peak(float fraction, float top, float left, float right, int seed, bool near)
    {
        float x = fraction * width;
        var lit = x < Moon ? 1 : -1;
        float foot = x - lit * width * .047f;
        const float baseY = 360;
        for (int side = -1; side <= 1; side += 2)
        {
            bool light = side == lit;
            float span = side * (side < 0 ? left : right) * width;
            float lastX = x, lastY = top, lastSnow = .225f;
            var face = near
                ? (light ? new UiColor(116, 118, 175) : new(50, 67, 127))
                : (light ? new UiColor(176, 136, 174) : new(121, 109, 167));
            var sun = light ? new UiColor(255, 207, 177) : new UiColor(153, 163, 213);
            const int slices = 32;
            for (int i = 1; i <= slices; i++)
            {
                var t = i / (float)slices;
                float px = x + span * t;
                float py = top + (baseY - top) * t + Sin(t * PI) *
                    ((Noise(seed * 31 + side * i) - .55f) * 26 + 10 * Sin(seed + 19 * t) + 6 * Sin(37 * t));
                Tri(lastX, lastY, px, py, foot, baseY, face);
                var n = Noise(side * i + seed + 63);
                float ribX = foot + (px - foot) * (.16f + .42f * n);
                float ribY = baseY + (py - baseY) * (.08f + .35f * n);
                Tri(lastX, lastY, px, py, ribX, ribY,
                    n > .5f ? new(255, 180, 192, (byte)(n * 48)) : new(16, 40, 95, (byte)(n * 112)));
                if (i % 3 == 1)
                    Tri(lastX, lastY, ribX, ribY, foot, baseY, new(28, 43, 97, (byte)(n * 58)));
                float snow = Max(0, (.46f - t) * (.07f + .58f * Noise(seed * 17 + side * i)));
                if (t < .51f && near)
                {
                    var ax = lastX + (foot - lastX) * lastSnow;
                    var ay = lastY + (baseY - lastY) * lastSnow;
                    var bx = px + (foot - px) * snow;
                    var by = py + (baseY - py) * snow;
                    Quad(lastX, lastY, px, py, bx, by, ax, ay, sun);
                    if (i % 3 != 0)
                        Tri(lastX, lastY, ax, ay, bx, by, light ? new(236, 140, 152, 160) : new(64, 84, 158, 134));
                }
                lastX = px;
                lastY = py;
                lastSnow = snow;
            }
        }
    }

    internal void Foothills()
    {
        for (int layer = 0; layer < 3; layer++)
        {
            var shade = layer switch { 0 => new UiColor(73, 76, 138), 1 => new(41, 70, 115), _ => new(23, 60, 91) };
            float previous = Horizon;
            float dx = (width + 180) / 192;
            for (int i = 0; i <= 192; i++)
            {
                float x = -90 + dx * i, edge = Min(1, Abs(x / width - .61f) * 2.25f);
                float altitude = (112 - layer * 34) * edge + (2 - layer) * 14 +
                    (9 + 14 * edge) * Sin(x * .012f + layer * 3) + 7 * Sin(x * .023f + layer) + Noise(i + 133) * 5;
                float y = Min(331, Horizon - altitude);
                if (i != 0) Quad(x - dx, previous, x, y, x, 348, x - dx, 348, shade);
                if (layer != 0 && y < 316)
                {
                    float h = (2 + Noise(612 + i) * 12) * (layer == 1 ? .5f : 1);
                    Tri(x - dx, previous + 3, x - dx * .66f, previous - h, x, y + 3, shade);
                    Tri(x - dx, previous + 3, x - dx * .34f, y - h * .6f, x, y + 3, shade);
                }
                previous = y;
            }
            Band(213 + layer * 28, 336, new(149, 151, 209, 0), new(191, 153, 199, (byte)(126 - 34 * layer)));
        }
    }

    internal void Shore()
    {
        var forest = new UiColor(14, 43, 68);
        var rock = new UiColor(19, 39, 65);
        Rect(-90, 328, width + 180, 14, new(51, 74, 109));
        for (int i = 0; i < 162; i++)
        {
            float x = (width + 180) * (i / 161f) - 90;
            float h = 5 + 14 * Noise(i + 6);
            if (x < width * .347f || x > width * .79f)
            {
                if (Abs(x - Beacon) > 24 && (x < Beacon || x > Beacon + 66))
                    Pine(x, 336, h * (2.5f + 1.5f * Noise(i + 8)), forest, i, false);
            }
            else if (i % 13 < 8)
            {
                Rect(x, 329 - h * .5f, h * .7f, h * .55f, new(42, 60, 100));
                Rect(x + 1, 329 - h * .3f, 2.6f, 2, new(255, 204, 129));
            }
        }
        Oval(Beacon - width * .117f, 334, width * .218f, 17, rock);
        Oval(Beacon, 317, 61 * Detail, 12, rock);
        Oval(width, 331, width * .24f, 9, forest);
        var roof = new UiColor(107, 54, 70);
        var lamp = new UiColor(255, 221, 130);
        float k = Detail, b = Beacon, y = 311, top = y - 57 * k;

        // The lighthouse has a shaded side, painted bands and a glazed lantern room.
        Glow(b, top - 7 * k, 55 * k, new(255, 197, 83, 123), new(255, 149, 83, 25));
        Quad(b - 11 * k, y, b - 6 * k, top, b + 6 * k, top, b + 11 * k, y, new(255, 202, 165));
        for (int i = 0; i < 2; i++)
        {
            float yy = top + (8 + i * 24) * k, r = (7 + i * 2) * k;
            Quad(b - r, yy, b + r, yy, b + r + k, yy + 12 * k, b - r - k, yy + 12 * k, new(191, 71, 81));
        }
        Quad(b - 11 * k, y, b - 6 * k, top, b + 1 * k, top, b + 3 * k, y, new(25, 39, 76, 152));
        Rect(b - 2 * k, y - 11 * k, 5 * k, 11 * k, rock);
        Rect(b + 2 * k, y - 30 * k, 2 * k, 4 * k, lamp);
        Rect(b - 10 * k, top - 2 * k, 20 * k, 4 * k, rock);
        Rect(b - 6 * k, top - 14 * k, 12 * k, 12 * k, rock);
        Rect(b - 4 * k, top - 12 * k, 8 * k, 9 * k, lamp);
        Tri(b - 10 * k, top - 13 * k, b, top - 22 * k, b + 10 * k, top - 13 * k, roof);
        Line(b, top - 22 * k, b, top - 27 * k, rock, 1.4f);
        Circle(b, top - 27 * k, k * 1.25f, lamp);
        for (int i = 0; i < 3; i++)
        {
            float x = b + k * (24 + 17 * i), bottom = 316 + 5 * i;
            Rect(x - 11 * k, bottom - 9 * k, 22 * k, 10 * k, new(76, 50, 71));
            Tri(x - 14 * k, bottom - 8 * k, x, bottom - 17 * k, x + 14 * k, bottom - 8 * k, roof);
            for (int j = 0; j < 3; j++) Rect(x + (j * 6 - 7) * k, bottom - 7 * k, 2.7f * k, 4 * k, lamp);
        }
        for (int i = 0; i < 10; i++) Pine(b - (19 + i * 5) * k, 313, (8 + 35 * Noise(i + 42)) * k, rock, i, false);
        for (int i = 0; i < 5; i++)
        {
            float x = b + (50 + i * 14) * k;
            Rect(x, 324, 2, 11, forest);
            Rect(x, 324, 15 * k, 3, forest);
            if (i % 2 == 0) Circle(x + 1, 322, 1.3f, lamp);
        }
    }

    private void Pine(float x, float bottom, float height, UiColor color, int seed, bool detailed)
    {
        var tiers = detailed ? 15 : 5;
        float w = height * (.124f + .084f * Noise(seed + 411));
        Rect(x - height * .013f, bottom - height * .87f, height * .026f, height * .88f, color);
        for (int i = 0; i < tiers; i++)
        {
            float f = i / (float)tiers;
            float y = bottom - height * (1 - .82f * f);
            float branch = w * (.19f + .81f * f) * (.73f + Noise(i + seed * 3) * .33f);
            float tip = y + height * (detailed ? .135f : .31f);
            Tri(x, y, x + branch, tip, x - branch, tip - .022f * height, color);
            if (!detailed) continue;
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = x + branch * side;
                Tri(x, y + .065f * height, edge, tip - .041f * height, edge + side * w * .22f, tip + .014f * height, color);
                Tri(x, y + .045f * height, edge, tip - .042f * height, x + .7f * branch * side, tip - .054f * height,
                    new(53, 124, 139, 59));
            }
        }
    }

    internal void Lake(float height)
    {
        Band(Horizon, Horizon + 24, new(210, 151, 165), new(107, 116, 159));
        Band(Horizon + 24, Horizon + 92, new(107, 116, 159), new(31, 82, 120));
        Band(Horizon + 92, height + 10, new(31, 82, 120), new(5, 25, 50));
        // Reflections are compressed vertically. Broken edges leave a light channel under the moon.
        for (int i = 0; i < 220; i++)
        {
            float x = width * i / 220, d = Min(1, Abs(x - Moon) / width * 3);
            float h = 8 + d * (73 + 22 * Sin(18 * x / width) + Noise(i + 39) * 18);
            var rect = R(x, Horizon, width / 220 + .18f, h);
            var top = d > .79f ? new UiColor(31, 61, 100, 219) : new(73, 85, 142, (byte)(196 * d));
            draw.AddRectFilledMultiColor(rect, top, top, new(39, 82, 130, 0), new(39, 82, 130, 0));
        }
        for (int i = 0; i < 260; i++)
        {
            float x = Noise(310 + i * 7) * width;
            float y = Horizon + 1 + 98 * Pow(Noise(124 + i * 7), 2);
            float l = (2 + 36 * Noise(i + 8)) * (1 + .009f * (y - Horizon));
            Rect(x, y, l, .55f + (y - Horizon) * .013f, i % 2 == 0 ? new(243, 157, 156, 44) : new(20, 50, 80, 57));
        }
        draw.PushClipRect(R(0, Horizon, width, height - Horizon));
        Glow(Moon, Horizon + 4, 135 * Detail, new(255, 218, 148, 117), new(247, 145, 98, 39));
        draw.PopClipRect();
    }

    internal void Reflection(float seconds, UiSprite[] glints, float height, float scroll, float parallax)
    {
        float depth = height - Horizon;
        float beaconX = Beacon + parallax;
        var beam = .5f + .5f * Sin(seconds * .93f);
        float lampY = 311 - 64 * Detail;
        var beamEnd = beaconX + (170 + beam * 132) * Detail;
        Quad(beaconX, lampY, beamEnd, lampY - 12 + 23 * beam, beamEnd, lampY + 14 + 23 * beam, beaconX, lampY + 3,
            new(255, 214, 136, (byte)(10 + 19 * beam)));
        Glow(beaconX, lampY, 17 + 13 * beam, new(255, 249, 189, 236), new(255, 165, 78, 72));
        Circle(beaconX, lampY, 2.6f * Detail, new(255, 254, 225));

        for (int i = 0; i < glints.Length; i++)
        {
            bool moon = i < 194, tower = !moon && i < 247;
            float t = Noise(4 * i + 82);
            float pulse = .5f + .5f * Sin(seconds * (1.9f + t) + i * 5);
            float d = (Noise(435 + i * 3) + (moon || tower ? 0 : scroll * .062f)) % 1;
            float y = Horizon + 1 + depth * d * d * (tower ? .54f : 1);
            float x = moon || tower
                ? (moon ? Moon : beaconX + 7) + (t - .5f) * (28 + 130 * d) * Detail * (moon ? 1f : .57f)
                : t * (width + 96) - 48;
            float light = (1 - Abs(t * 2 - 1) * .84f) * (1 - .7f * d);
            x += (1 + d * 6) * Sin(seconds * .83f + i);
            float length = (1.7f + 23 * pulse) * (.45f + d);
            var color = moon ? new UiColor(255, 220, 158, (byte)((106 + 141 * pulse) * light))
                : tower ? new(255, 168, 64, (byte)((140 + 114 * pulse) * light))
                : new(109, 206, 232, (byte)((20 + 42 * pulse) * d));
            glints[i] = new(P(x - length * .5f, y), P(x + length * .5f, y + .55f + d * 1.65f), default, new(1, 1), color);
        }
        draw.AddSprites(white, glints);
        if (height < 600) Sailboat(seconds);

        var streak = (seconds + 3) % 12;
        if (streak is > 0 and < 1.4f)
        {
            var tx = width * .58f - streak * 139;
            float ty = 5 + streak * 61;
            var alpha = Sin(PI * streak / 1.4f);
            for (int i = 0; i < 9; i++)
                Line(tx + 8 * i, ty - 3.5f * i, tx + 8 * (i + 1), ty - 3.5f * (i + 1),
                    new(206, 245, 255, (byte)(209 * alpha * (1 - i / 9f))), 1.7f);
            Circle(tx, ty, 1.9f, new(245, 248, 255, (byte)(253 * alpha)));
        }
    }

    private void Sailboat(float seconds)
    {
        float k = Detail, x = width * (.504f + .097f * Sin(seconds * .07f));
        float y = 387 + 1.7f * Sin(seconds * 1.25f), lean = Sin(seconds * 1.25f + 2) * k * 1.9f;
        var hull = new UiColor(25, 36, 70);
        Oval(x, y + 4 * k, 24 * k, 1.6f, new(239, 182, 131, 124));
        for (var i = 0; i < 14; i++)
        {
            float t = i / 14f;
            float d = 2.8f * Sin(2 * seconds + i);
            Rect(x + (d - 11 * (1 - t)) * k, y + (7 + t * 36) * k, 21 * (1 - t) * k, 1,
                new(245, 190, 132, (byte)(109 * (1 - t))));
        }
        Quad(x - 20 * k, y - 3 * k, x + 16 * k, y - 3 * k, x + 12 * k, y + 3 * k, x - 14 * k, y + 3 * k, hull);
        float top = y - 49 * k;
        Line(x, y, x + lean, top, hull, 1.8f);
        Tri(x - 1, y - 7 * k, x + lean - 1, top + 9 * k, x - 15 * k, y - 7 * k, new(255, 216, 164));
        Tri(x + 1, y - 6 * k, x + lean + 1, top + 4 * k, x + 17 * k, y - 9 * k, new(245, 170, 125));
        Tri(x + lean + 2, top + 10 * k, x + 14 * k, y - 10 * k, x + 5 * k, y - 7 * k, new(255, 210, 142, 164));
        Tri(x + lean, top, x + lean + 9 * k, top + 2, x + lean, top + 4, new(247, 86, 64));
        Glow(x + 5, y - 2, 7, new(255, 247, 137, 201), new(255, 209, 96, 52));
    }

    internal void Foreground()
    {
        var dark = new UiColor(6, 22, 41);
        // Receding headlands frame the opening, leaving the central channel unobstructed.
        for (int side = -1; side <= 1; side += 2)
        {
            float origin = side < 0 ? 0 : width;
            float extent = width * (side < 0 ? .176f : .214f);
            var treeColor = new UiColor(12, 43, 63);
            for (int i = 0; i < 27; i++)
            {
                float f = i / 26f;
                float x = origin - side * f * extent;
                Pine(x, 398 + (1 - f) * 31, (1.13f - f) * (58 + 91 * Noise(i + 173)), treeColor, i * 5, false);
            }
            Quad(origin, 401, origin - side * extent, 395, origin - side * extent, 401, origin, 452, treeColor);
            Rect(origin - (side < 0 ? 0 : extent), 400, extent, 2, new(138, 163, 183, 118));
            for (int i = 0; i < 14; i++)
            {
                float f = i / 13f, x = origin - side * extent * f;
                Tri(x - 8, 398, x + 8, 398, x, 412 + (1 - f) * 60, new(23, 56, 76, 100));
            }
        }
        // Pier and hanging storm lantern.
        float px = width * .345f;
        float k = Detail;
        for (int i = 0; i < 13; i++)
        {
            float t = i / 13f, next = (i + 1) / 13f;
            float y = 462 + 128 * t * t, end = 462 + 128 * next * next;
            float x = px - t * t * 134 * k, r = (47 + t * t * 99) * k;
            float xx = px - next * next * 134 * k, rr = (47 + next * next * 99) * k;
            Quad(x - r, y, x + r, y, xx + rr, end, xx - rr, end, dark);
            Quad(x - r, y, x + r, y, xx + rr, end - 1, xx - rr, end - 1, i % 3 == 1 ? new(64, 60, 83) : new(51, 52, 76));
            Line(x - r, y, x + r, y, new(249, 154, 104, (byte)(100 - 6 * i)));
        }
        for (int side = -1; side <= 1; side += 2)
        {
            float x = px + side * 48 * k;
            Rect(x - 4, 451, 8, 28, dark);
            Oval(x, 451, 4, 1.6f, new(182, 120, 107));
            Rect(x - 3, 480, 6, 27, new(11, 31, 51, 97));
        }
        for (int i = 1; i <= 2; i++)
        {
            float t = i * .36f;
            float x = px + (48 - t * 35) * k;
            float y = 451 + 128 * t;
            Rect(x - 5, y, 10, 32, dark);
            Oval(x, y, 5, 2, new(170, 105, 98));
            draw.AddBezierQuadratic(P(x, y + 5), P(x + 3 * k, y + 12), P(x + 12.6f * k, y - 41),
                new(22, 30, 49), 2.2f * scale);
        }
        var pole = px - 47 * k;
        Rect(pole - 3, 384, 6, 70, dark);
        Rect(pole, 387, 32 * k, 4, dark);
        Line(pole, 407, pole + 15 * k, 390, dark, 3);
        float lamp = pole + 25 * k;
        Line(lamp, 389, lamp, 402, dark, 2);
        Glow(lamp, 413, 53, new(255, 192, 77, 132), new(255, 138, 72, 40));
        Tri(lamp - 9, 407, lamp, 400, lamp + 9, 407, dark);
        Rect(lamp - 7, 407, 14, 17, dark);
        Rect(lamp - 5, 407, 10, 13, new(255, 190, 77));
        Rect(lamp - 2, 408, 4, 11, new(255, 247, 166));
        Glow(lamp - 6, 467, 54, new(255, 168, 91, 107), new(223, 113, 49, 28));

        for (int side = -1; side <= 1; side += 2)
        {
            float origin = side < 0 ? 0 : width;
            float extent = width * (side < 0 ? .136f : .215f);
            for (int i = 0; i < 12; i++)
            {
                float f = i / 11f;
                float x = origin - side * (f * (extent + 60) - 60);
                Pine(x, 565, Max(70, (1.22f - f) * (288 + 195 * Noise(i * 4 + side))), dark, i, true);
            }
            Oval(origin, 594, extent * 1.62f, 84, dark);
            for (int i = 0; i < 91; i++)
            {
                float f = Noise(i + 44), x = origin - side * f * extent * 1.35f;
                float y = 522 + 32 * f;
                float wind = (Noise(i + 32) - .5f) * 26;
                Tri(x - 3, y + 6, x + wind, y - 16 - 28 * Noise(i * 3), x + 3, y + 6, dark);
            }
        }
    }

    internal void Fireflies(float seconds)
    {
        for (int i = 0; i < 47; i++)
        {
            float edge = Noise(i * 5 + 41) * width * .29f;
            float x = (i % 2 == 0 ? edge : width - edge) + 13 * Sin(seconds * .62f + i * 3);
            float y = 374 + 183 * Noise(i + 71) + 8 * Sin(seconds * .87f + i);
            float glow = .5f + .5f * Sin(seconds * 1.23f + i * 2);
            Circle(x, y, 4 + glow * 3, new(228, 247, 117, (byte)(29 * glow)));
            Circle(x, y, 2 + glow, new(255, 232, 127, (byte)(52 * glow)));
            Circle(x, y, 1.15f + .58f * glow, new(255, 255, 177, (byte)(24 + 229 * glow)));
        }
    }
}
