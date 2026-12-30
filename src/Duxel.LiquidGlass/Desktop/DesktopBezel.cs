using Duxel.Core;

namespace Duxel.LiquidGlass;

// Continuous desktop corners in points. The shape is independent of the
// control's title, tint, screen origin and direction. Cache only the masks.
internal static class DesktopBezel
{
    private readonly record struct Corner(float RadiusX, float RadiusY, float PowerX, float PowerY,
        float Inset, float Slope, float Smooth, float DiagonalInset, float DiagonalSlope)
    {
        internal float Coverage(float x, float y, int scale)
        {
            // Distance to an asymmetric superellipse, along its unit normal.
            float u = MathF.Max(0, 1 - x / RadiusX), v = MathF.Max(0, 1 - y / RadiusY);
            float a = MathF.Pow(u, PowerX - 1), b = MathF.Pow(v, PowerY - 1);
            float dx = PowerX * a / RadiusX, dy = PowerY * b / RadiusY;
            float norm = dx * dx + dy * dy;
            if (norm == 0) return 1;
            float d = (u * a + v * b - 1) / MathF.Sqrt(norm);
            float diagonal = 2 * dx * dy / norm;
            // A diagonal edge crosses a longer part of a pixel. Keep the
            // antialiasing footprint in device pixels even on Retina.
            float distance = d * scale - Inset + diagonal * DiagonalInset;
            float t = Math.Clamp(.5f - distance * Slope * (1 + DiagonalSlope * diagonal), 0, 1);
            return t + Smooth * t * (1 - t) * (2 * t - 1);
        }
    }

    private static readonly Corner Check = new(8.01f, 8.01f, 3.3695f, 3.3695f,
        .024f, .725f, .23f, .146f, -.14f);
    private static readonly Corner Radio = new(8.0485f, 7.5f, 2.0495f, 1.6803f,
        -.177f, 1.198f, -.384f, -.22f, -.402f);
    private static readonly Corner Button = new(11.237f, 11.237f, 3.354f, 3.354f,
        .133f, .692f, -.227f, -.26f, .123f);

    private static readonly Corner Group = new(19.06f, 12.218f, 4.253f, 1.8735f,
        -.058f, .986f, -.333f, .266f, -.338f);
    private static readonly Corner FieldOuter = new(11.64383f, 11.64383f, 4.17134f, 4.17134f,
        .16611f, .66696f, -.44168f, .57854f, .56822f);
    private static readonly Corner FieldInner = new(11.22596f, 11.22596f, 4.35592f, 4.35592f,
        .15364f, .70820f, .43202f, .25631f, -.28935f);
    private static readonly Corner SearchOuter = new(20.867f, 12.218f, 4.159f, 1.689f,
        .024f, .908f, -.38f, .244f, -.106f);
    private static readonly Corner SearchInner = new(19.241f, 11.158f, 4.142f, 1.5894f,
        -.006f, .949f, -.098f, .06f, -.293f);

    private static readonly Corner Keyline = new(8.7723f, 7.803f, 2.7523f, 2.3524f,
        -.00692f, .9682f, -.0784f, .02575f, -.2299f);
    private static readonly Corner InactiveFace = new(8.1371f, 7.7301f, 2.7955f, 2.3087f,
        -.0324f, .9866f, .2839f, -.2114f, -.3172f);
    private static readonly Corner ProgressCap = new(4.478f, 4.438f, 1.519f, 1.742f,
        -.095f, 1.167f, .245f, -.50f, -.282f);
    private static readonly Corner Well = new(19.24f, 10.986f, 4.1826f, 1.6296f,
        -.021f, .8024f, -.1847f, .26f, -.173f);
    private static readonly Corner Thumb = new(18.89f, 9.983f, 4.7242f, 1.6475f,
        .128f, .758f, -.052f, .032f, .012f);

    private static readonly Corner Rail = new(7.9f, 3.736f, 5.507f, 1.7264f,
        .0188f, .9247f, .0486f, -.194f, -.0775f);
    private static readonly Corner SliderCap = new(10.647f, 7.668f, 3.2103f, 1.7755f,
        .106f, .778f, .052f, .229f, -.12f);

    // Focus covers three points outside and one inside the editing rect.
    // Both contours have continuous corners, with a wider cap for search.
    private static readonly Corner FieldFocusInner = new(8.37788f, 8.37788f, 3.97558f, 3.97558f,
        -.03297f, .92445f, .01231f, .68581f, .10711f);
    private static readonly Corner SearchFocusOuter = new(19.819f,14.785f,3.2485f,2.0538f,
        .0511f,.8271f,.2114f,.75f,-.0532f);
    private static readonly Corner SearchFocusInner = new(17.423f,11.608f,3.8937f,1.9669f,
        -.0103f,.9962f,-.1724f,.5286f,.4133f);

