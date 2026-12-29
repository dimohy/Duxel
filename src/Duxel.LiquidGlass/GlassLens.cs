using System.Numerics;
using Duxel.Core;

namespace Duxel.LiquidGlass;

internal readonly record struct GlassDrop(UiVector2 Center, float Radius, float Softness);
internal readonly record struct GlassNeck(UiRect Panel, float Radius, float Softness, float Anchor, float Reach);
internal readonly record struct GlassLight(UiVector2 Origin, float Intensity, float Glow = 0, float Reach = 0, float Halo = 0, float CompositedTint = 0);

// Spatial values in the reference control's design units. Unlike a button,
// a thumb has a resting material and a different lens while held.
internal readonly record struct GlassThumbOptics(float Rest, float Scale,
    float Refract, float AtRest, bool Segment = false, bool FadeRim = false);

/// <summary>The optical layer is submitted at its actual position in the UI command stream.</summary>
internal static partial class GlassLens
{
    internal static readonly Lazy<UiBackdropFilterProgram> Shader = new(() =>
        UiBackdropFilterProgram.Load(ReadSpirV,
            static () => File.ReadAllText("/.duxel/Duxel.LiquidGlass.backdrop.glsl") + "\n" +
                File.ReadAllText("/.duxel/Duxel.LiquidGlass.glass.glsl"),
            static () => File.ReadAllText("/.duxel/Duxel.LiquidGlass.glass.wgsl"), static () => ReadMetal("glass")));

    internal static string ReadMetal(string name)
    {
        using var source = typeof(GlassLens).Assembly.GetManifestResourceStream($"Duxel.LiquidGlass.{name}.metal")
            ?? throw new InvalidOperationException($"Missing Liquid Glass shader '{name}'.");
        using var reader = new StreamReader(source);
        return reader.ReadToEnd();
    }

    internal static readonly UiColor Black = new(24, 24, 28);
    internal static readonly UiColor White = new(255, 255, 255);
    internal static readonly UiColor Blue = new(0, 122, 255);

    internal static bool Dark(UiColor color) =>
        0.2126 * (color.Rgba & 255) + 0.7152 * (color.Rgba >> 8 & 255) + 0.0722 * (color.Rgba >> 16 & 255) < 129;
    internal static UiColor? Pigment(UiControlContext c, GlassAppearance style) =>
        Dark(c.Theme.WindowBg) ? style.DarkColor ?? style.Color : style.Color;
    internal static UiColor Ink(UiControlContext c, GlassAppearance style) =>
        c.Theme.ForcedColors?.HighlightText ?? style.Foreground ??
        (Dark(Pigment(c, style) ?? (style.Material == GlassMaterial.Tinted ? Blue : c.Theme.WindowBg)) ? White : Black);
    // Refraction dispersion is nonnegative. Only an opaque, labelled button
    // supplies a negative ceiling instead. Fully frosted thumbs can also be
    // opaque but still carry their own dispersion during the transition.
    private static float ContentCeiling(UiColor body, UiColor? ink)
    {
        if (ink is not { } color || Dark(color))
            return 0;
        var rgb = Channels(body);
        // Keep the hue of the unlit pigment even at the peak of a flash. The
        // small margin below the 4.5:1 white-on-colour limit covers rounding.
        float luminance = .2126f * Linear(rgb.X) + .7152f * Linear(rgb.Y) + .0722f * Linear(rgb.Z);
        return luminance <= .178f ? 1 : MathF.Sqrt(.178f / luminance);

        static float Linear(float x) => x <= .04045f ? x / 12.92f : MathF.Pow((x + .055f) / 1.055f, 2.4f);
    }

    internal static UiColor Opacity(UiColor color, float factor) =>
        new((color.Rgba & 0xffffff) | ((uint)Math.Clamp(MathF.Round((color.Rgba >> 24) * factor), 0, 255) << 24));
    internal static UiColor Mix(UiColor a, UiColor b, float factor)
    {
        return SpringTint(a,b,Math.Clamp(factor,0,1));
    }
    // Spring displacement can go past the destination. Only the resulting
    // color channels have a hard limit, not the animated displacement.
    internal static UiColor SpringTint(UiColor a, UiColor b, float displacement)
    {
        var v = Vector4.Clamp(Vector4.Lerp(Channels(a), Channels(b), displacement), Vector4.Zero, Vector4.One);
        v = v * 255 + new Vector4(.5f);
        return new((byte)v.X, (byte)v.Y, (byte)v.Z, (byte)v.W);
    }

