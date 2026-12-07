using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private readonly record struct DestinationGeometry(UiRect Icon, UiRect Indicator, UiRect Label);

    private static float DestinationInlineProgress(Material3NavigationItem item, float expansion) => item.IconPosition switch
    {
        Material3NavigationIconPosition.Start => 1,
        Material3NavigationIconPosition.Top => 0,
        _ => expansion
    };

    private static UiVector2 MeasureAdaptiveDestination(UiControlContext context, Material3NavigationItem item, bool rail,
        float expansion, float? assignedWidth = null)
    {
        var inline = DestinationInlineProgress(item, expansion);
        var largeLabel = rail && inline >= .5f;
        using var mediumTypography = context.BeginTypography<UiSemiboldTypeface, LabelMediumScale>(!item.IconOnly && !largeLabel);
        using var largeTypography = context.BeginTypography<UiSemiboldTypeface, LabelLargeScale>(!item.IconOnly && largeLabel);
        var text = item.IconOnly ? default : context.MeasureTextBlock(item.Label);
        var label = text.Size;
        var topWidth = MathF.Max(rail ? 96 : 56, label.X + (rail ? 40 : 12));
        var inlineWidth = label.X + (rail ? 84 : 60);
        var width = item.IconOnly ? (rail ? 96 : 56) : float.Lerp(topWidth, inlineWidth, inline);
        if (rail)
        {
            var expandedWidth = Math.Clamp(inlineWidth, 220, 360);
            width = float.Lerp(96, expandedWidth, expansion);
            label = ConstrainDestinationLabel(context, item.Label, text, width, inline, rail: true).Size;
        }
        else if (assignedWidth is { } assigned)
        {
            width = assigned;
            label = ConstrainDestinationLabel(context, item.Label, text, width, inline, rail: false).Size;
        }

        var topHeight = label.Y + (rail ? 36 : 48);
        var inlineHeight = MathF.Max(24, label.Y) + (rail ? 32 : 16);
        var height = item.IconOnly ? 0 : float.Lerp(topHeight, inlineHeight, inline);
        return new(width, MathF.Max(rail ? 56 : 64, height));
    }

    private static UiVector2? ArrangeShortDestinations(UiControlContext context, Span<UiRect> layouts,
        ReadOnlySpan<UiTabOption> tabs, Dictionary<string, Material3NavigationItem> items,
        Material3ShortNavigationBarArrangement arrangement, bool rightToLeft)
    {
        var limits = context.LayoutConstraints;
        if (!float.IsFinite(limits.MaxWidth))
            return layouts.IsEmpty ? limits.Constrain(new(0, 64)) : null;
        var width = limits.MaxWidth;
        if (layouts.IsEmpty)
            return limits.Constrain(new(width, 64));

        var widest = width / layouts.Length;
        var targetFraction = arrangement == Material3ShortNavigationBarArrangement.Centered
            ? MathF.Min(1, (layouts.Length + 3) / 10f) : 1;
        var narrowest = widest * targetFraction;
        var occupied = 0f;
        var height = 64f;
        for (var index = 0; index < layouts.Length; index++)
        {
            var intrinsic = layouts[index];
            var lane = Math.Clamp(intrinsic.Width, narrowest, widest);
            var itemHeight = intrinsic.Height;
            if (lane < intrinsic.Width && items.TryGetValue(tabs[index].Value, out var item))
                itemHeight = MeasureAdaptiveDestination(context, item, rail: false, expansion: 0, assignedWidth: lane).Y;
            height = MathF.Max(height, itemHeight);
            layouts[index] = new(occupied, 0, lane, itemHeight);
            occupied += lane;
        }

        height = Math.Clamp(height, limits.MinHeight, limits.MaxHeight);
        var inset = MathF.Max(0, (width - occupied) / 2);
        for (var index = 0; index < layouts.Length; index++)
        {
            var item = layouts[index];
            layouts[index] = item with
            {
                X = inset + (rightToLeft ? occupied - item.X - item.Width : item.X),
                Height = height
            };
        }

        return new(width, height);
    }

    private static UiControlTextBlock ConstrainDestinationLabel(UiControlContext context, string text,
        UiControlTextBlock label, float width, float inline, bool rail)
    {
        var available = width - float.Lerp(rail ? 40 : 12, rail ? 84 : 60, inline);
        return available <= 0 ? default
            : label.Size.X > available ? context.MeasureTextBlock(context.WrapText(text, available)) : label;
    }

    private static DestinationGeometry PlaceAdaptiveDestination(UiRect bounds, UiVector2 textSize, float inline,
        bool rail, bool iconOnly, bool rightToLeft)
    {
        var topHeight = MathF.Min(bounds.Height, iconOnly && rail ? 56 : 32);
        var topWidth = MathF.Min(bounds.Width, 56);
        var topX = rail ? MathF.Min(20, (bounds.Width - topWidth) / 2) : (bounds.Width - topWidth) / 2;
        var topY = MathF.Max(0, (bounds.Height - topHeight - (iconOnly ? 0 : 4 + textSize.Y)) / 2);
        var topLabelWidth = MathF.Min(textSize.X, MathF.Max(0, bounds.Width - (rail ? 40 : 12)));
        var top = new DestinationGeometry(new(topX + (topWidth - 24) / 2, topY + (topHeight - 24) / 2, 24, 24),
            new(topX, topY, topWidth, topHeight),
            new(Math.Clamp(topX + (topWidth - topLabelWidth) / 2, 0, bounds.Width - topLabelWidth),
                topY + topHeight + 4, topLabelWidth, textSize.Y));
        if (inline == 0 || iconOnly)
            return InBounds(top);

        var gap = rail ? 8 : 4;
        var gutter = rail ? MathF.Min(20, bounds.Width) : 0;
        var inlineLabelWidth = MathF.Min(textSize.X, MathF.Max(0, bounds.Width - gutter - (56 + gap)));
        var inlineWidth = MathF.Min(bounds.Width - gutter, inlineLabelWidth + 56 + gap);
        var inlineHeight = MathF.Min(bounds.Height, MathF.Max(24, textSize.Y) + (rail ? 32 : 16));
        var inlineX = rail ? gutter : (bounds.Width - inlineWidth) / 2;
        var iconX = inlineX + MathF.Min(16, MathF.Max(0, (inlineWidth - 24) / 2));
        var leading = new DestinationGeometry(new(iconX, (bounds.Height - 24) / 2, 24, 24),
            new(inlineX, (bounds.Height - inlineHeight) / 2, inlineWidth, inlineHeight),
            new(iconX + 24 + gap, (bounds.Height - textSize.Y) / 2, inlineLabelWidth, textSize.Y));
        return InBounds(new(Interpolate(top.Icon, leading.Icon), Interpolate(top.Indicator, leading.Indicator),
            Interpolate(top.Label, leading.Label)));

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
