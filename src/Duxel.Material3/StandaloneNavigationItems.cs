using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Appearance and motion settings for an individual standard navigation bar or rail destination.</summary>
[UiDslOptions]
public sealed record Material3NavigationItemOptions(Material3NavigationItemColors? Colors = null,
    bool AlwaysShowLabel = true, bool IconOnly = false, bool ReducedMotion = false);

/// <summary>Appearance and motion settings for an individual wide-rail destination.</summary>
[UiDslOptions]
public sealed record Material3WideNavigationRailItemOptions(Material3NavigationIconPosition? IconPosition = null,
    Material3NavigationItemColors? Colors = null, bool IconOnly = false, bool ReducedMotion = false)
{
    [UiDslOptions]
    public Material3WideNavigationRailIndicatorPadding? IndicatorPadding { get; init; }
}

/// <summary>Wide-rail indicator insets in each expansion state. Left and Right are logical start and end.</summary>
[UiDslOptions]
public sealed record Material3WideNavigationRailIndicatorPadding(UiEdgeInsets? Collapsed = null, UiEdgeInsets? Expanded = null)
{
    internal void Validate()
    {
        ValidateInsets(Collapsed);
        ValidateInsets(Expanded);

        static void ValidateInsets(UiEdgeInsets? padding)
        {
            if (padding is not { } edges)
                return;
            new UiContainerOptions(Padding: edges).Validate();
            if (!float.IsFinite(edges.Left + edges.Right) || !float.IsFinite(edges.Top + edges.Bottom))
                throw new ArgumentOutOfRangeException(nameof(padding));
        }
    }
}

public static partial class Material
{
    /// <summary>Creates a standard bar destination backed by caller-controlled selection and activation.</summary>
    public static UiWidget NavigationBarItem(string label, UiBinding<bool> selected, Action onClick, UiWidget icon,
        UiWidget? labelContent = null, bool enabled = true, Material3NavigationItemOptions? options = null,
        UiInteractionSource? interactionSource = null)
        => CreateStandardNavigationChild<BottomDestinations>(label, selected, onClick, icon, labelContent, enabled,
            options, interactionSource);

    /// <summary>Creates a standard rail destination backed by caller-controlled selection and activation.</summary>
    public static UiWidget NavigationRailItem(string label, UiBinding<bool> selected, Action onClick, UiWidget icon,
        UiWidget? labelContent = null, bool enabled = true, Material3NavigationItemOptions? options = null,
        UiInteractionSource? interactionSource = null)
        => CreateStandardNavigationChild<RailDestinations>(label, selected, onClick, icon, labelContent, enabled,
            options, interactionSource);

    /// <summary>Creates a wide-rail destination with caller-controlled expansion, selection and activation.</summary>
    public static UiWidget WideNavigationRailItem(string label, UiBinding<bool> selected, Action onClick, UiWidget icon,
        UiBinding<bool> railExpanded, UiWidget? labelContent = null, bool enabled = true,
        Material3WideNavigationRailItemOptions? options = null, UiInteractionSource? interactionSource = null)
    {
        ArgumentNullException.ThrowIfNull(railExpanded);
        if (options?.IconPosition is { } position && (uint)position > (uint)Material3NavigationIconPosition.Start)
            throw new ArgumentOutOfRangeException(nameof(options));
        options?.IndicatorPadding?.Validate();
        return CreateNavigationChild<WideRailDestinations>(label, selected, onClick, icon, labelContent, enabled,
            alwaysShowLabel: true, options?.IconOnly ?? false, options?.Colors, options?.ReducedMotion ?? false,
            interactionSource, options?.IconPosition, railExpanded, options?.IndicatorPadding);
    }

    private static UiWidget CreateStandardNavigationChild<TStyle>(string label, UiBinding<bool> selected, Action onClick,
        UiWidget icon, UiWidget? labelContent, bool enabled, Material3NavigationItemOptions? options,
        UiInteractionSource? interactionSource) where TStyle : INavigationStyle
        => CreateNavigationChild<TStyle>(label, selected, onClick, icon, labelContent, enabled, options?.AlwaysShowLabel ?? true,
            options?.IconOnly ?? false, options?.Colors, options?.ReducedMotion ?? false, interactionSource);

    private static UiWidget CreateNavigationChild<TStyle>(string label, UiBinding<bool> selected, Action onClick, UiWidget icon,
        UiWidget? labelContent, bool enabled, bool alwaysShowLabel, bool iconOnly, Material3NavigationItemColors? colors,
        bool reducedMotion, UiInteractionSource? interactionSource, Material3NavigationIconPosition? position = null,
        UiBinding<bool>? railExpanded = null, Material3WideNavigationRailIndicatorPadding? indicatorPadding = null)
        where TStyle : INavigationStyle
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(onClick);
        ArgumentNullException.ThrowIfNull(icon);
        if (iconOnly && labelContent is not null)
            throw new ArgumentException("An icon-only destination cannot display label content.", nameof(labelContent));

