using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Colors for the search surface, app bar and icon slots before and after scrolling.</summary>
[UiDslOptions]
public sealed record Material3AppBarWithSearchColors(UiColor? SearchBarContainer = null,
    UiColor? ScrolledSearchBarContainer = null, UiColor? AppBarContainer = null, UiColor? ScrolledAppBarContainer = null,
    UiColor? NavigationIcon = null, UiColor? ActionIcon = null);

public static partial class Material
{
    /// <summary>Displays an application-owned search input in the collapsed Material search surface.</summary>
    public static UiWidget SearchBar(UiWidget inputField, Material3SurfaceOptions? surface = null)
    {
        ArgumentNullException.ThrowIfNull(inputField);
        return surface is null
            ? new UiContainerBox<UiBoxContainerLayout, SearchInputSurface>(inputField)
            : Surface(inputField, surface);
    }

    /// <summary>Places a search input between optional navigation and action slots.</summary>
    public static UiWidget AppBarWithSearch(UiWidget inputField, UiWidget? navigationIcon = null,
        UiWidget? actions = null, Material3SurfaceOptions? surface = null)
        => CreateSearchAppBar(inputField, navigationIcon, actions, surface, null);

    /// <summary>Places a search input and optional action slots in an app bar with a configurable scroll palette.</summary>
    public static UiWidget AppBarWithSearch(Material3AppBarWithSearchColors colors, UiWidget inputField,
        UiWidget? navigationIcon = null, UiWidget? actions = null)
        => CreateSearchAppBar(inputField, navigationIcon, actions, null, colors ?? throw new ArgumentNullException(nameof(colors)));

    private static UiWidget CreateSearchAppBar(UiWidget inputField, UiWidget? navigationIcon, UiWidget? actions,
        Material3SurfaceOptions? surface, Material3AppBarWithSearchColors? colors)
    {
        ArgumentNullException.ThrowIfNull(inputField);
        var chrome = surface is null ? new SearchToolbarInput(inputField, colors) : null;
        var input = (UiWidget?)chrome ?? Surface(inputField, surface!);
        var leading = navigationIcon is null ? null : new SearchToolbarIconSlot(navigationIcon, colors?.NavigationIcon, leading: true);
        var trailing = actions is null ? null : new SearchToolbarIconSlot(actions, colors?.ActionIcon, leading: false);
        var toolbar = BarSlots(input, leading, trailing, mirrorInRightToLeft: true);
        return CreateSearchTopBar(toolbar, chrome, colors);
    }

    private static UiWidget CreateSearchTopBar(UiWidget toolbar, SearchToolbarInput? input, Material3AppBarWithSearchColors? colors = null)
        => new MaterialTopBar(toolbar, null, null, null, null, 72, [toolbar], input, colors);

    public static UiWidget DockedSearchBar(string label, UiWidget inputField, UiBinding<bool> expanded,
        UiWidget results, float resultsHeight = 240, bool reducedMotion = false)
        => CreateDockedSearchPopup(label, inputField, expanded, results, resultsHeight, 0, reducedMotion);

    public static UiWidget ExpandedDockedSearchBar(string label, UiWidget inputField, UiBinding<bool> expanded,
        UiWidget results, float resultsHeight = 240, bool reducedMotion = false)
        => CreateDockedSearchPopup(label, inputField, expanded, results, resultsHeight, 0, reducedMotion);

    public static UiWidget ExpandedDockedSearchBarWithGap(string label, UiWidget inputField, UiBinding<bool> expanded,
        UiWidget results, float resultsHeight = 240, float gap = 2, bool reducedMotion = false)
        => CreateDockedSearchPopup(label, inputField, expanded, results, resultsHeight, gap, reducedMotion);

    public static UiWidget ExpandedFullScreenSearchBar(string label, UiWidget inputField, UiBinding<bool> expanded,
        UiWidget results, string closeLabel = "Close", bool reducedMotion = false)
        => CreateFullscreenSearch(label, inputField, expanded, results, closeLabel, contained: false, reducedMotion);

