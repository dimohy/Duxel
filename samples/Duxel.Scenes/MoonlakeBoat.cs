using System.Numerics;
using Duxel.Core;
using static System.MathF;
using static Duxel.Scenes.MoonlakeLandscape;

namespace Duxel.Scenes;

public sealed partial class MoonlakeRegatta
{
    // Use the same camera for the retained gate planes and all projected hull, bank and wake vertices.
    // Coordinates are relative to the boat's current distance. Y increases toward the water.
    private readonly struct RegattaCamera
    {
        internal readonly UiRect Bounds;
        internal readonly bool Chase;
        internal readonly Matrix4x4 Projection;
        internal RegattaCamera(UiRect bounds, bool chase, float position, float velocity)
        {
            Bounds = bounds;
            Chase = chase;
            const float field = .96f;
            float pitch = (1 - 2 * Horizon / 842) * Tan(field * .5f);
            var eye = new Vector3(position * 2.78f - .11f * Math.Clamp(velocity, -1, 1), -1.207f, -2.82f);
            Projection = Matrix4x4.CreateLookAt(eye, eye + new Vector3(0, pitch, 1), -Vector3.UnitY)
                * Matrix4x4.CreatePerspectiveFieldOfView(field, bounds.Width / bounds.Height, .1f, 45)
                * Matrix4x4.CreateScale(1, -1, 1);
        }

        internal UiVector2 Screen(float x, float y) => new(Bounds.X + x * Bounds.Width, Bounds.Y + y * Bounds.Height);

        internal UiVector2 Project(float x, float z, float y = 0)
        {
            if (!Chase) return Screen(.5f + x * (.393f / 3), .76f - z * .068f + y * .084f);
            var p = Vector4.Transform(new Vector4(x, y, z, 1), Projection);
            return Screen(.5f + .5f * p.X / p.W, .5f + .5f * p.Y / p.W);
        }
    }

