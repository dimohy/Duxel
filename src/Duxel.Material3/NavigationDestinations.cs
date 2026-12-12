using Duxel.Core;

namespace Duxel.Material3;

/// <summary>A destination in a Material navigation bar or rail. Label supplies its accessible name.</summary>
/// <remarks>IconPosition overrides the short bar or wide rail layout. A wide rail defaults to its expansion state.</remarks>
[UiDslOptions]
public sealed record Material3NavigationItem(string Value, string Label, Material3Symbol Symbol,
    bool Enabled = true, bool AlwaysShowLabel = true, bool IconOnly = false, Material3Symbol? SelectedSymbol = null,
    Material3NavigationItemColors? Colors = null, UiInteractionSource? InteractionSource = null,
    Material3NavigationIconPosition? IconPosition = null)
{
    [UiDslOptions]
    public UiWidget? IconContent { get; init; }
    [UiDslOptions]
    public UiWidget? SelectedIconContent { get; init; }
    /// <summary>Optional visual label, measured in the destination and named for accessibility by Label.</summary>
    [UiDslOptions]
    public UiWidget? LabelContent { get; init; }

    /// <summary>Optional state-specific indicator padding for a wide rail destination.</summary>
    [UiDslOptions]
    public Material3WideNavigationRailIndicatorPadding? IndicatorPadding { get; init; }
}

public enum Material3NavigationIconPosition { Top, Start }

public enum Material3ShortNavigationBarArrangement { EqualWeight, Centered }

/// <summary>Optional overrides for the Material navigation destination color roles.</summary>
[UiDslOptions]
public sealed record Material3NavigationItemColors(UiColor? SelectedIcon = null, UiColor? SelectedLabel = null,
    UiColor? Indicator = null, UiColor? UnselectedIcon = null, UiColor? UnselectedLabel = null,
    UiColor? DisabledIcon = null, UiColor? DisabledLabel = null)
{
    /// <summary>Optional selected label color for an adaptive destination whose icon sits at the start edge.</summary>
    [UiDslOptions]
    public UiColor? SelectedStartLabel { get; init; }
}

public static partial class Material
{
    public static UiWidget NavigationBar(string label, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, bool reducedMotion = false)
        => NavigationBar(ConfiguredDestinations<BottomDestinations>(label, selected, destinations, vertical: false, reducedMotion));

    public static UiWidget NavigationBar(string label, UiBinding<string?> selected, Material3NavigationItem[] destinations,
        Material3NavigationBarOptions options, bool reducedMotion = false)
    {
        ValidateNavigationBarOptions(options);
        return NavigationBar(ConfiguredDestinations<BottomDestinations>(label, selected, destinations, vertical: false, reducedMotion), options);
    }

    public static UiWidget NavigationRail(string label, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, bool reducedMotion = false)
        => NavigationRail(ConfiguredDestinations<RailDestinations>(label, selected, destinations, vertical: true, reducedMotion));

    public static UiWidget NavigationRail(string label, UiBinding<string?> selected, Material3NavigationItem[] destinations,
        Material3NavigationRailOptions options, bool reducedMotion = false)
    {
        ValidateNavigationRailOptions(options);
        return NavigationRail(ConfiguredDestinations<RailDestinations>(label, selected, destinations, vertical: true, reducedMotion), options);
    }

    public static UiWidget ShortNavigationBar(string label, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, bool reducedMotion = false,
        Material3ShortNavigationBarArrangement arrangement = Material3ShortNavigationBarArrangement.EqualWeight)
        => ShortNavigationBarCore(label, selected, destinations, null, reducedMotion, arrangement);

    public static UiWidget ShortNavigationBar(string label, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, Material3ShortNavigationBarOptions options, bool reducedMotion = false,
        Material3ShortNavigationBarArrangement arrangement = Material3ShortNavigationBarArrangement.EqualWeight)
    {
        ArgumentNullException.ThrowIfNull(options);
        ValidateShortNavigationBarOptions(options);
        return ShortNavigationBarCore(label, selected, destinations, options, reducedMotion, arrangement);
    }

    private static UiWidget ShortNavigationBarCore(string label, UiBinding<string?> selected, Material3NavigationItem[] destinations,
        Material3ShortNavigationBarOptions? options, bool reducedMotion, Material3ShortNavigationBarArrangement arrangement)
    {
        ValidateShortNavigationArrangement(arrangement);
        var items = ConfiguredDestinations<ShortDestinations>(label, selected, destinations, vertical: false, reducedMotion,
            shortArrangement: arrangement);
        return WrapShortNavigationBar(items, options);
    }