    public static UiWidget ExpandedFullScreenContainedSearchBar(string label, UiWidget inputField,
        UiBinding<bool> expanded, UiWidget results, string closeLabel = "Close", bool reducedMotion = false)
        => CreateFullscreenSearch(label, inputField, expanded, results, closeLabel, contained: true, reducedMotion);

    private static UiWidget CreateDockedSearchPopup(string label, UiWidget inputField, UiBinding<bool> expanded,
        UiWidget results, float resultsHeight, float gap, bool reducedMotion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(inputField);
        ArgumentNullException.ThrowIfNull(expanded);
        ArgumentNullException.ThrowIfNull(results);
        if (!float.IsFinite(gap) || gap < 0)
            throw new ArgumentOutOfRangeException(nameof(gap));
        if (!float.IsFinite(resultsHeight) || resultsHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(resultsHeight));
        var radius = gap > 0 ? 12 : 28;
        var options = new UiPopoverOptions(DisableAutoFocus: true, MaximumHeight: resultsHeight, MotionEnabled: !reducedMotion,
            Positioning: new()
            {
                Position = UiPopupPosition.BelowStart,
                Gap = gap,
                MatchTargetWidth = true,
                AutoSize = UiPopupAutoSize.Height
            })
        {
            ContentPadding = new(8),
            SurfaceOverrides = new(null, null, radius, MaterialSurfaceShadow(3))
            {
                ResolveCorners = (size, _) => new UiCornerRadii(radius, radius, radius, radius).Fit(size)
            },
            TooltipMotion = static context => Material3Theme.IsExpressive(context.Theme)
                ? MaterialTooltipMotion.Expressive : MaterialTooltipMotion.Standard
        };
        return new UiPopover<MaterialPopoverPresentation>(SearchBar(inputField), label, results, options) { Open = expanded };
    }

    private readonly struct SearchInputSurface : IUiContainerPresentation
    {
        public static void Paint(UiControlContext context, UiRect bounds)
        {
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var contrast = theme.ForcedColors;
            context.Frame(bounds, contrast?.Canvas ?? colors.SurfaceContainerHigh ?? colors.SurfaceContainer,
                contrast?.CanvasText ?? default, MathF.Min(bounds.Width, bounds.Height) * .5f, contrast.HasValue ? 1 : 0);
        }
    }

    private sealed class SearchToolbarInput(UiWidget input, Material3AppBarWithSearchColors? palette = null)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(input)
    {
        internal bool Scrolled { get; set; }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var layout = GetLayout(context, render: true);
            layout = layout with { Child = layout.Child with { X = layout.Surface.X, Width = layout.Surface.Width } };
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var forced = theme.ForcedColors;
            var fill = forced?.Canvas ??
                (Scrolled ? palette?.ScrolledSearchBarContainer ?? colors.SurfaceContainerHighest
                    : palette?.SearchBarContainer ?? colors.SurfaceContainerHigh) ?? colors.SurfaceContainer;
            var radius = MathF.Min(layout.Surface.Width, layout.Surface.Height) * .5f;
            ui.RenderContainer<UiPlainContainerPresentation>(Child, layout,
                new(fill, colors.OnSurface, radius, default, forced?.CanvasText ?? default,
                    RoundBottomCorners: true, BorderWidth: forced.HasValue ? 1 : 0));
        }
    }

    private sealed class SearchToolbarIconSlot(UiWidget content, UiColor? color, bool leading)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(content)
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            var theme = ui.ButtonTheme;
            ref readonly var palette = ref Material3Theme.Colors(theme);
            var ink = theme.ForcedColors?.CanvasText ?? color ??
                (leading ? palette.OnSurface : palette.OnSurfaceVariant ?? palette.OnSurface);
            using var defaults = ui.BeginTextDefaults(new(Color: ink));
            ui.PushStyleColor(UiStyleColor.Text, ink);
            try { base.RenderControl(ui); }
            finally { ui.PopStyleColor(); }
        }
    }
}
