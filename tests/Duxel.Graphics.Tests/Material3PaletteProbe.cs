using Duxel.Core;

internal sealed class Material3PaletteProbe : UiControlWidget
{
    internal UiColor Color { get; private set; }

    internal static UiColor OpaqueFill(UiDrawData data, UiRect expected)
    {
        foreach (var list in data.DrawLists)
        {
            if (list.RectFilledPrimitives is not { } fills)
                continue;
            foreach (var fill in fills.AsSpan())
            {
                if (fill.Rect == expected && fill.BorderThickness >= 0 && (fill.Color.Rgba >> 24) == 255)
                    return fill.Color;
            }
        }
        return default;
    }

    internal static string Describe(params UiColor[] colors)
        => string.Join(',', colors.Select(static color =>
        {
            var packed = color.Rgba;
            var argb = (packed & 0xff00ff00u) | ((packed & 0xffu) << 16) | ((packed >> 16) & 0xffu);
            return argb.ToString("x8");
        }));

    protected override UiVector2 MeasureContent(UiControlContext context)
        => context.LayoutConstraints.Constrain(new(20, 16));

    protected override void RenderControl(UiImmediateContext ui)
    {
        var context = new UiControlContext(ui);
        Color = context.TextDefaults.Color ?? context.Theme.Text;
        var size = MeasureContent(context);
        var origin = ui.AllocateLayoutBox(size);
        ui.FinishLayoutBox(origin, size);
    }
}
