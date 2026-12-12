namespace Duxel.Core;

internal readonly record struct UiMenuSlotLayout(float Width, float Height, float LeadingColumn, float LabelColumn,
    float TrailingColumn, float PrimaryHeight, float SupportingHeight, float LeadingHeight, float TrailingHeight,
    float LeadingWidth, float TrailingWidth)
{
    private enum TextPart { Label, Supporting, Trailing }

    internal static UiVector2 MeasureWidget(UiControlContext context, UiWidget widget, float width)
        => context.Immediate.MeasureClippedLayoutDecoration(widget, new(0, width, 0, float.PositiveInfinity));

    private static float TrailingTextPadding(UiMenuItemContent content, UiMenuItemSlots slots, UiMenuTextStyles typography)
        => slots.Trailing is null && content.SecondaryContent is not null ? typography.TrailingTextEndPadding : 0;

    internal static UiMenuSlotLayout Measure(UiControlContext context, UiMenuItemContent content,
        UiMenuItemSlots slots, float width, float inset, UiMenuTextStyles typography)
    {
        var fixedWidth = 2 * inset + (content.HasSubmenu ? 24 : 0) + TrailingTextPadding(content, slots, typography);
        var free = MathF.Max(0, width - fixedWidth);
        var leading = slots.Leading is { } icon ? MeasureWidget(context, icon, free) : default;
        var selected = slots.SelectedLeading is { } selectedIcon ? MeasureWidget(context, selectedIcon, free) : default;
        var standardIcon = content.HasIcons ? typography.IconSize : content.HasCheckmarks ? 20 : 0;
        var leadingSize = new UiVector2(MathF.Max(standardIcon, MathF.Max(leading.X, selected.X)),
            MathF.Max(standardIcon, MathF.Max(leading.Y, selected.Y)));
        var leadingWidth = MathF.Min(leadingSize.X, free);
        var leadingGap = slots.LeadingSpacing ?? typography.LeadingIconSpacing ?? 8;
        var leadingColumn = leadingWidth == 0 ? 0 : MathF.Min(free, leadingWidth + leadingGap);
        var trailing = SlotMeasure(context, slots.Trailing, content.SecondaryContent, free - leadingColumn,
            typography, TextPart.Trailing);
        var trailingWidth = MathF.Min(trailing.X, free - leadingColumn);
        var trailingGap = slots.TrailingSpacing ?? typography.TrailingGap;
        var trailingColumn = trailingWidth == 0 ? 0 : MathF.Min(free - leadingColumn, trailingWidth + trailingGap);
        var column = free - leadingColumn - trailingColumn;
        var label = SlotMeasure(context, slots.Label, content.Label, column, typography, TextPart.Label);
        var description = SlotMeasure(context, slots.Supporting, content.SubText, column, typography, TextPart.Supporting);
        return new(fixedWidth + leadingColumn + trailingColumn + MathF.Max(label.X, description.X),
            MathF.Max(label.Y + description.Y, MathF.Max(leadingSize.Y, trailing.Y)), leadingColumn, column, trailingColumn,
            label.Y, description.Y, leadingSize.Y, trailing.Y, leadingWidth, trailingWidth);
    }

    private static UiVector2 SlotMeasure(UiControlContext context, UiWidget? widget, string? fallback, float width,
        UiMenuTextStyles typography, TextPart part)
    {
        if (widget is null && fallback is null || width <= 0)
            return default;
        using var textStyle = BeginTypography(context, typography, part);
        if (widget is not null)
        {
            using var defaults = context.BeginTextDefaults(SlotDefaults(typography, part));
            return MeasureWidget(context, widget, width);
        }
        var measure = UiMenuContentLayout.MeasureLabel(context, fallback!, width, wrap: true).Size;
        var measuredWidth = float.IsPositiveInfinity(width) ? typography.IntrinsicTextWidth(context, measure.X) : measure.X;
        return new(MathF.Min(measuredWidth, width), measure.Y);
    }

    internal static void Paint(UiControlContext context, UiMenuItemContent content, UiMenuItemSlots slots, UiRect bounds,
        UiButtonInteraction interaction, UiMenuOptions options, UiColor label, UiColor leading, UiColor trailing, UiColor supporting,
        float inset, UiMenuTextStyles typography, UiMenuIcon selectedMark, UiMenuIcon submenuMark, UiMenuLeadingReveal? reveal)
    {
        var layout = Measure(context, content, slots, bounds.Width, inset, typography);
        var rtl = options.RightToLeft;
        UiRect Place(float start, float width, float y, float height) => new(
            rtl ? bounds.X + bounds.Width - start - width : bounds.X + start, y, width, height);
        float Center(float height) => bounds.Y + (bounds.Height - height) * .5f;
        var labelTop = Center(layout.PrimaryHeight + layout.SupportingHeight);
        var leadingWidth = layout.LeadingWidth;
        var gained = leadingWidth * (1 - (reveal?.WidthFraction ?? 1));
        var labelStart = inset + layout.LeadingColumn - gained;
        var labelWidth = layout.LabelColumn + gained;

        var icon = content.Checked == true || reveal.HasValue ? slots.SelectedLeading ?? slots.Leading : slots.Leading;
        if (leadingWidth > 0)
        {
            var leadingBounds = Place(inset, leadingWidth, Center(layout.LeadingHeight), layout.LeadingHeight);
            if (icon is not null)
            {
                var size = MeasureWidget(context, icon, leadingWidth);
                var widgetBounds = new UiRect(leadingBounds.X + (leadingBounds.Width - size.X) * .5f, Center(size.Y), size.X, size.Y);
                if (reveal is { } widgetMotion)
                    widgetMotion.Paint(context, widgetBounds, leadingBounds, rtl, (context, icon, leading),
                        static (item, rect) => RenderWidget(item.context, item.icon, rect, item.leading));
                else
                    RenderWidget(context, icon, widgetBounds, leading);
            }
            else if (content.Checked == true && content.Icon.IsEmpty)
            {
                if (selectedMark.IsEmpty)
                    UiFluentCheckboxCheck16.Paint(context, leadingBounds, leading, interaction);
                else
                    selectedMark.Paint(context, leadingBounds, leading, interaction);
            }
            else if (!content.Icon.IsEmpty)
            {
                if (reveal is { } iconMotion)
                    iconMotion.Paint(context, leadingBounds, leadingBounds, rtl, (context, content.Icon, leading, interaction),
                        static (item, rect) => item.Icon.Paint(item.context, rect, item.leading, item.interaction));
                else
                    content.Icon.Paint(context, leadingBounds, leading, interaction);
            }
        }

        PaintSlot(context, slots.Label, content.Label, Place(labelStart, labelWidth, labelTop, layout.PrimaryHeight),
            label, rtl, typography, TextPart.Label);
        PaintSlot(context, slots.Supporting, content.SubText,
            Place(labelStart, labelWidth, labelTop + layout.PrimaryHeight, layout.SupportingHeight), supporting, rtl, typography, TextPart.Supporting);
        PaintSlot(context, slots.Trailing, content.SecondaryContent,
            Place(labelStart + labelWidth + layout.TrailingColumn - layout.TrailingWidth,
                layout.TrailingWidth, Center(layout.TrailingHeight), layout.TrailingHeight),
            trailing, rtl, typography, TextPart.Trailing);
        if (content.HasSubmenu)
        {
            var indicator = Place(bounds.Width - 26, 20, Center(20), 20);
            if (!submenuMark.IsEmpty)
                submenuMark.Paint(context, indicator, trailing, interaction);
            else if (rtl)
                UiMenuSubmenuLeft.Paint(context, indicator, trailing, interaction);
            else
                UiMenuSubmenuRight.Paint(context, indicator, trailing, interaction);
        }
    }

    private static void PaintSlot(UiControlContext context, UiWidget? widget, string? fallback, UiRect bounds,
        UiColor ink, bool rightToLeft, UiMenuTextStyles typography, TextPart part)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0 || widget is null && fallback is null)
            return;
        using var textStyle = BeginTypography(context, typography, part);
        if (widget is not null)
        {
            var defaults = SlotDefaults(typography, part);
            using var textDefaults = context.BeginTextDefaults(defaults == default ? defaults : defaults with { Color = ink });
            RenderWidget(context, widget, bounds, ink);
        }
        else
        {
            using var clip = context.Clip(bounds);
            var text = UiMenuContentLayout.MeasureLabel(context, fallback!, bounds.Width, wrap: true);
            context.TypographyTextBlock(text, bounds, ink, rightToLeft ? UiItemHorizontalAlign.Right : UiItemHorizontalAlign.Left);
        }
    }

    private static UiControlTypographyScope BeginTypography(UiControlContext context, UiMenuTextStyles typography, TextPart part)
        => part switch
        {
            TextPart.Supporting => typography.BeginSupporting(context),
            TextPart.Trailing => typography.BeginTrailing(context),
            _ => typography.BeginLabel(context)
        };

    private static UiTextDefaults SlotDefaults(UiMenuTextStyles typography, TextPart part) => part switch
    {
        TextPart.Supporting => typography.SlotSupporting,
        TextPart.Trailing => typography.SlotTrailing,
        _ => typography.SlotLabel
    };

    internal static void RenderWidget(UiControlContext context, UiWidget widget, UiRect bounds, UiColor ink)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return;
        var ui = context.Immediate;
        using var defaults = context.BeginTextDefaults(new(Color: ink));
        ui.PushStyleColor(UiStyleColor.Text, ink);
        try { ui.RenderLayoutDecoration(widget, bounds, clipOverflow: true); }
        finally { ui.PopStyleColor(); }
    }
}
