using Duxel.Core;

namespace Duxel.LiquidGlass;

// A desktop painter may defer blending until presentation. The input is
// ordinary Duxel geometry, text masks and colors. No AppKit view or
// captured artwork is involved. Keep the portable bezel in the command
// list for offscreen, clipped, projected and occluded content.
internal static class DesktopLayers
{
    internal static bool Supports(UiControlContext c, MacPalette p) => c.IsPresentationPass &&
        !p.UsesAppKit && !p.Contrast && !p.Opaque && c.Immediate.SystemAppearance.CompositesLayers;

    private static UiColor Shade(MacPalette p, byte alpha) => p.Dark
        ? new(255, 255, 255, alpha) : new(0, 0, 0, alpha);

    private static UiPaintLayer Base(UiRect b, MacPalette p, bool primary, float opacity)
    {
        var fill = new UiPaintLayer(b, primary ? p.Accent : Shade(p, 12), 6, Opacity: opacity);
        return new(b, primary ? p.Accent : Shade(p, 255), 6, fill,
            Opacity: opacity, FillAlpha: primary ? .75f : .03f);
    }

    private static UiPaintLayer Well(UiRect b, float radius, MacPalette p, bool selected, bool accent,
        float opacity, UiPaintLayer? below = null)
    {
        if (accent) below = new(b, p.Accent, radius, below, Opacity: opacity);
        var fill = new UiPaintLayer(b, Shade(p, 25), radius, below, Opacity: opacity);
        if (!selected) return fill;
        return accent ? new(b, p.Accent, radius, fill, Opacity: opacity, FillAlpha: .75f)
            : new(b, Shade(p, 12), radius, fill, Opacity: opacity);
    }

    private static UiPaintLayer ContactShadow(UiRect b, UiPaintLayer below, float lift, float spread = 0) =>
        new(b,default,b.Height/2,below,ShadowRadius: 12,ShadowY: 3,
            ShadowOpacity: .1f*(1-lift),ShadowSpread: -spread);

    private const int SwitchWidth = 50, SwitchHeight = 31;
    private const float SwitchCapOffset = 9.69f;

    // A glass thumb reflects the light most strongly on the nearly horizontal
    // faces. Sample a continuous capsule in points. The normal, reflection and
    // transmission are independent of the track color and the screen position.
    private class ThumbMasks
    {
        private static readonly Lazy<SwitchMasks> Switch1x = new(() => new(1));
        private static readonly Lazy<SwitchMasks> Switch2x = new(() => new(2));
        private static readonly Lazy<SliderMasks> Slider1x = new(() => new(1));
        private static readonly Lazy<SliderMasks> Slider2x = new(() => new(2));
        internal static SwitchMasks Switch(float scale) => (scale > 1 ? Switch2x : Switch1x).Value;
        internal static SliderMasks Slider(float scale) => (scale > 1 ? Slider2x : Slider1x).Value;

        internal readonly UiSvgRaster Shadow, Highlight, Refraction;
        internal UiRect Source => new(0, 0, Shadow.Width, Shadow.Height);