    public static UiWidget WideNavigationRail(string label, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, UiBinding<bool>? expanded = null, bool reducedMotion = false)
        => WrapDestinations<RailDestinations>(ConfiguredDestinations<WideRailDestinations>(label, selected, destinations,
            vertical: true, reducedMotion, expanded));

    private static UiWidget ConfiguredDestinations<TStyle>(string label, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, bool vertical, bool reducedMotion, UiBinding<bool>? expanded = null,
        Material3ShortNavigationBarArrangement? shortArrangement = null, bool modal = false)
        where TStyle : INavigationStyle
    {
        ArgumentNullException.ThrowIfNull(destinations);
        var styles = new Dictionary<string, Material3NavigationItem>(destinations.Length, StringComparer.Ordinal);
        var items = new UiTabOption[destinations.Length];
        for (var index = 0; index < destinations.Length; index++)
        {
            var destination = destinations[index];
            ArgumentNullException.ThrowIfNull(destination);
            ArgumentException.ThrowIfNullOrWhiteSpace(destination.Value);
            ArgumentException.ThrowIfNullOrWhiteSpace(destination.Label);
            if (destination.IconPosition is { } position && (uint)position > (uint)Material3NavigationIconPosition.Start)
                throw new ArgumentOutOfRangeException(nameof(destinations), "Unknown navigation icon position.");
            if (destination.IndicatorPadding is { } padding)
            {
                if (!TStyle.IsAdaptiveRail)
                    throw new ArgumentException("Indicator padding is supported only for wide rail destinations.", nameof(destinations));
                padding.Validate();
            }
            if (!styles.TryAdd(destination.Value, destination))
                throw new ArgumentException($"Duplicate navigation destination '{destination.Value}'.", nameof(destinations));
            var normalIcon = destination.IconContent is { } custom ? TabWidgetIcon(custom) : TabSymbol(destination.Symbol);
            var activeIcon = destination.SelectedIconContent is { } selectedContent ? TabWidgetIcon(selectedContent)
                : destination.SelectedSymbol is { } selectedSymbol ? TabSymbol(selectedSymbol) : normalIcon;
            var icon = normalIcon == activeIcon ? normalIcon : new UiTabIcon((context, bounds, ink, active, interaction) =>
                (active ? activeIcon : normalIcon).Paint(context, bounds, ink, active, interaction));
            items[index] = new(destination.Value, destination.Label, destination.Enabled, icon, destination.IconOnly);
        }

        var measuresSelectedIcon = Array.Exists(destinations, static item => item.SelectedIconContent is not null ||
                item.IconContent is not null && item.SelectedSymbol.HasValue);
        var tabList = new MaterialTabList<TStyle>(label, selected, items,
            DestinationOptions<TStyle>(vertical) with
            {
                ReducedMotion = reducedMotion,
                ReserveSelectedSpace = !measuresSelectedIcon
            }, styles, expanded, shortArrangement, modal);
        foreach (var destination in destinations)
        {
            tabList.OwnNavigationIcons(destination.Value, destination.IconContent, destination.SelectedIconContent);
            tabList.OwnNavigationLabel(destination.Value, destination.LabelContent);
        }
        return tabList;
    }

    private struct DestinationMotion
    {
        internal string? Key;
        internal UiControlInteraction? Interaction;
        private UiFloatSpringAnimation _indicator;
        private UiFloatSpringAnimation _alpha;
        internal MaterialRipple? Ripple;
        internal UiPaintGroup? LabelPaint;
        private MaterialColorTransition _iconColor, _labelColor;
        private bool _colorsInitialized;

        internal readonly void Dispose()
        {
            Interaction?.Dispose();
            LabelPaint?.Dispose();
        }

        internal (float Spatial, float Effects) Sample(UiControlContext context, bool selected, bool snap, bool adaptive)
        {
            var ui = context.Immediate;
            var now = ui.GetTime();
            var target = selected ? 1f : 0f;
            // Adaptive NavigationItem drives indicator geometry and opacity with the same spring.
            var spatialRole = adaptive ? Material3SpringRole.DefaultSpatial : Material3SpringRole.FastSpatial;
            var width = _indicator.Advance(now, target, snap, Material3Theme.Spring(context.Theme, spatialRole));
            var alpha = adaptive ? width : _alpha.Advance(now, target, snap,
                Material3Theme.Spring(context.Theme, Material3SpringRole.DefaultEffects));
            if (_indicator.IsRunning || !adaptive && _alpha.IsRunning)
                ui.RequestFrameAt(now + 1d / 60);
            return (Math.Clamp(width, 0, 1), Math.Clamp(alpha, 0, 1));
        }

