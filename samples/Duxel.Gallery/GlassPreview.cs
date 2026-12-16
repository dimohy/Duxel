using Duxel.Core;

namespace Duxel.Gallery;

internal enum GlassBackdrop
{
    Grid, Plain, Bands
}

/// <summary>Draw at device resolution before the lens samples its surroundings.</summary>
internal sealed class GlassPreview(UiWidget child, GlassBackdrop backdrop, float? minHeight)
    : UiArrangedChildrenWidget([child])
{
    private static readonly UiColor[] Bands = [
        new(0, 122, 255), new(255, 105, 55), new(45, 206, 87), new(255, 52, 91),
        new(255, 215, 30), new(184, 91, 237)
    ];

    protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
    {
        var limits = context.LayoutConstraints;
        float width = float.IsFinite(limits.MaxWidth) ? limits.MaxWidth : Math.Max(740, limits.MinWidth);
        float padding = width < 420 ? 10 : 28;
        var available = new UiBoxConstraints(0, Math.Max(0, width - 2 * padding), 0, Math.Max(0, limits.MaxHeight - 32));
        var content = context.MeasureConstrained(Children[0], available);
        // Leave room for the expanded example before its first animation.
        // Only the default preview shrinks with the available width.
        float reserved = minHeight ?? Math.Min(384, 248 + width * .185f);
        var size = limits.Constrain(new(width, Math.Max(content.Y + 48, reserved)));
        bounds[0] = new(MathF.Round((size.X - content.X) / 2), MathF.Round((size.Y - content.Y) / 2),
            content.X, content.Y);
        return size;
    }

    protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
    {
        var theme = ui.GetStyle();
        if (theme.ForcedColors is null && ui.IsPresentationPass && root.Width > 0 && root.Height > 0)
        {
            var draw = ui.GetWindowDrawList();
            var dark = (theme.WindowBg.Rgba & 255) < 128;
            var fill = dark ? new UiColor(32, 32, 36) : new UiColor(236, 236, 239);
            var white = ui.WhiteTextureId;
            draw.AddRectFilledRounded(root, fill, white, 16, root);
            var x = MathF.Round(root.X + root.Width / 2);
            var y = MathF.Round(root.Y + root.Height / 2);
            if (backdrop == GlassBackdrop.Grid)
            {
                // Match the 13 × 7 reference grid. Fade both axes together so corners disappear first.
                for (int row = -3; row <= 3; row++)
                {
                    for (int column = -6; column <= 6; column++)
                    {
                        float distance = MathF.Sqrt(column * column / 42.25f + row * row / 12.25f);
                        if (distance >= 1)
                            continue;
                        var alpha = (byte)MathF.Round(25.5f * MathF.Min(1, (1 - distance) / .45f));
                        var color = dark ? new UiColor(255, 255, 255, alpha) : new UiColor(0, 0, 0, alpha);
                        var left = x + column * 40 - 20;
                        var top = y + row * 40 - 20;
                        draw.AddRectFilled(new(left, top, 40, 1), color, white, root);
                        draw.AddRectFilled(new(left, top, 1, 40), color, white, root);
                    }
                }
            }
            if (backdrop == GlassBackdrop.Bands)
            {
                // The two rows move in opposite directions so blur and refraction stay visible at rest.
                var offset = ui.HostPrefersReducedMotion ? 0f : (float)(ui.GetTime() * 32 % (108 * Bands.Length));
                for (var row = 0; row < 2; row++)
                {
                    float first = x - 48 + (row == 0 ? offset : -offset + 28);
                    int index = (int)MathF.Floor((root.X - first) / 108);
                    for (float left = first + index * 108; left < root.X + root.Width; index++, left += 108)
                    {
                        int color = ((index + row * 2) % Bands.Length + Bands.Length) % Bands.Length;
                        draw.AddRectFilledRounded(new(left, y - 54 + row * 60, 96, 48), Bands[color], white, 24, root);
                    }
                }
                float fade = Math.Min(root.Width * .1f, 84);
                var clear = new UiColor(fill.Rgba & 0x00ffffff);
                for (int side = -1; side <= 1; side += 2)
                {
                    float edge = root.X + (side > 0 ? root.Width : 0);
                    draw.AddRectFilledGradient(new(side > 0 ? edge - fade : edge, y - 56, fade, 112),
                        new(new(edge, y), new(edge - side * fade, y), fill, new UiColor(clear.Rgba | 0x70000000), clear), white, root);
                }
            }
        }
        base.RenderArrangedChildren(ui, layout, root);
    }
}
