using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Colors for the search surface, app bar and icon slots before and after scrolling.</summary>
[UiDslOptions]
public sealed record Material3AppBarWithSearchColors(UiColor? SearchBarContainer = null,
    UiColor? ScrolledSearchBarContainer = null, UiColor? AppBarContainer = null, UiColor? ScrolledAppBarContainer = null,
    UiColor? NavigationIcon = null, UiColor? ActionIcon = null);

/// <summary>Configures the search app bar's window insets, spacing and input surface.</summary>
[UiDslOptions]
public sealed record Material3AppBarWithSearchOptions(Material3AppBarWithSearchColors? Colors = null,
    UiEdgeInsets? WindowInsets = null, UiEdgeInsets? ContentPadding = null, float TonalElevation = 0,
    float ShadowElevation = 0, float? CornerRadius = null, Material3SurfaceCorners? Corners = null,
    Material3SurfacePolygon? Polygon = null)
{
    internal bool TransparentBar => Colors?.AppBarContainer is { } color && (color.Rgba >> 24) == 0;
}

public static partial class Material
{
    private static readonly Material3AppBarWithSearchOptions DefaultSearchAppBarOptions = new();

    /// <summary>Displays an application-owned search input in the collapsed Material search surface.
    /// An input that fills the surface uses the surface outline for focus.</summary>
    public static UiWidget SearchBar(UiWidget inputField, Material3SurfaceOptions? surface = null)
        => CreateCollapsedSearchBar(inputField, surface, null);

    private static UiWidget CreateCollapsedSearchBar(UiWidget inputField, Material3SurfaceOptions? surface, Material3SearchBarState? state)
        => CreateSurface(inputField, surface ?? DefaultSurface, padding: 0, search: new(state));

    private static UiColor SearchContainerColor(in Material3ColorScheme colors)
        => colors.SurfaceContainerHigh ?? colors.SurfaceContainer;

    /// <summary>Places a search input between optional navigation and action slots.</summary>
    public static UiWidget AppBarWithSearch(UiWidget inputField, UiWidget? navigationIcon = null,
        UiWidget? actions = null, Material3SurfaceOptions? surface = null)
        => CreateSearchAppBar(inputField, navigationIcon, actions, surface, DefaultSearchAppBarOptions, null);

    /// <summary>Places a search input and optional action slots in an app bar with a configurable scroll palette.</summary>
    public static UiWidget AppBarWithSearch(Material3AppBarWithSearchColors colors, UiWidget inputField,
        UiWidget? navigationIcon = null, UiWidget? actions = null)
        => CreateSearchAppBar(inputField, navigationIcon, actions, null,
            new(Colors: colors ?? throw new ArgumentNullException(nameof(colors))), null);

    /// <summary>Configures the search surface and optionally shares its anchor with an expanded search view.</summary>
    public static UiWidget AppBarWithSearch(Material3AppBarWithSearchOptions options, UiWidget inputField,
        UiWidget? navigationIcon = null, UiWidget? actions = null, Material3SearchBarState? state = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        new UiContainerOptions(Padding: options.ContentPadding ?? default, Margin: options.WindowInsets ?? default).Validate();
        ValidateSurfaceOptions(new(TonalElevation: options.TonalElevation, ShadowElevation: options.ShadowElevation,
            CornerRadius: options.CornerRadius ?? 0, Corners: options.Corners, Polygon: options.Polygon));
        if (options.CornerRadius.HasValue && (options.Corners is not null || options.Polygon is not null))
            throw new ArgumentException("Specify one search surface outline.", nameof(options));
        return CreateSearchAppBar(inputField, navigationIcon, actions, null, options, state);
    }

    private static UiWidget CreateSearchAppBar(UiWidget inputField, UiWidget? navigationIcon, UiWidget? actions,
        Material3SurfaceOptions? surface, Material3AppBarWithSearchOptions options, Material3SearchBarState? state)
    {
        ArgumentNullException.ThrowIfNull(inputField);
        var content = surface is null ? inputField : CreateSurface(inputField, surface, padding: 0, shareSearchOutline: true);
        var chrome = new SearchToolbarInput(content, options, state, customSurface: surface is not null);
        var input = new UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(chrome,
            new(Padding: new(8, 4, 8, 4), Alignment: UiAlignment.Center));
        var colors = options.Colors;
        var leading = navigationIcon is null ? null : new SearchToolbarIconSlot(navigationIcon, colors?.NavigationIcon, leading: true);
        var trailing = actions is null ? null : new SearchToolbarIconSlot(actions, colors?.ActionIcon, leading: false);
        var toolbar = BarSlots(input, leading, trailing, mirrorInRightToLeft: true, spacing: 0);
        return new MaterialTopBar(toolbar, null, null, 0, [toolbar], searchInput: chrome);
    }

    public static UiWidget DockedSearchBar(string label, UiWidget inputField, UiBinding<bool> expanded,
        UiWidget results, float resultsHeight = float.PositiveInfinity, bool reducedMotion = false)
        => CreateInlineDockedSearch(label, inputField, expanded, results, SearchResultsHeightLimit(resultsHeight), reducedMotion);

