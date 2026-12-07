using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Overrides the colors of selected and unselected Material drawer destinations.</summary>
[UiDslOptions]
public sealed record Material3NavigationDrawerItemColors(
    UiColor? SelectedContainer = null, UiColor? UnselectedContainer = null,
    UiColor? SelectedIcon = null, UiColor? UnselectedIcon = null,
    UiColor? SelectedText = null, UiColor? UnselectedText = null,
    UiColor? SelectedBadge = null, UiColor? UnselectedBadge = null);

/// <summary>Appearance and motion options for a Material drawer destination.</summary>
[UiDslOptions]
public sealed record Material3NavigationDrawerItemOptions(Material3NavigationDrawerItemColors? Colors = null,
    Material3SurfaceCorners? Corners = null, Material3SurfacePolygon? Polygon = null, bool ReducedMotion = false);

public static partial class Material
{
    /// <summary>Creates a drawer row whose selected state and click action are controlled by the caller.</summary>
    public static UiWidget NavigationDrawerItem(string label, UiBinding<bool> selected, Action onClick,
        UiWidget? icon = null, UiWidget? badge = null, bool enabled = true,
        Material3NavigationDrawerItemOptions? options = null, UiInteractionSource? interactionSource = null)
        => NavigationDrawerItem(label, new UiText<DrawerItemLabel>(label), selected, onClick, icon, badge, enabled, options, interactionSource);

    /// <summary>Creates a drawer row with custom label content and an accessible label.</summary>
    public static UiWidget NavigationDrawerItem(string label, UiWidget labelContent, UiBinding<bool> selected, Action onClick,
        UiWidget? icon = null, UiWidget? badge = null, bool enabled = true,
        Material3NavigationDrawerItemOptions? options = null, UiInteractionSource? interactionSource = null)
    {
        ArgumentNullException.ThrowIfNull(selected);
        return CreateNavigationDrawerItem(label, labelContent, () => selected.Value, onClick,
            icon, badge, enabled, options, interactionSource);
    }

    /// <summary>Creates a drawer row that writes its value to a shared destination binding when activated.</summary>
    public static UiWidget NavigationDrawerItem(string label, string value, UiBinding<string?> selection,
        UiWidget? icon = null, UiWidget? badge = null, bool enabled = true,
        Material3NavigationDrawerItemOptions? options = null, UiInteractionSource? interactionSource = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        ArgumentNullException.ThrowIfNull(selection);
        return CreateNavigationDrawerItem(label, new UiText<DrawerItemLabel>(label), () => selection.Value == value, () => selection.Value = value,
            icon, badge, enabled, options, interactionSource);
    }

    private static UiWidget CreateNavigationDrawerItem(string label, UiWidget labelContent, Func<bool> isSelected,
        Action onClick, UiWidget? icon, UiWidget? badge, bool enabled,
        Material3NavigationDrawerItemOptions? options, UiInteractionSource? interactionSource)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(labelContent);
        ArgumentNullException.ThrowIfNull(onClick);
        options ??= DefaultDrawerItemOptions;
        if (options.Corners is not null && options.Polygon is not null)
            throw new ArgumentException("Specify one drawer item outline.", nameof(options));
        options.Corners?.Validate();

