using Duxel.Core;

namespace Duxel.Material3;

/// <summary>A destination in a Material navigation bar or rail. Label also names icon-only destinations.</summary>
/// <remarks>IconPosition overrides the short bar or wide rail layout. A wide rail defaults to its expansion state.</remarks>
[UiDslOptions]
public sealed record Material3NavigationItem(string Value, string Label, Material3Symbol Symbol,
    bool Enabled = true, bool AlwaysShowLabel = true, bool IconOnly = false, Material3Symbol? SelectedSymbol = null,
    Material3NavigationItemColors? Colors = null, UiInteractionSource? InteractionSource = null,
    Material3NavigationIconPosition? IconPosition = null);

public enum Material3NavigationIconPosition { Top, Start }

public enum Material3ShortNavigationBarArrangement { EqualWeight, Centered }

/// <summary>Optional overrides for the Material navigation destination color roles.</summary>
[UiDslOptions]
public sealed record Material3NavigationItemColors(UiColor? SelectedIcon = null, UiColor? SelectedLabel = null,
    UiColor? Indicator = null, UiColor? UnselectedIcon = null, UiColor? UnselectedLabel = null,
    UiColor? DisabledIcon = null, UiColor? DisabledLabel = null);

public static partial class Material
{
    public static UiWidget NavigationBar(string label, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, bool reducedMotion = false)
        => ConfiguredDestinations<BottomDestinations>(label, selected, destinations, vertical: false, reducedMotion);

    public static UiWidget NavigationRail(string label, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, bool reducedMotion = false)
        => ConfiguredDestinations<RailDestinations>(label, selected, destinations, vertical: true, reducedMotion);

    public static UiWidget ShortNavigationBar(string label, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, bool reducedMotion = false,
        Material3ShortNavigationBarArrangement arrangement = Material3ShortNavigationBarArrangement.EqualWeight)
    {
        if ((uint)arrangement > (uint)Material3ShortNavigationBarArrangement.Centered)
            throw new ArgumentOutOfRangeException(nameof(arrangement));
        return ConfiguredDestinations<ShortDestinations>(label, selected, destinations, vertical: false, reducedMotion,
            shortArrangement: arrangement);
    }

