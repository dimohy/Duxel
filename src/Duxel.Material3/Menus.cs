using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    /// <summary>Shows the standard Material menu at a caller-owned anchor and binds its open state.</summary>
    public static UiWidget DropdownMenu(string label, UiWidget anchor, UiBinding<bool> expanded,
        UiMenuOption[] choices, Action<string> onSelect, Material3MenuPopupOptions? popup = null,
        Material3MenuSurfaceOptions? surface = null)
        => new UiAnchoredMenuPopup<DropdownMenuPresentation>(label, anchor, expanded, choices, onSelect,
            PopupOptions(popup, surface));

    public static UiWidget DropdownMenu(string label, UiMenuOption[] choices, Action<string> onSelect)
        => new UiMenu<DropdownMenuPresentation>(label, choices, onSelect);

    public static UiWidget DropdownMenu(string label, UiMenuOption[] choices, Action<string> onSelect, Material3MenuSurfaceOptions surface)
        => new UiMenu<DropdownMenuPresentation>(label, choices, onSelect,
            DropdownMenuPresentation.DefaultOptions with { Surface = ValidateMenuSurface(surface) });

    public static UiWidget DropdownMenu(string label, UiMenuOption[] choices, Material3MenuPopupOptions popup,
        Action<string> onSelect, Material3MenuSurfaceOptions? surface = null)
        => new UiMenu<DropdownMenuPresentation>(label, choices, onSelect, PopupOptions(popup, surface));

    public static UiWidget DropdownMenuPopup(string label, UiWidget anchor, UiBinding<bool> expanded,
        UiMenuOption[] choices, Action<string> onSelect, UiMenuOptions? options = null)
        => new UiAnchoredMenuPopup<DropdownMenuPresentation>(label, anchor, expanded, choices, onSelect,
            PopupOptions(null, null, anchored: true, options));

    public static UiWidget DropdownMenuPopup(string label, UiWidget anchor, UiBinding<bool> expanded,
        UiMenuOption[] choices, Action<string> onSelect, UiMenuOptions? options, Material3MenuSurfaceOptions surface)
        => new UiAnchoredMenuPopup<DropdownMenuPresentation>(label, anchor, expanded, choices, onSelect,
            PopupOptions(null, surface, anchored: true, options));

    public static UiWidget DropdownMenuPopup(string label, UiWidget anchor, UiBinding<bool> expanded, UiMenuOption[] choices,
        Material3MenuPopupOptions popup, Action<string> onSelect, UiMenuOptions? options = null, Material3MenuSurfaceOptions? surface = null)
        => new UiAnchoredMenuPopup<DropdownMenuPresentation>(label, anchor, expanded, choices, onSelect,
            PopupOptions(popup, surface, anchored: true, options));

    /// <summary>Places a value-bound list of choices at a controlled anchor. Also available in YAML.</summary>
    public static UiWidget DropdownMenuPopup(string label, UiWidget anchor, UiBinding<bool> expanded, string[] choices,
        UiBinding<string> selected, Material3MenuSurfaceOptions? surface = null)
        => CreateValuePopup(label, anchor, expanded, choices, selected, surface, null);

    public static UiWidget DropdownMenuPopup(string label, UiWidget anchor, UiBinding<bool> expanded, string[] choices,
        Material3MenuPopupOptions popup, UiBinding<string> selected, Material3MenuSurfaceOptions? surface = null)
        => CreateValuePopup(label, anchor, expanded, choices, selected, surface, popup);

    private static UiWidget CreateValuePopup(string label, UiWidget anchor, UiBinding<bool> expanded, string[] choices,
        UiBinding<string> selected, Material3MenuSurfaceOptions? surface, Material3MenuPopupOptions? popup)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(selected);
        var items = Array.ConvertAll(choices, static choice => DropdownMenuItem(choice, choice));
        var options = PopupOptions(popup, surface, anchored: true);
        return new UiAnchoredMenuPopup<DropdownMenuPresentation>(label, anchor, expanded, items, value => selected.Value = value, options);
    }

    public static UiMenuOption[] DropdownMenuGroup(string label, params UiMenuOption[] choices)
        => DropdownMenuGroup(label, DefaultMenuGroup, null, choices);

    public static UiMenuOption[] DropdownMenuGroup(string label, Material3MenuGroupOptions options, params UiMenuOption[] choices)
        => DropdownMenuGroup(label, options, null, choices);

    public static UiMenuOption[] DropdownMenuGroup(string label, Material3MenuGroupOptions options,
        UiInteractionSource? interactionSource, params UiMenuOption[] choices)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(choices);
        if (choices.Length == 0)
            throw new ArgumentException("A dropdown menu group requires at least one entry.", nameof(choices));
        var group = GroupSurface(label, options, interactionSource);
        var items = new UiMenuOption[choices.Length];
        for (var i = 0; i < items.Length; i++)
            items[i] = StyleGroupedItem(choices[i], group, options.Color,
                i == 0 || IsGroupBreak(choices[i - 1]), i == items.Length - 1 || IsGroupBreak(choices[i + 1]));
        return items;
    }

    private static bool IsGroupBreak(UiMenuOption option) => option.IsSeparator || option.Content is not null;

    public static UiWidget DropdownMenu(string label, string[] choices, UiBinding<string> selected)
        => CreateDropdownMenu(label, choices, selected, null, null);

    public static UiWidget DropdownMenu(string label, string[] choices, UiBinding<string> selected, Material3MenuSurfaceOptions surface)
        => CreateDropdownMenu(label, choices, selected, surface, null);

    public static UiWidget DropdownMenu(string label, string[] choices, Material3MenuPopupOptions popup,
        UiBinding<string> selected, Material3MenuSurfaceOptions? surface = null)
        => CreateDropdownMenu(label, choices, selected, surface, popup);

    private static UiWidget CreateDropdownMenu(string label, string[] choices, UiBinding<string> selected,
        Material3MenuSurfaceOptions? surface, Material3MenuPopupOptions? popup)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(selected);
        var items = Array.ConvertAll(choices, choice => DropdownMenuItem(choice, choice));
        return new UiMenu<DropdownMenuPresentation>(label, items, item => selected.Value = item, PopupOptions(popup, surface));
    }

    private static UiMenuOptions PopupOptions(Material3MenuPopupOptions? popup, Material3MenuSurfaceOptions? surface,
        bool anchored = false, UiMenuOptions? options = null)
    {
        var result = (options ?? DropdownMenuPresentation.DefaultOptions) with
        {
            Surface = surface is not null ? ValidateMenuSurface(surface) : anchored ? AnchoredMenuSurface : DefaultMenuSurface,
            ArrangePopup = anchored ? MaterialMenuPlacement.Anchored : MaterialMenuPlacement.Dropdown,
            RespectWindowInsets = true,
            AllowMenusWithOnlyDisabledItems = true,
            RememberScrollOffset = true,
            TouchScroll = true
        };
        return popup?.Apply(result, anchored) ?? result;
    }

    public static UiMenuOption DropdownMenuItem(string value, string label, bool enabled = true,
        UiMenuIcon icon = default, string? supportingText = null, string? trailingText = null)
        => new(value, label, enabled) { Icon = icon, SubText = supportingText, SecondaryContent = trailingText };

    public static UiMenuOption CheckableDropdownMenuItem(string value, string label, UiBinding<bool> selected,
        bool enabled = true) => CheckableDropdownMenuItem(value, label, selected, DefaultMenuItem, enabled);

    public static UiMenuOption SelectableDropdownMenuItem(string value, string label, UiMenuRadioGroup group,
        bool enabled = true) => SelectableDropdownMenuItem(value, label, group, DefaultMenuItem, enabled);

    private readonly struct DropdownMenuPresentation : IUiMenuPresentation
    {
        private const float Inset = 12;
        private static float ItemInset(UiControlContext context)
            => UiMenuOptions.RoundLayoutLength(Inset, context.Immediate.DisplayFramebufferScale.X);
        public static bool CanRetainTriggerMeasurement => true;
        public static bool StyledGroupsSupplySurface => true;
        public static bool UseItemStyles => true;
        static IUiMenuItemStyle? IUiMenuPresentation.DefaultItemStyle => PlainMenuItemStyle.Instance;
        public static UiMenuOptions DefaultOptions => new(MinimumWidth: 112, ItemHeight: 48, Padding: 8)
        {
            SnapLayoutToDevicePixels = true,
            VerticalPaddingOnly = true,
            TextScaledMaximumWidth = 280,
            CreatePopupMotion = static (theme, initiallyOpen) => new MaterialFadeScaleMotion(theme, initiallyOpen),
            Surface = DefaultMenuSurface,
            ArrangePopup = MaterialMenuPlacement.Dropdown,
            RespectWindowInsets = true,
            DismissOnBack = true,
            AllowMenusWithOnlyDisabledItems = true,
            RememberScrollOffset = true,
            TouchScroll = true
        };

        public static UiVector2 MeasureTrigger(UiControlContext context, string label)
        {
            using var typography = ActionButtonPresentation<Tonal>.BeginText(context, true);
            var size = context.MeasureText(label);
            return ActionButtonPresentation<Tonal>.Measure(context, size, new(size.X + 48, 0));
        }

        public static void PaintTrigger(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction)
        {
            using var typography = ActionButtonPresentation<Tonal>.BeginText(context, true);
            ActionButtonPresentation<Tonal>.Paint(context, label, context.MeasureText(label), bounds, interaction);
        }

        public static float MeasureItem(UiControlContext context, string label)
            => MeasureItem(context, new UiMenuItemContent(label, null, false));

        public static float MeasureItem(UiControlContext context, UiMenuItemContent content)
            => content.ItemStyle is MenuItemDefinition item
                ? UiMenuContentLayout.Measure(context, item.LeadingContent(content), 0, item.Typography(context))
                    + item.WidthPadding(context)
                : UiMenuContentLayout.Measure(context, content, ItemInset(context), MaterialMenuText(context));

        public static float MeasureItemHeight(UiControlContext context, UiMenuItemContent content, float width, UiMenuOptions options)
        {
            if (content.ItemStyle is not MenuItemDefinition item)
            {
                var inset = ItemInset(context);
                return UiMenuContentLayout.MeasureHeight(context, content, width, options, inset, inset,
                    wrapLabel: true, MaterialMenuText(context), wrappedExtra: 12);
            }
            var padding = item.HeightPadding(content);
            var inner = options with { ItemHeight = MathF.Max(1, options.ItemHeight - padding) };
            return UiMenuContentLayout.MeasureHeight(context, item.LeadingContent(content), MathF.Max(0, width - item.WidthPadding(context)),
                inner, 0, 0, wrapLabel: true, item.Typography(context), wrappedExtra: 0) + padding;
        }

        public static void PaintSurface(UiControlContext context, UiRect bounds)
            => ResolveMenuSurface(DefaultMenuSurface, context, bounds, context.RightToLeft).Style.Paint(context, bounds);

        public static void PaintGroup(UiControlContext context, UiRect bounds, bool hovered)
        {
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var fill = theme.ForcedColors?.Canvas ?? colors.SurfaceContainerHigh ?? colors.SurfaceContainer;
            context.Frame(bounds, fill, theme.ForcedColors?.CanvasText ?? default, hovered ? 12 : 8,
                theme.ForcedColors is null ? 0 : 1);
        }

        public static void PaintItem(UiControlContext context, string label, UiRect bounds,
            UiButtonInteraction interaction, UiMenuOptions options)
            => PaintItem(context, new UiMenuItemContent(label, null, false), bounds, interaction, options);

        public static void PaintItem(UiControlContext context, UiMenuItemContent content, UiRect bounds,
            UiButtonInteraction interaction, UiMenuOptions options)
        {
            if (content.ItemPaint is StyledMenuItemPaint item)
            {
                item.Paint(context, content, bounds, interaction, options);
                return;
            }
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var touch = context.Immediate.IsTouchContact && theme.ForcedColors is null;
            var opacity = (!touch && interaction.Held) || interaction.FocusVisible ? .1f : !touch && interaction.Hovered ? .08f : 0;
            var foreground = content.VisualGroupForeground ?? colors.OnSurface;
            var secondary = content.VisualGroupForeground is { } groupInk && groupInk != colors.OnSurface
                ? groupInk : colors.OnSurfaceVariant ?? foreground;
            var fill = opacity > 0 && context.IsEnabled ? Material3Theme.WithOpacity(foreground, opacity) : default;
            var check = content.Checked == true ? colors.Primary : secondary;
            if (theme.ForcedColors is { } forced)
            {
                var highlighted = context.IsEnabled && opacity > 0;
                foreground = !context.IsEnabled ? forced.GrayText : highlighted ? forced.HighlightText : forced.CanvasText;
                secondary = check = foreground;
                fill = highlighted ? forced.Highlight : default;
            }
            else if (!context.IsEnabled)
            {
                foreground = secondary = check = Material3Theme.WithOpacity(foreground, .38f);
            }
            if (content.VisualGroupBounds is { } group)
            {
                using var clip = context.Clip(bounds);
                context.Frame(group, fill, default, content.VisualGroupHovered ? 12 : 8, 0);
            }
            else
                context.Frame(bounds, fill, default, 0, 0);
            if (content.ItemPaint is PlainMenuItemPaint plain)
                plain.PaintTouch(context, bounds, content, interaction, options, foreground);
            var inset = ItemInset(context);
            UiMenuContentLayout.Paint(context, content, bounds, interaction, options, foreground, secondary,
                secondary, check, inset, inset, wrapLabel: true, subTextColor: secondary, MaterialMenuText(context),
                MaterialMenuCheck, MaterialSubmenuMarker(options.RightToLeft));
        }

        public static void PaintFocus(UiControlContext context, UiRect bounds, UiButtonInteraction interaction, UiMenuOptions options)
        {
            if (context.IsEnabled && interaction.FocusVisible)
                context.FocusOutline(bounds, 2);
        }
    }
}