        var children = new List<UiWidget>(3);
        if (icon is not null)
            children.Add(icon);
        children.Add(labelContent);
        if (badge is not null)
            children.Add(badge);
        return new DrawerItem(new(children.ToArray(), icon is not null, badge is not null), label, isSelected, onClick,
            enabled, options, interactionSource);
    }

    private static readonly Material3NavigationDrawerItemOptions DefaultDrawerItemOptions = new();
    private static readonly UiTextDefaults DefaultDrawerTextStyle = ToTextDefaults(Material3TextStyle.BodyLarge);

    private readonly struct DrawerItemLabel : IUiTextPresentation
    {
        public static bool CanArrange => true;
        public static bool CanRetainMeasurement => true;
        public static UiVector2 Measure(UiControlContext context, string text) => InheritedMaterialText.Measure(context, text);
        public static void Render(UiControlContext context, string text, UiColor? color)
            => InheritedMaterialText.Render(context, text, color ?? context.TextDefaults.Color);
    }

    private readonly record struct DrawerItemPaint(UiColor Container, UiColor Text, UiColor Icon, UiColor Badge);

    private sealed class DrawerItem(DrawerItemSlots slots, string label, Func<bool> isSelected, Action onClick,
        bool enabled, Material3NavigationDrawerItemOptions options, UiInteractionSource? interactionSource)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(slots), IUiSurfaceInput
    {
        private MaterialRipple? _ripple;
        private UiControlInteraction? _interaction;

        string IUiSurfaceInput.Label => label;
        bool IUiSurfaceInput.Enabled => enabled;
        bool IUiSurfaceInput.Value => isSelected();
        UiSurfaceInputKind IUiSurfaceInput.Kind => UiSurfaceInputKind.Select;
        UiAccessibilityRole IUiSurfaceInput.AccessibilityRole => UiAccessibilityRole.Tab;
        void IUiSurfaceInput.Activate() => onClick();

        void IUiSurfaceInput.PaintInteraction(UiImmediateContext ui, UiControlContext context, UiRect surface,
            UiRoundedSurfaceStyle style, UiButtonInteraction input)
        {
            var interactive = enabled && context.IsEnabled && ui.IsHostWindowActive;
            var external = interactionSource is null
                ? UiInteraction.None : (_interaction ??= new(interactionSource, RequestFrame)).Update(ui, input, interactive);
            MaterialRipple.Paint(ref _ripple, context, surface, style, style.Foreground, input, external, interactive,
                Material3Theme.IsExpressive(context.Theme), options.ReducedMotion);
        }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            using var typography = context.BeginTextDefaults(context.TextDefaults.Merge(DefaultDrawerTextStyle));
            return base.MeasureContent(context);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            using var typography = context.BeginTextDefaults(context.TextDefaults.Merge(DefaultDrawerTextStyle));
            var layout = GetLayout(context, render: true);
            var paint = slots.Paint = ResolvePaint(context.Theme, isSelected(), enabled && context.IsEnabled);
            var size = new UiVector2(layout.Surface.Width, layout.Surface.Height);
            var corners = options.Corners?.Resolve(size, context.RightToLeft);
            var radius = corners is { Uniform: true } same ? same.TopLeft
                : corners is not null || options.Polygon is not null ? 0 : MathF.Min(size.X, size.Y) * .5f;
            var style = new UiRoundedSurfaceStyle(paint.Container, paint.Text, radius, default, default,
                RoundBottomCorners: true, Polygon: options.Polygon?.Outline, Corners: corners is { Uniform: false } ? corners : null);
            if (!enabled)
                ui.PushItemFlag(UiItemFlags.Disabled, true);
            try { ui.RenderContainer<UiPlainContainerPresentation>(Child, layout, style, input: this); }
            finally { if (!enabled) ui.PopItemFlag(); }
        }

        private DrawerItemPaint ResolvePaint(UiTheme theme, bool selected, bool active)
        {
            if (theme.ForcedColors is { } contrast)
            {
                var fill = selected && active ? contrast.Highlight : contrast.Canvas;
                var ink = !active ? contrast.GrayText : selected ? contrast.HighlightText : contrast.CanvasText;
                return new(fill, ink, ink, ink);
            }

            ref readonly var scheme = ref Material3Theme.Colors(theme);
            var colors = options.Colors;
            var fallback = selected ? scheme.OnSecondaryContainer ?? scheme.OnPrimaryContainer : scheme.OnSurfaceVariant ?? scheme.OnSurface;
            var text = (selected ? colors?.SelectedText : colors?.UnselectedText) ?? fallback;
            var icon = (selected ? colors?.SelectedIcon : colors?.UnselectedIcon) ?? fallback;
            var badge = (selected ? colors?.SelectedBadge : colors?.UnselectedBadge) ?? text;
            var container = selected ? colors?.SelectedContainer ?? scheme.SecondaryContainer ?? scheme.PrimaryContainer
                : colors?.UnselectedContainer ?? default;
            return active ? new(container, text, icon, badge)
                : new(container, Material3Theme.WithOpacity(text, .38f), Material3Theme.WithOpacity(icon, .38f),
                    Material3Theme.WithOpacity(badge, .38f));
        }

        protected override void OnDispose()
        {
            _interaction?.Dispose();
            base.OnDispose();
        }
    }

    private sealed class DrawerItemSlots(UiWidget[] children, bool hasIcon, bool hasBadge) : UiArrangedChildrenWidget(children)
    {
        private const float MinHeight = 56;
        private const float StartPadding = 16;
        private const float EndPadding = 24;
        private const float Spacing = 12;
        private readonly int _labelIndex = hasIcon ? 1 : 0;
        internal DrawerItemPaint Paint { get; set; }

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var constraints = context.LayoutConstraints;
            var maxWidth = constraints.MaxWidth;
            var start = MathF.Min(StartPadding, maxWidth);
            var end = MathF.Min(EndPadding, maxWidth - start);
            var spacing = Spacing * ((hasIcon ? 1 : 0) + (hasBadge ? 1 : 0));
            var room = MathF.Max(0, maxWidth - start - end - spacing);
            var icon = hasIcon ? Measure(context, 0, room) : default;
            var badge = hasBadge ? Measure(context, _labelIndex + 1, room - icon.X) : default;
            var labelRoom = MathF.Max(0, room - icon.X - badge.X);
            var label = Measure(context, _labelIndex, labelRoom);

            var naturalWidth = start + icon.X + spacing + label.X + badge.X + end;
            var height = MathF.Max(MinHeight, MathF.Max(label.Y, MathF.Max(icon.Y, badge.Y)));
            var size = constraints.Constrain(new(float.IsFinite(maxWidth) ? maxWidth : naturalWidth, height));
            var labelStart = MathF.Min(size.X, start + icon.X + (hasIcon ? Spacing : 0));
            var badgeStart = size.X - end - badge.X;
            var rtl = context.RightToLeft;
            if (hasIcon)
                bounds[0] = Place(start, icon, size, rtl);
            bounds[_labelIndex] = Place(labelStart, label, size, rtl);
            if (hasBadge)
                bounds[_labelIndex + 1] = Place(badgeStart, badge, size, rtl);
            return size;
        }

        private UiVector2 Measure(UiControlContext context, int index, float width) =>
            width <= 0 || context.LayoutConstraints.MaxHeight <= 0 ? default
                : context.MeasureConstrained(Children[index], new(0, width, 0, context.LayoutConstraints.MaxHeight));

        private static UiRect Place(float start, UiVector2 slot, UiVector2 size, bool rtl)
            => new(rtl ? size.X - start - slot.X : start, (size.Y - slot.Y) * .5f, slot.X, slot.Y);

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            for (var i = 0; i < Children.Length; i++)
            {
                var local = layout[i];
                if (local.Width <= 0 || local.Height <= 0)
                    continue;
                var ink = i == _labelIndex ? Paint.Text : i < _labelIndex ? Paint.Icon : Paint.Badge;
                using var text = ui.BeginTextDefaults(new(Color: ink));
                ui.PushStyleColor(UiStyleColor.Text, ink);
                try
                {
                    ui.RenderParentDataChild(Children[i], null, local with { X = root.X + local.X, Y = root.Y + local.Y }, root);
                }
                finally { ui.PopStyleColor(); }
            }
        }
    }
}
