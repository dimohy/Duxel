using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    /// <summary>Places independently selectable Material FAB actions above the trigger.</summary>
    public static UiWidget FloatingActionButtonMenu(string label, UiBinding<bool> expanded, UiMenuOption[] items,
        Action<string> onSelect, UiWidget? button = null, bool reducedMotion = false)
    {
        ArgumentNullException.ThrowIfNull(expanded);
        ArgumentNullException.ThrowIfNull(items);
        if (items.Length == 0)
            throw new ArgumentException("A floating action menu requires at least one item.", nameof(items));
        return new UiAnchoredMenuPopup<FabMenuPresentation>(label,
            button ?? ToggleFloatingActionButton(label, expanded, reducedMotion: reducedMotion), expanded, items, onSelect);
    }

    public static UiWidget FloatingActionButtonMenu(string label, UiBinding<bool> expanded, string[] choices,
        UiBinding<string> selected, bool reducedMotion = false)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(selected);
        return FloatingActionButtonMenu(label, expanded,
            Array.ConvertAll(choices, static choice => FloatingActionButtonMenuItem(choice, choice)),
            value => selected.Value = value, reducedMotion: reducedMotion);
    }

    public static UiMenuOption FloatingActionButtonMenuItem(string value, string label, Material3Symbol? symbol = null, bool enabled = true)
        => new(value, label, enabled) { Icon = symbol is { } icon ? Symbol(icon) : default };

    private readonly struct FabMenuPresentation : IUiMenuPresentation
    {
        public static UiMenuOptions DefaultOptions => new(MinimumWidth: 56, ItemHeight: 56, Padding: 0, ItemSpacing: 4, MaximumWidth: 360)
        {
            Positioning = new() { Position = UiPopupPosition.AboveEnd, Gap = 8 }, MaximumHeight = 332
        };

        public static UiVector2 MeasureTrigger(UiControlContext context, string label) => new(56, 56);
        public static void PaintTrigger(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction) { }
        public static void PaintSurface(UiControlContext context, UiRect bounds) { }
        public static float MeasureItem(UiControlContext context, string label) => MeasureItem(context, new UiMenuItemContent(label, null, false));
        public static float MeasureItem(UiControlContext context, UiMenuItemContent content)
        {
            using var type = context.BeginTypography<UiSemiboldTypeface, TitleMediumScale>();
            return UiMenuContentLayout.Measure(context, content, 24);
        }
        public static float MeasureItemHeight(UiControlContext context, UiMenuItemContent content, float width, UiMenuOptions options)
        {
            using var type = context.BeginTypography<UiSemiboldTypeface, TitleMediumScale>();
            return UiMenuContentLayout.MeasureHeight(context, content, width, options, 24, 24, wrapLabel: true);
        }
        public static void PaintItem(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options)
            => PaintItem(context, new UiMenuItemContent(label, null, false), bounds, interaction, options);

        public static void PaintItem(UiControlContext context, UiMenuItemContent content, UiRect bounds,
            UiButtonInteraction interaction, UiMenuOptions options)
        {
            using var type = context.BeginTypography<UiSemiboldTypeface, TitleMediumScale>();
            var theme = context.Theme;
            var palette = Material3Theme.Colors(theme);
            var highlighted = context.IsEnabled && (interaction.Held || interaction.Hovered || interaction.FocusVisible);
            var fill = highlighted ? Material3Theme.Blend(palette.PrimaryContainer, palette.OnPrimaryContainer, interaction.Held ? .1f : .08f)
                : palette.PrimaryContainer;
            var foreground = context.IsEnabled ? palette.OnPrimaryContainer : Material3Theme.WithOpacity(palette.OnSurface, .38f);
            var border = 0f;
            if (theme.ForcedColors is { } forced)
            {
                fill = highlighted ? forced.Highlight : forced.ButtonFace;
                foreground = !context.IsEnabled ? forced.GrayText : highlighted ? forced.HighlightText : forced.ButtonText;
                border = 1;
            }
            context.Frame(bounds, fill, foreground, MathF.Min(bounds.Width, bounds.Height) / 2, border);
            UiMenuContentLayout.Paint(context, content, bounds, interaction, options, foreground, foreground,
                foreground, foreground, 24, 24, wrapLabel: true, subTextColor: foreground, default,
                MaterialMenuCheck, MaterialSubmenuMarker(options.RightToLeft));
        }

        public static void PaintFocus(UiControlContext context, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options)
        {
            if (context.IsEnabled && interaction.FocusVisible)
                context.FocusOutline(bounds, MathF.Min(bounds.Width, bounds.Height) / 2);
        }
    }
}