    private static Vector4 Channels(UiColor color) =>
        new Vector4(color.Rgba & 255, color.Rgba >> 8 & 255, color.Rgba >> 16 & 255, color.Rgba >> 24) / 255;
    internal static UiRect Expand(UiRect r, float pad) => new(r.X - pad, r.Y - pad, r.Width + 2 * pad, r.Height + 2 * pad);
    internal static UiRect Center(UiRect r, float width, float height) =>
        new(r.X + (r.Width - width) * .5f, r.Y + (r.Height - height) * .5f, width, height);
    internal static UiRect Move(UiRect r, float x, float y) => r with { X = r.X + x, Y = r.Y + y };
    internal static UiVector2 Mid(UiRect r) => new(r.X + r.Width * .5f, r.Y + r.Height * .5f);
    internal static bool Contains(UiRect r, UiVector2 p) =>
        p.X >= r.X && p.X < r.X + r.Width && p.Y >= r.Y && p.Y < r.Y + r.Height;
    internal static UiRect Join(UiRect a, UiRect b)
    {
        float x = MathF.Min(a.X, b.X), y = MathF.Min(a.Y, b.Y);
        return new(x, y, MathF.Max(a.X + a.Width, b.X + b.Width) - x, MathF.Max(a.Y + a.Height, b.Y + b.Height) - y);
    }