    // Each row stores a regular, accent and (where needed) highlight mask.
    // A two-point gutter protects neighbouring shapes under linear sampling.
    private const int Pitch = 58, Height = 320;
    private static readonly UiImageSource?[] Atlases = new UiImageSource?[4];

    internal static void Choice(UiControlContext c, UiRect box, UiColor fill, bool radio, bool accent, bool dark)
    {
        int y = radio ? 22 : 2;
        Draw(c, box, fill, y, 16, 16, accent ? 1 : 0);
        if (accent)
            Draw(c, box, dark ? new(255,255,255) : new(0,0,0), y, 16, 16, 2);
    }

    internal static void Command(UiControlContext c, UiRect box, UiColor fill, bool accent, bool enabled, bool popup = false)
    {
        if (box.Height != 24 || box.Width < 22)
        {
            c.Frame(box, fill, default, 6, 0);
            return;
        }
        if (popup) Draw(c, box, fill, 70, 24, 24, 1, 11);
        else Draw(c, box, fill, 42, 24, 24, accent ? enabled ? 1 : 2 : 0, 11);
    }

    internal static void Container(UiControlContext c, UiRect box, UiColor color)
    {
        if (box.Height < 24 || box.Width < 48)
        {
            c.Frame(box, color, default, 12, 0);
            return;
        }
        // Batch the two atlas caps together. Drawing the middle last keeps a
        // child's animated atlas images out of the group background batch.
        var top = box with { Height = 12 };
        Draw(c, top, color, 70, 50, 12, 0, 24);
        Draw(c, top with { Y = box.Y + box.Height - 12 }, color, 82, 50, 12, 0, 24);
        if (box.Height > 24)
            c.Frame(box with { Y = box.Y + 12, Height = box.Height - 24 }, color, default, 0, 0);
    }

    internal static void InactiveCommand(UiControlContext c, UiRect box, bool dark)
    {
        var fill = dark ? new UiColor(50,50,50) : new(240,240,240);
        if (box.Height != 24 || box.Width < 24)
        {
            c.Frame(Glass.MacInset(box,-1), fill, dark ? new(0,0,0,122) : new(0,0,0,54), 7, 1);
            return;
        }
        // The inactive keyline is darker along the two short sides.
        UiColor stroke = new(0,0,0,dark ? (byte)148 : (byte)67);
        Draw(c, Glass.MacInset(box,-1), stroke, 70, 28, 26, 2, 13);
        Draw(c, box, fill, 98, 26, 24, 2, 12);
    }

    // Snap the field once, then expand by the same number of physical pixels
    // on each side. Rounding each layer separately moves a corner by half a
    // pixel at 125% or 175% and makes the two end caps sample different texels.
    private static UiRect EditorRect(UiControlContext c, UiRect box, float outset = 0)
    {
        float scale = c.Immediate.ContentScale;
        float pad = MathF.Round(outset * scale);
        return new((MathF.Round(box.X * scale) - pad) / scale,
            (MathF.Round(box.Y * scale) - pad) / scale,
            (MathF.Round(box.Width * scale) + 2 * pad) / scale,
            (MathF.Round(box.Height * scale) + 2 * pad) / scale);
    }

    internal static void EditorFocus(UiControlContext c, UiRect bounds, MacPalette p, bool search)
    {
        var ring = EditorRect(c, bounds, 3);
        int cap = search ? 24 : 14;
        if (bounds.Height == 24 && ring.Width >= cap * 2)
            Draw(c, ring, p.EditorFocus, p.SystemBlue ? 254 : 288, cap * 2 + 2, 30, search ? 1 : 0, cap);
        else
            c.Frame(ring, default, p.EditorFocus, search ? ring.Height / 2 : 9, 4);
    }

    internal static void TextField(UiControlContext c, UiRect box, UiColor fill, UiColor border)
    {
        Draw(c, EditorRect(c, box, 1), border, 254, 30, 26, 2, 14);
        Draw(c, EditorRect(c, box), fill, 288, 30, 24, 2, 14);
    }

    internal static void Search(UiControlContext c, UiRect box, UiColor fill, UiColor border)
    {
        Draw(c, EditorRect(c, box, 1), border, 98, 54, 26, 0, 26);
        Draw(c, EditorRect(c, box), fill, 98, 52, 24, 1, 25);
    }

