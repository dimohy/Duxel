using System.Numerics;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

// Keep input in the final list coordinates. The visual list rides the panel and
// is clipped to it, rather than being typeset again at every intermediate width.
internal sealed partial class GlassPopup
{
    private float _progress;
    internal UiRect Viewport
    {
        get; set;
    }
    internal float Softness => kind switch
    {
        GlassExpansion.Menu => 8 * (1 - Opacity),
        GlassExpansion.Morph => 5.5f * (1 - GlassMotion.Smooth(_progress)),
        _ => 0
    };

    internal float RowEntrance(UiControlContext c, int index)
    {
        if (kind != GlassExpansion.Stretch || _instant || !_open)
            return 1;
        var motion = new GlassMotion(c, PanelStyle, _final);
        if (motion.Reduced)
            return 1;
        // The 11 rad/s critically damped spring passes .85 at 306.6 ms.
        double pace = motion.Quick ? 2.12 : 1;
        return motion.Phase(_since + (.3066 + .06 * Math.Min(index, 7) - _from) / pace, .22 / pace);
    }

    internal Matrix3x2 ContentTransform(float inset)
    {
        if (_final.Width <= 0 || _final.Height <= 0)
            return Matrix3x2.Identity;
        if (kind == GlassExpansion.Stretch)
            return Matrix3x2.Identity;

        var center = Mid(_final);
        if (kind == GlassExpansion.Menu)
        {
            // Anchor the 22% zoom to the edge facing the trigger. A changing
            // glass shape is not a request to squeeze the text into that shape.
            float z = 1 + .22f * MathF.Pow(Math.Clamp((1 - _progress) / .55f, 0, 1), 1.5f);
            if (z - 1 < .0005f)
                return Matrix3x2.Identity;
            var from = Mid(_anchor);
            var origin = Vertical
                ? new Vector2(center.X, center.Y + Math.Sign(from.Y - center.Y) * (_final.Height / 2 - inset))
                : new Vector2(center.X + Math.Sign(from.X - center.X) * (_final.Width / 2 - inset), center.Y);
            return Matrix3x2.CreateScale(z, origin);
        }

        if (_progress > .999f && Math.Abs(Surface.Width - _final.Width) < .2f &&
            Math.Abs(Surface.Height - _final.Height) < .2f && Math.Abs(Surface.Y - _final.Y) < .2f)
            return Matrix3x2.Identity;
        float sx = Surface.Width / _final.Width, sy = Surface.Height / _final.Height;
        float even = MathF.Sqrt(sx * sy);
        sx = Math.Clamp(sx, even / 1.06f, even * 1.06f);
        sy = Math.Clamp(sy, even / 1.06f, even * 1.06f);
        float fit = FitRoundedContent(Math.Max(0, _final.Width / 2 - inset) * sx,
            Math.Max(0, _final.Height / 2 - inset) * sy);
        var target = Mid(Surface);
        return new(sx * fit, 0, 0, sy * fit, target.X - center.X * sx * fit, target.Y - center.Y * sy * fit);
    }

    private float FitRoundedContent(float x, float y)
    {
        float w = Surface.Width / 2, h = Surface.Height / 2, r = SurfaceRadius;
        bool Fits(float k)
        {
            float dx = Math.Max(0, k * x - w + r), dy = Math.Max(0, k * y - h + r);
            return dx * dx + dy * dy <= (r + .5f) * (r + .5f);
        }
        if (Fits(1))
            return 1;
        float lo = .2f, hi = 1;
        for (int i = 0; i < 12; i++)
        {
            float middle = (lo + hi) / 2;
            if (Fits(middle))
                lo = middle;
            else
                hi = middle;
        }
        return lo;
    }
}