        protected ThumbMasks(int scale, bool slider)
        {
            // Sample the fully lifted capsule and its optical margins in
            // points. Scale the resulting layers as the thumb lifts or settles.
            int w = (slider ? 43 : SwitchWidth + 4) * scale;
            int h = (slider ? 40 : SwitchHeight + 4) * scale;
            const float curvature = 2.09f;
            var shade = new byte[w * h * 4];
            var light = new byte[shade.Length];
            var bend = new byte[shade.Length];
            for (int i = 0; i < h; i++)
            for (int j = 0; j < w; j++)
            {
                float x = MathF.Abs((j + .5f - w / 2f) / scale);
                float vertical = (i + .5f) / scale - (slider ? 14 : SwitchHeight * .5f + 2);
                float y = MathF.Abs(vertical);
                float cap = MathF.Max(0, x - (slider ? 2.64f : SwitchCapOffset));
                float radius = MathF.Pow(MathF.Pow(cap, curvature) + MathF.Pow(y, curvature), 1 / curvature);
                float d = (slider ? 9.9f : 15.17f) - radius;
                float normal = y / MathF.Max(.01f, radius);
                int a = 4 * (i * w + j) + 3;
                float rim = (1 - .31f * normal * normal) * Bell((d + (slider ? 1.65f : 1.75f)) / .58f);
                if (slider)
                {
                    // The smaller lens projects the lower arc of the thumb below the rail.
                    float arc = MathF.Sqrt(cap * cap + (vertical - 8) * (vertical - 8));
                    float foot = Bell((arc - 8) / 4.5f) * GlassMotion.Smooth((vertical - 2.1f) / 1.2f);
                    shade[a] = Alpha(rim + .38f * foot);
                    float coverage = Math.Clamp(.5f + .87f * (d + .1f), 0, 1);
                    float face = .045f + .083f * MathF.Exp((MathF.Min(y, 10) - 9.5f) / 4.9f);
                    float sheen = (.045f + .121f * Bell(x / 3.8f)) * Bell((d - .1f) / .6f);
                    light[a] = Alpha((face + sheen) * coverage);
                    // The lower edge already receives the cast shadow.
                    float transmitted = vertical > 0 ? .022f : .047f;
                    bend[a] = Alpha(transmitted * MathF.Exp(-MathF.Max(0, y - 3) / 1.75f) * coverage);
                    continue;
                }
                shade[a] = Alpha(rim);
                float glint = (.099f * MathF.Pow(normal, 1.6f) + .069f * Bell(x / 7)) * Bell((d - .25f) / .56f);
                float trail = .039f * MathF.Pow(normal, 7.4f) * MathF.Exp(-MathF.Max(0, d - .5f) / 3.3f);
                light[a] = Alpha(glint + trail * Math.Clamp(.5f + .68f * d, 0, 1));
                // The short ends redirect the tint across the curved edge of the track.
                // The lifted lens sits half a point below the rail. Measure both
                // edges of the transmitted band from the rail, keeping the
                // highlight and the shadow centered on the lens itself.
                float faceDistance = MathF.Abs(vertical + .5f);
                float refracted = 2.5f + Bell((faceDistance - 9.5f) / .9f);
                float shoulder = GlassMotion.Smooth((faceDistance - 7) * .5f);
                bend[a] = Alpha(shoulder * GlassMotion.Smooth(11.5f - faceDistance)
                    * Math.Clamp(.45f + d, 0, 1) * GlassMotion.Smooth((refracted - d) / 3.15f));
            }
            Shadow = new(w, h, shade);
            Highlight = new(w, h, light);
            Refraction = new(w, h, bend);
        }

        protected static byte Alpha(float v) => (byte)MathF.Round(255 * Math.Clamp(v, 0, 1));
        protected static float Bell(float u) => MathF.Exp(-u * u);
    }

    private sealed class SwitchMasks : ThumbMasks
    {
        // Extend the projected shadow outside the thumb in points. Scale
        // the lens itself with pressure, but keep the soft margins fixed.
        private const int Margin = 7, TopInset = 9, BottomMargin = 15;
        internal readonly UiSvgRaster Cast;
        internal static UiRect CastBounds(UiRect b) => new(b.X - Margin, b.Y + TopInset,
            b.Width + 2 * Margin, b.Height + BottomMargin - TopInset);

