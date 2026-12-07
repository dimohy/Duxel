using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Divider length, thickness and color. A zero length fills the bounded axis. A zero thickness draws one pixel.</summary>
[UiDslOptions]
public sealed record Material3DividerOptions(float Length = 0, float Thickness = 1, UiColor? Color = null);

public static partial class Material
{
    private static readonly Material3DividerOptions DefaultDividerOptions = new();

    public static UiWidget HorizontalDivider(float length = 0) => Divider(length, vertical: false);
    public static UiWidget VerticalDivider(float length = 0) => Divider(length, vertical: true);
    public static UiWidget HorizontalDivider(Material3DividerOptions options) => Divider(options, vertical: false);
    public static UiWidget VerticalDivider(Material3DividerOptions options) => Divider(options, vertical: true);

    private static UiWidget Divider(float length, bool vertical)
    {
        if (!ValidSurfaceDimension(length))
            throw new ArgumentOutOfRangeException(nameof(length));
        return new MaterialDivider(length == 0 ? DefaultDividerOptions : new(Length: length), vertical);
    }

    private static UiWidget Divider(Material3DividerOptions options, bool vertical)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!ValidSurfaceDimension(options.Length) || !ValidSurfaceDimension(options.Thickness))
            throw new ArgumentOutOfRangeException(nameof(options), "Divider length and thickness must be finite and nonnegative.");
        return new MaterialDivider(options, vertical);
    }

    private sealed class MaterialDivider(Material3DividerOptions options, bool vertical) : UiControlWidget
    {
        // A hairline is measured at the current display scale.
        protected override bool CanRetainMeasurement => options.Thickness != 0;

        protected override UiVector2 MeasureContent(UiControlContext context) => MeasureDivider(context, Thickness(context.Immediate));

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var thickness = Thickness(ui);
            var size = MeasureDivider(context, thickness);
            var origin = ui.AllocateLayoutBox(size);
            var width = vertical ? MathF.Min(size.X, thickness) : size.X;
            var height = vertical ? size.Y : MathF.Min(size.Y, thickness);
            if (width <= 0 || height <= 0)
                return;

            var palette = Material3Theme.Colors(context.Theme);
            var color = context.Theme.ForcedColors?.CanvasText ?? options.Color ?? palette.OutlineVariant ?? palette.Outline;
            context.Frame(new(origin.X, origin.Y, width, height), color, default, 0, 0);
        }

        private float Thickness(UiImmediateContext ui) => options.Thickness == 0
            ? 1 / (vertical ? ui.DisplayFramebufferScale.X : ui.DisplayFramebufferScale.Y) : options.Thickness;

        private UiVector2 MeasureDivider(UiControlContext context, float thickness)
        {
            var constraints = context.LayoutConstraints;
            var maximum = vertical ? constraints.MaxHeight : constraints.MaxWidth;
            var length = options.Length != 0 ? options.Length : float.IsFinite(maximum) ? maximum : 0;
            return constraints.Constrain(vertical ? new(thickness, length) : new(length, thickness));
        }
    }
}
