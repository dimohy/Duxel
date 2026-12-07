using Duxel.Core;

namespace Duxel.Material3;

/// <summary>A selectable Material tab with a stable value and an optional icon.</summary>
[UiDslOptions]
public sealed record Material3TabItem(string Value, string Label, Material3Symbol? Symbol = null,
    bool Enabled = true, bool LeadingIcon = false, bool IconOnly = false);

public static partial class Material
{
    public static UiWidget PrimaryTabRow(string label, UiBinding<int> selected, string[] labels)
        => Destinations<PrimaryTabs>(label, selected, labels);

    public static UiWidget SecondaryTabRow(string label, UiBinding<int> selected, string[] labels)
        => Destinations<SecondaryTabs>(label, selected, labels);

    public static UiWidget PrimaryScrollableTabRow(string label, UiBinding<int> selected, string[] labels,
        string previousLabel = "Previous tabs", string nextLabel = "Next tabs")
        => Destinations<PrimaryTabs>(label, selected, labels, scroll: new(previousLabel, nextLabel));

    public static UiWidget SecondaryScrollableTabRow(string label, UiBinding<int> selected, string[] labels,
        string previousLabel = "Previous tabs", string nextLabel = "Next tabs")
        => Destinations<SecondaryTabs>(label, selected, labels, scroll: new(previousLabel, nextLabel));