        internal SwitchMasks(int scale) : base(scale, slider: false)
        {
            // The clear lens projects a soft arc around each end of the
            // thumb. Its center transmits the background.
            int w = (SwitchWidth + 2 * Margin) * scale;
            int h = (SwitchHeight + BottomMargin - TopInset) * scale;
            var cast = new byte[w * h * 4];
            for (int i = 0; i < h; i++)
            for (int j = 0; j < w; j++)
            {
                float x = MathF.Abs((j + .5f - w / 2f) / scale);
                float y = (i + .5f) / scale + TopInset - SwitchHeight * .5f;
                float cap = MathF.Max(0, x - SwitchCapOffset);
                float radius = MathF.Sqrt(cap * cap + (y - 8) * (y - 8));
                float coverage = GlassMotion.Smooth((y + 5.5f) / 8.5f);
                cast[4 * (i * w + j) + 3] = Alpha(coverage * Bell((radius - 13.5f) / 4.35f));
            }
            Cast = new(w, h, cast);
        }
    }

    private sealed class SliderMasks : ThumbMasks
    {
        internal readonly UiSvgRaster RailTint, RailLight;

        internal SliderMasks(int scale) : base(scale, slider: true)
        {
            // The glass transmits more light near the rail edges. The
            // gradient is constant along the rail, so one column suffices.
            var tint = new byte[20 * scale * 4];
            var glint = new byte[6 * scale * 4];
            for (int i = 0; i < 20 * scale; i++)
            {
                float y = (i + .5f) / scale - 10;
                float through = .5f * Bell((y + 3) / 1.5f) + .24f * Bell((y - 3) / 1.5f);
                float blend = GlassMotion.Smooth(MathF.Abs(y) - 2.5f);
                tint[4 * i + 3] = Alpha(float.Lerp(1 - through, .165f / .19f, blend));
            }
            for (int i = 0; i < 6 * scale; i++)
            {
                float y = (i + .5f) / scale - 3;
                glint[4 * i + 3] = Alpha(Bell((MathF.Abs(y) - 2.88f) / 1.75f));
            }
            RailTint = new(1, 20 * scale, tint);
            RailLight = new(1, 6 * scale, glint);
        }
    }

