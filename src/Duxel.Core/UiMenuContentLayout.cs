namespace Duxel.Core;

internal readonly struct UiMenuSecondaryMetrics : IUiTypographyMetrics
{
    public static float FontSize => 12;
    public static float LineHeight => 20;
}

internal readonly record struct UiMenuTextStyles(Func<UiControlContext, UiControlTypographyScope>? Label,
    Func<UiControlContext, UiControlTypographyScope>? Supporting,
    Func<UiControlContext, UiControlTypographyScope>? Trailing)
{
    internal UiTextDefaults SlotLabel { get; init; }
    internal UiTextDefaults SlotSupporting { get; init; }
    internal UiTextDefaults SlotTrailing { get; init; }
    internal float? LeadingIconSize { get; init; }
    internal float? LeadingIconSpacing { get; init; }
    internal float? TrailingSpacing { get; init; }
    internal float TrailingTextEndPadding { get; init; }
    internal bool ReserveTrackingWidth { get; init; }
    internal float IconSize => LeadingIconSize ?? 20;
    internal float IconColumn => IconSize + (LeadingIconSpacing ?? 4);
    internal float TrailingGap => TrailingSpacing ?? 8;

    internal UiControlTypographyScope BeginLabel(UiControlContext context) =>
        Label?.Invoke(context) ?? context.BeginTypography<UiRegularTypeface, UiFluentType300>();
    internal UiControlTypographyScope BeginSupporting(UiControlContext context) =>
        Supporting?.Invoke(context) ?? context.BeginTypography<UiRegularTypeface, UiFluentType100>();
    internal UiControlTypographyScope BeginTrailing(UiControlContext context) =>
        Trailing?.Invoke(context) ?? context.BeginTypography<UiRegularTypeface, UiMenuSecondaryMetrics>();

    internal float IntrinsicTextWidth(UiControlContext context, float width) =>
        ReserveTrackingWidth ? context.Immediate.MeasureTrackedMenuWidth(width) : width;
}

public sealed partial class UiImmediateContext
{
    internal float MeasureTrackedMenuWidth(float width)
    {
        if (width <= 0 || _controlLetterSpacing == 0)
            return width;
        // Android rounds the glyph advance up, then allows half a pixel for
        // tracked text. The integer menu layout rounds that allowance up again.
        var scale = DisplayFramebufferScale.X;
        return (MathF.Ceiling(width * scale) + 1) / scale;
    }
}

internal readonly record struct UiMenuLeadingReveal(float WidthFraction, float Opacity, UiPaintGroup? PaintGroup)
{
    internal void Paint<T>(UiControlContext context, UiRect bounds, UiRect clipBounds, bool rtl,
        T state, Action<T, UiRect> paint)
    {
        if (WidthFraction <= 0 || Opacity <= 0)
            return;
        if (WidthFraction >= 1 && PaintGroup is null)
        {
            paint(state, bounds);
            return;
        }
        var hidden = clipBounds.Width * (1 - WidthFraction);
        var visible = clipBounds with { X = clipBounds.X + (rtl ? hidden : 0), Width = clipBounds.Width - hidden };
        var moved = bounds with { X = bounds.X + (rtl ? hidden : -hidden) };
        using var clip = context.Clip(visible);
        if (PaintGroup is { } group)
            context.Immediate.PaintInteractiveContent(group, visible, Opacity, (State: state, Bounds: moved, Paint: paint),
                static frame => frame.Paint(frame.State, frame.Bounds));
        else
            paint(state, moved);
    }
}

