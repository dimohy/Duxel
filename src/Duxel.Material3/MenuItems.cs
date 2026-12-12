using Duxel.Core;

namespace Duxel.Material3;

public enum Material3MenuItemPosition { Automatic, Standalone, Leading, Middle, Trailing }

/// <summary>Overrides the painted colors for one state of a Material menu item.</summary>
[UiDslOptions]
public sealed record Material3MenuItemColors(UiColor? Container = null, UiColor? Text = null,
    UiColor? Leading = null, UiColor? Trailing = null, UiColor? Supporting = null);

/// <summary>Controls a menu row's shapes, colors and content padding independently of its action.</summary>
[UiDslOptions]
public sealed record Material3MenuItemOptions(Material3MenuItemPosition Position = Material3MenuItemPosition.Automatic,
    Material3MenuGroupColor? Color = null, UiEdgeInsets? ContentPadding = null,
    Material3SurfaceCorners? Corners = null, Material3SurfaceCorners? SelectedCorners = null,
    Material3MenuItemColors? Rest = null, Material3MenuItemColors? Selected = null,
    Material3MenuItemColors? Disabled = null, Material3MenuItemColors? DisabledSelected = null, bool ReducedMotion = false)
{
    [UiDslOptions] public Material3SurfacePolygon? Polygon { get; init; }
    [UiDslOptions] public Material3SurfacePolygon? SelectedPolygon { get; init; }
    [UiDslOptions] public float? LeadingSpacing { get; init; }
    [UiDslOptions] public float? TrailingSpacing { get; init; }
}

public static partial class Material
{
    private static readonly Material3MenuItemOptions DefaultMenuItem = new();
    private static readonly UiMenuIcon MaterialMenuCheck = Symbol(Material3Symbol.Check);
    private static readonly UiMenuIcon MaterialMenuAfter = UiMenuIcon.Create<MenuAfterMark, MenuAfterMark>();
    private static readonly UiMenuIcon MaterialMenuBefore = UiMenuIcon.Create<MenuBeforeMark, MenuBeforeMark>();
    private static UiMenuTextStyles MaterialMenuText(UiControlContext context)
    {
        var secondary = ToTextDefaults(context.Theme, Material3TextStyle.BodyMedium);
        var precision = Material3Theme.UsesPrecisionPointerSizing(context);
        return new(static control => control.BeginTypography<UiMediumTypeface, LabelLargeScale>(),
            static control => control.BeginTypography<UiRegularTypeface, BodyMediumScale>(),
            static control => control.BeginTypography<UiRegularTypeface, BodyMediumScale>())
        {
            SlotLabel = ToTextDefaults(context.Theme, Material3TextStyle.LabelLarge),
            SlotSupporting = secondary,
            SlotTrailing = secondary,
            LeadingIconSpacing = precision ? 12 : null,
            TrailingSpacing = precision ? 12 : null,
            TrailingTextEndPadding = precision ? 6 : 0,
            ReserveTrackingWidth = true
        };
    }

    private static UiMenuIcon MaterialSubmenuMarker(bool rightToLeft) => rightToLeft ? MaterialMenuBefore : MaterialMenuAfter;