    private static UiPaintLayer SwitchThumb(UiRect b, MacPalette p, UiPaintLayer below, UiRect track,
        float lift, float selection, float scale, UiRect refractedTrack)
    {
        // Build the shared masks on first presentation, before the first press.
        var optics = ThumbMasks.Switch(scale);
        float transition = lift * (1 - lift);
        float r = b.Height / 2;
        float spread = Math.Min(.1f, r * .5f);
        var shadow = ContactShadow(b, below, lift, spread);
        if (lift > 0)
        {
            shadow = new(b, default, r, shadow, ShadowRadius : 2, ShadowY : 1, ShadowOpacity : .13f * transition);
            // The refracting edge projects past the thumb. Its shadow
            // crosses the rail only as the lifted lens becomes transparent.
            var edgeBounds = GlassLens.Expand(b, 2);
            float rim = GlassMotion.Smooth((lift - .50f) / .50f);
            if (rim > 0)
            {
                var tint = GlassLens.Mix(Shade(p, 255), p.Accent, selection);
                shadow = new(edgeBounds, tint, 0, shadow, optics.Refraction, optics.Source,
                    Opacity : (.018f + (p.Dark ? .73f : .93f) * selection) * rim, CapsuleClip : track);
            }
            shadow = new(edgeBounds, new(0, 0, 0), 0, shadow, optics.Shadow, optics.Source,
                Opacity : (p.Dark ? .49f : .18f) * lift, CapsuleClip : track, ExcludeClip : true);
            // Reuse the same shadow on both sides of the track edge.
            // Only its tint and opacity change inside the track.
            float cast = (p.Dark ? .485f : .25f + .25f * selection) * rim +
                (p.Dark ? .67f : .35f) * transition * (1 - rim);
            var ink = GlassLens.Mix(new(0, 0, 0), TransmittedTint(p), selection * rim);
            shadow = new(edgeBounds, ink, 0, shadow, optics.Shadow, optics.Source,
                Opacity : cast, CapsuleClip : track);
            // The dark well already has its own transmitted tint.
            var shade = optics.Cast;
            shadow = new(SwitchMasks.CastBounds(b), new(0, 0, 0), 0, shadow, shade,
                new(0, 0, shade.Width, shade.Height), Opacity : .05f * lift,
                CapsuleClip : p.Dark ? track : default, ExcludeClip : p.Dark) { IsProjectedShadow = true };
            // A soft, displaced band of shade falls through the upper
            // half of the transparent thumb and onto the track beneath.
            var bandHeight = b.Height * .23f;
            var inner = new UiRect(b.X + .02f * b.Width, b.Y + .22f * b.Height, .96f * b.Width, bandHeight);
            shadow = new(inner, default, bandHeight / 2, shadow, ShadowRadius : 3,
                ShadowOpacity : (p.Dark ? .067f : .061f) * lift);
        }
        // The solid center fades after the edge. Reducing coverage here
        // preserves the hue of the underlying rail along the whole rim.
        float attenuation = p.Dark ? 1.12f : .86f + .12f * selection;
        float edge = (1 - lift) * Math.Max(0, 1 - (attenuation - .17f * selection) * lift);
        float fringe = .82f * transition;
        var thumb = new UiPaintLayer(GlassLens.Expand(b, fringe), p.Thumb, r + fringe, shadow,
            ShadowRadius : 2, ShadowY : 1, ShadowOpacity : .1f, ShadowSpread : spread, Opacity : edge);
        if (lift <= 0 || edge >= 1) return thumb;
        float inset = Math.Min(r * .4f, 3.08f);
        // The clear center opens more slowly near the crest. Match
        // both solid and transparent endpoints when reversing a press.
        float face = 1 - lift - .14f * transition * (.5f - lift);
        float center = Math.Clamp((face - edge) / (1 - edge), 0, 1);
        var core = new UiPaintLayer(GlassLens.Expand(b, -inset), p.Thumb, r - inset, thumb, Opacity : center);
        // As the image contracts, the surrounding bevel still transmits
        // some of the track color. Keep that light out of the refracted
        // image itself, especially when the pointer reverses during lift.
        float travel = selection * (1 - selection);
        float color = p.Dark ? (.88f + .72f * travel) * selection : 1.08f * selection + .68f * travel;
        float reflection = p.Dark ? .21f + .32f * selection + .46f * travel : 0;
        float sheen = (color + reflection) * transition;
        if (sheen > 0 && refractedTrack.Width > 0)
        {
            var band = UiImmediateContext.IntersectRect(GlassLens.Expand(b, -.45f),
                track with { Y = track.Y - .6f, Height = track.Height + 1.2f });
            if (band.Width > 0 && band.Height > 0)
            {
                // In dark appearance the pale rim remains visible over the
                // colored well. Composite the two contributions in one pass.
                var tint = GlassLens.Mix(p.Accent, p.Thumb, reflection / (color + reflection));
                core = new(band, tint, band.Height / 2, core,
                    FillAlpha : sheen, CapsuleClip : refractedTrack, ExcludeClip : true);
            }
        }
        if (!p.Dark) return core;

        return new(GlassLens.Expand(b, 2), new(255, 255, 255), 0, core, optics.Highlight,
            optics.Source, Opacity : lift);
    }

    private static UiColor TransmittedTint(MacPalette p)
    {
        // Approximate the tint under the rim with channel curves fitted
        // to the dark and light tracks. Preserve the user's accent color.
        uint tint = p.Accent.Rgba;
        byte Channel(uint value)
        {
            float v = (value & 255) / 255f;
            float transmitted = v * v;
            return (byte)MathF.Round(p.Dark ? 155 * transmitted : 126 * transmitted * transmitted);
        }
        return new(Channel(tint), Channel(tint >> 8), Channel(tint >> 16));
    }

    internal static UiSystemControlScope Command(UiControlContext c, UiRect b, MacPalette p,
        bool primary, bool held)
    {
        if (!Supports(c, p)) return default;
        var fill = Base(b, p, primary && !p.Inactive, c.IsEnabled ? 1 : .5f);
        if (held && c.IsEnabled) fill = new(b, Shade(p, 25), 6, fill);
        return c.Immediate.BeginDisplayLayers(b, fill, captions: 1);
    }