    // Ambient and contact shadows move with the thumb, independently of
    // the well. Composite after the well so the tint darkens under the thumb.
    internal static void SwitchTrack(UiControlContext c, UiRect box, UiColor fill, bool selected, bool dark)
    {
        int layer = !selected ? 0 : c.IsEnabled ? 1 : 2;
        Draw(c, box, fill, 128, 54, 24, layer);
        if (layer == 1) Draw(c, box, dark ? new(255,255,255) : new(0,0,0), 156, 54, 24, 0);
    }

    internal static void SwitchShadow(UiControlContext c, UiRect knob)
    {
        float scale = knob.Height / 20;
        var box = GlassLens.Center(knob, 84 * scale, 66 * scale);
        Draw(c, box with { Y = box.Y + 4 * scale }, new(0,0,0), 184, 84, 66, 0);
    }

    // The active end of the rail covers the tinted well twice, as it
    // does in the composited version. The center is opaque on both passes.
    internal static void SliderTrack(UiControlContext c, UiRect box, UiColor tint, bool accent = false)
    {
        if (box.Height != 6 || box.Width < 12)
        {
            c.Frame(box, tint, default, 3, 0);
            return;
        }
        Draw(c, box, tint, 242, 14, 6, 2, 6);
        if (accent) Draw(c, box, tint, 242, 14, 6, 2, 6);
    }

    internal static void SliderThumb(UiControlContext c, UiRect knob, UiColor tint, bool shadow)
    {
        if (shadow)
        {
            var box = GlassLens.Center(knob, 72, 54);
            Draw(c, box with { Y = box.Y + 4 }, new(0, 0, 0), 184, 72, 54, 0, offset : SliderShadowOffset);
        }
        Draw(c, knob, tint, 166, 20, 16, 2);
    }

    // The two shadow masks share one row spanning all three columns.
    private const int SliderShadowOffset = 88;

    internal static void Progress(UiControlContext c, UiRect bar, UiColor tint)
    {
        if (bar.Height == 8 && bar.Width >= 10)
            Draw(c, bar, tint, 156, 12, 8, 2, 5);
        else
            c.Frame(bar,tint,default,Math.Min(bar.Height,bar.Width)/2,0);
    }

    internal static void SwitchThumb(UiControlContext c, UiRect knob, UiColor tint) =>
        Draw(c, knob, tint, 156, 32, 20, 1);

    private static void Draw(UiControlContext c, UiRect box, UiColor tint, int row, int width, int height,
        int column, float cap = 0, int offset = 0)
    {
        var ui = c.Immediate;
        if (!c.IsPresentationPass || !ui.IsRectVisible(box)) return;
        int scale = Math.Clamp((int)MathF.Ceiling(ui.ContentScale), 1, Atlases.Length);
        ref var slot = ref Atlases[scale - 1];
        var atlas = Volatile.Read(ref slot);
        if (atlas is null)
        {
            var created = Rasterize(scale);
            atlas = Interlocked.CompareExchange(ref slot, created, null) ?? created;
        }
        ui.PaintControlImage(atlas, new((column * Pitch + 2 + offset) * scale, row * scale, width * scale, height * scale),
            box, ui.ContentScale, cap, cap, tint);
    }

    // Mac regular text fields have a flatter focus contour than the keyline.
    // Interpolate the measured outline in points from the diagonal into the
    // straight edge. Only the antialiasing footprint is in device pixels.
    private static float FieldFocusCoverage(float depth, float along, int scale)
    {
        float t = along - 3.5f;
        float inset = t switch
        {
            <= 0 => 5.50682f - along,
            < 2 => Hermite(t * .5f, 2.00682f, .77470f, -2, -1.0538f),
            < 4 => Hermite((t - 2) * .5f, .77470f, .26426f, -1.0538f, -.36318f),
            < 8 => Hermite((t - 4) * .25f, .26426f, 0, -.72636f, 0),
            _ => 0
        };
        float shoulder = MathF.Max(0, 1 - MathF.Abs(along - 5.5f));
        shoulder *= shoulder;
        float distance = (depth - inset) * scale - .14528f * shoulder;
        float slope = float.Lerp(.6961f, 1, Math.Clamp((along - 5.5f) / 1.01565f, 0, 1)) - .07191f * shoulder;
        float coverage = Math.Clamp(.5f + distance * slope, 0, 1);
        // A faint inner wash smooths the transition from the rim to the solid band.
        float wash = Math.Clamp(.5f + (distance - 1.46519f) * 5.4836f
            + 1.89f * Math.Clamp(7 - along, 0, 1) + .5617f * Math.Clamp(along - 7.5f, 0, 1), 0, 1);
        float fringe = MathF.Min(1, 8 * (1 - coverage)) * Math.Clamp(9 - along, 0, 1);
        return float.Lerp(coverage, wash, (6 + 1.5f * fringe) / 255);

        static float Hermite(float t, float start, float end, float fromSlope, float toSlope) =>
            (1 - t) * (1 - t) * ((1 + 2 * t) * start + t * fromSlope) +
            t * t * ((3 - 2 * t) * end + (t - 1) * toSlope);
    }

