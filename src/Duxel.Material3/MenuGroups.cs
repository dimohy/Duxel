using Duxel.Core;

namespace Duxel.Material3;

public enum Material3MenuGroupPosition { Standalone, Leading, Middle, Trailing }

public enum Material3MenuGroupColor { Standard, Vibrant }

/// <summary>Surface options for one contiguous group of menu items.</summary>
[UiDslOptions]
public sealed record Material3MenuGroupOptions(Material3MenuGroupPosition Position = Material3MenuGroupPosition.Standalone,
    Material3MenuGroupColor Color = Material3MenuGroupColor.Standard, UiColor? ContainerColor = null,
    float TonalElevation = 0, float ShadowElevation = 3, Material3SurfaceBorder? Border = null,
    UiEdgeInsets? ContentPadding = null, Material3SurfaceCorners? Corners = null,
    Material3SurfaceCorners? InactiveCorners = null, bool ReducedMotion = false);

/// <summary>A command, checked binding, or named radio binding in a value-bound menu.</summary>
[UiDslOptions]
public sealed record Material3MenuEntry(string Value, string Label, bool Enabled = true, string? SupportingText = null,
    string? TrailingText = null, Material3MenuItemOptions? Options = null, UiBinding<bool>? Checked = null,
    string? RadioGroup = null, UiBinding<string>? RadioSelection = null, UiMenuItemSlots? Slots = null, UiWidget? Content = null,
    bool Interactive = false);

/// <summary>A named group of entries for a value-bound menu.</summary>
[UiDslOptions]
public sealed record Material3MenuGroup(string Label, Material3MenuEntry[] Items, Material3MenuGroupOptions? Options = null);

public static partial class Material
{
    private static readonly Material3MenuGroupOptions DefaultMenuGroup = new();

    /// <summary>Builds a value-bound menu from named groups of commands. Also available in YAML.</summary>
    public static UiWidget DropdownMenu(string label, UiBinding<string> selected, Material3MenuGroup[] groups)
        => CreateGroupedDropdownMenu(label, selected, groups, null, null);

    public static UiWidget DropdownMenu(string label, UiBinding<string> selected, Material3MenuGroup[] groups, Material3MenuSurfaceOptions surface)
        => CreateGroupedDropdownMenu(label, selected, groups, surface, null);

    public static UiWidget DropdownMenu(string label, UiBinding<string> selected, Material3MenuPopupOptions popup,
        Material3MenuGroup[] groups, Material3MenuSurfaceOptions? surface = null)
        => CreateGroupedDropdownMenu(label, selected, groups, surface, popup);

    private static UiWidget CreateGroupedDropdownMenu(string label, UiBinding<string> selected, Material3MenuGroup[] groups,
        Material3MenuSurfaceOptions? surface, Material3MenuPopupOptions? popup)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(selected);
        var entries = new List<UiMenuOption>();
        var commands = new HashSet<string>(StringComparer.Ordinal);
        var radioGroups = new Dictionary<string, (UiBinding<string> Binding, UiMenuRadioGroup Group)>(StringComparer.Ordinal);
        var radioBindings = new HashSet<UiBinding<string>>(ReferenceEqualityComparer.Instance);
        foreach (var group in groups)
        {
            ArgumentNullException.ThrowIfNull(group);
            ArgumentNullException.ThrowIfNull(group.Items);
            var items = Array.ConvertAll(group.Items, CreateItem);
            entries.AddRange(DropdownMenuGroup(group.Label, group.Options ?? DefaultMenuGroup, items));
        }
        return new UiMenu<DropdownMenuPresentation>(label, entries.ToArray(), value =>
        {
            if (commands.Contains(value))
                selected.Value = value;
        }, PopupOptions(popup, surface));