    internal static UiSystemControlScope Segments(UiControlContext c, UiRect b, MacPalette p, UiRect thumb,
        ReadOnlySpan<UiRadioOptionLayout> layouts, int held)
    {
        if (!Supports(c, p) || thumb.Width <= 0) return default;
        float opacity = c.IsEnabled ? 1 : .5f;
        var fill = Base(b, p, false, 1);
        if (p.Inactive)
        {
            fill = new(thumb, Shade(p, 25), 6, fill, Opacity: opacity);
            fill = new(thumb, Shade(p, 255), 6, fill, Opacity: opacity, FillAlpha: .03f);
        }
        else fill = Well(thumb, 6, p, true, true, opacity, fill);
        if (c.IsEnabled && (uint)held < (uint)layouts.Length)
        {
            var local = layouts[held].Bounds;
            var r = new UiRect(b.X + local.X, b.Y, local.Width, b.Height);
            fill = new(r, Shade(p, 12), 6, fill);
            fill = new(r, Shade(p, 255), 6, fill, FillAlpha: .03f);
            fill = new(r, Shade(p, 25), 6, fill);
        }
        for (int i = 1; i < layouts.Length; ++i)
        {
            float x = b.X + layouts[i].Bounds.X;
            if (x >= thumb.X && x <= thumb.X + thumb.Width || held == i || held == i - 1) continue;
            var line = new UiRect(x, b.Y + 5, 1, b.Height - 10);
            fill = new(line, Shade(p, 25), .5f, fill);
            fill = new(line, Shade(p, 255), 0, fill, FillAlpha: .125f);
        }
        return c.Immediate.BeginDisplayLayers(b, fill, layouts.Length);
    }

    internal static UiSystemControlScope Choice(UiControlContext c, UiRect b, MacPalette p,
        bool radio, bool selected, bool held, UiRect? row = null)
    {
        if (!Supports(c, p) || b.Width != 16 || b.Height != 16) return default;
        var ui = c.Immediate;
        float radius = radio ? 8 : 5.5f;
        var fill = Well(b, radius, p, selected, selected && c.IsEnabled && !p.Inactive, c.IsEnabled ? 1 : .5f);
        if (held && c.IsEnabled) fill = new(b, Shade(p, 25), radius, fill);
        if (selected)
        {
            var ink = p.MarkInk(c.IsEnabled);
            if (radio)
                fill = new(GlassLens.Center(b, 5, 5), ink, 2.5f, fill, Circular: true);
            else
            {
                var mask = DesktopGlyphs.GetMask(ui, DesktopGlyphs.Shape.Check, out var source);
                fill = new(b, ink, 0, fill, mask.Raster, source);
            }
        }
        return ui.BeginDisplayLayers(row ?? b, fill, captions: row.HasValue ? 1 : 0);
    }

