using Duxel.Core;

namespace Duxel.Material3;

/// <summary>A selectable Material tab with a stable value and an optional icon.</summary>
[UiDslOptions]
public sealed record Material3TabItem(string Value, string Label, Material3Symbol? Symbol = null,
    bool Enabled = true, bool LeadingIcon = false, bool IconOnly = false)
{
    [UiDslOptions]
    public UiWidget? IconContent { get; init; }
    /// <summary>Visible label widget. Label remains the accessible name.</summary>
    [UiDslOptions] public UiWidget? TextContent { get; init; }
    /// <summary>Replaces the standard icon and label layout.</summary>
    [UiDslOptions] public UiWidget? Content { get; init; }
    [UiDslOptions] public UiColor? SelectedContentColor { get; init; }
    [UiDslOptions] public UiColor? UnselectedContentColor { get; init; }
    [UiDslOptions] public UiInteractionSource? InteractionSource { get; init; }
}

/// <summary>Logical edge padding and minimum item width for a scrollable Material tab row.</summary>
[UiDslOptions]
public sealed record Material3TabRowScrollOptions(float EdgePadding = 52, float MinimumTabWidth = 90)
{
    [UiDslOptions] public bool AnimateSelection { get; init; } = true;
    [UiDslOptions] public bool TouchFling { get; init; } = true;
    [UiDslOptions] public bool ShowEdgeActions { get; init; }
    [UiDslOptions] public bool ShowOverlayScrollbar { get; init; }
    [UiDslOptions] public UiBinding<float>? Offset { get; init; }
    [UiDslOptions] public UiBinding<float?>? AnimatedTarget { get; init; }
    [UiDslOptions] public UiBinding<float>? MaximumOffset { get; init; }
    [UiDslOptions] public UiBinding<float>? ViewportWidth { get; init; }
    [UiDslOptions] public UiBinding<bool>? IsAnimating { get; init; }
}

public static partial class Material
{
    public static UiWidget PrimaryTabRow(string label, UiBinding<int> selected, string[] labels)
        => Destinations<PrimaryTabs>(label, selected, labels, equalTabWidths: true);

    public static UiWidget SecondaryTabRow(string label, UiBinding<int> selected, string[] labels)
        => Destinations<SecondaryTabs>(label, selected, labels, equalTabWidths: true);

    public static UiWidget PrimaryScrollableTabRow(string label, UiBinding<int> selected, string[] labels,
        string previousLabel = "Previous tabs", string nextLabel = "Next tabs")
        => Destinations<PrimaryTabs>(label, selected, labels, scroll: TabRowScroll(previousLabel, nextLabel));

    public static UiWidget SecondaryScrollableTabRow(string label, UiBinding<int> selected, string[] labels,
        string previousLabel = "Previous tabs", string nextLabel = "Next tabs")
        => Destinations<SecondaryTabs>(label, selected, labels, scroll: TabRowScroll(previousLabel, nextLabel));

