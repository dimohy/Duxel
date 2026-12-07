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
    Material3MenuItemColors? Disabled = null, Material3MenuItemColors? DisabledSelected = null, bool ReducedMotion = false);

public static partial class Material
{
    private static readonly Material3MenuItemOptions DefaultMenuItem = new();
    private static readonly UiMenuIcon MaterialMenuCheck = Symbol(Material3Symbol.Check);
    private static readonly UiMenuIcon MaterialMenuAfter = UiMenuIcon.Create<MenuAfterMark, MenuAfterMark>();
    private static readonly UiMenuIcon MaterialMenuBefore = UiMenuIcon.Create<MenuBeforeMark, MenuBeforeMark>();
    private static readonly UiMenuTextStyles MaterialMenuText = new(
        static context => context.BeginTypography<UiSemiboldTypeface, LabelLargeScale>(),
        static context => context.BeginTypography<UiRegularTypeface, BodyMediumScale>(),
        static context => context.BeginTypography<UiRegularTypeface, BodyMediumScale>())
    {
        SlotLabel = ToTextDefaults(Material3TextStyle.LabelLarge),
        SlotSupporting = ToTextDefaults(Material3TextStyle.BodyMedium),
        SlotTrailing = ToTextDefaults(Material3TextStyle.BodyMedium)
    };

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
    {
        ArgumentNullException.ThrowIfNull(options);
        if ((uint)options.Position > (uint)Material3MenuItemPosition.Trailing ||
            options.Color is { } color && (uint)color > (uint)Material3MenuGroupColor.Vibrant)
            throw new ArgumentOutOfRangeException(nameof(options));
        var padding = options.ContentPadding ?? new(12);
        if (!ValidSurfaceDimension(padding.Left) || !ValidSurfaceDimension(padding.Top) ||
            !ValidSurfaceDimension(padding.Right) || !ValidSurfaceDimension(padding.Bottom) ||
            !float.IsFinite(padding.Left + padding.Right) || !float.IsFinite(padding.Top + padding.Bottom))
            throw new ArgumentOutOfRangeException(nameof(options), "Menu item padding must be finite and nonnegative.");
        options.Corners?.Validate();
        options.SelectedCorners?.Validate();
        return item with { ItemStyle = new MenuItemDefinition(options, padding, source, selectedIcon) };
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
        internal float WidthPadding => Padding.Left + Padding.Right + 8;
        internal float HeightPadding(UiMenuItemContent content) => Padding.Top + Padding.Bottom + 2 * VerticalMargin(content);
        public UiMenuItemPaint CreatePaint(Action? requestFrame) => new StyledMenuItemPaint(this, requestFrame);
    }

    private static float VerticalMargin(UiMenuItemContent content) => content.SubText is null && content.Slots?.Supporting is null ? 0 : 2;

