using Duxel.Core;

namespace Duxel.LiquidGlass;

public static partial class Glass
{
    /// <summary>A segmented tab strip with tab semantics, keyboard navigation and scrolling for narrow windows.
    /// Use the displayed labels as selection values, or supply separate stable values with the C# overload.</summary>
    public static UiWidget TabList(string label, string[] labels, UiBinding<string?> selected)
    {
        ArgumentNullException.ThrowIfNull(labels);
        return TabList(label, selected, Array.ConvertAll(labels, static text => new UiTabOption(text, text)));
    }

    /// <summary>Creates a text-only tab strip. Each tab needs a unique value.</summary>
    public static UiWidget TabList(string label, UiBinding<string?> selected, ReadOnlyMemory<UiTabOption> items,
        UiTabListScrollOptions? scroll = null)
    {
        foreach (var item in items.Span)
            if (!item.Icon.IsEmpty || item.Badge is not null)
                throw new ArgumentException("Glass.TabList expects text tabs.", nameof(items));
        return new DesktopTabs(label, selected, items, scroll ?? new UiTabListScrollOptions());
    }

    private sealed class DesktopTabs(string label, UiBinding<string?> selected, ReadOnlyMemory<UiTabOption> items,
        UiTabListScrollOptions scroll)
        : UiTabList<UiFluentTabListBehavior, TabPresentation>(label, selected, items,
            new UiTabListOptions { ItemSpacing = 0, Scroll = scroll })
    {
        private protected override void PaintTabListBackground(UiControlContext c, UiRect bounds)
        {
            var p = MacPalette.For(c);
            c.Frame(bounds, p.Surface, p.Contrast ? p.Ink : default, 6, p.Contrast ? 1 : 0);
        }
    }

    private readonly struct TabPresentation : IUiTabListPresentation
    {
        public static bool CanRetainMeasurement => true;

        public static UiVector2 MeasureTab(UiControlContext c, string label, bool selected, UiTabListOptions options)
        {
            using var type = c.BeginTypography<UiRegularTypeface, Body>();
            var size = c.MeasureTextBlock(label).Size;
            return new(MathF.Ceiling(size.X) + 24, MathF.Max(24, MathF.Ceiling(size.Y) + 4));
        }

        public static void PaintTab(UiControlContext c, string label, UiRect b, bool selected,
            UiButtonInteraction hit, UiTabListOptions options)
        {
            var p = MacPalette.For(c);
            if (selected) c.Frame(b, p.SegmentFill(c.IsEnabled), default, 6, 0);
            if (hit.Held && !p.Contrast) c.Frame(b, new(0, 0, 0, 28), default, 6, 0);
            var ink = !c.IsEnabled ? p.Disabled : selected && !p.Inactive ? p.OnAccent : p.Ink;
            using var type = c.BeginTypography<UiRegularTypeface, Body>();
            var block = c.MeasureTextBlock(label);
            c.TypographyTextBlock(block, b with { Y = b.Y + (b.Height - block.Size.Y) / 2, Height = block.Size.Y },
                ink, UiItemHorizontalAlign.Center);
            if (hit.FocusVisible) c.FocusOutline(MacInset(b, 2), 4, selected ? ink : p.Accent);
        }

        public static UiVector2 MeasureOverflow(UiControlContext c, UiTabListOptions options) => new(24, 24);

        public static void PaintOverflow(UiControlContext c, UiRect bounds, UiButtonInteraction hit, UiTabListOptions options)
        {
            var p = MacPalette.For(c);
            using var clip = c.Clip(bounds);
            c.Frame(bounds, hit.Held ? p.Pressed : hit.Hovered ? p.Hover : p.Surface, default, 6, 0);
            for (var i = -1; i <= 1; ++i)
                c.Circle(new(bounds.X + bounds.Width / 2 + 4 * i, bounds.Y + bounds.Height / 2), 1.2f, p.Ink);
        }
    }
}