        internal (UiColor Icon, UiColor Label) SampleColors(UiImmediateContext ui, UiColor icon, UiColor label, bool snap)
        {
            var now = ui.GetTime();
            if (!_colorsInitialized)
            {
                _colorsInitialized = true;
                _iconColor = new(icon, now);
                _labelColor = new(label, now);
            }
            var spring = Material3Theme.Spring(new UiControlContext(ui).Theme, Material3SpringRole.DefaultEffects);
            var iconInk = _iconColor.Advance(now, icon, spring, snap);
            var labelInk = _labelColor.Advance(now, label, spring, snap);
            if (!_iconColor.Settled || !_labelColor.Settled)
                ui.RequestFrameAt(now + 1d / 60);
            return (iconInk, labelInk);
        }
    }

    private static UiVector2 MeasureStandardDestination<TStyle>(UiControlContext context, UiTabOption item, UiWidget? label = null)
        where TStyle : INavigationStyle
    {
        using var typography = context.BeginTypography<UiMediumTypeface, LabelMediumScale>(!item.IconOnly);
        var text = item.IconOnly ? default : label is null ? context.MeasureTextBlock(item.Label).Size
            : MeasureDestinationLabelContent(context, label, context.LayoutConstraints.MaxWidth, large: false);
        return new(MathF.Max(TStyle.MinWidth, text.X + 24), MathF.Max(TStyle.Height, text.Y + 40));
    }

    private static UiWidget? DestinationIcon(Material3NavigationItem? item, bool selected)
    {
        if (item is null)
            return null;
        if (selected && item.SelectedIconContent is { } active)
            return active;
        return selected && item.SelectedSymbol.HasValue ? null : item.IconContent;
    }

    private static UiVector2 MeasureDestinationIcon(UiControlContext context, UiWidget? icon, float width, float height)
        => icon is null ? new(MathF.Min(24, width), MathF.Min(24, height))
            : context.MeasureConstrained(icon, new(0, width, 0, height));

    private static UiControlTextBlock StandardDestinationLabel(UiControlContext context, UiTabOption item, float width)
        => item.IconOnly || width <= 0 ? default : context.MeasureTextBlock(
            float.IsFinite(width) ? context.WrapText(item.Label, width) : item.Label);

    private static UiTextDefaults DestinationText(in UiTheme theme, bool large)
        => ToTextDefaults(theme, large ? Material3TextStyle.LabelLarge : Material3TextStyle.LabelMedium);

    private static UiVector2 MeasureDestinationLabelContent(UiControlContext context, UiWidget content, float width,
        bool large, UiColor? color = null)
    {
        var ui = context.Immediate;
        using var defaults = ui.BeginTextDefaults(DestinationText(ui.GetStyle(), large) with { Color = color });
        return ui.MeasureClippedLayoutDecoration(content, new(0, MathF.Max(0, width), 0, context.LayoutConstraints.MaxHeight));
    }

    private static UiVector2 MeasureStackedDestination<TStyle>(UiControlContext context, UiTabOption item,
        UiWidget? icon, UiWidget? labelContent, float laneWidth) where TStyle : INavigationStyle
    {
        using var typography = context.BeginTypography<UiMediumTypeface, LabelMediumScale>(!item.IconOnly);
        var iconSize = MeasureDestinationIcon(context, icon, laneWidth, context.LayoutConstraints.MaxHeight);
        var labelSize = labelContent is null || item.IconOnly ? StandardDestinationLabel(context, item, laneWidth).Size
            : MeasureDestinationLabelContent(context, labelContent, laneWidth, large: false);
        var contentHeight = item.IconOnly ? TStyle.Height : iconSize.Y + labelSize.Y + 16;
        var iconWidth = iconSize.X + (TStyle.IsBaselineRail ? 32 : 88);
        var naturalWidth = MathF.Max(TStyle.MinWidth, MathF.Max(iconWidth, labelSize.X));
        return new(TStyle.IsBaselineRail ? MathF.Min(laneWidth, naturalWidth) : naturalWidth,
            MathF.Max(TStyle.Height, contentHeight));
    }