    private sealed class StyledMenuItemPaint(MenuItemDefinition definition, Action? requestFrame) : UiMenuItemPaint
    {
        private readonly UiControlInteraction? _interaction = definition.Source is { } source
            ? new(source, requestFrame ?? IgnoreInvalidation) : null;
        private MaterialEffectsSpring _shapeMotion, _colorMotion;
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
            var snap = options.ReducedMotion || ui.HostPrefersReducedMotion || forced.HasValue;
            var expressive = Material3Theme.IsExpressive(context.Theme);
            var shapeProgress = Math.Clamp(_shapeMotion.Update(ui, selected ? 1 : 0, snap,
                expressive ? .6 : .9, expressive ? 800 : 1400), 0, 1);
            var colorProgress = Math.Clamp(_colorMotion.Update(ui, selected ? 1 : 0, snap, 1, 3800), 0, 1);
            var margin = VerticalMargin(content);
            _face = Inset(row, new(4, margin));
            var size = new UiVector2(_face.Width, _face.Height);
            var rest = options.Corners?.Resolve(size, menu.RightToLeft) ?? RestingCorners(options.Position);
            var chosen = options.SelectedCorners?.Resolve(size, menu.RightToLeft) ?? new UiCornerRadii(12, 12, 12, 12);
            float Corner(float a, float b) => a + (b - a) * shapeProgress;
            var corners = new UiCornerRadii(Corner(rest.TopLeft, chosen.TopLeft), Corner(rest.TopRight, chosen.TopRight),
                Corner(rest.BottomRight, chosen.BottomRight), Corner(rest.BottomLeft, chosen.BottomLeft)).Fit(size);
            var vibrant = options.Color == Material3MenuGroupColor.Vibrant;
            var defaultLabel = vibrant ? colors.OnTertiaryContainer ?? colors.OnSurface : content.VisualGroupForeground ?? colors.OnSurface;
            var defaultSelected = vibrant ? colors.OnTertiary ?? colors.OnSurface : colors.OnTertiaryContainer ?? colors.OnSurface;
            var chosenFill = options.Selected?.Container ?? (vibrant ? colors.Tertiary : colors.TertiaryContainer)
                ?? colors.SecondaryContainer ?? colors.PrimaryContainer;
            var restFill = options.Rest?.Container ?? default;
            var state = enabled ? (selected ? options.Selected : options.Rest) : (selected ? options.DisabledSelected : options.Disabled);
            var fill = enabled ? InterpolateFill(restFill, chosenFill, colorProgress)
                : state?.Container ?? (selected && !vibrant ? Material3Theme.WithOpacity(chosenFill, .38f) : default);
            var label = selected ? options.Selected?.Text ?? defaultSelected : options.Rest?.Text ?? defaultLabel;
            var secondary = !vibrant && !selected ? colors.OnSurfaceVariant ?? label : label;
            label = state?.Text ?? (enabled ? label : Material3Theme.WithOpacity(label, .38f));
            var icon = state?.Leading ?? (enabled ? secondary : label);
            var trailing = state?.Trailing ?? (enabled ? secondary : label);
            var supporting = state?.Supporting ?? (enabled ? secondary : label);
            if (forced is { } contrast)
            {
                var highlight = selected || input.Hovered || input.Held || input.FocusVisible;
                fill = highlight && enabled ? contrast.Highlight : contrast.Canvas;
                label = icon = trailing = supporting = !enabled ? contrast.GrayText : highlight ? contrast.HighlightText : contrast.CanvasText;
            }
            _style = new(fill, label, corners.Uniform ? corners.TopLeft : 0, default, default,
                RoundBottomCorners: true, Corners: corners.Uniform ? null : corners);
            _style.Paint(context, _face);
            var external = _interaction?.Update(ui, input with { Focused = input.FocusVisible }, enabled) ?? UiInteraction.None;
            MaterialRipple.Paint(ref _ripple, context, _face, _style, label, input, external, enabled,
                useFocusRing: false, reducedMotion: snap);
            var padding = definition.Padding;
            if (menu.RightToLeft)
                padding = padding with { Left = padding.Right, Right = padding.Left };
            var body = Inset(_face, padding);
            if (body.Width <= 0 || body.Height <= 0)
                return;
            using var clip = _style.ClipContents(context, _face);
            UiMenuContentLayout.Paint(context, content, body, input, menu with { ItemHeight = body.Height },
                label, icon, trailing, trailing, 0, 0, wrapLabel: true, supporting, MaterialMenuText,
                definition.SelectedIcon.IsEmpty ? MaterialMenuCheck : definition.SelectedIcon, MaterialSubmenuMarker(menu.RightToLeft));
        }

        internal override void PaintFocus(UiControlContext context)
        {
            var ink = context.Theme.ForcedColors?.HighlightText ?? _style.Foreground;
            _style.PaintOutline(context, _face, ink, 2);
        }

        public override void Dispose() => _interaction?.Dispose();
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

    private static UiColor InterpolateFill(UiColor from, UiColor to, float fraction)
    {
        var a = from.Rgba >> 24;
        var b = to.Rgba >> 24;
        var alpha = (byte)MathF.Round(a + ((float)b - a) * fraction);
        if (a == 0 || b == 0)
            return new((a == 0 ? to.Rgba : from.Rgba) & 0x00ffffffu | ((uint)alpha << 24));
        byte Component(int shift)
        {
            var start = (byte)(from.Rgba >> shift);
            var end = (byte)(to.Rgba >> shift);
            return (byte)MathF.Round(start + (end - start) * fraction);
        }
        return new(Component(0), Component(8), Component(16), alpha);
    }
}
