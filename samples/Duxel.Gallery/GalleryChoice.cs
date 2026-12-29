using Duxel.Core;

namespace Duxel.Gallery;

internal class GalleryChoice(UiWidget[] children) : UiArrangedChildrenWidget(children)
{
    // A sibling may change the selection during input, after layout assigned this frame's bounds.
    // Paint the prepared child until its replacement has a measured rectangle of its own.
    protected int ArrangedIndex
    {
        get; private set;
    }
    internal int Active
    {
        get; private set;
    }

    internal void Select(int index)
    {
        if (index < 0 || index == Active)
            return;
        Active = index;
        RequestRebuild();
    }

    protected override bool PreserveChildOverflow => true;
    protected override bool ShouldRenderChild(int index) => index == ArrangedIndex;

    protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
    {
        bounds.Clear();
        ArrangedIndex = Active;
        var size = context.MeasureConstrained(Children[ArrangedIndex], context.LayoutConstraints);
        bounds[ArrangedIndex] = new(0, 0, size.X, size.Y);
        return size;
    }
}