    internal static void Draw(UiControlContext c, UiRect bounds, GlassAppearance style,
        float pressure = 0, float opacity = 1, GlassLight light = default,
        ReadOnlySpan<GlassDrop> drops = default, GlassNeck neck = default,
        float restHeight = 0, Vector4? corners = null, float? radius = null, UiColor? color = null, float? tint = null,
        float? magnification = null, float? refraction = null, float contentShift = 0, bool mirror = false, bool cohesive = false, GlassThumbOptics thumb = default, UiColor? ink = null)
    {
        if (!c.IsPresentationPass || opacity <= .001f || bounds.Width < .1f || bounds.Height < .1f)
            return;
        float half = MathF.Min(bounds.Width, bounds.Height) * .5f;
        float r = Math.Clamp(radius ?? style.Radius ?? half, 0, half);
        if (c.Theme.ForcedColors is { } forced)
        {
            c.Frame(bounds, forced.Highlight, forced.HighlightText, r, 1);
            if (neck.Panel.Width > 0)
                c.Frame(neck.Panel, forced.Highlight, forced.HighlightText, neck.Radius, 1);
            foreach (var drop in drops)
                c.Circle(drop.Center, drop.Radius, forced.Highlight);
            return;
        }

        var center = Mid(bounds);
        float press = Math.Clamp(pressure, 0, 1);
        bool radial = style.Bend == GlassBend.Radial;
        bool bezel = style.Bend == GlassBend.Bezel;
        var optics = style.Optics ?? (bezel ? GlassOptics.Default : null);
        float unit = MathF.Max(1, restHeight > 0 ? restHeight : bounds.Height) / 120;
        bool tinted = style.Material == GlassMaterial.Tinted;
        var dark = Dark(c.Theme.WindowBg);
        var body = color ?? Pigment(c, style) ?? (tinted ? Blue : dark ? new UiColor(0, 0, 0) : White);
        float cover = tinted ? 1 : tint ?? (dark ? optics?.DarkTint : null) ?? style.Tint;
        float shadowY = unit * (11 + 11 * press) * style.ShadowOffset;
        float softness = unit * (20.4f + 13.6f * press) * Math.Max(.05f, style.ShadowSoftness);
        if (thumb.Scale > 0)
        {
            softness *= thumb.Scale;
            shadowY *= thumb.Scale;
        }
        var area = bounds;
        if (neck.Panel.Width > 0 && neck.Panel.Height > 0)
            area = Join(area, neck.Panel);
        if (drops.Length > 4)
            throw new ArgumentOutOfRangeException(nameof(drops));
        // Three optional vectors share unused droplet slots. Input and search can
        // have four droplets but never join another lens, leaving the peer slots free.
        int extra = optics is null ? 0 : drops.Length <= 1 ? 7 : 20;
        if (cohesive && extra == 20)
            throw new InvalidOperationException("A joined lens with custom optics can contain one droplet.");
        Span<Vector4> fields = stackalloc Vector4[cohesive ? GlassCohesion.Capacity : Math.Max(20, extra + 3)];
        fields.Clear();
        for (int i = 0; i < drops.Length; ++i)
        {
            var drop = drops[i];
            if (drop.Radius <= 0)
                continue;
            fields[6 + i] = new(drop.Center.X - center.X, drop.Center.Y - center.Y, drop.Radius, drop.Softness);
            area = Join(area, Expand(new(drop.Center.X, drop.Center.Y, 0, 0), drop.Radius));
        }
        float fringe = MathF.Ceiling(MathF.Max(2, light.Halo > 0 ? 56 * unit : softness * 1.5f));
        area = Expand(area, fringe) with
        {
            Height = area.Height + 2 * fringe + MathF.Ceiling(1.6f * shadowY)
        };
        var clip = UiImmediateContext.IntersectRect(c.ClipRect, area);
        if (clip.Width <= 0 || clip.Height <= 0)
            return;

        fields[0] = new(center.X - area.X, center.Y - area.Y, bounds.Width * .5f, bounds.Height * .5f);
        fields[1] = corners.HasValue ? Vector4.Clamp(corners.Value, Vector4.Zero, new(half)) : new(r);
        fields[2] = Channels(body) with
        {
            W = cover
        };
        fields[3] = new(unit, press, Math.Clamp(opacity, 0, 1), drops.Length);
        if (neck.Panel.Width > 0)
        {
            var m = Mid(neck.Panel);
            fields[4] = new(m.X - center.X, m.Y - center.Y, neck.Panel.Width * .5f, neck.Panel.Height * .5f);
            fields[5] = new(MathF.Min(neck.Radius, MathF.Min(neck.Panel.Width, neck.Panel.Height) * .5f),
                neck.Softness, neck.Anchor - center.X, neck.Reach);
        }
        float bevel = MathF.Max(2 * unit, MathF.Min(unit * (50.4f + 11.6f * press), 1.2f * r));
        float bend = refraction ?? style.RefractionScale;
        float width = !bezel ? 0 : style.BendDepth is { } depth ? depth * half : Math.Min(36, .6f * half);
        fields[10] = new(bevel * (optics?.Bevel ?? 1),
            bezel ? .5f * width * bend : unit * (44 - 7 * press) * bend,
            width > 0 ? optics!.Zoom : magnification ?? style.Magnify, style.Blur);
        fields[11] = new(.12f * (.55f + .45f * press) * style.Shadow, softness, shadowY, style.CommandBezel ? -1-light.CompositedTint : style.ShadowFlush ? 1 : 0);
        fields[12] = new(style.Light, style.FrostMix, style.FrostEdge, style.Saturation);
        fields[13] = Channels((dark ? style.DarkBorder : null) ?? style.Border ?? default);
        // Positive = radial scale, negative = bezel width in layout units, zero = edge.
        fields[14] = new(style.BorderWidth, Math.Max(.05f, optics?.RimWidth ?? 1),
            radial ? .065f * bend : -width, contentShift);
        float lx = light.Origin.X - center.X, ly = light.Origin.Y - center.Y;
        fields[15] = new(lx, ly, light.Reach, light.Glow);
        fields[16] = new((radial ? 1 : .35f) * (bezel ? 1 : style.BendDepth ?? 1),
            width > 0 ? optics!.RimShine : style.BendCurve, tinted ? -ContentCeiling(body, ink) : style.ColorSpread, .1f);
        if (thumb.Scale > 0)
        {
            if (thumb.FadeRim)
            {
                fields[13].W *= press;
                fields[14].X *= press;
            }
            float clear = thumb.Segment ? press : 1 - cover;
            float centerBlur = 4 - 3.65f * clear;
            float rimBlur = 4 - 1.8f * clear;
            float thumbWidth = .42f * thumb.Rest;
            float thumbBend = thumb.AtRest + (thumb.Refract - thumb.AtRest) * press;
            fields[10] = new(unit * (thumbWidth + (62 * thumb.Scale - thumbWidth) * press),
                unit * thumbBend * (.06f + .94f * clear), style.Magnify * press, centerBlur);
            fields[11].X *= clear;
            fields[12].Z = rimBlur / centerBlur;
            fields[16].Z = style.ColorSpread * clear;
            if (thumb.Segment)
                fields[10].Z = .12f * press;
            else
            {
                fields[12].X *= clear;
                // A negative value selects the white centre and cool grey edge
                // of the thumb, including its intermediate frosted states.
                fields[16].W = -1;
            }
        }
        fields[17] = new(lx, ly, Math.Clamp(MathF.Max(bounds.Width, bounds.Height) * .9f, 36, 180),
            style.PointerLight ? light.Intensity * (dark ? .16f : .3f) : 0);
        float reach = (optics?.Mirror > 0 || mirror) && cover < 1
            ? Math.Clamp(unit * 66, 24, 96) : 0;
        fields[18] = Channels(c.Theme.WindowBg) with
        {
            W = reach
        };
        fields[19].X = light.Halo;
        fields[19].Z = (style.RimLight ?? style.Light) * (optics?.Rim ?? 1);
        if (thumb.Scale > 0 && !thumb.Segment)
            fields[19].Z *= .04f + .96f * (1 - cover);
        fields[19].W = style.OutlineShade;
        var fallback = Opacity(Mix(c.Theme.WindowBg, body, cover), opacity);
        float blur = fields[10].W * MathF.Max(1, fields[12].Z);
        float margin = MathF.Max(blur * 4 + unit * 12, reach * 1.7f);
        float maxBlur = MathF.Max(blur, reach * .25f);
        if (optics is not null)
        {
            var outline = (dark ? optics.DarkOutline : null) ?? optics.Outline;
            // The shader reserves the leading four vectors for the host.
            fields[19].W = -(extra + 4);
            fields[16].W = optics.OutlineWidth;
            fields[extra] = Channels(outline ?? default);
            fields[extra + 1] = new(optics.Fresnel, optics.Inner, optics.Reflection, optics.Caustic);
            fields[extra + 2] = new(optics.Mirror, LightAngle(c, style, optics, center),
                optics.ClearBlur, optics.ClearBlurEdge);
            if (width > 0)
            {
                float zoomOut = Math.Max(0, 1 / optics.Zoom - 1) * Math.Max(bounds.Width, bounds.Height) * .5f;
                float spread = Math.Abs(fields[10].Y) * style.ColorSpread * .2f;
                float outward = Math.Max(0, -fields[10].Y) + spread;
                maxBlur = Math.Max(maxBlur, spread / 3);
                margin = Math.Max(margin, zoomOut + outward + blur * 2 + 2);
            }
        }
        if (!bezel && (blur == 0 || style.FrostMix < 1))
        {
            float scale = radial ? 1 : optics is null ? 4.594793f // 2 ^ 2.2
                : MathF.Pow(2, Math.Min(6, Math.Max(optics.ClearBlur, optics.ClearBlurEdge)));
            maxBlur = Math.Max(maxBlur, scale * unit / 2.27f);
        }
        var draw = c.Immediate.BackdropFilter(area, Shader.Value, fields, fallback, r, margin, bounds,
            maximumBlur: cover < 1 ? maxBlur : 0);
        if (cohesive && draw != null)
            GlassCohesion.Join(c, bounds, draw);
    }

    private static float LightAngle(UiControlContext c, GlassAppearance style, GlassOptics optics, UiVector2 center)
    {
        const float off = 10; // outside [-pi, pi]
        if (!optics.CursorLight || style.ReducedMotion || c.HostPrefersReducedMotion || c.Immediate.IsTouchContact)
            return off;
        var p = c.Immediate.GetMousePos();
        if (p.X < 0 || p.Y < 0)
            return off;
        float x = p.X - center.X, y = p.Y - center.Y;
        return x * x + y * y > .25f
            ? MathF.Round(MathF.Atan2(y, x) * (360 / MathF.PI)) * (MathF.PI / 360) : off;
    }
}