    private static UiImageSource Rasterize(int scale)
    {
        int pitch = Pitch * scale, width = pitch * 3, height = Height * scale;
        var rgba = new byte[width * height * 4];
        Band(Check, 2, 16, 16, false);
        Band(Radio, 22, 16, 16, false);
        Band(Button, 42, 24, 24, true);
        Single(Group, 70, 50, 24, 0);
        Single(Button, 70, 24, 24, 1);
        Single(SearchOuter, 98, 54, 26, 0);
        Single(SearchInner, 98, 52, 24, 1);
        Band(Well, 128, 54, 24, false);
        Single(Thumb, 156, 32, 20, 1);
        Single(Keyline, 70, 28, 26, 2);
        Single(InactiveFace, 98, 26, 24, 2);
        Single(ProgressCap, 156, 12, 8, 2);
        Single(SliderCap, 166, 20, 16, 2);
        ThumbShadow(184, 84, 66, slider : false);
        ThumbShadow(184, 72, 54, slider : true);
        Single(Rail, 242, 14, 6, 2);
        Single(FieldOuter, 254, 30, 26, 2);
        Single(FieldInner, 288, 30, 24, 2);
        Focus(FieldFocusInner, 30, 0, search: false);
        Focus(SearchFocusInner, 50, 1, search: true);
        return new(new(width, height, rgba));

        void Focus(Corner inner, int w, int column, bool search)
        {
            for (int i = 0; i < 30 * scale; i++)
            for (int j = 0; j < w * scale; j++)
            {
                float x = MathF.Min(j + .5f, w * scale - j - .5f) / scale;
                float y = MathF.Min(i + .5f, 30 * scale - i - .5f) / scale;
                float depth = MathF.Min(x, y), along = MathF.Max(x, y);
                float hole = depth >= 4 ? inner.Coverage(x - 4, y - 4, scale) : 0;
                // Finish the curve at the pixel-aligned edge. A fractional
                // alpha on the stretched center would tint the entire line.
                if (!search && depth >= 4)
                    hole = float.Lerp(hole, 1, Math.Clamp((along - 10.5f) / 1.5f, 0, 1));
                int at = ((i + 254 * scale) * width + j + 2 * scale + column * pitch) * 4;
                float outer = search ? SearchFocusOuter.Coverage(x, y, scale)
                    : FieldFocusCoverage(depth, along, scale);
                float coverage = outer * (1 - hole);
                // Keep custom accents and high-contrast colors unmodified.
                Mask(at + 34 * width * scale * 4, coverage);
                Mask(at, coverage);
                // The system blue is slightly cooler over the keyline.
                float center = Math.Clamp(depth - 2, -1.5f, 1.5f);
                float red = MathF.Round(240 + 14 * Math.Clamp(1.5f - depth, 0, 1));
                float green = MathF.Round(253 - 1.3f * center * center);
                if (!search && along < 11.5f)
                {
                    // Blend the softer, cooler corner back into the straight stroke.
                    float amount = rgba[at + 3] / 255f;
                    float solid = Math.Clamp((rgba[at + 3] - 252) * .5f, 0, 1);
                    float weight = MathF.Min(1, (11.5f - along) / 1.3f);
                    float inside = Math.Clamp(depth - 2.5f, 0, 1) * Math.Clamp(along - 5.5f, 0, 1);
                    red = float.Lerp(red, float.Lerp(250 + amount * (72 * amount - 78), 240, solid), weight);
                    float rim = MathF.Min(255, 258 - amount * (3 + 4 * amount));
                    green = float.Lerp(green, float.Lerp(rim, 253 - 2 * inside, solid), weight);
                }
                rgba[at] = (byte)MathF.Round(red);
                rgba[at + 1] = (byte)MathF.Round(green);
            }
        }

        void Single(Corner curve, int row, int w, int h, int column)
        {
            for (int i = 0; i < h * scale; i++)
            for (int j = 0; j < w * scale; j++)
            {
                float x = MathF.Min(j + .5f, w * scale - j - .5f) / scale;
                float y = MathF.Min(i + .5f, h * scale - i - .5f) / scale;
                float a = curve.Coverage(x, y, scale);
                if (curve == FieldOuter || curve == FieldInner)
                    a = float.Lerp(a, 1, Math.Clamp(MathF.Max(x, y) - 10.5f, 0, 1));
                if (curve == Keyline)
                    a *= 1 - .3765f * MathF.Pow(MathF.Max(0, 13 - y) / 12, 1.113f);
                if (curve == Button) a += a * (1 - a) * (-.33f + 1.18f * a);
                if (curve == Group && (x >= 18 || y >= 12)) a = 1;
                if (curve == Rail && x >= 5) a = 1;
                int at = ((i + row * scale) * width + j + 2 * scale + column * pitch) * 4;
                Mask(at, a);
            }
        }

        void Band(Corner curve, int row, int w, int h, bool button)
        {
            for (int i = 0; i < h * scale; i++)
            for (int j = 0; j < w * scale; j++)
            {
                float x = MathF.Min(j + .5f, w * scale - j - .5f) / scale;
                float y = MathF.Min(i + .5f, h * scale - i - .5f) / scale;
                float a = curve.Coverage(x, y, scale);
                // The accent is applied over the same footprint as the
                // underlying well. A thin neutral edge softens the tint.
                // The caps become straight at the center of a switch.
                if (curve == Well) a = float.Lerp(a, 1, Math.Clamp((x - 15.5f) * .5f, 0, 1));
                float edge = a * (1 - a), solid = a + edge;
                float rim = button ? 0 : edge * .059f;
                int at = ((i + row * scale) * width + j + 2 * scale) * 4;
                if (curve == Well)
                {
                    Mask(at, a + edge * (-.26f + 1.14f * a));
                    Mask(at + pitch * 4, (solid - rim) / (1 - rim));
                    Mask(at + pitch * 8, a + edge * (.20f + .67f * a));
                    Mask(at + 28 * width * scale * 4, rim);
                    continue;
                }
                float shoulder = button ? .01f + .395f * a
                    : curve == Check ? .05f + .46f * a + .06f * (x - y) / (x + y)
                    : MathF.Min(.48f, .46f - 3.3f * a + 4.9f * a * a);
                Mask(at, a + edge * shoulder);
                Mask(at + pitch * 4, (solid - rim) / (1 - rim));
                Mask(at + pitch * 8, button ? a + edge * (.35f + .4f * a) : rim);
            }
        }

        void ThumbShadow(int row, int w, int h, bool slider)
        {
            int left = (2 + (slider ? SliderShadowOffset : 0)) * scale;
            float halfStraight = slider ? 2 : 6;
            float radius = slider ? 8 : 10.25f;
            for (int i = 0; i < h * scale; i++)
            for (int j = 0; j < w * scale; j++)
            {
                float x = (j + .5f) / scale - w / 2f;
                float y = (i + .5f) / scale - h / 2f + 4;
                float dx = MathF.Max(MathF.Abs(x) - halfStraight, 0), dy = y - 1;
                float ambient = slider
                    ? Interval(x, 10, 12) * Interval(y - 3, 8, 12)
                    : Interval(x, 16.33f, 11.19f) * Interval(y - 3.54f, 13.24f, 11.19f);
                float contact = Normal((radius - MathF.Sqrt(dx * dx + dy * dy)) / 1.97f);
                int at = ((i + row * scale) * width + j + left) * 4;
                Mask(at, slider ? .09f * (ambient + contact) : .0605f * ambient + .0797f * contact);
            }
        }

        static float Interval(float x, float half, float sigma) =>
            Normal((half + x) / sigma) + Normal((half - x) / sigma) - 1;

        static float Normal(float distance)
        {
            // Fast normal CDF for the two separable shadow axes.
            return .5f + .5f * MathF.Tanh(.7978846f * distance * (1 + .044715f * distance * distance));
        }

        void Mask(int offset, float coverage)
        {
            rgba[offset] = rgba[offset + 1] = rgba[offset + 2] = 255;
            rgba[offset + 3] = (byte)MathF.Round(255 * Math.Clamp(coverage, 0, 1));
        }
    }
}
