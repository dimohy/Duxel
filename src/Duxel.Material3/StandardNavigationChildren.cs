using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private abstract class DirectNavigationChildren(UiWidget[] children, string label) : UiArrangedChildrenWidget(children)
    {
        protected override bool CanRetainArrangement => true;

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var parent = ui.BeginAccessibilityGroup(ui.GetID("destinations"), label, root, focusable: false,
                busy: false, hint: null, role: UiAccessibilityRole.TabList);
            try { base.RenderArrangedChildren(ui, layout, root); }
            finally { ui.EndAccessibilityGroup(parent); }
        }
    }

    private sealed class StandardNavigationChildren(UiWidget[] children, string label, bool vertical)
        : DirectNavigationChildren(children, label)
    {
        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
            => vertical ? ArrangeRail(context, bounds) : ArrangeBar(context, bounds);

        private UiVector2 ArrangeBar(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var bounded = float.IsFinite(limits.MaxWidth);
            var gaps = Math.Max(0, bounds.Length - 1);
            var gap = gaps == 0 ? 0 : MathF.Min(BottomDestinations.Spacing.GetValueOrDefault(), limits.MaxWidth / gaps);
            var width = gap * gaps;
            var height = BottomDestinations.Height;
            var weighted = 0;
            for (var index = 0; index < bounds.Length; index++)
            {
                var child = Children[index];
                if (bounded && child is NavigationChild<BottomDestinations>)
                {
                    weighted++;
                    continue;
                }

                var size = context.MeasureConstrained(child, new(0, MathF.Max(0, limits.MaxWidth - width), 0, limits.MaxHeight));
                bounds[index] = new(0, 0, size.X, size.Y);
                width += size.X;
                height = MathF.Max(height, size.Y);
            }

            var lane = weighted == 0 ? 0 : MathF.Max(0, limits.MaxWidth - width) / weighted;
            var fullSize = limits.Constrain(new(bounded ? limits.MaxWidth : width, height));
            var start = 0f;
            for (var index = 0; index < bounds.Length; index++)
            {
                var child = bounds[index];
                if (bounded && Children[index] is NavigationChild<BottomDestinations> destination)
                {
                    var size = context.MeasureConstrained(destination, new(lane, lane, 0, limits.MaxHeight));
                    child = new(0, 0, size.X, size.Y);
                    height = MathF.Max(height, size.Y);
                }
                bounds[index] = child with { X = context.RightToLeft ? fullSize.X - start - child.Width : start };
                start += child.Width + gap;
            }

            fullSize = limits.Constrain(new(fullSize.X, height));
            for (var index = 0; index < bounds.Length; index++)
                bounds[index] = bounds[index] with { Y = (fullSize.Y - bounds[index].Height) / 2 };
            return fullSize;
        }

        private UiVector2 ArrangeRail(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var gap = RailDestinations.Spacing.GetValueOrDefault();
            var width = 0f;
            var bottom = 0f;
            for (var index = 0; index < bounds.Length; index++)
            {
                var top = MathF.Min(limits.MaxHeight, bottom + (index == 0 ? 0 : gap));
                var size = context.MeasureConstrained(Children[index], new(0, limits.MaxWidth, 0, limits.MaxHeight - top));
                bounds[index] = new(0, top, size.X, size.Y);
                width = MathF.Max(width, size.X);
                bottom = top + size.Y;
            }

            var fullSize = limits.Constrain(new(width, bottom));
            for (var index = 0; index < bounds.Length; index++)
                bounds[index] = bounds[index] with { X = (fullSize.X - bounds[index].Width) / 2 };
            return fullSize;
        }
    }

    private sealed class NavigationRailWithHeader(UiWidget header, UiWidget content)
        : UiArrangedChildrenWidget([header, content])
    {
        protected override bool CanRetainArrangement => true;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var headerSize = context.MeasureConstrained(Children[0], new(0, limits.MaxWidth, 0, limits.MaxHeight));
            var contentTop = MathF.Min(limits.MaxHeight, headerSize.Y + 16);
            var contentSize = context.MeasureConstrained(Children[1], new(0, limits.MaxWidth, 0, limits.MaxHeight - contentTop));
            var size = limits.Constrain(new(MathF.Max(headerSize.X, contentSize.X), contentTop + contentSize.Y));
            bounds[0] = new((size.X - headerSize.X) / 2, 0, headerSize.X, headerSize.Y);
            bounds[1] = new((size.X - contentSize.X) / 2, contentTop, contentSize.X, contentSize.Y);
            return size;
        }
    }
}
