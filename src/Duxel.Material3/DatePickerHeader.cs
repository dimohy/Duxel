using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class DatePickerHeader(bool range, UiWidget? title, UiWidget? headline, UiWidget? toggle, UiColor? divider)
        : UiArrangedChildrenWidget([title ?? Dux.SizedBox(), headline ?? Dux.SizedBox(), toggle ?? Dux.SizedBox(),
            HorizontalDivider(new Material3DividerOptions(Color: divider))], childKeys: ["title", "headline", "mode", "divider"])
    {
        protected override bool ShouldRenderChild(int index)
            => index switch { 0 => title is not null, 1 => headline is not null, 2 => toggle is not null, _ => true };

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            const float end = 12;
            const float bottom = 12;
            const float dividerHeight = 1;
            var start = range ? 64 : 24;
            var top = range ? 0 : 16;
            var width = context.LayoutConstraints.MaxWidth;
            var titleSize = Measure(title, width - start - end);
            var toggleSize = Measure(toggle, width - end);
            var headlineSize = Measure(headline, width - start - end - toggleSize.X);
            var rowHeight = MathF.Max(headlineSize.Y, toggleSize.Y);
            var titleExtent = title is null ? 0 : top + titleSize.Y;
            var rowExtent = rowHeight == 0 ? 0 : rowHeight + bottom;
            var minimum = title is null ? 0 : range ? 68 : 120;
            var size = context.ConstrainToLayout(new(width, MathF.Max(minimum, titleExtent + rowExtent + dividerHeight)));
            var rowBottom = MathF.Max(0, size.Y - dividerHeight - bottom);
            bounds[0] = At(start, top, titleSize);
            bounds[1] = At(start, MathF.Max(0, rowBottom - (rowHeight + headlineSize.Y) / 2), headlineSize);
            bounds[2] = At(width - end - toggleSize.X, MathF.Max(0, rowBottom - (rowHeight + toggleSize.Y) / 2), toggleSize);
            bounds[3] = new(0, MathF.Max(0, size.Y - dividerHeight), size.X, MathF.Min(size.Y, dividerHeight));
            return size;

            UiVector2 Measure(UiWidget? child, float available)
                => child is null ? default : context.MeasureParentDataChild(child, null, new(0, MathF.Max(0, available), 0, float.PositiveInfinity));
            UiRect At(float x, float y, UiVector2 child)
                => new(context.RightToLeft ? width - x - child.X : x, y, child.X, child.Y);
        }
    }

    private sealed class DateRangeHeadline(Func<(string Start, string End)> dates, Func<UiTheme, UiColor> ink,
        Func<string> describe) : UiControlWidget
    {
        private string? _accessibilityIdentity;

        private readonly record struct Layout(UiControlTextBlock Start, UiControlTextBlock Separator, UiControlTextBlock End,
            float StartWidth, float SeparatorWidth, float EndWidth, float Gap, UiVector2 Size);

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            using var typography = context.BeginTypography<UiRegularTypeface, TitleLargeScale>();
            return Measure(context).Size;
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            using var typography = context.BeginTypography<UiRegularTypeface, TitleLargeScale>();
            var layout = Measure(context);
            var origin = ui.AllocateLayoutBox(layout.Size);
            var color = ink(context.Theme);
            Paint(layout.Start, 0, layout.StartWidth);
            Paint(layout.Separator, layout.StartWidth + layout.Gap, layout.SeparatorWidth);
            Paint(layout.End, layout.StartWidth + layout.SeparatorWidth + 2 * layout.Gap, layout.EndWidth);

            if (ui.AccessibilityTree is { } tree
                && ui.ExposePassiveText(ref _accessibilityIdentity, describe(), new(origin.X, origin.Y, layout.Size.X, layout.Size.Y)) is { } id)
                tree.QueueLiveLabelChange(id);
            ui.FinishLayoutBox(origin, layout.Size);

            void Paint(UiControlTextBlock block, float offset, float width)
            {
                if (width <= 0)
                    return;
                var x = origin.X + (context.RightToLeft ? layout.Size.X - offset - width : offset);
                var y = origin.Y + MathF.Max(0, (layout.Size.Y - block.Size.Y) / 2);
                var bounds = new UiRect(x, y, width, block.Size.Y);
                using var clip = context.Clip(new(x, origin.Y, width, layout.Size.Y));
                context.TypographyTextBlock(block, bounds, color,
                    context.RightToLeft ? UiItemHorizontalAlign.Right : UiItemHorizontalAlign.Left);
            }
        }

        private Layout Measure(UiControlContext context)
        {
            var (startText, endText) = dates();
            var start = context.MeasureTextBlock(startText);
            var separator = context.MeasureTextBlock("-");
            var end = context.MeasureTextBlock(endText);
            var maxWidth = context.LayoutConstraints.MaxWidth;
            var gap = MathF.Min(4, maxWidth / 2);
            var separatorWidth = MathF.Min(separator.Size.X, maxWidth - 2 * gap);
            var available = maxWidth - 2 * gap - separatorWidth;
            var startWidth = start.Size.X;
            var endWidth = end.Size.X;
            if (startWidth + endWidth > available)
            {
                var startLimit = MathF.Min(startWidth, MathF.Max(available / 2, available - endWidth));
                var endLimit = available - startLimit;
                start = context.MeasureTextBlock(context.WrapText(startText, MathF.Max(1, startLimit)));
                end = context.MeasureTextBlock(context.WrapText(endText, MathF.Max(1, endLimit)));
                startWidth = MathF.Min(startLimit, start.Size.X);
                endWidth = MathF.Min(endLimit, end.Size.X);
            }
            var height = MathF.Max(separator.Size.Y, MathF.Max(start.Size.Y, end.Size.Y));
            var size = context.ConstrainToLayout(new(startWidth + separatorWidth + endWidth + 2 * gap, height));
            return new(start, separator, end, startWidth, separatorWidth, endWidth, gap, size);
        }
    }

    private sealed class DateHeaderContent(UiWidget child, Material3TextStyle style, UiColor? color)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(child)
    {
        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            using var scope = context.BeginTextDefaults(ToTextDefaults(context.Theme, style));
            return base.MeasureContent(context);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var ink = DateInk(new UiControlContext(ui).Theme, color);
            using var scope = ui.BeginTextDefaults(ToTextDefaults(ui.GetStyle(), style) with { Color = ink });
            base.RenderControl(ui);
        }
    }
}