    public static UiWidget PrimaryTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        bool reducedMotion = false) => ConfiguredTabs<PrimaryTabs>(label, selected, items, reducedMotion);

    public static UiWidget SecondaryTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        bool reducedMotion = false) => ConfiguredTabs<SecondaryTabs>(label, selected, items, reducedMotion);

    public static UiWidget PrimaryScrollableTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        string previousLabel = "Previous tabs", string nextLabel = "Next tabs", bool reducedMotion = false)
        => ConfiguredTabs<PrimaryTabs>(label, selected, items, reducedMotion, new(previousLabel, nextLabel));

    public static UiWidget SecondaryScrollableTabRow(string label, Material3TabItem[] items, UiBinding<string?> selected,
        string previousLabel = "Previous tabs", string nextLabel = "Next tabs", bool reducedMotion = false)
        => ConfiguredTabs<SecondaryTabs>(label, selected, items, reducedMotion, new(previousLabel, nextLabel));

    public static UiWidget NavigationBar(string label, UiBinding<int> selected, string[] labels)
        => SurroundedDestinations<BottomDestinations>(label, selected, labels);

    public static UiWidget ShortNavigationBar(string label, UiBinding<int> selected, string[] labels)
        => SurroundedDestinations<ShortDestinations>(label, selected, labels);

    public static UiWidget NavigationRail(string label, UiBinding<int> selected, string[] labels)
        => SurroundedDestinations<RailDestinations>(label, selected, labels, vertical: true);

    public static UiWidget WideNavigationRail(string label, UiBinding<int> selected, string[] labels)
        => SurroundedDestinations<WideRailDestinations>(label, selected, labels, vertical: true);

    public static UiWidget PrimaryTabRow(string label, UiBinding<string?> selected, UiTabOption[] destinations)
        => new MaterialTabList<PrimaryTabs>(label, selected, destinations);

    public static UiWidget NavigationBar(string label, UiBinding<string?> selected, UiTabOption[] destinations)
        => SurroundedDestinations<BottomDestinations>(label, selected, destinations, vertical: false);

    public static UiWidget ShortNavigationBar(string label, UiBinding<string?> selected, UiTabOption[] destinations)
        => SurroundedDestinations<ShortDestinations>(label, selected, destinations, vertical: false);

    public static UiWidget NavigationRail(string label, UiBinding<string?> selected, UiTabOption[] destinations)
        => SurroundedDestinations<RailDestinations>(label, selected, destinations, vertical: true);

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
        bool reducedMotion, UiTabListScrollOptions? scroll = null) where TStyle : INavigationStyle
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Length == 0)
            throw new ArgumentException("At least one tab is required.", nameof(items));
        var tabs = Array.ConvertAll(items, static item =>
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Value);
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Label);
            if (item.LeadingIcon && (item.Symbol is null || item.IconOnly))
                throw new ArgumentException("A leading-icon tab requires an icon and visible text.", nameof(items));
            var tab = item.LeadingIcon
                ? LeadingIconTab(item.Value, item.Label, item.Symbol!.Value, item.Enabled)
                : Tab(item.Value, item.Label, item.Symbol is { } symbol ? TabSymbol(symbol) : default, item.Enabled);
            return tab with { IconOnly = item.IconOnly };
        });
        return new MaterialTabList<TStyle>(label, selected, tabs,
            new UiTabListOptions { Scroll = scroll, ReducedMotion = reducedMotion }, equalTabWidths: scroll is null);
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

    public static UiWidget Scaffold(UiWidget content, UiWidget? topBar = null, UiWidget? bottomBar = null,
        UiWidget? navigationRail = null, UiWidget? floatingAction = null, float height = 480)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!float.IsFinite(height) || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));
        if (floatingAction is not null)
            content = Dux.Stack(new UiStackOptions(), content,
                Dux.Positioned(floatingAction, new(Right: 16, Bottom: 16)));
        if (navigationRail is not null)
            content = Dux.Row(new UiFlexOptions(CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
                navigationRail, Dux.Expanded(content));
        var children = new List<UiWidget>(3);
        if (topBar is not null)
            children.Add(topBar);
        children.Add(Dux.Expanded(content));
        if (bottomBar is not null)
            children.Add(bottomBar);
        return Surface(Dux.SizedBox(Dux.Column(new UiFlexOptions(CrossAxisAlignment: UiCrossAxisAlignment.Stretch),
            children.ToArray()), height: height));
    }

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
        bool vertical = false, UiTabListScrollOptions? scroll = null) where TStyle : INavigationStyle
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
        return new MaterialTabList<TStyle>(label, binding, items,
            DestinationOptions<TStyle>(vertical) with { Scroll = scroll });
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
        private MaterialEffectsSpring _expansionMotion;
        private float _expansion = modal ? 1 : 0;

        private bool AdaptivePlacement => TStyle.AdaptivePlacement && destinations is not null;
        private protected override bool CanRetainTabMeasurement => expanded is null && base.CanRetainTabMeasurement;

        private protected override UiTabListOptions ResolveTabOptions(UiTabListOptions value)
            => AdaptivePlacement && TStyle.IsAdaptiveRail ? value with { ItemSpacing = 4 * (1 - _expansion) } : value;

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

        private void UpdateExpansion(UiImmediateContext ui, bool scheduleFrame)
        {
            if (expanded is null)
                return;
            var now = ui.GetTime();
            var theme = ui.GetStyle();
            var expressive = Material3Theme.IsExpressive(theme);
            var snap = modal || Options.ReducedMotion || ui.HostPrefersReducedMotion || theme.ForcedColors.HasValue;
            _expansion = Math.Clamp(_expansionMotion.Advance(now, expanded.Value ? 1 : 0, snap,
                expressive ? .8 : .9, expressive ? 380 : 700, .001, .02), 0, 1);
            if (scheduleFrame && !_expansionMotion.Settled)
                ui.RequestFrameAt(now + 1d / 60);
        }

        private protected override UiVector2 MeasureTabItem(UiControlContext context, UiTabOption item, bool selected,
            UiTabListOptions options)
            => AdaptivePlacement && destinations!.TryGetValue(item.Value, out var style)
                ? MeasureAdaptiveDestination(context, style, TStyle.IsAdaptiveRail, _expansion)
                : base.MeasureTabItem(context, item, selected, options);

        private protected override UiVector2? ArrangeTabItems(UiControlContext context, Span<UiRect> layouts,
            UiTabListOptions options)
        {
            if (shortArrangement is { } arrangement)
                return ArrangeShortDestinations(context, layouts, Items, destinations!, arrangement, options.RightToLeft);
            if (!equalTabWidths || layouts.IsEmpty)
                return null;

            var height = 0f;
            var widest = 0f;
            foreach (var item in layouts)
            {
                height = MathF.Max(height, item.Height);
                widest = MathF.Max(widest, item.Width);
            }
            var constraints = context.LayoutConstraints;
            var width = float.IsFinite(constraints.MaxWidth) ? constraints.MaxWidth : MathF.Max(constraints.MinWidth, widest * layouts.Length);
            // The same equal-width rectangles drive painting, hit testing and accessibility in both directions.
            for (var i = 0; i < layouts.Length; i++)
            {
                var index = options.RightToLeft ? layouts.Length - 1 - i : i;
                var left = width * (index / (float)layouts.Length);
                var right = width * ((index + 1) / (float)layouts.Length);
                layouts[i] = new(left, 0, right - left, height);
            }
            return new(width, height);
        }

        private protected override void PaintTabItem(UiControlContext context, UiTabOption item, UiRect rect, bool selected,
            UiButtonInteraction visual, UiTabListOptions options, int index, bool activated)
        {
            visual = visual with { Activated = activated };
            if (equalTabWidths && !item.IconOnly)
            {
                var textWidth = MathF.Max(0, rect.Width - (item.LeadingIcon ? 56 : 24));
                if (context.MeasureText(item.Label).X > textWidth)
                    item = item with { Label = context.FitTextWithEllipsis(item.Label, textWidth).Text };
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
                PaintStandardDestination<TStyle>(context, item, rect, selected, visual, options, style, _expansion, ref motion);
                return;
            }
            if (!_ripples.HasFeedback(visual))
            {
                NavigationPresentation<TStyle>.PaintTab(context, item, rect, selected, visual, options);
                return;
            }
            NavigationPresentation<TStyle>.PaintTab(context, item, rect, selected, visual, options,
                ref _ripples.ForItem(Items.Length, index, item.Value));
        }

        private protected override void ReleaseOwnedResources()
        {
            _ripples = default;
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
        static virtual bool StandardNavigation => false;
        static virtual bool IsBaselineRail => false;
        static virtual bool AdaptivePlacement => false;
        static virtual bool IsAdaptiveRail => false;
        static virtual float? Spacing => null;
        static virtual UiEdgeInsets ContainerPadding => new(8);
    }

    private readonly struct PrimaryTabs : INavigationStyle
    { public static float Height => 48; public static float MinWidth => 72; }
    private readonly struct SecondaryTabs : INavigationStyle
    { public static float Height => 48; public static float MinWidth => 72; public static bool FullIndicator => true; }
    private readonly struct BottomDestinations : INavigationStyle
    {
        public static float Height => 80;
        public static float MinWidth => 72;
        public static bool Pill => true;
        public static bool StandardNavigation => true;
        public static float? Spacing => 8;
        public static UiEdgeInsets ContainerPadding => default;
    }
    private readonly struct ShortDestinations : INavigationStyle
    {
        public static float Height => 48;
        public static float MinWidth => 64;
        public static bool Pill => true;
        public static bool LeadingIcons => true;
        public static bool AdaptivePlacement => true;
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
                item.Icon.Paint(context, new(iconX, iconY, 24, 24), iconInk, selected, interaction);
            var textX = inlineIcon ? options.RightToLeft ? iconX - 8 - textSize.X : iconX + 32 : bounds.X + (bounds.Width - textSize.X) / 2;
            var textY = hasIcon && !inlineIcon ? bounds.Y + bounds.Height - textSize.Y - 6 : bounds.Y + (bounds.Height - textSize.Y) / 2;
            if (!item.IconOnly)
                context.Text(item.Label, new(textX, textY), label);
            if (interaction.FocusVisible && !TStyle.Pill)
                context.FocusOutline(bounds, 4);
        }

        public static (UiRect Bounds, UiColor Color)? SelectionIndicator(UiControlContext context,
            UiRect bounds, UiTabListOptions options, UiButtonVisualState state)
        {
            if (TStyle.Pill)
                return null;
            var width = TStyle.FullIndicator ? bounds.Width : MathF.Min(bounds.Width, MathF.Max(24, bounds.Width - 32));
            var height = TStyle.FullIndicator ? 2 : 3;
            var color = context.Theme.ForcedColors?.Highlight ?? Material3Theme.Colors(context.Theme).Primary;
            return (new(bounds.X + (bounds.Width - width) / 2, bounds.Y + bounds.Height - height, width, height), color);
        }
    }
}
