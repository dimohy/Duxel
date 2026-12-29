namespace Duxel.Core;

// A single UiNav owns the selected row, disclosure state, accessibility, focus and scrolling.
// A widget set only supplies the row metrics, typography and colours.
internal enum UiSidebarText { Label, Selected, Category, Detail, Section }
internal readonly record struct UiSidebarMetrics(float Height, float Inset, float Padding, float IconSize,
    float Gap, float Radius, float VerticalPadding);
internal readonly record struct UiSidebarInk(UiColor Background, UiColor Text, UiColor Detail, UiColor Icon,
    UiColor Badge, UiColor BadgeText);
internal interface IUiSidebarStyle
{
    UiSidebarMetrics SidebarMetrics { get; }
    UiControlTypographyScope SidebarFont(UiControlContext c, UiSidebarText role);
    UiSidebarInk SidebarInk(UiControlContext c, bool current, bool caption, UiButtonInteraction hit);
}

/// <summary>Renders a navigation tree with the widget set active in its theme scope.</summary>
public readonly struct UiWidgetNavPresentation : IUiNavPresentation
{
    public static bool CanRetainMeasurement => true;
    private const float ActionWidth = 32, DisclosureWidth = 18;

    static float IUiNavPresentation.ChildInset(UiControlContext c, in UiNavGroup parent, float width)
    {
        if (c.Theme.WidgetSet is not IUiSidebarStyle style) return 0;
        var m = style.SidebarMetrics;
        float parentIcon = parent.Icon.IsEmpty ? 0 : m.IconSize + m.Gap;
        // Keep the child inside the parent's text column in either direction.
        // Limit the inset in a compressed drawer so links remain reachable.
        return MathF.Min(parentIcon + 6,MathF.Max(0,width - 2*(m.Inset + m.Padding) - 48));
    }

    private static UiSidebarText Role(UiNavRowContent item, bool selected) =>
        item.SectionHeader ? UiSidebarText.Section : item.Category ? UiSidebarText.Category :
        selected ? UiSidebarText.Selected : UiSidebarText.Label;

    public static UiNavRowLayout Measure(UiControlContext c, UiNavRowContent item, float width)
    {
        if (c.Theme.WidgetSet is not IUiSidebarStyle style)
            return UiFluentNavPresentation.Measure(c, item, width);
        var m = style.SidebarMetrics;
        float reserved = (m.Inset + m.Padding) * 2;
        if (item.HasSecondaryAction) reserved += ActionWidth;
        if (item.Category && item.Disclosure) reserved += DisclosureWidth;
        if (!item.Icon.IsEmpty) reserved += m.IconSize + m.Gap;
        UiVector2 badge = default;
        if (item.Badge is { } mark)
        {
            using var small = style.SidebarFont(c, UiSidebarText.Detail);
            var size = c.MeasureText(mark.Text);
            badge = new(size.X + 10, MathF.Max(16, size.Y + 2));
            reserved += badge.X + m.Gap;
        }
        float available = MathF.Max(0, width - reserved);
        UiControlTextBlock text, detail = default;
        using (style.SidebarFont(c, Role(item, true)))
            text = UiFluentNavPresentation.MeasureRowText(c, item.Label, available);
        if (item.Description.Length > 0)
        {
            using var small = style.SidebarFont(c, UiSidebarText.Detail);
            detail = UiFluentNavPresentation.MeasureRowText(c, item.Description, available);
        }
        float height = MathF.Max(badge.Y, BlockHeight(text, detail)) + 2 * m.VerticalPadding;
        return new(new(width, MathF.Max(m.Height, height)), text, badge, detail);
    }

    private static float BlockHeight(UiControlTextBlock text, UiControlTextBlock detail) =>
        text.Size.Y + (detail.Size.Y > 0 ? 2 + detail.Size.Y : 0);

    public static void Paint(UiControlContext c, UiNavRowContent item, UiNavRowLayout layout, UiRect b,
        bool current, bool expanded, UiButtonInteraction hit, UiNavOptions options)
    {
        if (c.Theme.WidgetSet is not IUiSidebarStyle style)
        {
            UiFluentNavPresentation.Paint(c, item, layout, b, current, expanded, hit, options);
            return;
        }
        var m = style.SidebarMetrics;
        var ink = style.SidebarInk(c, current, item.SectionHeader, hit);
        bool rtl = options.RightToLeft;
        using var clip = c.Clip(b);
        float cy = b.Y + b.Height / 2;
        float y = MathF.Round(cy - BlockHeight(layout.Text, layout.Description) / 2);
        float iconCenterY = layout.IconCenterY(item.Category, y, cy);
        var row = new UiRect(b.X + m.Inset, b.Y + 1, Math.Max(0, b.Width - 2 * m.Inset), b.Height - 2);
        float radius = Math.Min(row.Height * .5f, m.Radius);
        if (ink.Background.Rgba != 0 && row.Width > 0) c.Frame(row, ink.Background, default, radius, 0);
        if (hit.FocusVisible && row.Width > 0) c.FocusOutline(row, radius);
        float left = row.X + m.Padding, right = row.X + row.Width - m.Padding;
        if (item.HasSecondaryAction)
        {
            if (rtl) left += ActionWidth; else right -= ActionWidth;
        }
        if (!item.Icon.IsEmpty)
        {
            item.Icon.Paint(c, new(rtl ? right - m.IconSize : left, iconCenterY - m.IconSize / 2, m.IconSize, m.IconSize), ink.Icon, hit);
            if (rtl) right -= m.IconSize + m.Gap; else left += m.IconSize + m.Gap;
        }
        if (item.Category && item.Disclosure && !item.SectionHeader)
        {
            c.PaintDisclosure(new(rtl ? left + 6 : right - 6, iconCenterY), ink.Text, expanded, rtl ? 90 : -90, 0);
            if (rtl) left += DisclosureWidth; else right -= DisclosureWidth;
        }
        if (item.Badge is { } badge)
        {
            using var small = style.SidebarFont(c, UiSidebarText.Detail);
            var size = layout.BadgeSize;
            var mark = new UiRect(rtl ? left : right - size.X, cy - size.Y / 2, size.X, size.Y);
            c.Frame(mark, ink.Badge, default, size.Y / 2, 0);
            c.TypographyButtonText(badge.Text, mark, c.MeasureText(badge.Text), ink.BadgeText);
            if (rtl) left += size.X + m.Gap; else right -= size.X + m.Gap;
        }
        if (right <= left) return;
        using var textClip = c.Clip(new(left, b.Y, right - left, b.Height));
        var alignment = rtl ? UiItemHorizontalAlign.Right : UiItemHorizontalAlign.Left;
        using (style.SidebarFont(c, Role(item, current)))
            c.TypographyTextBlock(layout.Text, new(left, y, right - left, layout.Text.Size.Y), ink.Text, alignment);
        if (layout.Description.Size.Y > 0)
        {
            using var small = style.SidebarFont(c, UiSidebarText.Detail);
            c.TypographyTextBlock(layout.Description, new(left, y + layout.Text.Size.Y + 2, right - left, layout.Description.Size.Y),
                ink.Detail, alignment);
        }
    }

    public static UiRect SecondaryActionBounds(UiRect row, UiNavOptions options) =>
        UiFluentNavPresentation.SecondaryActionBounds(row, options);

    public static void PaintSecondaryAction(UiControlContext c, UiNavSecondaryAction action, UiRect bounds,
        UiButtonInteraction hit, UiNavOptions options)
    {
        if (c.Theme.WidgetSet is not IUiSidebarStyle style)
        {
            UiFluentNavPresentation.PaintSecondaryAction(c, action, bounds, hit, options);
            return;
        }
        var ink = style.SidebarInk(c, false, false, hit);
        float radius = MathF.Min(style.SidebarMetrics.Radius, bounds.Height / 2);
        using var clip = c.Clip(bounds);
        if (hit.Held || hit.Hovered) c.Frame(bounds, ink.Background, default, radius, 0);
        action.Icon.Paint(c, new(bounds.X + 4, bounds.Y + 4, bounds.Width - 8, bounds.Height - 8), ink.Text, hit);
        if (hit.FocusVisible) c.FocusOutline(bounds, radius);
    }
}