        var item = new Material3NavigationItem(label, label, default, enabled, alwaysShowLabel, iconOnly,
            Colors: colors, InteractionSource: interactionSource, IconPosition: position)
        {
            IconContent = icon,
            LabelContent = labelContent,
            IndicatorPadding = indicatorPadding
        };
        return new NavigationChild<TStyle>(item, selected, onClick, reducedMotion, railExpanded);
    }

    private sealed class NavigationChild<TStyle> : UiControlWidget, IUiSurfaceInput where TStyle : INavigationStyle
    {
        private readonly Material3NavigationItem _item;
        private readonly UiBinding<bool> _selected;
        private readonly Action _onClick;
        private readonly UiTabOption _tab;
        private readonly UiTabListOptions _paintOptions;
        private readonly UiBinding<bool>? _railExpanded;
        private WideRailLayoutMotion _expansionMotion;
        private float _expansion;
        private DestinationMotion _motion;

        internal NavigationChild(Material3NavigationItem item, UiBinding<bool> selected, Action onClick, bool reducedMotion,
            UiBinding<bool>? railExpanded)
        {
            _item = item;
            _selected = selected;
            _onClick = onClick;
            _tab = new(item.Value, item.Label, item.Enabled, default, item.IconOnly);
            _paintOptions = new() { ReducedMotion = reducedMotion };
            _railExpanded = railExpanded;
            if (item.LabelContent is { } label)
                AdoptOwnedChildren([new("icon", item.IconContent!), new("label", label)]);
            else
                OwnChild("icon", item.IconContent!);
            if (item.InteractionSource is { } source)
                _motion.Interaction = new(source, RequestFrame);
        }

        string IUiSurfaceInput.Label => _item.Label;
        bool IUiSurfaceInput.Enabled => _item.Enabled;
        bool IUiSurfaceInput.Value => _selected.Value;
        UiSurfaceInputKind IUiSurfaceInput.Kind => UiSurfaceInputKind.Select;
        UiAccessibilityRole IUiSurfaceInput.AccessibilityRole => UiAccessibilityRole.Tab;
        void IUiSurfaceInput.Activate() => _onClick();

        protected override bool CanRetainMeasurement => _railExpanded is null && CanRetainOwnedMeasurement(_item.IconContent!) &&
            (_item.LabelContent is null || CanRetainOwnedMeasurement(_item.LabelContent));

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var limits = context.LayoutConstraints;
            if (TStyle.StandardNavigation)
                return limits.Constrain(MeasureStackedDestination<TStyle>(context, _tab, _item.IconContent,
                    _item.LabelContent, limits.MaxWidth));

            if (_railExpanded is { } expanded)
            {
                var layout = _expansionMotion.Advance(context.Immediate, expanded.Value, _paintOptions.ReducedMotion,
                    scheduleFrame: false);
                _expansion = layout.Progress;
                return limits.Constrain(MeasureAdaptiveDestination(context, _item, selected: false, rail: true, _expansion, expanded.Value,
                    railLayout: layout));
            }

            var size = MeasureAdaptiveDestination(context, _item, selected: false, rail: false, expansion: 0);
            return limits.Constrain(size.X > limits.MaxWidth
                ? MeasureAdaptiveDestination(context, _item, selected: false, rail: false, expansion: 0,
                    assignedWidth: limits.MaxWidth, shortIntrinsic: true)
                : size);
        }

        internal float MeasureExpandedRailItemWidth(UiControlContext context, float available) =>
            MeasureAdaptiveDestination(context, _item, _selected.Value, rail: true, expansion: 1, expanded: true,
                assignedWidth: available, railIntrinsic: true).X;

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var limits = context.LayoutConstraints;
            var size = limits.MinWidth == limits.MaxWidth && limits.MinHeight == limits.MaxHeight
                ? new UiVector2(limits.MinWidth, limits.MinHeight) : MeasureContent(context);
            if (_railExpanded is { } expanded)
                _expansion = _expansionMotion.Advance(ui, expanded.Value, _paintOptions.ReducedMotion, scheduleFrame: true).Progress;
            var area = new UiRect(0, 0, size.X, size.Y);
            if (!_item.Enabled)
                ui.PushItemFlag(UiItemFlags.Disabled, true);
            try
            {
                ui.RenderContainer<UiPlainContainerPresentation>(null, new(size, area, area), default(UiRoundedSurfaceStyle), input: this);
            }
            finally
            {
                if (!_item.Enabled)
                    ui.PopItemFlag();
            }
        }

        void IUiSurfaceInput.PaintInteraction(UiImmediateContext ui, UiControlContext context, UiRect surface,
            UiRoundedSurfaceStyle style, UiButtonInteraction interaction)
            => PaintStandardDestination<TStyle>(context, _tab, surface, _selected.Value, interaction,
                _paintOptions with { RightToLeft = context.RightToLeft }, _item, _expansion, _railExpanded?.Value == true, ref _motion);

        private protected override void ReleaseOwnedResources()
        {
            _motion.Dispose();
            base.ReleaseOwnedResources();
        }
    }
}
