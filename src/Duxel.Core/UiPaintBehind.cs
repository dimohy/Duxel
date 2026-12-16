namespace Duxel.Core;

public static partial class Dux
{
    /// <summary>
    /// Paints a decoration directly behind a child without adding layout space or a pointer target.
    /// The callback receives the child's arranged bounds in screen coordinates and is clipped to them.
    /// </summary>
    public static UiWidget PaintBehind(UiWidget child, Action<UiControlContext, UiRect> paint)
    {
        ArgumentNullException.ThrowIfNull(child);
        ArgumentNullException.ThrowIfNull(paint);
        return new PaintedChild(child, paint);
    }

    private sealed class PaintedChild(UiWidget child, Action<UiControlContext, UiRect> paint)
        : UiArrangedChildrenWidget([child])
    {
        internal override bool AllowsContentOverflow => true;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var size = limits.Constrain(context.MeasureConstrained(Children[0], limits));
            bounds[0] = new(0, 0, size.X, size.Y);
            return size;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            if (ui.IsPresentationPass && root.Width > 0 && root.Height > 0)
            {
                var context = new UiControlContext(ui);
                using var clip = context.Clip(root);
                if (context.ClipRect is { Width: > 0, Height: > 0 })
                    paint(context, root);
            }
            base.RenderArrangedChildren(ui, layout, root);
        }
    }
}