    private readonly struct MenuAfterMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            MarkLine(context, bounds, color, .4f, .27f, .63f, .5f);
            MarkLine(context, bounds, color, .63f, .5f, .4f, .73f);
        }
    }

    private readonly struct MenuBeforeMark : IUiButtonIcon
    {
        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            MarkLine(context, bounds, color, .6f, .27f, .37f, .5f);
            MarkLine(context, bounds, color, .37f, .5f, .6f, .73f);
        }
    }

    public static UiMenuOption DropdownMenuItem(string value, string label, Material3MenuItemOptions options, bool enabled = true,
        UiMenuIcon icon = default, string? supportingText = null, string? trailingText = null, UiInteractionSource? interactionSource = null)
        => WithMenuItemStyle(DropdownMenuItem(value, label, enabled, icon, supportingText, trailingText), options, interactionSource);

    public static UiMenuOption CheckableDropdownMenuItem(string value, string label, UiBinding<bool> selected,
        Material3MenuItemOptions options, bool enabled = true, UiMenuIcon icon = default, UiMenuIcon checkedIcon = default,
        string? supportingText = null, string? trailingText = null, UiInteractionSource? interactionSource = null)
        => WithMenuItemStyle(UiMenuOption.Checkbox(value, label, selected, enabled) with
        {
            Icon = icon,
            SubText = supportingText,
            SecondaryContent = trailingText
        }, options, interactionSource, checkedIcon);

    public static UiMenuOption SelectableDropdownMenuItem(string value, string label, UiMenuRadioGroup group,
        Material3MenuItemOptions options, bool enabled = true, UiMenuIcon icon = default, UiMenuIcon selectedIcon = default,
        string? supportingText = null, string? trailingText = null, UiInteractionSource? interactionSource = null)
        => WithMenuItemStyle(UiMenuOption.Radio(value, label, group, enabled) with
        {
            Icon = icon,
            SubText = supportingText,
            SecondaryContent = trailingText
        }, options, interactionSource, selectedIcon);

    private static UiMenuOption WithMenuItemStyle(UiMenuOption item, Material3MenuItemOptions options,
        UiInteractionSource? source = null, UiMenuIcon selectedIcon = default)
        => item with { ItemStyle = CreateMenuItemStyle(options, source, selectedIcon) };

    private static MenuItemDefinition CreateMenuItemStyle(Material3MenuItemOptions options,
        UiInteractionSource? source = null, UiMenuIcon selectedIcon = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        if ((uint)options.Position > (uint)Material3MenuItemPosition.Trailing ||
            options.Color is { } color && (uint)color > (uint)Material3MenuGroupColor.Vibrant ||
            options.LeadingSpacing is { } leading && !ValidSurfaceDimension(leading) ||
            options.TrailingSpacing is { } trailing && !ValidSurfaceDimension(trailing))
            throw new ArgumentOutOfRangeException(nameof(options));
        var padding = options.ContentPadding ?? new(12);
        if (!ValidSurfaceDimension(padding.Left) || !ValidSurfaceDimension(padding.Top) ||
            !ValidSurfaceDimension(padding.Right) || !ValidSurfaceDimension(padding.Bottom) ||
            !float.IsFinite(padding.Left + padding.Right) || !float.IsFinite(padding.Top + padding.Bottom))
            throw new ArgumentOutOfRangeException(nameof(options), "Menu item padding must be finite and nonnegative.");
        ValidateMenuOutline(options.Corners, options.Polygon, nameof(options));
        ValidateMenuOutline(options.SelectedCorners, options.SelectedPolygon, nameof(options));
        return new(options, padding, source, selectedIcon);
    }

    private static UiMenuOption StyleGroupedItem(UiMenuOption item, UiMenuVisualGroup group, Material3MenuGroupColor color,
        bool first, bool last)
    {
        if (item.IsSeparator || item.Content is not null)
            return item with { VisualGroup = group };
        var definition = item.ItemStyle as MenuItemDefinition ?? new(DefaultMenuItem, new(12), null, default);
        var position = first && last ? Material3MenuItemPosition.Standalone : first ? Material3MenuItemPosition.Leading
            : last ? Material3MenuItemPosition.Trailing : Material3MenuItemPosition.Middle;
        var options = definition.Options;
        return item with
        {
            VisualGroup = group,
            ItemStyle = definition with
            {
                Options = options with
                {
                    Position = options.Position == Material3MenuItemPosition.Automatic ? position : options.Position,
                    Color = options.Color ?? color
                }
            }
        };
    }

    private sealed record MenuItemDefinition(Material3MenuItemOptions Options, UiEdgeInsets Padding,
        UiInteractionSource? Source, UiMenuIcon SelectedIcon) : IUiMenuItemStyle
    {
        internal UiEdgeInsets ContentPadding(UiControlContext context) =>
            Options.ContentPadding is null && Material3Theme.UsesPrecisionPointerSizing(context) ? new(16, 12, 10, 12) : Padding;

        internal float WidthPadding(UiControlContext context)
        {
            var padding = ContentPadding(context);
            return padding.Left + padding.Right + 8;
        }

        internal UiMenuTextStyles Typography(UiControlContext context)
        {
            var typography = MaterialMenuText(context);
            return typography with
            {
                LeadingIconSpacing = Options.LeadingSpacing ?? typography.LeadingIconSpacing,
                TrailingSpacing = Options.TrailingSpacing ?? typography.TrailingSpacing
            };
        }
        internal float HeightPadding(UiMenuItemContent content) => Padding.Top + Padding.Bottom + 2 * VerticalMargin(content);
        public UiMenuItemPaint CreatePaint(Action? requestFrame) => new StyledMenuItemPaint(this, requestFrame);

        internal bool HasSelectedOnlyIcon(UiMenuItemContent content)
            => content.Checked.HasValue && content.Icon.IsEmpty && content.Slots?.Leading is null &&
                (!SelectedIcon.IsEmpty || content.Slots?.SelectedLeading is not null);

        internal UiMenuItemContent LeadingContent(UiMenuItemContent content, bool retainSelectionIcon = false)
            => SelectedIcon.IsEmpty || content.Slots?.SelectedLeading is not null
                ? content
                : content with
                {
                    Icon = content.Checked == true || retainSelectionIcon ? SelectedIcon : content.Icon,
                    HasIcons = true,
                    HasCheckmarks = false,
                    Checked = null
                };
    }

    private static float VerticalMargin(UiMenuItemContent content) => content.SubText is null && content.Slots?.Supporting is null ? 0 : 2;

    private sealed class StyledMenuItemPaint(MenuItemDefinition definition, Action? requestFrame) : UiMenuItemPaint
    {
        private readonly UiControlInteraction? _interaction = definition.Source is { } source
            ? new(source, requestFrame ?? IgnoreInvalidation) : null;
        private MaterialEffectsSpring _shapeMotion, _iconWidth, _iconOpacity;
        private MaterialColorTransition? _containerMotion;
        private UiPaintGroup? _leadingPaint;
        private MaterialRipple? _ripple;
        private UiRoundedSurfaceStyle _style;
        private UiRect _face;

        private static void IgnoreInvalidation() { }

        internal void Paint(UiControlContext context, UiMenuItemContent content, UiRect row, UiButtonInteraction input, UiMenuOptions menu)
        {
            var options = definition.Options;
            var ui = context.Immediate;
            var forced = context.Theme.ForcedColors;
            var colors = Material3Theme.Colors(context.Theme);
            var enabled = context.IsEnabled;
            var selected = content.Checked == true;
            var snap = options.ReducedMotion || menu.ReducedMotion || ui.HostPrefersReducedMotion || forced.HasValue;
            var margin = VerticalMargin(content);
            _face = Inset(row, new(4, margin));
            var size = new UiVector2(_face.Width, _face.Height);
            var themeShapes = Material3Theme.Shapes(context.Theme);
            var inner = options is { Corners: null, Polygon: null }
                && options.Position is not (Material3MenuItemPosition.Leading or Material3MenuItemPosition.Trailing)
                ? themeShapes?.ExtraSmall : null;
            var selectedToken = options is { SelectedCorners: null, SelectedPolygon: null } ? themeShapes?.Medium : null;
            var rest = options.Corners?.ResolveUnfitted(size, menu.RightToLeft)
                ?? inner?.ResolveUnfitted(size, menu.RightToLeft) ?? RestingCorners(options.Position);
            var chosen = options.SelectedCorners?.ResolveUnfitted(size, menu.RightToLeft)
                ?? selectedToken?.ResolveUnfitted(size, menu.RightToLeft) ?? new UiCornerRadii(12, 12, 12, 12);
            var cut = (selected ? selectedToken : inner)?.CutCorners == true;
            var spatial = Material3Theme.Spring(context.Theme, Material3SpringRole.FastSpatial);
            var shapeProgress = Math.Clamp(_shapeMotion.Update(ui, selected ? 1 : 0, snap ||
                options.Polygon is not null || options.SelectedPolygon is not null || (inner?.CutCorners == true) != (selectedToken?.CutCorners == true),
                spatial), 0, 1);
            float Corner(float a, float b) => a + (b - a) * shapeProgress;
            var corners = new UiCornerRadii(Corner(rest.TopLeft, chosen.TopLeft), Corner(rest.TopRight, chosen.TopRight),
                Corner(rest.BottomRight, chosen.BottomRight), Corner(rest.BottomLeft, chosen.BottomLeft)).Fit(size);
            var vibrant = options.Color == Material3MenuGroupColor.Vibrant;
            var onTertiaryContainer = colors.OnTertiaryContainer ?? colors.OnSurface;
            var state = enabled ? (selected ? options.Selected : options.Rest)
                : (selected ? options.DisabledSelected ?? options.Disabled : options.Disabled);
            var baseFill = vibrant ? colors.TertiaryContainer ?? colors.SurfaceContainer
                : content.Checked.HasValue ? colors.SurfaceContainerLow ?? colors.SurfaceContainer : default;
            var selectedFill = (vibrant ? colors.Tertiary : colors.TertiaryContainer) ??
                colors.SecondaryContainer ?? colors.PrimaryContainer;
            var fillTarget = state?.Container ?? (enabled && selected ? selectedFill : baseFill);
            var fill = AnimateSelectionColor(ref _containerMotion, context, fillTarget, snap, Material3SpringRole.FastEffects);
            var normalInk = vibrant ? onTertiaryContainer : colors.OnSurface;
            var selectedInk = vibrant ? colors.OnTertiary ?? colors.OnSurface : onTertiaryContainer;
            var label = state?.Text ?? (enabled ? (selected ? selectedInk : normalInk)
                : Material3Theme.WithOpacity(normalInk, .38f));
            var slotInk = !enabled || selected || vibrant ? label : colors.OnSurfaceVariant ?? label;
            var icon = state?.Leading ?? slotInk;
            var trailing = state?.Trailing ?? slotInk;
            var supporting = state?.Supporting ?? label;
            if (forced is { } contrast)
            {
                var highlight = selected || input.Hovered || input.Held || input.FocusVisible;
                fill = highlight && enabled ? contrast.Highlight : contrast.Canvas;
                label = icon = trailing = supporting = !enabled ? contrast.GrayText : highlight ? contrast.HighlightText : contrast.CanvasText;
            }
            var polygon = (selected ? options.SelectedPolygon : options.Polygon)?.Outline;
            var uniform = corners.Uniform && !cut && polygon is null;
            _style = new(fill, label, uniform ? corners.TopLeft : 0, default, default, RoundBottomCorners: true,
                Polygon: polygon, Corners: uniform || polygon is not null ? null : corners, CutCorners: cut);
            _style.Paint(context, _face);
            var external = _interaction?.Update(ui, input with { Focused = input.FocusVisible }, enabled) ?? UiInteraction.None;
            MaterialRipple.Paint(ref _ripple, context, _face, _style, label, input, external, enabled,
                useFocusRing: false, reducedMotion: snap, patternedTouch: true);
            var padding = definition.ContentPadding(context);
            if (menu.RightToLeft)
                padding = padding with { Left = padding.Right, Right = padding.Left };
            var body = Inset(_face, padding);
            if (body.Width <= 0 || body.Height <= 0)
                return;
            UiMenuLeadingReveal? reveal = null;
            if (definition.HasSelectedOnlyIcon(content))
            {
                var target = selected ? 1f : 0f;
                var width = Math.Clamp(_iconWidth.Update(ui, target, snap, spatial), 0, 1);
                var opacity = Math.Clamp(_iconOpacity.Update(ui, target, snap,
                    Material3Theme.Spring(context.Theme, Material3SpringRole.FastEffects)), 0, 1);
                reveal = new(width, opacity, opacity is > 0 and < 1 ? _leadingPaint ??= new() : null);
            }
            using var clip = _style.ClipContents(context, _face);
            UiMenuContentLayout.Paint(context, definition.LeadingContent(content, reveal.HasValue), body, input, menu with { ItemHeight = body.Height },
                label, icon, trailing, trailing, 0, 0, wrapLabel: true, supporting, definition.Typography(context),
                definition.SelectedIcon.IsEmpty ? MaterialMenuCheck : definition.SelectedIcon, MaterialSubmenuMarker(menu.RightToLeft), reveal);
        }

        internal override void PaintFocus(UiControlContext context)
        {
            var ink = context.Theme.ForcedColors?.HighlightText ?? _style.Foreground;
            _style.PaintOutline(context, _face, ink, 2);
        }

        public override void Dispose()
        {
            _interaction?.Dispose();
            _leadingPaint?.Dispose();
        }
    }

    private sealed class PlainMenuItemStyle : IUiMenuItemStyle
    {
        internal static readonly PlainMenuItemStyle Instance = new();
        public UiMenuItemPaint CreatePaint(Action? requestFrame) => new PlainMenuItemPaint();
    }

    private sealed class PlainMenuItemPaint : UiMenuItemPaint
    {
        private MaterialRipple? _ripple;
        private UiRect _bounds;

        internal void PaintTouch(UiControlContext context, UiRect bounds, UiMenuItemContent content,
            UiButtonInteraction input, UiMenuOptions options, UiColor ink)
        {
            _bounds = bounds;
            if (context.Theme.ForcedColors is not null)
            {
                _ripple = null;
                return;
            }
            var touch = context.Immediate.IsTouchContact;
            var shapeBounds = content.VisualGroupBounds ?? bounds;
            var radius = content.VisualGroupBounds.HasValue ? content.VisualGroupHovered ? 12 : 8 : 0;
            var shape = new UiRoundedSurfaceStyle(default, ink, radius, default, default, RoundBottomCorners: true);
            MaterialRipple.Paint(ref _ripple, context, bounds, shape, ink, new(touch && input.Activated,
                touch && input.Hovered, touch && input.Held), UiInteraction.None, context.IsEnabled,
                useFocusRing: false, reducedMotion: options.ReducedMotion, shapeBounds: shapeBounds, patternedTouch: true);
        }

        internal override void PaintFocus(UiControlContext context) => context.FocusOutline(_bounds, 2);
        public override void Dispose() { }
    }

    private static UiCornerRadii RestingCorners(Material3MenuItemPosition position) => position switch
    {
        Material3MenuItemPosition.Leading => new(12, 12, 4, 4),
        Material3MenuItemPosition.Trailing => new(4, 4, 12, 12),
        _ => new(4, 4, 4, 4)
    };

    private static UiRect Inset(UiRect rect, UiEdgeInsets insets)
        => new(rect.X + insets.Left, rect.Y + insets.Top, MathF.Max(0, rect.Width - insets.Left - insets.Right),
            MathF.Max(0, rect.Height - insets.Top - insets.Bottom));

}
