using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private readonly struct ListItemBoxLayout : IUiContainerLayout
    {
        public static bool CanRetainMeasurement => true;

        public static UiContainerLayoutResult Measure(UiControlContext context, UiWidget child,
            UiContainerOptions options, UiBoxConstraints constraints)
        {
            var size = context.MeasureConstrained(child, constraints);
            var bounds = new UiRect(0, 0, size.X, size.Y);
            return new(size, bounds, bounds);
        }
    }

    private sealed class ListItemSlots(UiWidget[] children, bool leading, bool trailing, int titleIndex,
        bool classic, UiEdgeInsets? paddingOverride, Material3ListItemVerticalAlignment alignment, bool precisionPointer,
        bool widgetContent)
        : UiArrangedChildrenWidget(children)
    {
        private const float OneLineHeight = 56, TwoLineHeight = 72, ThreeLineHeight = 88;
        private static readonly UiTextDefaults LeadingStyle = ToTextDefaults(Material3TextStyle.TitleMedium);
        private static readonly UiTextDefaults HeadlineStyle = ToTextDefaults(Material3TextStyle.BodyLarge);
        private static readonly UiTextDefaults SupportingStyle = ToTextDefaults(Material3TextStyle.BodyMedium);
        private static readonly UiTextDefaults LabelStyle = ToTextDefaults(Material3TextStyle.LabelSmall);
        private readonly int _textStart = leading ? 1 : 0;
        private readonly int _textEnd = children.Length - (trailing ? 1 : 0);
        private float _textWrapWidth;
        internal ListItemPaint Paint { get; set; }

        private readonly record struct Slots(UiVector2 Leading, UiVector2 Trailing, float Start, float End,
            float TextWidth, float TextHeight, float TextRoom, bool MultilineSupporting);

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var constraints = context.LayoutConstraints;
            var supporting = titleIndex + 1 < _textEnd;
            var overline = titleIndex > _textStart;
            var threeLines = supporting && overline;
            var defaultPadding = precisionPointer ? 12 : 10;
            var verticalPadding = classic ? threeLines ? 12 : 8 : defaultPadding;
            var padding = paddingOverride ?? new UiEdgeInsets(16, verticalPadding, 16, verticalPadding);
            var slots = MeasureSlots(context, bounds, padding, checkSupportingLines: supporting && !threeLines);
            threeLines |= slots.MultilineSupporting;
            if (classic && slots.MultilineSupporting && verticalPadding == 8 && paddingOverride is null)
            {
                padding = padding with { Top = 12, Bottom = 12 };
                if (float.IsFinite(constraints.MaxHeight))
                    slots = MeasureSlots(context, bounds, padding, checkSupportingLines: false);
            }

            var minimum = threeLines ? ThreeLineHeight : supporting || overline ? TwoLineHeight : OneLineHeight;
            var verticalInsets = padding.Top + padding.Bottom;
            // The interactive Compose row supplies its default minimum only when its inner constraints have no minimum.
            if (!classic && constraints.MinHeight > verticalInsets)
                minimum = 0;
            var contentHeight = MathF.Max(slots.TextHeight, MathF.Max(slots.Leading.Y, slots.Trailing.Y));
            var naturalHeight = UiLayoutDistribution.Finite((double)contentHeight + verticalInsets);
            var width = float.IsFinite(constraints.MaxWidth) ? constraints.MaxWidth : UiLayoutDistribution.Finite(
                (double)padding.Left + slots.Start + slots.TextWidth + slots.End + padding.Right);
            var size = constraints.Constrain(new(width, MathF.Max(minimum, naturalHeight)));
            var innerHeight = MathF.Max(0, size.Y - verticalInsets);
            var breakpoint = (TwoLineHeight + ThreeLineHeight) / 2 - 2 * defaultPadding;
            var vertical = alignment switch
            {
                Material3ListItemVerticalAlignment.Top => 0,
                Material3ListItemVerticalAlignment.Center => .5f,
                Material3ListItemVerticalAlignment.Bottom => 1,
                _ => (classic ? threeLines : innerHeight >= breakpoint) ? 0 : .5f,
            };
            var rtl = context.RightToLeft;
            var start = rtl ? padding.Right : padding.Left;
            var end = rtl ? padding.Left : padding.Right;
            var textStart = start + slots.Start;
            var textY = PositionY(slots.TextHeight);
            for (var i = _textStart; i < _textEnd; i++)
            {
                var slot = bounds[i];
                bounds[i] = slot with { X = rtl ? size.X - textStart - slot.Width : textStart, Y = slot.Y + textY };
            }
            if (leading)
                bounds[0] = new(rtl ? size.X - start - slots.Leading.X : start, PositionY(slots.Leading.Y), slots.Leading.X, slots.Leading.Y);
            if (trailing)
                bounds[^1] = new(rtl ? end : size.X - end - slots.Trailing.X, PositionY(slots.Trailing.Y), slots.Trailing.X, slots.Trailing.Y);
            _textWrapWidth = slots.TextRoom;
            return size;

            float PositionY(float height) => padding.Top + MathF.Max(0, innerHeight - height) * vertical;
        }

        private Slots MeasureSlots(UiControlContext context, Span<UiRect> bounds, UiEdgeInsets padding, bool checkSupportingLines)
        {
            var limits = context.LayoutConstraints.Deflate(padding);
            var room = limits.MaxWidth;
            var gap = classic ? 16 : 12;
            var startGap = leading ? MathF.Min(room, gap) : 0;
            var leadingSize = leading ? Measure(context, 0, room - startGap, limits.MaxHeight) : default;
            var start = startGap + leadingSize.X;
            room = MathF.Max(0, room - start);
            var endGap = trailing ? MathF.Min(room, gap) : 0;
            var trailingSize = trailing ? Measure(context, Children.Length - 1, room - endGap, limits.MaxHeight) : default;
            var end = endGap + trailingSize.X;
            room = MathF.Max(0, room - end);
            var textWidth = 0f;
            var textHeight = 0f;
            for (var i = _textStart; i < _textEnd; i++)
            {
                var size = Measure(context, i, room, MathF.Max(0, limits.MaxHeight - textHeight));
                bounds[i] = new(0, textHeight, size.X, size.Y);
                textWidth = MathF.Max(textWidth, size.X);
                textHeight = UiLayoutDistribution.Finite((double)textHeight + size.Y);
            }
            var multiline = checkSupportingLines && IsMultiline(context, bounds[titleIndex + 1].Height);
            return new(leadingSize, trailingSize, start, end, textWidth, textHeight, room, multiline);
        }

        private UiVector2 Measure(UiControlContext context, int index, float width, float height)
        {
            if (width <= 0 || height <= 0)
                return default;
            var constraints = new UiBoxConstraints(0, width, 0, height);
            if (!widgetContent)
                return context.MeasureConstrained(Children[index], constraints);
            using var typography = context.BeginTextDefaults(GetSlotStyle(index));
            return context.MeasureConstrained(Children[index], constraints);
        }

        private UiTextDefaults GetSlotStyle(int index)
        {
            if (index == titleIndex)
                return HeadlineStyle;
            if (index < _textStart)
                return LeadingStyle;
            return index > titleIndex && index < _textEnd ? SupportingStyle : LabelStyle;
        }

        private static bool IsMultiline(UiControlContext context, float measuredHeight)
        {
            if (measuredHeight <= 0)
                return false;
            using var typography = context.BeginTypography<UiRegularTypeface, BodyMediumScale>();
            return measuredHeight > typography.LineHeight + .01f;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            for (var i = 0; i < Children.Length; i++)
            {
                var local = layout[i];
                if (local.Width <= 0 || local.Height <= 0)
                    continue;
                var ink = i == titleIndex ? Paint.Headline : i < titleIndex
                    ? leading && i == 0 ? Paint.Leading : Paint.Overline
                    : trailing && i == Children.Length - 1 ? Paint.Trailing : Paint.Supporting;
                var isText = i >= _textStart && i < _textEnd;
                using var wrap = !widgetContent && isText && _textWrapWidth != local.Width && float.IsFinite(_textWrapWidth)
                    ? ui.BeginControlTextWrapWidth(_textWrapWidth) : default;
                var bounds = local with { X = root.X + local.X, Y = root.Y + local.Y };
                ui.PushStyleColor(UiStyleColor.Text, ink);
                try
                {
                    if (widgetContent)
                    {
                        using var typography = ui.BeginTextDefaults(GetSlotStyle(i) with { Color = ink });
                        ui.RenderParentDataChild(Children[i], null, bounds, root);
                    }
                    else
                        ui.RenderParentDataChild(Children[i], null, bounds, root);
                }
                finally { ui.PopStyleColor(); }
            }
        }
    }
}