    internal static UiSystemControlScope Switch(UiControlContext c, UiRect b, MacPalette p, bool selected,
        UiRect knob, float position, float lift, bool stable, bool dragging, UiRect row, int captions)
    {
        if (!Supports(c, p) || b.Width != 54 || b.Height != 24) return default;
        UiPaintLayer fill;
        UiRect refractedTrack = default;
        if (stable || p.Inactive || !c.IsEnabled)
            fill = Well(b, 12, p, selected, selected && !p.Inactive, c.IsEnabled ? 1 : .5f);
        else
        {
            float progress = Math.Clamp(position, 0, 1);
            const float coverage = 25f/255;
            float overshoot = MathF.Min(position,0);
            var shade = p.Dark
                ? GlassLens.Mix(Shade(p,255), new UiColor(p.Accent.Rgba ^ 0x00ffffff), -overshoot / coverage)
                : Shade(p,255);
            float alpha = p.Dark ? coverage - .29f*overshoot : coverage + .82f*overshoot;
            float tint = progress;
            if (!p.Dark && !selected && !dragging)
            {
                // The accent stays saturated at pickup. It clears before
                // the neutral backing lightens, revealing a darker interval.
                // Both adjustments vanish at the ends of the track.
                float remaining = 1 - progress;
                float blend = progress * remaining;
                float neutral = remaining * remaining;
                tint += .66f * blend * (progress - .52f);
                alpha += .45f * blend * neutral * neutral * neutral;
            }
            float highlight = (.068f + .03f * lift + .026f * progress * (1 - lift)
                - (p.Dark ? .011f : .004f) * progress * lift) * lift +
                (p.Dark ? selected ? .01f : .105f : selected ? .105f : .195f)*progress*(1-progress);

            // The same track continues through the raised lens. Refract it
            // inside the thumb and leave the original material outside. Both
            // passes blend against the live surface, including translucent panes.
            var lens = lift > 0 ? knob : default;
            fill = Track(b,true,null);
            if (lift > 0)
            {
                // The tinted well is visible through the rim earlier
                // than the neutral track under the opaque center.
                float bend = GlassMotion.Smooth(lift*(1.62f+1.93f*progress));
                float top = float.Lerp(3.09f, p.Dark ? 3.165f : 3.085f, progress);
                refractedTrack = new UiRect(b.X+2.26f*bend,b.Y+top*bend,b.Width-4.52f*bend,b.Height-(top+3.05f)*bend);
                fill = Track(refractedTrack,false,fill);
            }

            UiPaintLayer Track(UiRect bounds, bool outside, UiPaintLayer? below)
            {
                float radius = bounds.Height/2;
                if (progress > 0)
                    below = new(bounds,p.Accent,radius,below,FillAlpha:tint,CapsuleClip:lens,ExcludeClip:outside);
                UiPaintLayer part = new(bounds,shade,radius,below,FillAlpha:Math.Clamp(alpha,0,1),
                    CapsuleClip:lens,ExcludeClip:outside);
                if (progress > 0)
                    part = new(bounds,p.Accent,radius,part,
                        FillAlpha: Math.Min(1,.75f*tint + (p.Dark ? 1.1f : .75f)*MathF.Max(0,position-1)),
                        CapsuleClip:lens,ExcludeClip:outside);
                return highlight <= 0 ? part : new(bounds,Shade(p,255),radius,part,FillAlpha:highlight,
                    CapsuleClip:lens,ExcludeClip:outside);
            }
        }
        var thumb = SwitchThumb(knob,p,fill,b,lift,Math.Clamp(position,0,1),c.Immediate.ContentScale,refractedTrack);
        return c.Immediate.BeginDisplayLayers(row,thumb,captions);
    }