        UiMenuOption CreateItem(Material3MenuEntry item)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (item.Content is { } content)
            {
                if (item.Slots is not null || item.Checked is not null || item.RadioGroup is not null || item.RadioSelection is not null)
                    throw new ArgumentException("A content entry cannot also have slots or selection bindings.", nameof(groups));
                return item.Interactive ? UiMenuOption.Embedded(item.Value, item.Label, content, item.Enabled)
                    : UiMenuOption.Decorative(item.Value, item.Label, content);
            }
            if (item.Interactive)
                throw new ArgumentException("An interactive content entry requires a widget.", nameof(groups));
            var options = item.Options ?? DefaultMenuItem;
            if (item.RadioGroup is { } name)
            {
                if (item.Checked is not null || item.RadioSelection is not { } binding)
                    throw new ArgumentException("Radio entries require a radio selection binding and cannot also be checked.", nameof(groups));
                if (!radioGroups.TryGetValue(name, out var radio))
                {
                    if (!radioBindings.Add(binding))
                        throw new ArgumentException("Each radio group requires its own selection binding.", nameof(groups));
                    radio = (binding, new UiMenuRadioGroup(name, new(() => binding.Value, value =>
                    {
                        if (value is not null)
                            binding.Value = value;
                    })));
                    radioGroups.Add(name, radio);
                }
                else if (!ReferenceEquals(radio.Binding, binding))
                    throw new ArgumentException("Entries in one radio group must share a binding.", nameof(groups));
                return SelectableDropdownMenuItem(item.Value, item.Label, radio.Group, options, item.Enabled,
                    supportingText: item.SupportingText, trailingText: item.TrailingText) with { Slots = item.Slots };
            }
            if (item.RadioSelection is not null)
                throw new ArgumentException("A radio selection binding requires a group name.", nameof(groups));
            if (item.Checked is { } state)
                return CheckableDropdownMenuItem(item.Value, item.Label, state, options, item.Enabled,
                    supportingText: item.SupportingText, trailingText: item.TrailingText) with { Slots = item.Slots };
            commands.Add(item.Value);
            return DropdownMenuItem(item.Value, item.Label, options, item.Enabled,
                supportingText: item.SupportingText, trailingText: item.TrailingText) with { Slots = item.Slots };
        }
    }

    private static UiMenuVisualGroup GroupSurface(string label, Material3MenuGroupOptions options, UiInteractionSource? source)
    {
        if ((uint)options.Position > (uint)Material3MenuGroupPosition.Trailing ||
            (uint)options.Color > (uint)Material3MenuGroupColor.Vibrant ||
            !ValidSurfaceDimension(options.TonalElevation) || !ValidSurfaceDimension(options.ShadowElevation) ||
            options.Border is { } border && !ValidSurfaceDimension(border.Width))
            throw new ArgumentOutOfRangeException(nameof(options));
        var padding = options.ContentPadding ?? new(0, 2);
        if (!ValidSurfaceDimension(padding.Left) || !ValidSurfaceDimension(padding.Top) ||
            !ValidSurfaceDimension(padding.Right) || !ValidSurfaceDimension(padding.Bottom))
            throw new ArgumentOutOfRangeException(nameof(options), "Menu group padding must be finite and nonnegative.");
        options.Corners?.Validate();
        options.InactiveCorners?.Validate();
        return new(label, padding, gap: 2, invalidate => new MenuGroupSurface(options, source, invalidate));
    }

    private sealed class MenuGroupSurface(Material3MenuGroupOptions options, UiInteractionSource? source, Action? invalidate)
        : UiMenuGroupPaint
    {
        private readonly UiControlInteraction? _interaction = source is null ? null : new(source, invalidate ?? IgnoreInvalidation);
        private MaterialEffectsSpring _morph;
        private bool _visited;
        private UiBoxShadow? _shadow;

        private static void IgnoreInvalidation() { }

        internal override UiRoundedSurfaceStyle Paint(UiControlContext context, UiRect bounds, bool hovered, bool rightToLeft)
        {
            var ui = context.Immediate;
            hovered &= context.IsEnabled && ui.IsHostWindowActive && !ui.IsTouchContact;
            var external = _interaction?.Update(ui, new(false, hovered, false), context.IsEnabled) ?? UiInteraction.None;
            hovered |= (external & UiInteraction.Hover) != 0;
            _visited |= hovered;
            var theme = context.Theme;
            var expressive = Material3Theme.IsExpressive(theme);
            var fraction = Math.Clamp(_morph.Update(ui, _visited && !hovered ? 1 : 0,
                options.ReducedMotion || ui.HostPrefersReducedMotion || theme.ForcedColors.HasValue,
                expressive ? .6 : .9, expressive ? 800 : 1400), 0, 1);
            var size = new UiVector2(bounds.Width, bounds.Height);
            var basis = options.Corners?.Resolve(size, rightToLeft) ?? DefaultCorners(options.Position);
            var inactive = options.InactiveCorners?.Resolve(size, rightToLeft) ?? new UiCornerRadii(8, 8, 8, 8);
            var corners = new UiCornerRadii(
                basis.TopLeft + (inactive.TopLeft - basis.TopLeft) * fraction,
                basis.TopRight + (inactive.TopRight - basis.TopRight) * fraction,
                basis.BottomRight + (inactive.BottomRight - basis.BottomRight) * fraction,
                basis.BottomLeft + (inactive.BottomLeft - basis.BottomLeft) * fraction).Fit(size);

            ref readonly var colors = ref Material3Theme.Colors(theme);
            var forced = theme.ForcedColors;
            var container = options.ContainerColor ?? (options.Color == Material3MenuGroupColor.Vibrant
                ? colors.TertiaryContainer ?? colors.SurfaceContainer : colors.SurfaceContainerLow ?? colors.SurfaceContainer);
            var fill = forced?.Canvas ?? ElevatedSurfaceColor(in colors, container, AddSurfaceElevation(ui, options.TonalElevation));
            var ink = forced?.CanvasText ?? SurfaceContentColor(in colors, container, colors.OnSurface);
            var shadow = forced.HasValue ? default : MaterialSurfaceShadow(options.ShadowElevation);
            var shape = new UiRoundedSurfaceStyle(fill, ink, corners.Uniform ? corners.TopLeft : 0, shadow,
                default, RoundBottomCorners: true, BorderColor: options.Border?.Color ?? colors.Outline,
                BorderWidth: options.Border?.Width ?? (forced.HasValue ? 1 : 0), Corners: corners.Uniform ? null : corners);
            if (bounds.Width > 0 && bounds.Height > 0)
            {
                if (shadow != default)
                    shape.PaintShadow(context, bounds, _shadow ??= new(shadow));
                shape.Paint(context, bounds);
                shape.PaintBorder(context, bounds);
            }
            return shape;
        }

        private static UiCornerRadii DefaultCorners(Material3MenuGroupPosition position) => position switch
        {
            Material3MenuGroupPosition.Leading => new(16, 16, 8, 8),
            Material3MenuGroupPosition.Middle => new(8, 8, 8, 8),
            Material3MenuGroupPosition.Trailing => new(8, 8, 16, 16),
            _ => new(16, 16, 16, 16)
        };

        public override void Dispose()
        {
            _interaction?.Dispose();
            _shadow?.Dispose();
        }
    }
}