    private static UiVector2 Mix(UiVector2 a, UiVector2 b, float t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private static void Halo(UiDrawListBuilder draw, UiTextureId white, UiVector2 p, float r, UiColor hot, UiColor mid)
    {
        if (r < 1) return;
        draw.AddRectFilledRadialGradient(new(p.X - r, p.Y - r, 2 * r, 2 * r),
            new(p, r, hot, mid, new(mid.Rgba & 0x00ffffff), .38f), white, draw.GetClipRect());
    }

    private void DrawWake(UiDrawListBuilder d, RegattaCamera cam, UiTextureId white)
    {
        var h = cam.Bounds.Height;
        var center = cam.Project(_position * 3, 0);
        var shadow = h * (cam.Chase ? .068f : .046f);
        d.AddEllipseFilled(center, new(shadow, shadow * (cam.Chase ? .5f : 1.8f)), new(4, 19, 49, 137));
        for (int side = -1; side <= 1; side += 2)
        {
            UiVector2 lastEdge = default, lastInside = default;
            var length = cam.Chase ? 1.44f : 3.85f;
            for (int i = 0; i <= 32; i++)
            {
                var f = i / 32f;
                var z = .015f + length * f;
                var x = Trail(z / Speed) * 3;
                var width = .078f + Sqrt(f) * (cam.Chase ? .64f : .78f);
                var foam = .021f * Sin(28 * f - 12 * Time);
                var edge = cam.Project(x + side * (width + foam), -z);
                var inside = cam.Project(x + side * width * .48f, -z);
                if (i > 0)
                {
                    d.AddQuadFilled(lastInside, lastEdge, edge, inside, new(94, 223, 232, (byte)(107 * (1 - f))));
                    d.AddLine(lastEdge, edge, new(213, 255, 248, (byte)(230 * (1 - f))), Max(1, h * .0042f * (1 - f)));
                    d.AddLine(lastInside, inside, new(110, 224, 232, (byte)(164 * (1 - f))), Max(1, h * .0023f));
                }
                lastEdge = edge;
                lastInside = inside;
            }
            for (int i = 0; i < 96; i++)
            {
                var t = (Noise(14 * i + side) + Time * (cam.Chase ? 2.1f : .73f)) % 1;
                var z = t * length + .1f;
                var x = Trail(z / Speed) * 3 + side * (.045f + (.19f + .61f * Noise(116 + i)) * Sqrt(t));
                var p = cam.Project(x, -z, -.08f * Sin(t * PI) * Noise(i + 173));
                var r = Max(.5f, h * (.001f + .004f * Noise(i + 25)) * (1 - t));
                d.AddRectFilled(new(p.X, p.Y, 1.25f * r, r), new(207, 255, 254, (byte)(216 * (1 - t))), white);
            }
        }

        // Spray breaks at the bow. Its initial direction follows the turn, then droplets fall back.
        for (int i = 0; i < 56; i++)
        {
            var side = i % 2 == 0 ? -1 : 1;
            float t = (Noise(i * 5 + 132) + Time * 3.1f) % 1;
            float x = Trail(t * .19f) * 3 + side * (.129f + (.131f + Noise(775 + i) * .19f) * t);
            float y = -.38f * (t - t * t) * (.4f + Noise(77 + i) + Min(.8f, Abs(_velocity) * .42f));
            var p = cam.Project(x, .081f - t * .73f, y);
            var size = h * (.003f + Noise(i + 187) * .0036f) * (1 - .72f * t);
            d.AddEllipseFilled(p, new(size * .77f, size), new(211, 251, 253, (byte)(201 * (1 - t))), 5);
        }
        if (_flash <= 0) return;
        float age = 1 - _flash / .45f;
        var tint = _hit ? new UiColor(255, 229, 139) : new UiColor(255, 114, 99);
        var ring = cam.Project(Course[_crossed - 1] * 3, _crossed * Spacing - _distance);
        var radius = h * (.05f + .18f * age);
        d.AddEllipse(ring, new(radius, radius * .39f), new UiColor((tint.Rgba & 0xffffff) | (uint)(185 * (1 - age)) << 24), 48, 1.8f);
        for (int i = 0; i < 32; i++)
        {
            float angle = i * 2.4f;
            var p = new UiVector2(ring.X + radius * Cos(angle), ring.Y + radius * .49f * Sin(angle) -
                h * .17f * Sin(PI * age) * Noise(i + 7));
            d.AddCircleFilled(p, Max(.55f, h * .004f * (1 - age)), tint, white);
        }
    }

    private void DrawBoat(UiDrawListBuilder d, RegattaCamera cam, UiTextureId white)
    {
        var yaw = Atan(_velocity * .68f) * .73f;
        float roll = .037f * Sin(3.15f * Time) + yaw * .23f;
        float bob = .014f * Sin(3.5f * Time);
        float sheet = .37f + .028f * Sin(5 * Time) - .046f * yaw;
        var transform = Matrix4x4.CreateRotationZ(roll) * Matrix4x4.CreateRotationX(.025f * Cos(Time * 3.5f))
            * Matrix4x4.CreateRotationY(yaw);
        var origin = cam.Project(_position * 3, 0);
        float h = cam.Bounds.Height;
        float stroke = Max(.76f, h / 427);

        UiVector2 V(float x, float y, float z)
        {
            var p = Vector3.Transform(new(x, y, z), transform);
            if (cam.Chase) return cam.Project(_position * 3 + p.X, p.Z, p.Y + bob);
            // The chart is orthographic. Preserve the hull proportions on ultrawide windows.
            return new(origin.X + h * .184f * p.X, origin.Y + h * .184f * (-.88f * p.Z + .475f * (p.Y + bob)));
        }

        var navy = new UiColor(17, 36, 62);
        var brass = new UiColor(255, 191, 80);
        var canvas = new UiColor(255, 241, 207);
        var hull = new UiColor(21, 103, 127);
        // Tapered hull, transom, gunwales and recessed cockpit.
        ReadOnlySpan<float> stations = [.51f, .28f, -.06f, -.29f, -.405f];
        ReadOnlySpan<float> widths = [.003f, .109f, .157f, .142f, .115f];
        for (int i = 1; i < stations.Length; i++)
        {
            var z0 = stations[i - 1];
            var z1 = stations[i];
            var top0 = -.088f - Max(0, z0) * .084f;
            var top1 = -.088f - Max(0, z1) * .084f;
            float a = widths[i - 1], b = widths[i];
            for (int side = -1; side <= 1; side += 2)
            {
                d.AddQuadFilled(V(side * a, top0, z0), V(side * b, top1, z1), V(side * b * .79f, .023f, z1),
                    V(side * a * .79f, .023f, z0), side == 1 ? hull : navy);
                d.AddLine(V(side * a, top0, z0), V(side * b, top1, z1), canvas, stroke * 2);
            }
            d.AddQuadFilled(V(-a, top0, z0), V(a, top0, z0), V(b, top1, z1), V(-b, top1, z1), i == 1 ? canvas : new(189, 110, 63));
        }
        d.AddQuadFilled(V(-.115f,-.088f,-.405f), V(.115f,-.088f,-.405f), V(.091f,.023f,-.405f), V(-.091f,.023f,-.405f), hull);
        d.AddLine(V(-.111f,-.075f,-.408f), V(.111f,-.075f,-.408f), brass, stroke * 2);
        d.AddQuadFilled(V(-.088f,-.093f,.12f), V(.088f,-.093f,.12f), V(.09f,-.093f,-.31f), V(-.09f,-.093f,-.31f), navy);
        for (int i = 0; i < 3; i++)
        {
            float z = .07f - .153f * i;
            d.AddLine(V(-.099f,-.103f,z), V(.099f,-.103f,z), new(212, 142, 85), 2.8f * stroke);
        }
        d.AddLine(V(0,-.09f,.03f), V(0,-.19f,.03f), navy, 3 * stroke);
        d.AddLine(V(0,-.19f,.03f), V(0,-.95f,.03f), canvas, 1.65f * stroke);
        d.AddLine(V(0,-.84f,.03f), V(0,-.143f,.49f), new(242, 224, 197, 195), stroke);
        d.AddLine(V(0,-.84f,.03f), V(-.101f,-.12f,-.37f), new(201, 205, 203, 188), stroke);

        // The head is fixed to the mast. A gust moves the clew and bows the cloth between seams.
        UiVector2 Sail(float t, float s, bool jib)
        {
            float fullness = Sin(PI * s) * t * (.05f + .017f * Cos(8 * Time + 2 * s));
            if (jib)
                return V((sheet - .065f) * t * s + fullness, -.79f + t * (.63f - .045f * s),
                    .045f + t * (cam.Chase ? .41f - .49f * s : .49f - .66f * s));
            return V(-sheet * t * s - fullness, -.904f + t * (.676f - .053f * s), .03f - t * (.016f + .318f * s));
        }
        for (int sail = 0; sail < 2; sail++)
        {
            bool jib = sail == 0;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f, b = (i + 1) / 8f;
                for (int j = 0; j < 4; j++)
                {
                    float s = j / 4f, t = (j + 1) / 4f;
                    var color = (jib, i) switch
                    {
                        (true, 4 or 5) => new UiColor(255, 236, 177),
                        (true, _) => new(250, 112, 70),
                        (false, 0 or 1 or 6) => new(239, 77, 59),
                        (false, 7) => new(249, 150, 58),
                        _ => canvas
                    };
                    var p0 = Sail(a, s, jib);
                    var p1 = Sail(a, t, jib);
                    var p2 = Sail(b, t, jib);
                    var p3 = Sail(b, s, jib);
                    d.AddQuadFilled(p0, p1, p2, p3, color);
                    if (j is 0 or 3) d.AddQuadFilled(p0, p1, p2, p3, new(117, 45, 64, (byte)(j == 0 ? 54 : 28)));
                    if (i % 2 == 1) d.AddLine(p2, p3, new(128, 46, 54, 66), stroke * .56f);
                }
            }
            d.AddLine(Sail(0, 1, jib), Sail(1, 1, jib), new(255, 215, 144), stroke);
            d.AddLine(Sail(1, 1, jib), Sail(1, 0, jib), navy, stroke);
        }
        var badge = Sail(.535f, .51f, false);
        d.AddCircleFilled(badge, h * (cam.Chase ? .013f : .008f), hull, white);
        d.AddCircleFilled(new(badge.X + .004f*h, badge.Y - .004f*h), h * (cam.Chase ? .0105f : .0066f), canvas, white);
        d.AddTriangleFilled(V(0,-.96f,.03f), V(.173f,-.941f + .034f * Sin(12 * Time),-.04f), V(0,-.889f,.03f), new(255, 92, 70));
        Halo(d, white, V(0,-.94f,.03f), h * .018f, new(255, 249, 164, 236), new(255, 209, 136, 64));
    }
}