    private static UiPaintLayer SliderLens(UiRect b, MacPalette p, UiPaintLayer below, UiRect track,
        float lift, float activeEnd, float scale, bool hasFill)
    {
        float r = b.Height/2;
        var optics = ThumbMasks.Slider(scale);
        var shadow = ContactShadow(b,below,lift);
        if (lift <= 0)
            return new(b,p.Thumb,r,shadow,ShadowRadius: 2,ShadowY: 1,ShadowOpacity: .1f);
        var bounds = new UiRect(b.X-9,b.Y-4,b.Width+18,b.Height+20);
        // The shadow keeps the tint of the filled rail. At the ends of
        // the track only the portion above the rail picks up that color.
        // At the minimum the lens remains raised over an empty fill.
        // No intersection means an uncut shadow, with no capsule mask.
        var crossing = !p.Dark ? track : hasFill && activeEnd > track.X
            ? track with { Width = activeEnd - track.X }
            : default;
        shadow = new(bounds, new(0, 0, 0), 0, shadow, optics.Shadow, optics.Source,
            Opacity : (p.Dark ? .48f : .20f) * lift, CapsuleClip : crossing, ExcludeClip : crossing.Width > 0);
        if (crossing.Width > 0)
        {
            var transmitted = p.Dark ? GlassLens.Mix(new(0,0,0),p.Accent,.6f) : new UiColor(0,0,0);
            shadow = new(bounds, transmitted, 0, shadow, optics.Shadow, optics.Source,
                Opacity: (p.Dark ? .5f : .21f) * lift, CapsuleClip: crossing);
        }
        var lens = p.Dark
            ? new UiPaintLayer(b, new(53,53,53), r, shadow, optics.RailTint, new(0,0,1,optics.RailTint.Height),
                Opacity: .19f * lift, CapsuleClip: b)
            : new UiPaintLayer(b, new(232,232,232), r, shadow, FillAlpha: .047f * lift);
        lens = new(bounds, Shade(p,255), 0, lens, p.Dark ? optics.Highlight : optics.Refraction, optics.Source,
            Opacity: lift, CapsuleClip: track, ExcludeClip: true);
        // Refraction widens the colored edge at the leading side and
        // darkens (or brightens in dark mode) the rail behind the lens.
        var rear = new UiRect(activeEnd-1,track.Y,r+2,track.Height);
        lens = new(rear,Shade(p,255),track.Height/2,lens,
            FillAlpha: (p.Dark ? .036f : .058f) * lift, CapsuleClip: b);
        var band = UiImmediateContext.IntersectRect(track, b);
        if (band.Width > 0 && band.Height > 0)
            lens = new(band, new(255,255,255), 0, lens, optics.RailLight, new(0,0,1,optics.RailLight.Height),
                Opacity: (p.Dark ? .028f : .01f) * lift, CapsuleClip: b);
        lens = new(b,Shade(p,255),r,lens,StrokeWidth: 2,
            FillAlpha: (p.Dark ? .038f : .014f)*lift,CapsuleClip: track);
        if (b.X >= track.X && b.X+3 < activeEnd)
        {
            // The active rail bends upward and downward as it meets
            // the steep side of the lens. The narrow reflection peaks
            // where that bend meets the edge of the track.
            float reach = .29f * r;
            var edge = new UiRect(b.X+.083f*r,track.Y-reach,.126f*r,track.Height+2*reach);
            var ink = p.Dark ? GlassLens.Mix(p.Accent,new(255,255,255),.18f) : p.Accent;
            lens = new(edge,ink,edge.Width/2,lens,FillAlpha:.43f*lift,
                CapsuleClip: track,ExcludeClip: true);
            var flare = GlassLens.Expand(edge,.083f*r) with { Y=track.Y-.11f*r,Height=track.Height+.22f*r };
            lens = new(flare,ink,flare.Width/2,lens,FillAlpha:.54f*lift*lift,
                CapsuleClip:track,ExcludeClip:true);
        }
        return new(b,p.Thumb,r,lens,Opacity: 1-lift);
    }

    internal static UiSystemControlScope Slider(UiControlContext c, UiRect b, MacPalette p, UiRect knob,
        UiRect track, float fillWidth, bool hasFill, float lift, float highlight)
    {
        if (!Supports(c, p) || b.Height != 16 || b.Width < 20) return default;
        var fill = new UiPaintLayer(track, Shade(p, 25), 3);
        if (hasFill)
        {
            var active = track with { Width = fillWidth };
            fill = c.IsEnabled || p.Inactive
                ? Well(active, 3, p, true, !p.Inactive, c.IsEnabled ? 1 : .5f, fill)
                : new(active, new(255, 255, 255, p.Dark ? (byte)25 : (byte)63), 3, fill, Opacity: .5f);
            if (highlight > 0) fill = new(active, Shade(p, 255), 3, fill, FillAlpha: highlight * (25f/255));
        }
        return c.Immediate.BeginDisplayLayers(b, SliderLens(knob, p, fill, track, lift,
            b.X + fillWidth, c.Immediate.ContentScale, hasFill && !p.Inactive));
    }
}