    private static void PaintStandardDestination<TStyle>(UiControlContext context, UiTabOption item, UiRect bounds,
        bool selected, UiButtonInteraction visual, UiTabListOptions options, Material3NavigationItem? style,
        float expansion, bool expanded, ref DestinationMotion motion)
        where TStyle : INavigationStyle
    {
        var ui = context.Immediate;
        var theme = context.Theme;
        var forced = theme.ForcedColors;
        var adaptive = TStyle.AdaptivePlacement && style is not null;
        var inline = adaptive ? DestinationInlineProgress(style!, expansion) : 0;
        var targetStart = TStyle.IsAdaptiveRail && style is not null && WideRailTargetsStart(style, expanded);
        var useStartColor = TStyle.IsAdaptiveRail ? targetStart : inline >= .5f;
        ref readonly var palette = ref Material3Theme.Colors(theme);
        var colors = style?.Colors;
        var indicatorInk = palette.OnSecondaryContainer ?? palette.OnPrimaryContainer;
        var selectedIcon = colors?.SelectedIcon ?? indicatorInk;
        var selectedLabel = (adaptive && useStartColor ? colors?.SelectedStartLabel : null) ??
            colors?.SelectedLabel ?? (useStartColor ? indicatorInk : palette.Secondary ?? palette.OnSurface);
        var inactiveIcon = colors?.UnselectedIcon ?? palette.OnSurfaceVariant ?? palette.OnSurface;
        var inactiveLabel = colors?.UnselectedLabel ?? palette.OnSurfaceVariant ?? palette.OnSurface;
        var indicator = forced?.Highlight ?? colors?.Indicator ?? palette.SecondaryContainer ?? palette.PrimaryContainer;
        var iconInk = selected ? selectedIcon : inactiveIcon;
        var textInk = selected ? selectedLabel : inactiveLabel;
        if (forced.HasValue)
        {
            iconInk = selected ? forced.Value.HighlightText : forced.Value.CanvasText;
            textInk = forced.Value.CanvasText;
        }
        if (!context.IsEnabled)
        {
            iconInk = forced?.GrayText ?? colors?.DisabledIcon ?? Material3Theme.WithOpacity(inactiveIcon, .38f);
            textInk = forced?.GrayText ?? colors?.DisabledLabel ?? Material3Theme.WithOpacity(inactiveLabel, .38f);
        }

        var snap = options.ReducedMotion || ui.HostPrefersReducedMotion || forced.HasValue;
        var (spatial, effects) = motion.Sample(context, selected, snap, TStyle.AdaptivePlacement);
        (iconInk, textInk) = motion.SampleColors(ui, iconInk, textInk, snap);
        var alwaysShow = adaptive || (style?.AlwaysShowLabel ?? true);
        var largeLabel = TStyle.IsAdaptiveRail && (targetStart || inline >= .5f);
        var labelContent = item.IconOnly ? null : style?.LabelContent;
        using var mediumTypography = context.BeginTypography<UiMediumTypeface, LabelMediumScale>(
            !item.IconOnly && labelContent is null && !largeLabel);
        using var largeTypography = context.BeginTypography<UiMediumTypeface, LabelLargeScale>(
            !item.IconOnly && labelContent is null && largeLabel);
        var label = labelContent is not null || item.IconOnly ? default
            : TStyle.StandardNavigation ? StandardDestinationLabel(context, item, bounds.Width) : context.MeasureTextBlock(item.Label);
        var ownedIcon = DestinationIcon(style, selected);
        var indicatorPadding = TStyle.IsAdaptiveRail ? ResolveAdaptiveIndicatorPadding(style, item.IconOnly, inline) : null;
        UiVector2 iconSize;
        using (ui.BeginTextDefaults(new UiTextDefaults(Color: iconInk)))
            iconSize = adaptive
                ? MeasureAdaptiveIcon(context, ownedIcon, bounds.Width, bounds.Height, inline, TStyle.IsAdaptiveRail, item.IconOnly,
                    indicatorPadding)
                : MeasureDestinationIcon(context, ownedIcon, bounds.Width, bounds.Height);
        var labelWidth = adaptive ? AdaptiveDestinationLabelWidth(bounds.Width, iconSize.X, inline, TStyle.IsAdaptiveRail,
            indicatorPadding) : bounds.Width;
        if (adaptive && labelContent is null && !item.IconOnly)
            label = ConstrainDestinationLabel(context, item.Label, label, labelWidth);
        var labelSize = labelContent is null ? label.Size
            : MeasureDestinationLabelContent(context, labelContent, labelWidth, largeLabel, textInk);
        var labelPosition = alwaysShow ? 1 : spatial;
        var geometry = TStyle.StandardNavigation
            ? PlaceStackedDestination(bounds, iconSize, labelSize.Y, item.IconOnly, labelPosition,
                item.IconOnly && TStyle.IsBaselineRail ? 32 : 8)
            : PlaceAdaptiveDestination(bounds, iconSize, labelSize, inline, TStyle.IsAdaptiveRail, targetStart, item.IconOnly,
                options.RightToLeft, indicatorPadding);
        var strip = geometry.Indicator;
        var radius = MathF.Min(strip.Width, strip.Height) / 2;
        using var clip = context.Clip(bounds);
        if (spatial > 0 && effects > 0 && strip.Width > 0 && strip.Height > 0)
        {
            var activeWidth = strip.Width * spatial;
            context.Frame(strip with { X = strip.X + (strip.Width - activeWidth) / 2, Width = activeWidth },
                Material3Theme.WithOpacity(indicator, effects), default, MathF.Min(radius, activeWidth / 2), 0);
        }
        var external = motion.Interaction?.Update(ui, visual, context.IsEnabled) ?? UiInteraction.None;
        MaterialRipple.Paint(ref motion.Ripple, context, strip, new(default, selectedIcon, radius, default, default,
            RoundBottomCorners: true), selectedIcon, visual, external, context.IsEnabled,
            useFocusRing: Material3Theme.IsExpressive(theme), reducedMotion: snap);
        if (ownedIcon is not null)
        {
            using var placement = ui.BeginDecorationPlacement(bounds, options.RightToLeft);
            using var iconDefaults = ui.BeginTextDefaults(new UiTextDefaults(Color: iconInk));
            if (geometry.Icon.Width > 0 && geometry.Icon.Height > 0)
                ui.RenderLayoutDecoration(ownedIcon, geometry.Icon, paintClip: bounds);
        }
        else
            PaintNavigationIcon(context, item.Icon, geometry.Icon, bounds, iconInk, selected, visual, options.RightToLeft);
        var labelOpacity = alwaysShow ? 1 : effects;
        if (TStyle.IsAdaptiveRail)
        {
            var distanceFromMidpoint = 2 * inline - 1;
            labelOpacity *= distanceFromMidpoint * distanceFromMidpoint;
        }
        if (labelContent is not null)
        {
            var labelBounds = geometry.Label;
            if (!adaptive)
                labelBounds = labelBounds with { X = labelBounds.X + (labelBounds.Width - labelSize.X) / 2, Width = labelSize.X };
            PaintDestinationLabelContent(ui, labelContent, labelBounds, textInk, largeLabel, labelOpacity, ref motion.LabelPaint);
        }
        else if (!item.IconOnly && labelOpacity > 0)
        {
            using var labelClip = adaptive && geometry.Label.Width < label.Size.X ? context.Clip(geometry.Label) : default;
            context.TypographyTextBlock(label, geometry.Label,
                Material3Theme.WithOpacity(textInk, labelOpacity), UiItemHorizontalAlign.Center);
        }
    }

