using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private const float ShortNavigationBarMinHeight = 64;
    private const float TopIndicatorHorizontalPadding = 32;
    private const float TopIndicatorVerticalPadding = 8;
    private const float RailIconOnlyIndicatorVerticalPadding = 32;
    private const float ShortTopItemVerticalPadding = 6;
    private const float ShortStartIconLabelGap = 4;
    private const float WideRailItemGutter = 20;
    private const float WideRailStartIconLabelGap = 8;

    private readonly record struct DestinationGeometry(UiRect Icon, UiRect Indicator, UiRect Label);

    private static float DestinationInlineProgress(Material3NavigationItem item, float expansion) => item.IconPosition switch
    {
        Material3NavigationIconPosition.Start => 1,
        Material3NavigationIconPosition.Top => 0,
        _ => expansion
    };

    private static bool WideRailTargetsStart(Material3NavigationItem item, bool expanded) =>
        item.IconPosition is { } position ? position == Material3NavigationIconPosition.Start : expanded;

    private static UiVector2 MeasureAdaptiveDestination(UiControlContext context, Material3NavigationItem item, bool selected, bool rail,
        float expansion, bool expanded = false, float? assignedWidth = null, bool shortIntrinsic = false, bool railIntrinsic = false,
        WideRailLayout? railLayout = null)
    {
        var inline = DestinationInlineProgress(item, expansion);
        var targetStart = rail && WideRailTargetsStart(item, expanded);
        var padding = rail ? ResolveAdaptiveIndicatorPadding(item, item.IconOnly, inline) : null;
        var iconContent = DestinationIcon(item, selected);
        var maxWidth = assignedWidth ?? context.LayoutConstraints.MaxWidth;
        var maxHeight = railIntrinsic ? float.PositiveInfinity : context.LayoutConstraints.MaxHeight;
        var icon = shortIntrinsic ? MeasureDestinationIcon(context, iconContent, maxWidth, maxHeight)
            : MeasureAdaptiveIcon(context, iconContent, maxWidth, maxHeight, inline, rail, item.IconOnly, padding);
        var largeLabel = rail && (targetStart || inline >= .5f);
        var content = item.IconOnly ? null : item.LabelContent;
        using var mediumTypography = context.BeginTypography<UiMediumTypeface, LabelMediumScale>(!item.IconOnly && content is null && !largeLabel);
        using var largeTypography = context.BeginTypography<UiMediumTypeface, LabelLargeScale>(!item.IconOnly && content is null && largeLabel);
        var text = item.IconOnly || content is not null ? default : context.MeasureTextBlock(item.Label);
        var label = content is null ? text.Size : MeasureDestinationLabelContent(context, content, float.PositiveInfinity, largeLabel);
        var topWidth = MathF.Max(MathF.Max(rail ? 96 : 48, icon.X + TopIndicatorHorizontalPadding), label.X + (rail ? 40 : 0));
        var inlineWidth = label.X + icon.X + (rail ? WideRailInlineOverhead(padding) : 36);
        var width = item.IconOnly ? topWidth : float.Lerp(topWidth, inlineWidth, inline);
        if (rail)
        {
            var contentWidth = item.IconOnly ? icon.X + TopIndicatorHorizontalPadding + 2 * WideRailItemGutter
                : targetStart ? inlineWidth : topWidth;
            var expandedWidth = Math.Clamp(contentWidth, railIntrinsic || railLayout.HasValue ? 0 : WideRailExpandedMinWidth,
                WideRailExpandedMaxWidth);
            width = railLayout is { } sizing ? sizing.WidthFor(expandedWidth)
                : float.Lerp(WideRailCollapsedWidth, expandedWidth, expansion);
            if (railIntrinsic)
                return new(MathF.Min(width, maxWidth), 0);
            label = MeasureConstrainedLabel(width);
        }
        else if (assignedWidth is { } assigned)
        {
            width = assigned;
            label = MeasureConstrainedLabel(width);
        }

        var topHeight = icon.Y + label.Y + (padding is { } topPadding ? topPadding.Top + topPadding.Bottom + 4 : rail ? 12 : 24);
        var inlineHeight = MathF.Max(icon.Y, label.Y) + (padding is { } inlinePadding ? inlinePadding.Top + inlinePadding.Bottom : rail ? 32 : 16);
        var height = item.IconOnly ? icon.Y + AdaptiveTopIndicatorHeightPadding(rail, iconOnly: true, inline)
            : float.Lerp(topHeight, inlineHeight, inline);
        return new(width, MathF.Max(rail ? 56 : ShortNavigationBarMinHeight, height));

        UiVector2 MeasureConstrainedLabel(float itemWidth)
        {
            var available = shortIntrinsic ? itemWidth : AdaptiveDestinationLabelWidth(itemWidth, icon.X, inline, rail, padding);
            return content is null ? ConstrainDestinationLabel(context, item.Label, text, available).Size
                : MeasureDestinationLabelContent(context, content, available, largeLabel);
        }
    }

    private static UiVector2 MeasureAdaptiveIcon(UiControlContext context, UiWidget? icon,
        float width, float height, float inline, bool rail, bool iconOnly, UiEdgeInsets? padding)
    {
        var stacked = iconOnly ? 1 : 1 - inline;
        var horizontalPadding = padding is { } edges ? edges.Left + edges.Right : TopIndicatorHorizontalPadding;
        var verticalPadding = padding is { } custom ? custom.Top + custom.Bottom : AdaptiveTopIndicatorHeightPadding(rail, iconOnly, inline);
        return MeasureDestinationIcon(context, icon,
            MathF.Max(0, width - horizontalPadding * stacked),
            MathF.Max(0, height - verticalPadding * stacked));
    }

    private static float AdaptiveTopIndicatorHeightPadding(bool rail, bool iconOnly, float inline)
        => !iconOnly ? TopIndicatorVerticalPadding
            : rail ? RailIconOnlyIndicatorVerticalPadding : float.Lerp(TopIndicatorVerticalPadding, 16, inline);

    private static UiEdgeInsets? ResolveAdaptiveIndicatorPadding(Material3NavigationItem? item, bool iconOnly, float inline)
    {
        if (iconOnly || item?.IndicatorPadding is not { } padding)
            return null;
        var collapsed = padding.Collapsed ?? new UiEdgeInsets(16, 4);
        var expanded = padding.Expanded ?? new UiEdgeInsets(16, 16);
        return new(float.Lerp(collapsed.Left, expanded.Left, inline), float.Lerp(collapsed.Top, expanded.Top, inline),
            float.Lerp(collapsed.Right, expanded.Right, inline), float.Lerp(collapsed.Bottom, expanded.Bottom, inline));
    }

    private static float WideRailInlineOverhead(UiEdgeInsets? padding)
        => WideRailItemGutter + WideRailStartIconLabelGap +
            (padding is { } custom ? custom.Left + custom.Right : TopIndicatorHorizontalPadding);

    private static UiVector2? ArrangeShortDestinations(UiControlContext context, Span<UiRect> layouts,
        ReadOnlySpan<UiTabOption> tabs, Dictionary<string, Material3NavigationItem>? items, string? selected,
        Material3ShortNavigationBarArrangement arrangement, bool rightToLeft)
    {
        var limits = context.LayoutConstraints;
        if (!float.IsFinite(limits.MaxWidth))
            return layouts.IsEmpty ? limits.Constrain(new(0, ShortNavigationBarMinHeight)) : null;
        var width = limits.MaxWidth;
        if (layouts.IsEmpty)
            return limits.Constrain(new(width, ShortNavigationBarMinHeight));

        var (narrowest, widest) = ShortNavigationLaneWidths(width, layouts.Length, arrangement);
        var occupied = 0f;
        var height = ShortNavigationBarMinHeight;
        for (var index = 0; index < layouts.Length; index++)
        {
            var intrinsic = layouts[index];
            var lane = Math.Clamp(intrinsic.Width, narrowest, widest);
            var itemHeight = intrinsic.Height;
            if (narrowest < intrinsic.Width && items is not null && items.TryGetValue(tabs[index].Value, out var item))
                itemHeight = MeasureAdaptiveDestination(context, item, item.Value == selected, rail: false, expansion: 0,
                    assignedWidth: narrowest, shortIntrinsic: true).Y;
            height = MathF.Max(height, itemHeight);
            layouts[index] = new(occupied, 0, lane, itemHeight);
            occupied += lane;
        }

        return PlaceShortNavigationLanes(layouts, occupied, limits.Constrain(new(width, height)), rightToLeft);
    }

    private static (float Min, float Max) ShortNavigationLaneWidths(float width, int count,
        Material3ShortNavigationBarArrangement arrangement)
    {
        var max = width / count;
        var min = arrangement == Material3ShortNavigationBarArrangement.Centered && count <= 6
            ? max * ((count + 3) / 10f) : max;
        return (min, max);
    }

    private static UiVector2 PlaceShortNavigationLanes(Span<UiRect> layouts, float occupied, UiVector2 size, bool rightToLeft)
    {
        var inset = MathF.Max(0, (size.X - occupied) / 2);
        for (var index = 0; index < layouts.Length; index++)
        {
            var item = layouts[index];
            layouts[index] = item with
            {
                X = inset + (rightToLeft ? occupied - item.X - item.Width : item.X),
                Height = size.Y
            };
        }

        return size;
    }

    private static float AdaptiveDestinationLabelWidth(float width, float iconWidth, float inline, bool rail, UiEdgeInsets? padding)
        => MathF.Max(0, width - float.Lerp(rail ? 40 : 0, iconWidth + (rail ? WideRailInlineOverhead(padding) : ShortStartIconLabelGap), inline));

    private static UiControlTextBlock ConstrainDestinationLabel(UiControlContext context, string text,
        UiControlTextBlock label, float available)
        => available <= 0 ? default : label.Size.X > available ? context.MeasureTextBlock(context.WrapText(text, available)) : label;

    private static DestinationGeometry PlaceAdaptiveDestination(UiRect bounds, UiVector2 icon, UiVector2 textSize, float inline,
        bool rail, bool targetStart, bool iconOnly, bool rightToLeft, UiEdgeInsets? padding)
    {
        var padX = padding is { } edges ? edges.Left + edges.Right : TopIndicatorHorizontalPadding;
        var topPadY = padding is { } custom ? custom.Top + custom.Bottom : AdaptiveTopIndicatorHeightPadding(rail, iconOnly, inline);
        var topHeight = MathF.Min(bounds.Height, icon.Y + topPadY);
        var topWidth = MathF.Min(bounds.Width, icon.X + padX);
        var topX = ((rail && !iconOnly ? MathF.Min(WideRailCollapsedWidth, bounds.Width) : bounds.Width) - topWidth) / 2;
        topX = MathF.Max(0, topX);
        var topY = !rail && !iconOnly ? MathF.Min(ShortTopItemVerticalPadding, bounds.Height - topHeight)
            : MathF.Max(0, (bounds.Height - topHeight - (iconOnly ? 0 : 4 + textSize.Y)) / 2);
        var topLabelWidth = MathF.Min(textSize.X, MathF.Max(0, bounds.Width - (rail ? 40 : 0)));
        var topIconX = padding is { } logical ? Math.Clamp(logical.Left, 0, MathF.Max(0, topWidth - icon.X)) : (topWidth - icon.X) / 2;
        var topIconY = padding is { } vertical ? Math.Clamp(vertical.Top, 0, MathF.Max(0, topHeight - icon.Y)) : (topHeight - icon.Y) / 2;
        var top = new DestinationGeometry(new(topX + topIconX, topY + topIconY, icon.X, icon.Y),
            new(topX, topY, topWidth, topHeight),
            new(Math.Clamp(topX + (topWidth - topLabelWidth) / 2, 0, bounds.Width - topLabelWidth),
                topY + topHeight + 4, topLabelWidth, textSize.Y));
        if (inline == 0 || iconOnly)
            return InBounds(top);

        var gap = rail ? WideRailStartIconLabelGap : ShortStartIconLabelGap;
        var gutter = rail ? MathF.Min(WideRailItemGutter, bounds.Width) : 0;
        var iconWidth = icon.X + padX;
        var labelLimit = rail ? bounds.Width - gutter - (iconWidth + gap) : bounds.Width - icon.X - gap;
        var inlineLabelWidth = MathF.Min(textSize.X, MathF.Max(0, labelLimit));
        var inlineWidth = MathF.Min(bounds.Width - gutter, inlineLabelWidth + iconWidth + gap);
        var bodyHeight = MathF.Max(icon.Y, textSize.Y);
        var inlineHeight = MathF.Min(bounds.Height, bodyHeight + (padding.HasValue ? topPadY : rail ? 32 : 16));
        var inlineX = rail ? gutter : (bounds.Width - inlineWidth) / 2;
        var inlineY = (bounds.Height - inlineHeight) / 2;
        var freeX = MathF.Max(0, inlineWidth - icon.X - gap - inlineLabelWidth);
        var iconX = inlineX + (padding is { } start ? MathF.Min(start.Left, freeX)
            : rail ? MathF.Min(16, MathF.Max(0, (inlineWidth - icon.X) / 2)) : freeX / 2);
        var bodyY = padding is { } inset
            ? inlineY + MathF.Min(inset.Top, MathF.Max(0, inlineHeight - bodyHeight))
            : (bounds.Height - bodyHeight) / 2;
        var leading = new DestinationGeometry(new(iconX, bodyY + (bodyHeight - icon.Y) / 2, icon.X, icon.Y),
            new(inlineX, inlineY, inlineWidth, inlineHeight),
            new(iconX + icon.X + gap, bodyY + (bodyHeight - textSize.Y) / 2, inlineLabelWidth, textSize.Y));
        var movingIcon = Interpolate(top.Icon, leading.Icon);
        var label = Interpolate(top.Label, leading.Label);
        if (rail)
        {
            // The wide rail fades the label out in the top slot before fading it in beside the icon.
            label = inline < .5f
                ? top.Label
                : leading.Label with { X = (movingIcon.X + icon.X + gap - (targetStart ? gutter * (1 - inline) : 0)) * inline };
        }
        return InBounds(new(movingIcon, Interpolate(top.Indicator, leading.Indicator), label));

        UiRect Interpolate(UiRect from, UiRect to) => new(float.Lerp(from.X, to.X, inline),
            float.Lerp(from.Y, to.Y, inline), float.Lerp(from.Width, to.Width, inline), float.Lerp(from.Height, to.Height, inline));

        DestinationGeometry InBounds(DestinationGeometry value) => new(ToScreen(value.Icon), ToScreen(value.Indicator), ToScreen(value.Label));

        UiRect ToScreen(UiRect rect) => rect with
        {
            X = bounds.X + (rightToLeft ? bounds.Width - rect.X - rect.Width : rect.X),
            Y = bounds.Y + rect.Y
        };
    }
}