    public static UiWidget WideNavigationRail(string label, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, UiBinding<bool>? expanded = null, bool reducedMotion = false)
        => ConfiguredDestinations<WideRailDestinations>(label, selected, destinations, vertical: true, reducedMotion, expanded);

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
            if (!styles.TryAdd(destination.Value, destination))
                throw new ArgumentException($"Duplicate navigation destination '{destination.Value}'.", nameof(destinations));
            var icon = TabSymbol(destination.Symbol);
            if (destination.SelectedSymbol is { } selectedSymbol && selectedSymbol != destination.Symbol)
            {
                var normalIcon = icon;
                var selectedIcon = TabSymbol(selectedSymbol);
                icon = new((context, bounds, ink, active, interaction) =>
                    (active ? selectedIcon : normalIcon).Paint(context, bounds, ink, active, interaction));
            }
            items[index] = new(destination.Value, destination.Label, destination.Enabled, icon, destination.IconOnly);
        }

        var tabList = new MaterialTabList<TStyle>(label, selected, items,
            DestinationOptions<TStyle>(vertical) with { ReducedMotion = reducedMotion }, styles, expanded, shortArrangement, modal);
        if (modal)
            return tabList;
        if (TStyle.IsAdaptiveRail)
            return new UiContainerBox<UiBoxContainerLayout, NavigationSurface<RailDestinations>>(tabList, new(Padding: new(0, 4)));
        return TStyle.AdaptivePlacement
            ? new UiContainerBox<UiBoxContainerLayout, NavigationSurface<TStyle>>(tabList)
            : WrapDestinations<TStyle>(tabList);
    }

    private struct DestinationMotion
    {
        internal string? Key;
        internal UiControlInteraction? Interaction;
        internal MaterialEffectsSpring Indicator;
        internal MaterialEffectsSpring Alpha;
        internal MaterialRipple? Ripple;
        private MaterialColorTransition _iconColor, _labelColor;
        private bool _colorsInitialized;

        internal readonly void Dispose() => Interaction?.Dispose();

        internal (float Spatial, float Effects) Sample(UiControlContext context, bool selected, bool snap)
        {
            var ui = context.Immediate;
            var now = ui.GetTime();
            var expressive = Material3Theme.IsExpressive(context.Theme);
            var target = selected ? 1f : 0f;
            var width = Indicator.Advance(now, target, snap, expressive ? .6 : .9, expressive ? 800 : 1400, .002, .03);
            var alpha = Alpha.Advance(now, target, snap, 1, 1600, .002, .03);
            if (!Indicator.Settled || !Alpha.Settled)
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
            const float defaultEffectsDecay = 40;
            var iconInk = _iconColor.Advance(now, icon, snap, defaultEffectsDecay);
            var labelInk = _labelColor.Advance(now, label, snap, defaultEffectsDecay);
            if (!_iconColor.Settled || !_labelColor.Settled)
                ui.RequestFrameAt(now + 1d / 60);
            return (iconInk, labelInk);
        }
    }

    private static UiVector2 MeasureStandardDestination<TStyle>(UiControlContext context, UiTabOption item)
        where TStyle : INavigationStyle
    {
        using var typography = context.BeginTypography<UiSemiboldTypeface, LabelMediumScale>(!item.IconOnly);
        var text = item.IconOnly ? default : context.MeasureTextBlock(item.Label).Size;
        return new(MathF.Max(TStyle.MinWidth, text.X + 24), MathF.Max(TStyle.Height, text.Y + 40));
    }

    private static void PaintStandardDestination<TStyle>(UiControlContext context, UiTabOption item, UiRect bounds,
        bool selected, UiButtonInteraction visual, UiTabListOptions options, Material3NavigationItem? style,
        float expansion, ref DestinationMotion motion)
        where TStyle : INavigationStyle
    {
        var ui = context.Immediate;
        var theme = context.Theme;
        var forced = theme.ForcedColors;
        var adaptive = TStyle.AdaptivePlacement && style is not null;
        var inline = adaptive ? DestinationInlineProgress(style!, expansion) : 0;
        ref readonly var palette = ref Material3Theme.Colors(theme);
        var colors = style?.Colors;
        var indicatorInk = palette.OnSecondaryContainer ?? palette.OnPrimaryContainer;
        var selectedIcon = colors?.SelectedIcon ?? indicatorInk;
        var selectedLabel = colors?.SelectedLabel ?? (inline >= .5f ? indicatorInk : palette.Secondary ?? palette.OnSurface);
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
        var (spatial, effects) = motion.Sample(context, selected, snap);
        (iconInk, textInk) = motion.SampleColors(ui, iconInk, textInk, snap);
        var alwaysShow = adaptive || (style?.AlwaysShowLabel ?? true);
        var largeLabel = TStyle.IsAdaptiveRail && inline >= .5f;
        using var mediumTypography = context.BeginTypography<UiSemiboldTypeface, LabelMediumScale>(!item.IconOnly && !largeLabel);
        using var largeTypography = context.BeginTypography<UiSemiboldTypeface, LabelLargeScale>(!item.IconOnly && largeLabel);
        var label = item.IconOnly ? default : context.MeasureTextBlock(item.Label);
        if (adaptive && !item.IconOnly)
            label = ConstrainDestinationLabel(context, item.Label, label, bounds.Width, inline, TStyle.IsAdaptiveRail);
        var geometry = adaptive
            ? PlaceAdaptiveDestination(bounds, label.Size, inline, TStyle.IsAdaptiveRail, item.IconOnly, options.RightToLeft)
            : PlaceStandardDestination(bounds, label.Size.Y, item.IconOnly, TStyle.IsBaselineRail, alwaysShow ? 1 : spatial);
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
        item.Icon.Paint(context, geometry.Icon, iconInk, selected, visual);
        if (!item.IconOnly && (alwaysShow || effects > 0))
        {
            using var labelClip = adaptive && geometry.Label.Width < label.Size.X ? context.Clip(geometry.Label) : default;
            context.TypographyTextBlock(label, geometry.Label,
                alwaysShow ? textInk : Material3Theme.WithOpacity(textInk, effects), UiItemHorizontalAlign.Center);
        }
    }

    private static DestinationGeometry PlaceStandardDestination(UiRect bounds, float labelHeight, bool iconOnly,
        bool rail, float labelPosition)
    {
        var centeredOffset = (bounds.Height - 24) / 2;
        var labeledOffset = MathF.Max(4, (bounds.Height - 32 - labelHeight) / 2);
        var iconY = bounds.Y + (iconOnly ? centeredOffset : float.Lerp(centeredOffset, labeledOffset, labelPosition));
        var center = bounds.X + bounds.Width / 2;
        var height = MathF.Min(bounds.Height, iconOnly && rail ? 56 : 32);
        var width = MathF.Min(bounds.Width, 56);
        return new(new(center - 12, iconY, 24, 24), new(center - width / 2, iconY + (24 - height) / 2, width, height),
            new(bounds.X, iconY + 32, bounds.Width, labelHeight));
    }
}