    private static void PaintDestinationLabelContent(UiImmediateContext ui, UiWidget label, UiRect bounds,
        UiColor ink, bool large, float opacity, ref UiPaintGroup? fade)
    {
        if (opacity is <= 0 or >= 1)
        {
            fade?.Dispose();
            fade = null;
        }
        if (opacity <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
            return;

        using var defaults = ui.BeginTextDefaults(DestinationText(ui.GetStyle(), large) with { Color = ink });
        ui.PushStyleColor(UiStyleColor.Text, ink);
        try
        {
            if (opacity < 1)
                ui.RenderCompositedLayoutDecoration(label, bounds, fade ??= new(), opacity, bounds);
            else
                ui.RenderLayoutDecoration(label, bounds, clipOverflow: true);
        }
        finally { ui.PopStyleColor(); }
    }

    private static DestinationGeometry PlaceStackedDestination(UiRect bounds, UiVector2 icon,
        float labelHeight, bool iconOnly, float labelPosition, float indicatorPadding)
    {
        var iconCenterY = (bounds.Height - icon.Y) / 2;
        var labeledY = MathF.Max(4, (bounds.Height - icon.Y - 8 - labelHeight) / 2);
        var iconY = bounds.Y + (iconOnly ? iconCenterY : float.Lerp(iconCenterY, labeledY, labelPosition));
        var centerX = bounds.X + bounds.Width / 2;
        var indicatorWidth = MathF.Min(bounds.Width, icon.X + 32);
        var indicatorHeight = MathF.Min(bounds.Height, icon.Y + indicatorPadding);
        return new(new(centerX - icon.X / 2, iconY, icon.X, icon.Y),
            new(centerX - indicatorWidth / 2, iconY + (icon.Y - indicatorHeight) / 2, indicatorWidth, indicatorHeight),
            new(bounds.X, iconY + icon.Y + 8, bounds.Width, labelHeight));
    }

}
