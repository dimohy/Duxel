using Duxel.Core;

namespace Duxel.LiquidGlass;

public static partial class Glass
{
    /// <summary>A single tab stop with arrow-key navigation. The label names the group for accessibility.</summary>
    /// <remarks>A zero width fits the widest option up to the available width.</remarks>
    public static UiWidget RadioGroup(string label, UiBinding<string?> selection, UiRadioOption[] items, float width = 220)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new UiRadioGroup<UiFluentRadioGroupBehavior, MacRadios>(label, selection, items, width);
    }

    private readonly struct MacRadios : IUiRadioGroupPresentation
    {
        public static bool ReuseLayout => true;
        public static UiControlTypographyScope BeginText(UiControlContext c) => c.BeginTypography<UiRegularTypeface, Body>();

        public static UiRadioGroupLayout Measure(UiControlContext c, string label, ReadOnlySpan<UiRadioOption> items,
            Span<UiRadioOptionLayout> layouts, float width)
        {
            const float inset = 22;
            if (c.PaintOwner is UiRadioGroup<UiFluentRadioGroupBehavior,MacRadios> { Width: 0 })
            {
                float longest = 0;
                foreach (var option in items)
                {
                    longest = Math.Max(longest,c.MeasureText(option.Label).X);
                    if (!string.IsNullOrEmpty(option.Description))
                        longest = Math.Max(longest,c.MeasureText(option.Description).X);
                }
                width = Math.Min(width,inset + MathF.Ceiling(longest));
            }
            float y = 0, textWidth = Math.Max(1, width - inset);
            float labelX = c.RightToLeft ? 0 : inset, optionX = c.RightToLeft ? Math.Max(0, width - 16) : 0;
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                var block = c.MeasureTextBlock(c.WrapText(item.Label, textWidth));
                var detail = string.IsNullOrEmpty(item.Description)
                    ? default : c.MeasureTextBlock(c.WrapText(item.Description, textWidth));
                float top = MathF.Max(16, block.Size.Y);
                float height = top + (detail.Size.Y == 0 ? 0 : detail.Size.Y + 2);
                if (i > 0) y += 7;
                layouts[i] = new(new(0, y, width, height),
                    new(optionX, MathF.Max(0, (c.TypographyLineHeight - 16) / 2), 16, 16),
                    new(labelX, (top - block.Size.Y) / 2, textWidth, block.Size.Y),
                    new(labelX, top + 2, textWidth, detail.Size.Y), item.Label, item.Description)
                {
                    LabelBlock = block, DescriptionBlock = detail
                };
                y += height;
            }
            return new(new(width, y), default, label);
        }

        public static UiRadioGroupLayout Arrange(UiControlContext c, in UiRadioGroupLayout natural, UiVector2 allocated) =>
            natural with { Size = allocated };

        public static void PaintLabel(UiControlContext c, UiRadioGroupLayout layout, UiRect bounds) { }

        public static void PaintOption(UiControlContext c, UiRadioOptionLayout layout, bool selected, UiButtonInteraction hit)
        {
            var p = MacPalette.For(c);
            var row = layout.Bounds;
            UiRect At(UiRect b) => b with { X = row.X + b.X, Y = row.Y + b.Y };
            var circle = At(layout.Indicator);
            using var control = !hit.FocusVisible && row.Height == 16 && string.IsNullOrEmpty(layout.Description)
                ? SystemView(c,p,UiSystemControl.Radio,row,layout.Label,selected,hit.Held) : default;
            if (row.Height == 16 && string.IsNullOrEmpty(layout.Description) &&
                SystemCaption(c,p,UiSystemControl.Radio,row,layout.Label,selected,hit.Held))
            {
                if (hit.FocusVisible) MacFocus(c, circle, 8, p);
                return;
            }
            if (!SystemPart(c, p, UiSystemControl.Radio, circle, selected, hit.Held))
            {
                using var ink = hit.FocusVisible ? default : DesktopLayers.Choice(c,circle,p,true,selected,hit.Held);
                var fill = p.MarkFill(c.IsEnabled,selected,hit.Held);
                if (p.Contrast) c.Frame(circle, fill, p.Ink, 8, 1);
                else DesktopBezel.Choice(c, circle, fill, true, selected && c.IsEnabled && !p.Inactive, p.Dark);
                if (selected) DesktopGlyphs.Draw(c, DesktopGlyphs.Shape.Dot, circle, p.MarkInk(c.IsEnabled));
            }
            if (hit.FocusVisible) MacFocus(c, circle, 8, p);
            var align = c.RightToLeft ? UiItemHorizontalAlign.Right : UiItemHorizontalAlign.Left;
            c.TypographyTextBlock(layout.LabelBlock, At(layout.LabelBounds), p.CaptionInk(c.IsEnabled), align);
            if (layout.DescriptionBlock.Size.Y > 0)
                c.TypographyTextBlock(layout.DescriptionBlock, At(layout.DescriptionBounds), c.IsEnabled ? p.Secondary : p.Disabled, align);
        }
    }
}