public readonly record struct UiMenuContentLayout(UiRect Checkmark, UiRect Icon, UiRect Label, UiRect Secondary)
{
    public static float Measure(UiControlContext context, UiMenuItemContent content, float textInset)
        => Measure(context, content, textInset, default);

    internal static float Measure(UiControlContext context, UiMenuItemContent content, float textInset, UiMenuTextStyles textStyles)
    {
        if (content.Slots is { } slots)
            return UiMenuSlotLayout.Measure(context, content, slots, float.PositiveInfinity, textInset, textStyles).Width;
        float label;
        using (textStyles.BeginLabel(context))
            label = textStyles.IntrinsicTextWidth(context, context.MeasureTextBlock(content.Label).Size.X);
        if (content.SubText is { } description)
            using (textStyles.BeginSupporting(context))
                label = MathF.Max(label, textStyles.IntrinsicTextWidth(context, context.MeasureTextBlock(description).Size.X));
        var trailing = 0f;
        if (content.SecondaryContent is { } secondary)
            using (textStyles.BeginTrailing(context))
                trailing = textStyles.IntrinsicTextWidth(context, context.MeasureTextBlock(secondary).Size.X)
                    + textStyles.TrailingGap + textStyles.TrailingTextEndPadding;
        return label + 2 * textInset + (content.HasCheckmarks ? 20 : 0) + (content.HasIcons ? textStyles.IconColumn : 0)
            + trailing + (content.HasSubmenu ? 24 : 0);
    }

    public static float MeasureHeight(UiControlContext context, UiMenuItemContent content, float width,
        UiMenuOptions options, float textInset, float slotInset, bool wrapLabel)
        => MeasureHeight(context, content, width, options, textInset, slotInset, wrapLabel, default, 12);

    internal static float MeasureHeight(UiControlContext context, UiMenuItemContent content, float width,
        UiMenuOptions options, float textInset, float slotInset, bool wrapLabel, UiMenuTextStyles textStyles, float wrappedExtra)
    {
        if (content.Slots is { } slots)
            return MathF.Max(options.ItemHeight, UiMenuSlotLayout.Measure(context, content, slots, width, textInset, textStyles).Height + wrappedExtra);
        if (!wrapLabel && content.SubText is null)
            return options.ItemHeight;
        var labelWidth = Arrange(context, content, new(0, 0, width, options.ItemHeight),
            options.RightToLeft, textInset, slotInset, textStyles).Label.Width;
        var (label, description) = MeasureText(context, content, labelWidth, wrapLabel, textStyles);
        return label.LineCount <= 1 && description.LineCount == 0
            ? wrappedExtra == 0 ? MathF.Max(options.ItemHeight, label.Size.Y) : options.ItemHeight
            : MathF.Max(options.ItemHeight, label.Size.Y + description.Size.Y + wrappedExtra);
    }

    internal static UiMenuContentLayout Arrange(UiControlContext context, UiMenuItemContent content, UiRect bounds,
        bool rightToLeft, float textInset, float slotInset, UiMenuTextStyles textStyles = default, float leadingFraction = 1)
    {
        var checks = content.HasCheckmarks ? 20 : 0;
        var icons = content.HasIcons ? textStyles.IconColumn - textStyles.IconSize * (1 - leadingFraction) : 0;
        var indicator = content.HasSubmenu ? 24 : 0;
        var endPadding = content.SecondaryContent is null ? 0 : textStyles.TrailingTextEndPadding;
        var available = MathF.Max(0, bounds.Width - 2 * textInset - checks - icons - indicator - endPadding);
        var secondary = 0f;
        if (content.SecondaryContent is { } text)
            using (textStyles.BeginTrailing(context))
                secondary = MathF.Min(context.MeasureTextBlock(text).Size.X, MathF.Max(0, available - textStyles.TrailingGap));
        var trailing = content.SecondaryContent is null ? 0 : secondary + textStyles.TrailingGap;
        UiRect Slot(float start, float width, float height) => new(
            rightToLeft ? bounds.X + bounds.Width - start - width : bounds.X + start,
            bounds.Y + (bounds.Height - height) * .5f, width, height);
        return new(Slot(slotInset, 16, 16), Slot(slotInset + checks, textStyles.IconSize, textStyles.IconSize),
            Slot(textInset + checks + icons, MathF.Max(0, available - trailing), bounds.Height),
            Slot(bounds.Width - textInset - secondary - indicator - endPadding, secondary, 20));
    }

    public static void Paint(UiControlContext context, UiMenuItemContent content, UiRect bounds, UiButtonInteraction interaction,
        UiMenuOptions options, UiColor labelColor, UiColor iconColor, UiColor secondaryColor, UiColor secondaryHover,
        float textInset, float slotInset, bool wrapLabel = false, UiColor? subTextColor = null)
        => Paint(context, content, bounds, interaction, options, labelColor, iconColor, secondaryColor, secondaryHover,
            textInset, slotInset, wrapLabel, subTextColor, default, default);

    internal static void Paint(UiControlContext context, UiMenuItemContent content, UiRect bounds, UiButtonInteraction interaction,
        UiMenuOptions options, UiColor labelColor, UiColor iconColor, UiColor secondaryColor, UiColor secondaryHover,
        float textInset, float slotInset, bool wrapLabel, UiColor? subTextColor, UiMenuTextStyles textStyles,
        UiMenuIcon selectedMarker, UiMenuIcon submenuMarker = default, UiMenuLeadingReveal? reveal = null)
    {
        using var clip = context.Clip(bounds);
        if (content.Slots is { } contentSlots)
        {
            UiMenuSlotLayout.Paint(context, content, contentSlots, bounds, interaction, options, labelColor, iconColor,
                secondaryColor, subTextColor ?? secondaryColor, textInset, textStyles, selectedMarker, submenuMarker, reveal);
            return;
        }
        var slots = wrapLabel || content.SubText is not null ? bounds with { Height = MathF.Min(bounds.Height, options.ItemHeight) } : bounds;
        var layout = Arrange(context, content, slots, options.RightToLeft, textInset, slotInset, textStyles, reveal?.WidthFraction ?? 1);
        if (content.Checked == true)
        {
            if (selectedMarker.IsEmpty)
                UiFluentCheckboxCheck16.Paint(context, layout.Checkmark, labelColor, interaction);
            else
                selectedMarker.Paint(context, layout.Checkmark, iconColor, interaction);
        }
        if (!content.Icon.IsEmpty)
        {
            if (reveal is { } motion)
                motion.Paint(context, layout.Icon, layout.Icon, options.RightToLeft, (context, content.Icon, iconColor, interaction),
                    static (item, rect) => item.Icon.Paint(item.context, rect, item.iconColor, item.interaction));
            else
                content.Icon.Paint(context, layout.Icon, iconColor, interaction);
        }
        if (content.HasSubmenu)
        {
            var centerX = options.RightToLeft ? bounds.X + 16 : bounds.X + bounds.Width - 16;
            var indicator = new UiRect(centerX - 10, slots.Y + (slots.Height - 20) * .5f, 20, 20);
            if (!submenuMarker.IsEmpty)
                submenuMarker.Paint(context, indicator, iconColor, interaction);
            else if (options.RightToLeft)
                UiMenuSubmenuLeft.Paint(context, indicator, labelColor, interaction);
            else
                UiMenuSubmenuRight.Paint(context, indicator, labelColor, interaction);
        }
        using (context.Clip(layout.Label with { Height = bounds.Height }))
        {
            var description = MeasureSubText(context, content.SubText, layout.Label.Width, textStyles);
            var align = options.RightToLeft ? UiItemHorizontalAlign.Right : UiItemHorizontalAlign.Left;
            float descriptionY;
            using (textStyles.BeginLabel(context))
            {
                var label = MeasureLabel(context, content.Label, layout.Label.Width, wrapLabel || content.SubText is not null);
                var y = bounds.Y + (bounds.Height - label.Size.Y - description.Size.Y) * .5f;
                descriptionY = y + label.Size.Y;
                context.TypographyTextBlock(label, layout.Label with { Y = y, Height = label.Size.Y }, labelColor, align);
            }
            if (description.LineCount > 0)
                using (textStyles.BeginSupporting(context))
                    context.TypographyTextBlock(description, layout.Label with { Y = descriptionY, Height = description.Size.Y },
                        subTextColor ?? secondaryColor, align);
        }
        if (content.SecondaryContent is { } secondary)
        {
            var hoverBounds = layout.Secondary with { X = layout.Secondary.X - 2, Width = layout.Secondary.Width + 4 };
            var color = context.IsEnabled && context.IsHovered(hoverBounds) ? secondaryHover : secondaryColor;
            using var secondaryClip = context.Clip(layout.Secondary);
            using var typography = textStyles.BeginTrailing(context);
            var text = context.MeasureTextBlock(secondary);
            context.TypographyTextBlock(text, layout.Secondary with { Y = slots.Y + (slots.Height - text.Size.Y) * .5f, Height = text.Size.Y },
                color, options.RightToLeft ? UiItemHorizontalAlign.Left : UiItemHorizontalAlign.Right);
        }
    }

    private static (UiControlTextBlock Label, UiControlTextBlock Description) MeasureText(UiControlContext context,
        UiMenuItemContent content, float labelWidth, bool wrapLabel, UiMenuTextStyles textStyles)
    {
        UiControlTextBlock label;
        using (textStyles.BeginLabel(context))
            label = MeasureLabel(context, content.Label, labelWidth, wrapLabel || content.SubText is not null);
        return (label, MeasureSubText(context, content.SubText, labelWidth, textStyles));
    }

    private static UiControlTextBlock MeasureSubText(UiControlContext context, string? text, float width, UiMenuTextStyles textStyles)
    {
        if (text is null)
            return default;
        using var typography = textStyles.BeginSupporting(context);
        return MeasureLabel(context, text, width, wrap : true);
    }

    internal static UiControlTextBlock MeasureLabel(UiControlContext context, string label, float width, bool wrap)
    {
        var block = context.MeasureTextBlock(label);
        return wrap && width > 0 && block.Size.X > width
            ? context.MeasureTextBlock(UiMenuLabelWrapping.Wrap(context, label, width))
            : block;
    }
}

[UiFluentIcon("chevron_left", UiFluentIconStyle.Regular, 20)]
internal readonly partial struct UiMenuSubmenuLeft;

[UiFluentIcon("chevron_right", UiFluentIconStyle.Regular, 20)]
internal readonly partial struct UiMenuSubmenuRight;