    public static UiWidget PrimaryTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        bool reducedMotion = false) => ConfiguredTabs<PrimaryTabs>(label, selected, items, reducedMotion);

    public static UiWidget SecondaryTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        bool reducedMotion = false) => ConfiguredTabs<SecondaryTabs>(label, selected, items, reducedMotion);

    public static UiWidget PrimaryScrollableTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        string previousLabel = "Previous tabs", string nextLabel = "Next tabs", bool reducedMotion = false)
        => ConfiguredTabs<PrimaryTabs>(label, selected, items, reducedMotion, TabRowScroll(previousLabel, nextLabel));

    public static UiWidget SecondaryScrollableTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        string previousLabel = "Previous tabs", string nextLabel = "Next tabs", bool reducedMotion = false)
        => ConfiguredTabs<SecondaryTabs>(label, selected, items, reducedMotion, TabRowScroll(previousLabel, nextLabel));

    public static UiWidget PrimaryScrollableTabRow(string label, UiBinding<int> selected, string[] labels,
        Material3TabRowScrollOptions scroll, string previousLabel = "Previous tabs", string nextLabel = "Next tabs")
        => Destinations<PrimaryTabs>(label, selected, labels, scroll: TabRowScroll(previousLabel, nextLabel, scroll));

    public static UiWidget SecondaryScrollableTabRow(string label, UiBinding<int> selected, string[] labels,
        Material3TabRowScrollOptions scroll, string previousLabel = "Previous tabs", string nextLabel = "Next tabs")
        => Destinations<SecondaryTabs>(label, selected, labels, scroll: TabRowScroll(previousLabel, nextLabel, scroll));

    public static UiWidget PrimaryScrollableTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        Material3TabRowScrollOptions scroll, string previousLabel = "Previous tabs", string nextLabel = "Next tabs", bool reducedMotion = false)
        => ConfiguredTabs<PrimaryTabs>(label, selected, items, reducedMotion, TabRowScroll(previousLabel, nextLabel, scroll));

    public static UiWidget SecondaryScrollableTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        Material3TabRowScrollOptions scroll, string previousLabel = "Previous tabs", string nextLabel = "Next tabs", bool reducedMotion = false)
        => ConfiguredTabs<SecondaryTabs>(label, selected, items, reducedMotion, TabRowScroll(previousLabel, nextLabel, scroll));

    private static UiTabListScrollOptions TabRowScroll(string previousLabel, string nextLabel, Material3TabRowScrollOptions? options = null)
    {
        options ??= new();
        return new(previousLabel, nextLabel)
        {
            EdgePadding = options.EdgePadding,
            MinimumTabWidth = options.MinimumTabWidth,
            CenterSelectedTab = true,
            AnimateSelection = options.AnimateSelection,
            AnimateInitialSelection = true,
            FillViewportWidth = true,
            TouchFling = options.TouchFling,
            ShowEdgeActions = options.ShowEdgeActions,
            ShowOverlayScrollbar = options.ShowOverlayScrollbar,
            Offset = options.Offset,
            AnimatedTarget = options.AnimatedTarget,
            MaximumOffset = options.MaximumOffset,
            ViewportWidth = options.ViewportWidth,
            IsAnimating = options.IsAnimating
        };
    }

    public static UiWidget NavigationBar(string label, UiBinding<int> selected, string[] labels)
        => NavigationBar(Destinations<BottomDestinations>(label, selected, labels));

    public static UiWidget NavigationBar(string label, UiBinding<int> selected, string[] labels,
        Material3NavigationBarOptions options)
        => NavigationBar(Destinations<BottomDestinations>(label, selected, labels), options);

    public static UiWidget ShortNavigationBar(string label, UiBinding<int> selected, string[] labels)
        => ShortNavigationBar(Destinations<ShortDestinations>(label, selected, labels));

    public static UiWidget NavigationRail(string label, UiBinding<int> selected, string[] labels)
        => NavigationRail(Destinations<RailDestinations>(label, selected, labels, vertical: true));

    public static UiWidget NavigationRail(string label, UiBinding<int> selected, string[] labels, Material3NavigationRailOptions options)
        => NavigationRail(Destinations<RailDestinations>(label, selected, labels, vertical: true), options);

    public static UiWidget WideNavigationRail(string label, UiBinding<int> selected, string[] labels)
        => SurroundedDestinations<WideRailDestinations>(label, selected, labels, vertical: true);

    public static UiWidget PrimaryTabRow(string label, UiBinding<string?> selected, UiTabOption[] destinations)
        => new MaterialTabList<PrimaryTabs>(label, selected, destinations, equalTabWidths: true);

    public static UiWidget NavigationBar(string label, UiBinding<string?> selected, UiTabOption[] destinations)
        => NavigationBar(new MaterialTabList<BottomDestinations>(label, selected, destinations,
            DestinationOptions<BottomDestinations>(vertical: false)));

    public static UiWidget NavigationBar(string label, UiBinding<string?> selected, UiTabOption[] destinations,
        Material3NavigationBarOptions options)
        => NavigationBar(new MaterialTabList<BottomDestinations>(label, selected, destinations,
            DestinationOptions<BottomDestinations>(vertical: false)), options);

    public static UiWidget ShortNavigationBar(string label, UiBinding<string?> selected, UiTabOption[] destinations)
        => ShortNavigationBar(new MaterialTabList<ShortDestinations>(label, selected, destinations,
            DestinationOptions<ShortDestinations>(vertical: false)));

    public static UiWidget NavigationRail(string label, UiBinding<string?> selected, UiTabOption[] destinations)
        => NavigationRail(new MaterialTabList<RailDestinations>(label, selected, destinations,
            DestinationOptions<RailDestinations>(vertical: true)));

    public static UiWidget NavigationRail(string label, UiBinding<string?> selected, UiTabOption[] destinations, Material3NavigationRailOptions options)
        => NavigationRail(new MaterialTabList<RailDestinations>(label, selected, destinations,
            DestinationOptions<RailDestinations>(vertical: true)), options);

    public static UiWidget WideNavigationRail(string label, UiBinding<string?> selected, UiTabOption[] destinations)
        => SurroundedDestinations<WideRailDestinations>(label, selected, destinations, vertical: true);

    public static UiTabOption Tab(string value, string label, UiTabIcon icon = default, bool enabled = true)
        => new(value, label, enabled, icon);

    public static UiTabOption LeadingIconTab(string value, string label, Material3Symbol symbol, bool enabled = true)
        => Tab(value, label, TabSymbol(symbol), enabled) with { LeadingIcon = true };

    public static UiTabOption NavigationBarItem(string value, string label, Material3Symbol symbol, bool enabled = true)
        => Tab(value, label, TabSymbol(symbol), enabled);

    public static UiTabOption ShortNavigationBarItem(string value, string label, Material3Symbol symbol, bool enabled = true)
        => LeadingIconTab(value, label, symbol, enabled);

    public static UiTabOption NavigationRailItem(string value, string label, Material3Symbol symbol, bool enabled = true)
        => Tab(value, label, TabSymbol(symbol), enabled);

    public static UiTabOption WideNavigationRailItem(string value, string label, Material3Symbol symbol, bool enabled = true)
        => LeadingIconTab(value, label, symbol, enabled);

    public static UiTabOption NavigationDrawerItem(string value, string label, Material3Symbol symbol, bool enabled = true)
        => LeadingIconTab(value, label, symbol, enabled);

    private static UiWidget ConfiguredTabs<TStyle>(string label, UiBinding<string?> selected, Material3TabItem[] items,
        bool reducedMotion, UiTabListScrollOptions? scroll = null, Material3TabRowAppearance? tabAppearance = null) where TStyle : INavigationStyle
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Length == 0)
            throw new ArgumentException("At least one tab is required.", nameof(items));
        var tabs = Array.ConvertAll(items, CreateTabOption);
        var list = new MaterialTabList<TStyle>(label, selected, tabs,
            new UiTabListOptions { Scroll = scroll, ReducedMotion = reducedMotion }, equalTabWidths: scroll is null);
        list.SetTabAppearance(tabAppearance);
        foreach (var item in items)
        {
            list.OwnNavigationIcons(item.Value, item.IconContent);
            list.OwnTabContent(item);
        }
        return list;
    }

    private static UiTabIcon TabWidgetIcon(UiWidget widget) => new((context, bounds, ink, _, _) =>
    {
        var ui = context.Immediate;
        var itemBounds = ui.DecorationPlacement?.Bounds ?? bounds;
        using var text = ui.BeginTextDefaults(new UiTextDefaults(Color: ink));
        var size = context.MeasureConstrained(widget, new(0, itemBounds.Width, 0, itemBounds.Height));
        if (size.X <= 0 || size.Y <= 0)
            return;
        var at = new UiRect(bounds.X + (bounds.Width - size.X) / 2, bounds.Y + (bounds.Height - size.Y) / 2, size.X, size.Y);
        ui.RenderLayoutDecoration(widget, at, paintClip: itemBounds);
    });

    private static void PaintNavigationIcon(UiControlContext context, UiTabIcon icon, UiRect bounds, UiRect itemBounds,
        UiColor ink, bool selected, UiButtonInteraction interaction, bool rightToLeft)
    {
        using var placement = context.Immediate.BeginDecorationPlacement(itemBounds, rightToLeft);
        icon.Paint(context, bounds, ink, selected, interaction);
    }

    private static UiTabIcon TabSymbol(Material3Symbol symbol) => symbol switch
    {
        Material3Symbol.Add => UiTabIcon.Create<AddMark, AddMark>(),
        Material3Symbol.Close => UiTabIcon.Create<CloseMark, CloseMark>(),
        Material3Symbol.Menu => UiTabIcon.Create<MenuMark, MenuMark>(),
        Material3Symbol.More => UiTabIcon.Create<MoreMark, MoreMark>(),
        Material3Symbol.Check => UiTabIcon.Create<CheckMark, CheckMark>(),
        Material3Symbol.ArrowBack => UiTabIcon.Create<BackMark, BackMark>(),
        _ => throw new ArgumentOutOfRangeException(nameof(symbol)),
    };

    public static UiWidget ButtonGroup(UiWidget[] buttons)
        => Dux.Wrap(new UiWrapOptions(Spacing: 4, RunSpacing: 4), buttons);

    private static UiWidget SurroundedDestinations<TStyle>(string label, UiBinding<int> selected, string[] labels,
        bool vertical = false) where TStyle : INavigationStyle
        => WrapDestinations<TStyle>(Destinations<TStyle>(label, selected, labels, vertical));

    private static UiWidget SurroundedDestinations<TStyle>(string label, UiBinding<string?> selected, UiTabOption[] destinations,
        bool vertical) where TStyle : INavigationStyle
        => WrapDestinations<TStyle>(new MaterialTabList<TStyle>(label, selected, destinations, DestinationOptions<TStyle>(vertical)));

    private static UiWidget WrapDestinations<TStyle>(UiWidget child) where TStyle : INavigationStyle
        => new UiContainerBox<UiBoxContainerLayout, NavigationSurface<TStyle>>(child, new(Padding: TStyle.ContainerPadding));

    private static UiTabListOptions DestinationOptions<TStyle>(bool vertical) where TStyle : INavigationStyle
        => new UiTabListOptions(Vertical: vertical) { ItemSpacing = TStyle.Spacing };

    private static UiWidget Destinations<TStyle>(string label, UiBinding<int> selected, string[] labels,
        bool vertical = false, UiTabListScrollOptions? scroll = null, bool equalTabWidths = false,
        Material3TabRowAppearance? tabAppearance = null) where TStyle : INavigationStyle
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(labels);
        if (labels.Length == 0)
            throw new ArgumentException("At least one destination is required.", nameof(labels));
        var items = new UiTabOption[labels.Length];
        var values = new Dictionary<string, int>(labels.Length, StringComparer.Ordinal);
        for (var index = 0; index < items.Length; index++)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(labels[index], nameof(labels));
            var key = index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            items[index] = new(key, labels[index]);
            values.Add(key, index);
        }
        var binding = new UiBinding<string?>(() =>
        {
            var index = selected.Value;
            return (uint)index < (uint)items.Length ? items[index].Value : null;
        }, key =>
        {
            if (key is not null && values.TryGetValue(key, out var index))
                selected.Value = index;
        });
        var list = new MaterialTabList<TStyle>(label, binding, items,
            DestinationOptions<TStyle>(vertical) with { Scroll = scroll }, equalTabWidths: equalTabWidths);
        list.SetTabAppearance(tabAppearance);
        return list;
    }

    private sealed class MaterialTabList<TStyle>(string label, UiBinding<string?> selected, UiTabOption[] items,
        UiTabListOptions? options = null, Dictionary<string, Material3NavigationItem>? destinations = null,
        UiBinding<bool>? expanded = null, Material3ShortNavigationBarArrangement? shortArrangement = null, bool modal = false,
        bool equalTabWidths = false)
        : UiTabList<UiFluentTabListBehavior, NavigationPresentation<TStyle>>(label, selected, items, options)
        where TStyle : INavigationStyle
    {
        private MaterialItemRipples _ripples;
        private DestinationMotion[]? _navigationMotion;
        private WideRailLayoutMotion _expansionMotion;
        private WideRailLayout? _railLayout;
        private MaterialEffectsSpring _tabScrollMotion;
        private MaterialEffectsSpring _tabIndicatorStart;
        private MaterialEffectsSpring _tabIndicatorWidth;
        private float _expansion = modal ? 1 : 0;
        private readonly bool _hasCustomLabels = destinations?.Values.Any(static item => !item.IconOnly && item.LabelContent is not null) == true;
        private Material3TabRowAppearance? _tabAppearance;
        private Dictionary<string, TabContent>? _tabContent;
        private Func<UiControlContext, UiTabOption, float, float>? _measureIndicatorContent;
        private bool _hasTabDecorations;

        internal void OwnTabContent(Material3TabItem item)
        {
            if (item.Content is null && item.TextContent is null && item.IconContent is null &&
                item.SelectedContentColor is null && item.UnselectedContentColor is null && item.InteractionSource is null)
                return;
            var state = new TabContent(item, RequestFrame);
            (_tabContent ??= new(StringComparer.Ordinal)).Add(item.Value, state);
            if (item.Content is { } content)
                OwnChild("tab-content:" + item.Value, content);
            if (item.TextContent is { } text)
                OwnChild("tab-text:" + item.Value, text);
            _hasTabDecorations |= item.Content is not null || item.TextContent is not null || item.IconContent is not null;
        }

        internal void SetTabAppearance(Material3TabRowAppearance? appearance)
        {
            if (appearance is null)
                return;
            appearance.Validate();
            if (appearance.Divider is { } divider)
                OwnChild("tab-row-divider", divider);
            if (appearance.Indicator is { } indicator)
                OwnChild("tab-row-indicator", indicator);
            _tabAppearance = appearance;
        }

        internal void OwnNavigationIcons(string key, UiWidget? normal, UiWidget? selected = null)
        {
            if (normal is not null)
                OwnChild("icon:" + key, normal);
            if (selected is not null && !ReferenceEquals(selected, normal))
                OwnChild("selected-icon:" + key, selected);
        }

        internal void OwnNavigationLabel(string key, UiWidget? label)
        {
            if (label is not null)
                OwnChild("label:" + key, label);
        }

        private bool AdaptivePlacement => TStyle.AdaptivePlacement && destinations is not null;
        private bool RailExpanded => expanded?.Value ?? modal;
        private bool FillsNavigationBar
        {
            get
            {
                if (!TStyle.FillsBarWidth)
                    return false;
                foreach (var item in Items)
                    if (!item.Icon.IsEmpty)
                        return true;
                return false;
            }
        }
        private protected override bool CanRetainTabMeasurement =>
            !_hasTabDecorations && !_hasCustomLabels && !FillsNavigationBar &&
            expanded is null && base.CanRetainTabMeasurement;

        private protected override bool FillVerticalItemWidth => !TStyle.IsBaselineRail;

        private protected override UiTabListOptions ResolveTabOptions(UiTabListOptions value)
            => AdaptivePlacement && TStyle.IsAdaptiveRail ? value with { ItemSpacing = _railLayout?.Gap ?? 4 * (1 - _expansion) } : value;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            UpdateExpansion(context.Immediate, scheduleFrame: false);
            return base.MeasureContent(context);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            UpdateExpansion(ui, scheduleFrame: true);
            base.RenderControl(ui);
        }

        private protected override UiTransitionFrame SampleTabScroll(UiImmediateContext ui, float current, float target, bool reset)
        {
            var now = ui.GetTime();
            if (reset)
                _tabScrollMotion.Reset(current, now);
            var (damping, stiffness) = TabSpatialSpring(ui);
            var value = _tabScrollMotion.Advance(now, target, snap: false, damping, stiffness, .05, .5);
            return new(value, !_tabScrollMotion.Settled, null);
        }

        private protected override UiRect? SampleSelectionIndicator(UiImmediateContext ui, UiRect target, bool snap)
        {
            snap |= ui.HostPrefersReducedMotion || ui.GetStyle().ForcedColors.HasValue ||
                _tabAppearance?.IndicatorLayout is { Calculate: not null, Animate: false };
            var (damping, stiffness) = TabSpatialSpring(ui);
            var now = ui.GetTime();
            var x = _tabIndicatorStart.Advance(now, target.X, snap, damping, stiffness, .05, .5);
            var width = _tabIndicatorWidth.Advance(now, target.Width, snap, damping, stiffness, .05, .5);
            if (!_tabIndicatorStart.Settled || !_tabIndicatorWidth.Settled)
                ui.RequestFrameAt(now + 1d / 60);
            return target with { X = x, Width = MathF.Max(0, width) };
        }

        private static Material3SpringSpec TabSpatialSpring(UiImmediateContext ui) =>
            Material3Theme.Spring(ui.GetStyle(), Material3SpringRole.DefaultSpatial);

        private void UpdateExpansion(UiImmediateContext ui, bool scheduleFrame)
        {
            if (expanded is not null)
            {
                var layout = _expansionMotion.Advance(ui, expanded.Value, modal || Options.ReducedMotion, scheduleFrame);
                _railLayout = layout;
                _expansion = layout.Progress;
            }
        }

        private protected override UiVector2 MeasureTabItem(UiControlContext context, UiTabOption item, bool selected,
            UiTabListOptions options)
        {
            if (TStyle.IsTabRow)
            {
                TabContent? tab = null;
                _tabContent?.TryGetValue(item.Value, out tab);
                var maxWidth = options.Scroll is null ? context.LayoutConstraints.MaxWidth : float.PositiveInfinity;
                if (equalTabWidths && float.IsFinite(maxWidth))
                {
                    var gaps = MathF.Min(maxWidth, options.Gap * (Items.Length - 1));
                    maxWidth = (maxWidth - gaps) / Items.Length;
                }
                return MeasureMaterialTab(context, item, tab?.Item, maxWidth);
            }
            if (TStyle.StandardNavigation && !item.Icon.IsEmpty && !item.LeadingIcon)
            {
                Material3NavigationItem? style = null;
                destinations?.TryGetValue(item.Value, out style);
                var maxWidth = context.LayoutConstraints.MaxWidth;
                var laneWidth = TStyle.FillsBarWidth && float.IsFinite(maxWidth)
                    ? MathF.Max(0, maxWidth - options.Gap * (Items.Length - 1)) / Items.Length
                    : maxWidth;
                return MeasureStackedDestination<TStyle>(context, item, DestinationIcon(style, selected),
                    style?.LabelContent, laneWidth);
            }
            if (destinations is not null && destinations.TryGetValue(item.Value, out var destination))
            {
                if (AdaptivePlacement)
                    return MeasureAdaptiveDestination(context, destination, selected, TStyle.IsAdaptiveRail, _expansion, RailExpanded,
                        railLayout: _railLayout);
                if (destination.LabelContent is { } label)
                    return MeasureStandardDestination<TStyle>(context, item, label);
            }
            return base.MeasureTabItem(context, item, selected, options);
        }

        private protected override UiVector2? ArrangeTabItems(UiControlContext context, Span<UiRect> layouts,
            UiTabListOptions options)
        {
            if (TStyle.IsShortBar)
                return ArrangeShortDestinations(context, layouts, Items, destinations, Value.Value,
                    shortArrangement ?? Material3ShortNavigationBarArrangement.EqualWeight, options.RightToLeft);
            if (TStyle.IsAdaptiveRail && !modal && _railLayout is { } sizing && !layouts.IsEmpty)
            {
                var intrinsic = 0f;
                foreach (var item in layouts)
                    intrinsic = MathF.Max(intrinsic, item.Width);
                var railWidth = _expansionMotion.ResolveWidth(sizing, intrinsic, RailExpanded);
                return new(railWidth, layouts[^1].Y + layouts[^1].Height);
            }
            if (TStyle.IsBaselineRail && !layouts.IsEmpty)
            {
                var railWidth = 0f;
                foreach (var item in layouts)
                    railWidth = MathF.Max(railWidth, item.Width);
                for (var i = 0; i < layouts.Length; i++)
                    layouts[i] = layouts[i] with { X = (railWidth - layouts[i].Width) / 2 };
                return new(railWidth, layouts[^1].Y + layouts[^1].Height);
            }
            if (!(equalTabWidths || FillsNavigationBar) || layouts.IsEmpty)
                return null;

            var height = 0f;
            var widest = 0f;
            foreach (var item in layouts)
            {
                height = MathF.Max(height, item.Height);
                widest = MathF.Max(widest, item.Width);
            }
            var constraints = context.LayoutConstraints;
            var gapCount = layouts.Length - 1;
            var width = float.IsFinite(constraints.MaxWidth) ? constraints.MaxWidth
                : MathF.Max(constraints.MinWidth, widest * layouts.Length + options.Gap * gapCount);
            var gap = gapCount == 0 ? 0 : MathF.Min(options.Gap, width / gapCount);
            var laneArea = MathF.Max(0, width - gap * gapCount);
            // The same equal-width rectangles drive painting, hit testing and accessibility in both directions.
            for (var i = 0; i < layouts.Length; i++)
            {
                var index = options.RightToLeft ? layouts.Length - 1 - i : i;
                var left = laneArea * (index / (float)layouts.Length) + gap * index;
                var right = laneArea * ((index + 1) / (float)layouts.Length) + gap * index;
                layouts[i] = new(left, 0, right - left, height);
            }
            return new(width, height);
        }

        private protected override (UiRect Bounds, UiColor Color)? ResolveSelectionIndicator(UiControlContext context,
            UiTabOption item, UiRect bounds, UiTabListOptions options, UiButtonVisualState state, UiTabIndicatorGeometry geometry)
        {
            if (!TStyle.IsTabRow || _tabAppearance is { ShowIndicator: false })
                return null;
            var width = bounds.Width;
            if (_tabAppearance?.MatchIndicatorContent ?? !TStyle.FullIndicator)
                width = MeasureIndicatorContent(context, item, bounds.Width);
            var height = _tabAppearance?.IndicatorHeight ?? (_tabAppearance?.Indicator is { } indicator
                ? MeasureBottomDecoration(context, indicator, width, bounds.Height) : 3);
            height = MathF.Min(height, bounds.Height);
            var indicatorBounds = new UiRect(bounds.X + (bounds.Width - width) / 2, bounds.Y + bounds.Height - height, width, height);
            if (_tabAppearance?.IndicatorLayout?.Calculate is { } calculate)
            {
                if (calculate(new(geometry, Items, context, indicatorBounds, options.RightToLeft,
                    _measureIndicatorContent ??= MeasureIndicatorContent)) is not { } custom)
                    return null;
                if (!float.IsFinite(custom.X) || !float.IsFinite(custom.Y) || !float.IsFinite(custom.Width) ||
                    !float.IsFinite(custom.Height) || custom.Width < 0 || custom.Height < 0)
                    throw new InvalidOperationException("The tab indicator layout must return finite bounds and a nonnegative size.");
                indicatorBounds = options.RightToLeft
                    ? custom with { X = geometry.ContentWidth - custom.X - custom.Width }
                    : custom;
            }
            if (indicatorBounds.Height <= 0 || indicatorBounds.Width <= 0)
                return null;
            var color = context.Theme.ForcedColors?.Highlight ?? _tabAppearance?.IndicatorColor ?? Material3Theme.Colors(context.Theme).Primary;
            return (indicatorBounds, color);
        }

        private float MeasureIndicatorContent(UiControlContext context, UiTabOption item, float tabWidth)
        {
            TabContent? tab = null;
            _tabContent?.TryGetValue(item.Value, out tab);
            var intrinsic = MeasureMaterialTab(context, item, tab?.Item, float.PositiveInfinity).X;
            return MathF.Min(tabWidth, MathF.Max(24, MathF.Min(intrinsic, tabWidth) - 2 * TabTextPadding));
        }

        private protected override void PaintSelectionIndicatorShape(UiControlContext context, UiRect bounds,
            UiColor color, UiTabListOptions options)
        {
            if (_tabAppearance?.Indicator is { } indicator)
                PaintBottomDecoration(context, indicator, bounds, color);
            else
                context.Frame(bounds, color, default, TStyle.FullIndicator ? 0 : 3, 0);
        }

        private protected override void PaintTabListBackground(UiControlContext context, UiRect bounds)
        {
            if (TStyle.IsTabRow)
                context.Frame(bounds, context.Theme.ForcedColors?.Canvas ?? _tabAppearance?.ContainerColor ??
                    Material3Theme.Colors(context.Theme).Surface, default, 0, 0);
        }

        private protected override void PaintTabListDivider(UiControlContext context, UiRect bounds)
        {
            if (!TStyle.IsTabRow || _tabAppearance is { ShowDivider: false } || bounds.Width <= 0 || bounds.Height <= 0)
                return;
            var colors = Material3Theme.Colors(context.Theme);
            var color = context.Theme.ForcedColors?.CanvasText ?? _tabAppearance?.DividerColor ?? colors.OutlineVariant ?? colors.Outline;
            var divider = _tabAppearance?.Divider;
            var height = divider is null ? MathF.Min(1, bounds.Height) : MeasureBottomDecoration(context, divider, bounds.Width, bounds.Height);
            if (height <= 0)
                return;
            var band = new UiRect(bounds.X, bounds.Y + bounds.Height - height, bounds.Width, height);
            if (divider is null)
                context.Frame(band, color, default, 0, 0);
            else
                PaintBottomDecoration(context, divider, band, color);
        }

        private static float MeasureBottomDecoration(UiControlContext context, UiWidget child, float width, float maximumHeight)
            => context.MeasureConstrained(child, new(width, width, 0, maximumHeight)).Y;

        private static void PaintBottomDecoration(UiControlContext context, UiWidget child, UiRect bounds, UiColor ink)
        {
            var ui = context.Immediate;
            using var text = ui.BeginTextDefaults(new UiTextDefaults(Color: ink));
            ui.RenderLayoutDecoration(child, bounds, clipOverflow: true);
        }

        private protected override void PaintTabItem(UiControlContext context, UiTabOption item, UiRect rect, bool selected,
            UiButtonInteraction visual, UiTabListOptions options, int index, bool activated)
        {
            visual = visual with { Activated = activated };
            if (TStyle.IsTabRow)
            {
                PaintTabRowItem(context, item, rect, selected, visual, options, index);
                return;
            }
            if ((TStyle.StandardNavigation && !item.LeadingIcon || AdaptivePlacement) && !item.Icon.IsEmpty)
            {
                if (_navigationMotion?.Length != Items.Length)
                {
                    for (var i = Items.Length; _navigationMotion is not null && i < _navigationMotion.Length; i++)
                        _navigationMotion[i].Dispose();
                    Array.Resize(ref _navigationMotion, Items.Length);
                }
                ref var motion = ref _navigationMotion![index];
                Material3NavigationItem? style = null;
                destinations?.TryGetValue(item.Value, out style);
                if (motion.Key != item.Value)
                {
                    motion.Dispose();
                    motion = new() { Key = item.Value };
                    if (style?.InteractionSource is { } source)
                        motion.Interaction = new(source, RequestFrame);
                }
                PaintStandardDestination<TStyle>(context, item, rect, selected, visual, options, style, _expansion, RailExpanded, ref motion);
                return;
            }
            if (!_ripples.HasFeedback(visual))
            {
                MaterialRipple? ripple = null;
                NavigationPresentation<TStyle>.PaintTab(context, item, rect, selected, visual, options, ref ripple);
                return;
            }
            NavigationPresentation<TStyle>.PaintTab(context, item, rect, selected, visual, options,
                ref _ripples.ForItem(Items.Length, index, item.Value));
        }

        private void PaintTabRowItem(UiControlContext context, UiTabOption item, UiRect rect, bool selected,
            UiButtonInteraction visual, UiTabListOptions options, int index)
        {
            TabContent? tab = null;
            _tabContent?.TryGetValue(item.Value, out tab);
            ref readonly var colors = ref Material3Theme.Colors(context.Theme);
            var active = tab?.Item.SelectedContentColor ?? _tabAppearance?.ContentColor ??
                (TStyle.FullIndicator ? colors.OnSurface : colors.Primary);
            var external = tab?.Interaction?.Update(context.Immediate, visual, context.IsEnabled) ?? UiInteraction.None;
            var ink = tab?.SampleInk(context, selected ? active : tab.Item.UnselectedContentColor ?? active,
                selected, options.ReducedMotion) ?? active;
            MaterialRipple? emptyRipple = null;
            ref var ripple = ref (_ripples.HasFeedback(visual) || external != UiInteraction.None
                ? ref _ripples.ForItem(Items.Length, index, item.Value) : ref emptyRipple);
            PaintMaterialTab(context, item, rect, selected, visual, options.RightToLeft, options.ReducedMotion,
                ref ripple, ink, active, tab?.Item, external);
        }

        private protected override void ReleaseOwnedResources()
        {
            _ripples = default;
            if (_tabContent is not null)
                foreach (var tab in _tabContent.Values)
                    tab.Interaction?.Dispose();
            if (_navigationMotion is { } motion)
                foreach (ref var item in motion.AsSpan())
                    item.Dispose();
            _navigationMotion = null;
            base.ReleaseOwnedResources();
        }
    }

    private interface INavigationStyle
    {
        static abstract float Height { get; }
        static abstract float MinWidth { get; }
        static virtual bool Pill => false;
        static virtual bool LeadingIcons => false;
        static virtual bool FullIndicator => false;
        static virtual bool IsTabRow => false;
        static virtual bool FillsBarWidth => false;
        static virtual bool StandardNavigation => false;
        static virtual bool IsBaselineRail => false;
        static virtual bool IsShortBar => false;
        static virtual bool AdaptivePlacement => false;
        static virtual bool IsAdaptiveRail => false;
        static virtual float? Spacing => null;
        static virtual UiEdgeInsets ContainerPadding => new(8);
    }

    private readonly struct PrimaryTabs : INavigationStyle
    { public static float Height => 48; public static float MinWidth => 72; public static bool IsTabRow => true; }
    private readonly struct SecondaryTabs : INavigationStyle
    { public static float Height => 48; public static float MinWidth => 72; public static bool FullIndicator => true; public static bool IsTabRow => true; }
    private readonly struct BottomDestinations : INavigationStyle
    {
        public static float Height => 80;
        public static float MinWidth => 72;
        public static bool Pill => true;
        public static bool StandardNavigation => true;
        public static bool FillsBarWidth => true;
        public static float? Spacing => 8;
    }
    private readonly struct ShortDestinations : INavigationStyle
    {
        public static float Height => 48;
        public static float MinWidth => 64;
        public static bool Pill => true;
        public static bool LeadingIcons => true;
        public static bool AdaptivePlacement => true;
        public static bool IsShortBar => true;
    }
    private readonly struct RailDestinations : INavigationStyle
    {
        public static float Height => 56;
        public static float MinWidth => 80;
        public static bool Pill => true;
        public static bool StandardNavigation => true;
        public static bool IsBaselineRail => true;
        public static float? Spacing => 4;
        public static UiEdgeInsets ContainerPadding => new(0, 4);
    }
    private readonly struct WideRailDestinations : INavigationStyle
    {
        public static float Height => 56;
        public static float MinWidth => 160;
        public static bool Pill => true;
        public static bool LeadingIcons => true;
        public static bool AdaptivePlacement => true;
        public static bool IsAdaptiveRail => true;
    }

    private readonly struct NavigationSurface<TStyle> : IUiContainerPresentation where TStyle : INavigationStyle
    {
        public static void Paint(UiControlContext context, UiRect bounds)
        {
            ref readonly var palette = ref Material3Theme.Colors(context.Theme);
            var surface = TStyle.IsBaselineRail ? palette.Surface : palette.SurfaceContainer;
            context.Frame(bounds, context.Theme.ForcedColors?.Canvas ?? surface, default, 0, 0);
        }
    }

    private readonly struct NavigationPresentation<TStyle> : IUiTabListPresentation where TStyle : INavigationStyle
    {
        public static bool CanRetainMeasurement => true;

        public static UiVector2 MeasureOverflow(UiControlContext context, UiTabListOptions options) => new(40, TStyle.Height);

        public static void PaintOverflow(UiControlContext context, UiRect bounds, UiButtonInteraction interaction,
            UiTabListOptions options)
        {
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var ink = theme.ForcedColors?.CanvasText ?? colors.OnSurface;
            if (interaction.Hovered || interaction.Held)
                context.Frame(bounds, Material3Theme.WithOpacity(ink, .08f), default, 8, 0);
            var x = bounds.X + bounds.Width / 2;
            var y = bounds.Y + bounds.Height / 2;
            context.Circle(new(x - 5, y), 1.5f, ink);
            context.Circle(new(x, y), 1.5f, ink);
            context.Circle(new(x + 5, y), 1.5f, ink);
            if (interaction.FocusVisible)
                context.FocusOutline(bounds, 8);
        }
        public static UiVector2 MeasureTab(UiControlContext context, string label, bool selected, UiTabListOptions options)
            => MeasureTab(context, new UiTabOption("", label), selected, options);

        public static UiVector2 MeasureTab(UiControlContext context, UiTabOption item, bool selected, UiTabListOptions options)
        {
            if (TStyle.StandardNavigation && !item.Icon.IsEmpty && !item.LeadingIcon)
                return MeasureStandardDestination<TStyle>(context, item);
            var text = item.IconOnly ? default : context.MeasureText(item.Label);
            return MeasureTabLabel(item, text);
        }

        private static UiVector2 MeasureTabLabel(UiTabOption item, UiVector2 text)
        {
            var hasIcon = !item.Icon.IsEmpty;
            var inlineIcon = hasIcon && !item.IconOnly && (item.LeadingIcon || TStyle.LeadingIcons);
            var combinedHeight = hasIcon && !item.IconOnly && !inlineIcon ? MathF.Max(64, text.Y + 42) : text.Y + 16;
            return new(MathF.Max(TStyle.MinWidth, text.X + (inlineIcon ? 56 : 24)), MathF.Max(TStyle.Height, combinedHeight));
        }

        public static void PaintTab(UiControlContext context, string label, UiRect bounds, bool selected,
            UiButtonInteraction interaction, UiTabListOptions options)
            => PaintTab(context, new UiTabOption("", label), bounds, selected, interaction, options);

        public static void PaintTab(UiControlContext context, UiTabOption item, UiRect bounds, bool selected,
            UiButtonInteraction interaction, UiTabListOptions options)
        {
            MaterialRipple? ripple = null;
            PaintTab(context, item, bounds, selected, interaction, options, ref ripple);
        }

        internal static void PaintTab(UiControlContext context, UiTabOption item, UiRect bounds, bool selected,
            UiButtonInteraction interaction, UiTabListOptions options, ref MaterialRipple? ripple)
        {
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var label = theme.ForcedColors?.CanvasText ?? (selected && !TStyle.Pill ? colors.Primary : colors.OnSurface);
            var fill = theme.ForcedColors?.Highlight ?? colors.SecondaryContainer ?? colors.PrimaryContainer;
            if (!context.IsEnabled)
                label = theme.ForcedColors?.GrayText ?? Material3Theme.WithOpacity(label, .38f);
            using var clip = context.Clip(bounds);
            var hasIcon = !item.Icon.IsEmpty;
            var inlineIcon = hasIcon && !item.IconOnly && (item.LeadingIcon || TStyle.LeadingIcons);
            var textSize = item.IconOnly ? default : context.MeasureText(item.Label);
            var iconInk = label;
            var rippleBounds = bounds;
            var rippleRadius = 0f;
            if (TStyle.Pill)
            {
                var height = MathF.Min(bounds.Height, !hasIcon || inlineIcon ? 40 : 32);
                var indicatorWidth = inlineIcon ? textSize.X + 56 : hasIcon ? 64 : MathF.Max(64, textSize.X + 32);
                var width = MathF.Min(bounds.Width, indicatorWidth);
                var y = !hasIcon || inlineIcon || item.IconOnly ? bounds.Y + (bounds.Height - height) / 2 : bounds.Y + 4;
                rippleBounds = new(bounds.X + (bounds.Width - width) / 2, y, width, height);
                rippleRadius = height / 2;
                if (selected)
                {
                    if (!context.IsEnabled)
                        fill = theme.ForcedColors?.Canvas ?? Material3Theme.WithOpacity(colors.OnSurface, .12f);
                    context.Frame(rippleBounds, fill, default, rippleRadius, 0);
                    if (context.IsEnabled)
                    {
                        iconInk = theme.ForcedColors?.HighlightText ?? colors.OnSecondaryContainer ?? colors.OnPrimaryContainer;
                        if (!hasIcon || inlineIcon)
                            label = iconInk;
                    }
                }
            }
            var rippleInk = TStyle.Pill ? colors.OnSurface : colors.Primary;
            MaterialRipple.Paint(ref ripple, context, rippleBounds, new(default, rippleInk, rippleRadius, default, default,
                RoundBottomCorners: true), rippleInk, interaction, default, context.IsEnabled,
                useFocusRing: TStyle.Pill && Material3Theme.IsExpressive(theme), reducedMotion: options.ReducedMotion);

            var inlineWidth = MathF.Min(bounds.Width, textSize.X + 56);
            var iconX = inlineIcon ? bounds.X + (bounds.Width - inlineWidth) / 2 + 16 : bounds.X + (bounds.Width - 24) / 2;
            var iconY = inlineIcon || item.IconOnly ? bounds.Y + (bounds.Height - 24) / 2 : bounds.Y + 8;
            if (options.RightToLeft && inlineIcon)
                iconX = bounds.X + bounds.Width - (iconX - bounds.X) - 24;
            if (hasIcon)
                PaintNavigationIcon(context, item.Icon, new(iconX, iconY, 24, 24), bounds, iconInk,
                    selected, interaction, options.RightToLeft);
            var textX = inlineIcon ? options.RightToLeft ? iconX - 8 - textSize.X : iconX + 32 : bounds.X + (bounds.Width - textSize.X) / 2;
            var textY = hasIcon && !inlineIcon ? bounds.Y + bounds.Height - textSize.Y - 6 : bounds.Y + (bounds.Height - textSize.Y) / 2;
            if (!item.IconOnly)
                context.Text(item.Label, new(textX, textY), label);
            if (interaction.FocusVisible && !TStyle.Pill && MaterialRipple.UsesLegacyFocus(context))
                context.FocusOutline(bounds, 4);
        }

    }
}