    public static UiWidget ExpandedDockedSearchBar(string label, UiWidget inputField, UiBinding<bool> expanded,
        UiWidget results, float resultsHeight = float.PositiveInfinity, bool reducedMotion = false)
        => CreateBoundDockedSearch(label, inputField, new(expanded), results, MaterialSearchPresentation.Docked, resultsHeight, 0, reducedMotion);

    public static UiWidget ExpandedDockedSearchBarWithGap(string label, UiWidget inputField, UiBinding<bool> expanded,
        UiWidget results, float resultsHeight = float.PositiveInfinity, float gap = 2, bool reducedMotion = false)
        => CreateBoundDockedSearch(label, inputField, new(expanded), results, MaterialSearchPresentation.DockedWithGap, resultsHeight, gap, reducedMotion);

    public static UiWidget ExpandedFullScreenSearchBar(string label, UiWidget inputField, UiBinding<bool> expanded,
        UiWidget results, string closeLabel = "Close", bool reducedMotion = false)
        => CreateSearchTransition(label, inputField, new(expanded), results, closeLabel, reducedMotion,
            MaterialSearchPresentation.FullScreen, 0, 0, BoundSearchWindow);

    public static UiWidget ExpandedFullScreenContainedSearchBar(string label, UiWidget inputField,
        UiBinding<bool> expanded, UiWidget results, string closeLabel = "Close", bool reducedMotion = false)
        => CreateSearchTransition(label, inputField, new(expanded), results, closeLabel, reducedMotion,
            MaterialSearchPresentation.Contained, null, 0, BoundSearchWindow);

    private sealed class SearchToolbarInput(UiWidget input, Material3AppBarWithSearchOptions options,
        Material3SearchBarState? state, bool customSurface)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(input,
            new(Alignment: UiAlignment.Center, Constraints: new(360, 720, 56, float.PositiveInfinity)))
    {
        private UiBoxShadow? _shadow;
        internal Material3AppBarWithSearchOptions Appearance { get; } = options;
        internal bool Scrolled { get; set; }
        internal override bool AllowsVisualOverflow => Appearance.TransparentBar && Appearance.ShadowElevation > 0 || Child.AllowsVisualOverflow;

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var layout = GetLayout(context, render: true);
            layout = layout with { Child = layout.Child with { X = layout.Surface.X, Width = layout.Surface.Width } };
            if (state is not null && layout.Size.X > 0 && layout.Size.Y > 0)
            {
                state.TrackAnchor(context, layout.Surface);
                if (state.HideClosingAppBarInput(ui))
                {
                    ui.RenderContainer<UiPlainContainerPresentation>(null, layout);
                    return;
                }
            }

            using var keyboard = ui.SuppressSoftwareKeyboardRequests(state is not null);
            if (customSurface)
            {
                ui.RenderContainer<UiPlainContainerPresentation>(Child, layout);
                return;
            }
            var theme = context.Theme;
            ref readonly var colors = ref Material3Theme.Colors(theme);
            var forced = theme.ForcedColors;
            var appearance = Appearance;
            var palette = appearance.Colors;
            var container = Scrolled ? palette?.ScrolledSearchBarContainer ?? colors.SurfaceContainerHighest ?? colors.SurfaceContainer
                : palette?.SearchBarContainer ?? SearchContainerColor(in colors);
            var tonal = AddSurfaceElevation(ui, appearance.TransparentBar ? appearance.TonalElevation : 0);
            using var tonalScope = ui.BeginSurfaceTonalScope(tonal);
            var fill = forced?.Canvas ?? ElevatedSurfaceColor(in colors, container, tonal);
            var ink = forced?.CanvasText ?? SurfaceContentColor(in colors, container, context.TextDefaults.Color ?? theme.Text);
            var size = new UiVector2(layout.Surface.Width, layout.Surface.Height);
            var corners = appearance.Corners?.Resolve(size, context.RightToLeft);
            var radius = corners is { Uniform: true } uniform ? uniform.TopLeft
                : appearance.CornerRadius ?? (corners is null && appearance.Polygon is null ? MathF.Min(size.X, size.Y) * .5f : 0);
            var shadowStyle = !forced.HasValue && appearance.TransparentBar ? MaterialSurfaceShadow(appearance.ShadowElevation) : default;
            var shadow = shadowStyle == default ? null : _shadow ??= new(shadowStyle);
            using var text = ui.BeginTextDefaults(new(Color: ink));
            ui.RenderContainer<UiPlainContainerPresentation>(Child, layout,
                new(fill, ink, radius, shadowStyle, default, RoundBottomCorners: true, BorderColor: forced?.CanvasText ?? default,
                    BorderWidth: forced.HasValue ? 1 : 0, Polygon: appearance.Polygon?.ForDirection(context.RightToLeft),
                    Corners: corners is { Uniform: false } ? corners : null), shadow, shareSurfaceOutline: true);
        }

        protected override void OnDispose()
        {
            _shadow?.Dispose();
            base.OnDispose();
        }
    }

    private sealed class SearchToolbarIconSlot(UiWidget content, UiColor? color, bool leading)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(content)
    {
        protected override UiContainerOptions ResolveLayoutOptions(UiControlContext context)
            => new(Padding: leading != context.RightToLeft ? new(4, 0, 0, 0) : new(0, 0, 4, 0));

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
