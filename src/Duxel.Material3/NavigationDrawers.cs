using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Surface appearance and insets for a Material navigation drawer sheet.</summary>
[UiDslOptions]
public sealed record Material3NavigationDrawerSheetOptions(Material3SurfaceOptions? Surface = null,
    UiEdgeInsets? WindowInsets = null, UiEdgeInsets? ContentPadding = null, string PaneTitle = "Navigation menu")
{
    /// <summary>Enables mouse-driven Back previews on a dismissible navigation drawer.</summary>
    [UiDslOptions] public bool AllowMouseBackGesture { get; init; }
}

public static partial class Material
{
    public static UiWidget ModalNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, float width, string closeLabel = "Close")
        => ModalNavigationDrawer(title, open, drawerContent, content, (float?)width, closeLabel);

    public static UiWidget ModalNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, float? width = null, string closeLabel = "Close")
        => ModalNavigationDrawer(title, open, drawerContent, content, new(PaneTitle: title), true, width, closeLabel);

    public static UiWidget ModalNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, Material3NavigationDrawerSheetOptions options, float width, string closeLabel = "Close",
        bool allowMouseBackGesture = false, UiColor? scrimColor = null)
        => ModalNavigationDrawer(title, open, drawerContent, content, options, (float?)width, closeLabel,
            allowMouseBackGesture, scrimColor);

    public static UiWidget ModalNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, Material3NavigationDrawerSheetOptions options, float? width = null, string closeLabel = "Close",
        bool allowMouseBackGesture = false, UiColor? scrimColor = null)
        => ModalNavigationDrawer(title, open, drawerContent, content, options, true, width, closeLabel,
            allowMouseBackGesture, scrimColor);

    /// <summary>Controls horizontal swipes and dismissal by tapping the modal scrim.</summary>
    public static UiWidget ModalNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, Material3NavigationDrawerSheetOptions options, bool gesturesEnabled, float? width = null,
        string closeLabel = "Close", bool allowMouseBackGesture = false, UiColor? scrimColor = null)
        => new ModalDrawerHost(content, CreateModalDrawerSheet(title, open, drawerContent, options, width, closeLabel,
            allowMouseBackGesture, scrimColor, gesturesEnabled));

    public static UiWidget DismissibleNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, float width, string closeLabel = "Close", float heightWhenUnbounded = 320)
        => DismissibleNavigationDrawer(title, open, drawerContent, content, (float?)width, closeLabel, heightWhenUnbounded);

    public static UiWidget DismissibleNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, float? width = null, string closeLabel = "Close", float heightWhenUnbounded = 320)
        => DismissibleNavigationDrawer(title, open, drawerContent, content, new(PaneTitle: title), true,
            width, closeLabel, heightWhenUnbounded);

    public static UiWidget DismissibleNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, Material3NavigationDrawerSheetOptions options, float width, string closeLabel = "Close",
        float heightWhenUnbounded = 320)
        => DismissibleNavigationDrawer(title, open, drawerContent, content, options, (float?)width, closeLabel, heightWhenUnbounded);

    public static UiWidget DismissibleNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, Material3NavigationDrawerSheetOptions options, float? width = null, string closeLabel = "Close",
        float heightWhenUnbounded = 320)
        => DismissibleNavigationDrawer(title, open, drawerContent, content, options, true, width, closeLabel, heightWhenUnbounded);

    public static UiWidget DismissibleNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, Material3NavigationDrawerSheetOptions options, bool gesturesEnabled, float width,
        string closeLabel = "Close", float heightWhenUnbounded = 320)
        => DismissibleNavigationDrawer(title, open, drawerContent, content, options, gesturesEnabled, (float?)width, closeLabel, heightWhenUnbounded);

    /// <summary>Places a sliding drawer beside the page with a content-based default width.</summary>
    public static UiWidget DismissibleNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, Material3NavigationDrawerSheetOptions options, bool gesturesEnabled, float? width = null,
        string closeLabel = "Close", float heightWhenUnbounded = 320)
        => new DrawerLayout(CreateDismissibleDrawerSheet(title, open, drawerContent, options, width, closeLabel),
            content, heightWhenUnbounded, gesturesEnabled);

    public static UiWidget PermanentNavigationDrawer(UiWidget drawerContent, UiWidget content, float? width = null,
        float heightWhenUnbounded = 320)
        => PermanentNavigationDrawer(drawerContent, content, DefaultPermanentDrawerSheet, width, heightWhenUnbounded);

    public static UiWidget PermanentNavigationDrawer(UiWidget drawerContent, UiWidget content, float width,
        float heightWhenUnbounded)
        => PermanentNavigationDrawer(drawerContent, content, DefaultPermanentDrawerSheet, width, heightWhenUnbounded);

    public static UiWidget PermanentNavigationDrawer(UiWidget drawerContent, UiWidget content,
        Material3NavigationDrawerSheetOptions options, float? width = null, float heightWhenUnbounded = 320)
        => new DrawerLayout(PermanentDrawerSheet(drawerContent, options, width), content, heightWhenUnbounded);

    public static UiWidget ModalDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        float width, string closeLabel = "Close")
        => ModalDrawerSheet(title, open, content, (float?)width, closeLabel);

    public static UiWidget ModalDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        float? width = null, string closeLabel = "Close")
        => ModalDrawerSheet(title, open, content, allowMouseBackGesture: false, width, closeLabel);

    public static UiWidget ModalDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        bool allowMouseBackGesture, float width, string closeLabel = "Close")
        => ModalDrawerSheet(title, open, content, allowMouseBackGesture, (float?)width, closeLabel);

    public static UiWidget ModalDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        bool allowMouseBackGesture, float? width = null, string closeLabel = "Close")
        => ModalDrawerSheet(title, open, content, new(PaneTitle: title), width, closeLabel, allowMouseBackGesture);

    public static UiWidget ModalDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        Material3NavigationDrawerSheetOptions options, float width, string closeLabel = "Close",
        bool allowMouseBackGesture = false, UiColor? scrimColor = null)
        => ModalDrawerSheet(title, open, content, options, (float?)width, closeLabel, allowMouseBackGesture, scrimColor);

    public static UiWidget ModalDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        Material3NavigationDrawerSheetOptions options, float? width = null, string closeLabel = "Close",
        bool allowMouseBackGesture = false, UiColor? scrimColor = null)
        => CreateModalDrawerSheet(title, open, content, options, width, closeLabel, allowMouseBackGesture, scrimColor);

    private static ModalNavigationSheet CreateModalDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        Material3NavigationDrawerSheetOptions options, float? width, string closeLabel, bool allowMouseBackGesture,
        UiColor? scrimColor, bool? gesturesEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        var surface = ValidateNavigationDrawerSheet(options, width, modal: true);
        return new ModalNavigationSheet(title, content,
            new(Extent: width, CloseLabel: closeLabel, LightDismiss: gesturesEnabled ?? true), options,
            surface, allowMouseBackGesture, scrimColor)
        {
            Open = open, AccessibleName = options.PaneTitle,
            OverlaySwipeArea = gesturesEnabled == true ? UiDrawerSwipeArea.Viewport : UiDrawerSwipeArea.None
        };
    }

    public static UiWidget DismissibleDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        float width, string closeLabel = "Close")
        => DismissibleDrawerSheet(title, open, content, (float?)width, closeLabel);

    public static UiWidget DismissibleDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        float? width = null, string closeLabel = "Close")
        => DismissibleDrawerSheet(title, open, content, new(PaneTitle: title), width, closeLabel);

    public static UiWidget DismissibleDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        Material3NavigationDrawerSheetOptions options, float width, string closeLabel = "Close")
        => DismissibleDrawerSheet(title, open, content, options, (float?)width, closeLabel);

    public static UiWidget DismissibleDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        Material3NavigationDrawerSheetOptions options, float? width = null, string closeLabel = "Close")
        => CreateDismissibleDrawerSheet(title, open, content, options, width, closeLabel);

    private static DismissibleNavigationSheet CreateDismissibleDrawerSheet(string title, UiBinding<bool> open,
        UiWidget content, Material3NavigationDrawerSheetOptions options, float? width, string closeLabel)
    {
        ArgumentNullException.ThrowIfNull(open);
        var surface = ValidateNavigationDrawerSheet(options, width);
        return new DismissibleNavigationSheet(title, content, new(Type: UiDrawerType.Inline, Extent: width, CloseLabel: closeLabel),
            options, surface) { Open = open, AccessibleName = options.PaneTitle };
    }

    public static UiWidget PermanentDrawerSheet(UiWidget content)
        => PermanentDrawerSheet(content, DefaultPermanentDrawerSheet);

    public static UiWidget PermanentDrawerSheet(UiWidget content, float width)
        => PermanentDrawerSheet(content, DefaultPermanentDrawerSheet, width);

    public static UiWidget PermanentDrawerSheet(UiWidget content, Material3NavigationDrawerSheetOptions options,
        float? width = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        var surface = ValidateNavigationDrawerSheet(options, width);
        return new SurfaceWidget(new PermanentDrawerContent(content, width, options), 0, surface, null);
    }

    private static Material3SurfaceOptions ValidateNavigationDrawerSheet(Material3NavigationDrawerSheetOptions options,
        float? width, bool modal = false)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.PaneTitle);
        if (UiAccessibilityTree.ContainsControl(options.PaneTitle, false))
            throw new ArgumentException("The pane title must be single-line text.", nameof(options));
        if (width is { } exact && (!float.IsFinite(exact) || exact <= 0))
            throw new ArgumentOutOfRangeException(nameof(width));
        var window = options.WindowInsets.GetValueOrDefault();
        var padding = options.ContentPadding.GetValueOrDefault();
        new UiContainerOptions(Padding: window, Margin: padding).Validate();
        new UiContainerOptions(Padding: AddDrawerInsets(window, padding)).Validate();
        var surface = options.Surface ?? (modal ? DefaultModalNavigationDrawerSurface : DefaultSurface);
        ValidateSurfaceOptions(surface);
        return surface;
    }

    private static readonly Material3NavigationDrawerSheetOptions DefaultPermanentDrawerSheet = new(ContentPadding: new(12));
    private static readonly Material3SurfaceOptions DefaultModalNavigationDrawerSurface = new(TonalElevation: 1);
    private static readonly Material3SurfaceCorners ModalNavigationDrawerCorners = new(TopEnd: new(16), BottomEnd: new(16));
    private const float MinimumNavigationDrawerWidth = 240;
    private const float MaximumNavigationDrawerWidth = 360;

    private static UiEdgeInsets AddDrawerInsets(UiEdgeInsets window, UiEdgeInsets content)
        => new(window.Left + content.Left, window.Top + content.Top, window.Right + content.Right, window.Bottom + content.Bottom);

    private static UiEdgeInsets NavigationDrawerInsets(UiControlContext context, Material3NavigationDrawerSheetOptions options)
    {
        var bars = context.Immediate.WindowInsets.SystemBars;
        var window = options.WindowInsets ?? new(context.RightToLeft ? 0 : bars.Left, bars.Top,
            context.RightToLeft ? bars.Right : 0, bars.Bottom);
        return AddDrawerInsets(window, options.ContentPadding.GetValueOrDefault());
    }

    private static bool AnimateNavigationDrawer(UiControlContext context) =>
        !context.Immediate.HostPrefersReducedMotion && !context.Theme.ForcedColors.HasValue;

    private static float MeasureDrawerWidth(UiControlContext context, UiWidget content, string title,
        UiDrawerOptions drawer, Material3NavigationDrawerSheetOptions sheet, float available)
    {
        if (drawer.Extent is { } width)
            return MathF.Min(width, available);
        var maximum = MathF.Min(available, MaximumNavigationDrawerWidth);
        var minimum = MathF.Min(maximum, MinimumNavigationDrawerWidth);
        if (minimum == maximum)
            return maximum;

        var insets = NavigationDrawerInsets(context, sheet);
        var metrics = DrawerSheetPresentation.Metrics;
        var padding = insets.Left + insets.Right + 2 * (metrics.Padding + metrics.BorderWidth);
        var natural = context.MeasureConstrained(content, new(0, MathF.Max(0, maximum - padding), 0, float.PositiveInfinity));
        var header = DrawerSheetPresentation.MeasureTitle(context, title).X;
        if (drawer.ShowCloseButton)
            header += 24 + metrics.Gap;
        return Math.Clamp(MathF.Max(natural.X, header) + padding, minimum, maximum);
    }

    private static UiRoundedSurfaceStyle NavigationDrawerSurface(UiControlContext context, UiRect bounds,
        Material3SurfaceOptions options, bool modal, UiColor? scrim = null)
    {
        var theme = context.Theme;
        var forced = theme.ForcedColors;
        ref readonly var scheme = ref Material3Theme.Colors(theme);
        var container = options.ContainerColor ?? (modal ? scheme.SurfaceContainerLow ?? scheme.SurfaceContainer : scheme.Surface);
        var fill = forced?.Canvas ?? ElevatedSurfaceColor(in scheme, container, context.SurfaceTonalState);
        var ink = forced?.CanvasText ?? options.ContentColor ?? SurfaceContentColor(in scheme, container, theme.Text);
        var size = new UiVector2(bounds.Width, bounds.Height);
        var rightToLeft = context.RightToLeft;
        var useModalShape = modal && options is { Corners: null, Polygon: null, CornerRadius: 0, CutCorners: false };
        var themeShape = useModalShape ? Material3Theme.Shapes(theme)?.Large : null;
        var corners = options.Corners?.Resolve(size, rightToLeft);
        if (themeShape is not null)
        {
            var outer = themeShape.ResolveUnfitted(size, rightToLeft);
            corners = rightToLeft
                ? Material3SurfaceCorners.Fit(new(outer.TopLeft, 0, 0, outer.BottomLeft), size)
                : Material3SurfaceCorners.Fit(new(0, outer.TopRight, outer.BottomRight, 0), size);
        }
        else if (useModalShape)
            corners = ModalNavigationDrawerCorners.Resolve(size, rightToLeft);
        var cutCorners = options.CutCorners || themeShape?.CutCorners == true;
        var radius = corners is null && options.Polygon is null ? options.CornerRadius : 0;
        if (cutCorners)
        {
            corners ??= Material3SurfaceCorners.Fit(new(radius, radius, radius, radius), size);
            radius = 0;
        }
        return new(fill, ink, radius, forced.HasValue ? default : MaterialSurfaceShadow(options.ShadowElevation),
            modal ? scrim ?? ScrimColor(theme) : default, RoundBottomCorners: true,
            BorderColor: options.Border?.Color ?? scheme.Outline, BorderWidth: options.Border?.Width ?? 0,
            Polygon: options.Polygon?.Outline, Corners: corners,
            CutCorners: cutCorners);
    }

    private sealed class ModalDrawerHost(UiWidget content, ModalNavigationSheet drawer)
        : UiArrangedChildrenWidget([content, drawer])
    {
        private bool _bounded;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> layout)
        {
            var limits = context.LayoutConstraints;
            _bounded = context.HasBoxConstraints && float.IsFinite(limits.MaxWidth) && float.IsFinite(limits.MaxHeight);
            var available = new UiVector2(limits.MaxWidth, limits.MaxHeight);
            var body = context.MeasureConstrained(content, UiBoxConstraints.Loose(available));
            layout[0] = new(0, 0, body.X, body.Y);
            layout[1] = default;
            return _bounded ? available : limits.Constrain(body);
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var clickRevision = ui.ViewportClickRevision;
            drawer.HostViewport = _bounded ? ui.ResolveDrawerViewport(root) : null;
            var body = layout[0] with { X = root.X, Y = root.Y };
            ui.RenderParentDataChild(content, null, body, root, blockPointer: drawer.IsOpen || drawer.Open?.Value == true);
            ui.RenderParentDataChild(drawer, null, new(root.X, root.Y, 0, 0), root);
            ui.CaptureClosedDrawerSwipe(drawer, clickRevision);
        }
    }

    private sealed class ModalNavigationSheet(string title, UiWidget content, UiDrawerOptions drawer,
        Material3NavigationDrawerSheetOptions sheet, Material3SurfaceOptions surface, bool allowMouseBackGesture,
        UiColor? scrimColor)
        : NavigationOverlayDrawer(title, content, drawer, new(12, 24, 48, allowMouseBackGesture), dismissOnBack: true)
    {
        internal override bool FillOpeningOvershoot => true;
        internal override bool DismissOnEscapeRelease => true;

        internal override UiRoundedSurfaceStyle? GetSurfaceStyle(UiControlContext context, UiRect bounds)
            => NavigationDrawerSurface(context, bounds, surface, modal: true, scrimColor);

        internal override UiEdgeInsets GetBodyInsets(UiControlContext context) => NavigationDrawerInsets(context, sheet);

        internal override float ResolveExtent(UiControlContext context, float available) =>
            MeasureDrawerWidth(context, Content, Title, Options, sheet, available);

        internal override bool IsMotionEnabled(UiControlContext context) =>
            Options.MotionEnabled && AnimateNavigationDrawer(context);

        internal override IUiOverlayMotion GetOverlayMotion(UiControlContext context) =>
            Material3Theme.DrawerMotion(context.Theme);

        internal override UiAccessibilitySurfaceActions? SurfaceActions =>
            new UiAccessibilitySurfaceActions(null, CanExpand: false, CanCollapse: false, DismissLabel: Options.CloseLabel);

        protected override void RenderControl(UiImmediateContext ui)
        {
            using var tonal = ui.BeginSurfaceTonalScope(AddSurfaceElevation(ui, surface.TonalElevation));
            base.RenderControl(ui);
        }
    }

    private sealed class DismissibleNavigationSheet(string title, UiWidget content, UiDrawerOptions drawer,
        Material3NavigationDrawerSheetOptions sheet, Material3SurfaceOptions surface)
        : UiInlineDrawer<DrawerSheetPresentation>(title, content, options: drawer)
    {
        internal override bool SlideInlineFromOutside => true;
        internal override bool FillOpeningOvershoot => true;
        internal override bool AllowsVisualOverflow => true;
        internal override bool FocusInlineOnOpen => true;
        internal override bool DismissOnEscapeRelease => true;
        internal override UiDrawerBackMotion? PredictiveBackMotion => new(12, 24, 48, sheet.AllowMouseBackGesture);

        internal override UiAccessibilitySurfaceActions? SurfaceActions =>
            new UiAccessibilitySurfaceActions(null, CanExpand: false, CanCollapse: false, DismissLabel: Options.CloseLabel);

        internal override UiRoundedSurfaceStyle? GetSurfaceStyle(UiControlContext context, UiRect bounds)
            => NavigationDrawerSurface(context, bounds, surface, modal: false);

        internal override UiEdgeInsets GetBodyInsets(UiControlContext context) => NavigationDrawerInsets(context, sheet);

        internal override float ResolveExtent(UiControlContext context, float available) =>
            MeasureDrawerWidth(context, Content, Title, Options, sheet, available);

        internal override bool IsMotionEnabled(UiControlContext context) =>
            Options.MotionEnabled && AnimateNavigationDrawer(context);

        internal override IUiDrawerAnchorMotion GetInlineMotion(UiControlContext context) =>
            Material3Theme.DrawerMotion(context.Theme);

        protected override void RenderControl(UiImmediateContext ui)
        {
            using var tonal = ui.BeginSurfaceTonalScope(AddSurfaceElevation(ui, surface.TonalElevation));
            base.RenderControl(ui);
        }
    }

    public static UiWidget ModalWideNavigationRail(string title, UiBinding<bool> open, UiWidget content,
        float width = 280, string closeLabel = "Close")
    {
        ArgumentNullException.ThrowIfNull(open);
        return new NavigationOverlayDrawer(title, content, new(Extent: width, CloseLabel: closeLabel),
            new(24, 24, 48, false), dismissOnBack: true) { Open = open };
    }

    public static UiWidget ModalWideNavigationRail(string title, UiBinding<bool> open, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, float width = 280, string closeLabel = "Close",
        bool dismissOnEscape = true, bool lightDismiss = true, bool reducedMotion = false,
        bool hideOnCollapse = false, string expandLabel = "Open navigation rail", bool dismissOnBack = true)
        => ModalWideNavigationRail(title, open, selected, destinations, allowMouseBackGesture: false,
            width, closeLabel, dismissOnEscape, lightDismiss, reducedMotion, hideOnCollapse, expandLabel, dismissOnBack);

    public static UiWidget ModalWideNavigationRail(string title, UiBinding<bool> open, UiBinding<string?> selected,
        Material3NavigationItem[] destinations, bool allowMouseBackGesture, float width = 280, string closeLabel = "Close",
        bool dismissOnEscape = true, bool lightDismiss = true, bool reducedMotion = false,
        bool hideOnCollapse = false, string expandLabel = "Open navigation rail", bool dismissOnBack = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(open);
        if (!hideOnCollapse)
            ArgumentException.ThrowIfNullOrWhiteSpace(expandLabel);
        var options = new UiDrawerOptions(Extent: width, CloseLabel: closeLabel, LightDismiss: lightDismiss, MotionEnabled: !reducedMotion);
        options.Validate();
        var rail = ConfiguredDestinations<WideRailDestinations>(title, selected, destinations, vertical: true, reducedMotion,
            expanded: hideOnCollapse ? null : open, modal: true);
        return new ModalRailDrawer(title, rail, options, dismissOnEscape, dismissOnBack, allowMouseBackGesture,
            hideOnCollapse ? null : expandLabel) { Open = open };
    }

    /// <summary>Places directly supplied destinations in the same rail when compact or modal.</summary>
    public static UiWidget ModalWideNavigationRail(string title, UiBinding<bool> open, UiWidget[] children,
        Material3WideNavigationRailOptions? options = null, float? width = null, string closeLabel = "Close",
        bool dismissOnEscape = true, bool lightDismiss = true, bool reducedMotion = false,
        bool hideOnCollapse = false, string expandLabel = "Open navigation rail", bool dismissOnBack = true,
        bool allowMouseBackGesture = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(open);
        if (!hideOnCollapse)
            ArgumentException.ThrowIfNullOrWhiteSpace(expandLabel);
        var drawer = new UiDrawerOptions(Extent: width, CloseLabel: closeLabel, LightDismiss: lightDismiss, MotionEnabled: !reducedMotion);
        drawer.Validate();
        options = ValidateWideRailOptions(options);
        var rail = new WideRailChildren(children, title, open, options, reducedMotion, modal: true);
        return new ModalRailDrawer(title, rail, drawer, dismissOnEscape, dismissOnBack, allowMouseBackGesture,
            hideOnCollapse ? null : expandLabel, options) { Open = open };
    }

    private class NavigationOverlayDrawer(string title, UiWidget content, UiDrawerOptions options,
        UiDrawerBackMotion backMotion, bool dismissOnBack) : UiOverlayDrawer<DrawerSheetPresentation>(title, content, options: options)
    {
        internal override UiDrawerBackMotion? PredictiveBackMotion => dismissOnBack ? backMotion : null;

        internal override bool IsAdditionalDismissKey(UiKeyEvent key) => dismissOnBack && UiDrawerBackGesture.IsBackKey(key);
    }

    private sealed class ModalRailDrawer : NavigationOverlayDrawer
    {
        private const float CompactHeaderHeight = 56;
        private const float HeightWhenUnbounded = 320;
        private readonly bool _dismissOnEscape;
        private readonly UiWidget? _expandButton, _compactViewport;
        private readonly Material3WideNavigationRailOptions? _surface;
        private float _openExtent = WideRailExpandedMinWidth;
        private bool _openingFromCompact;

        internal ModalRailDrawer(string title, UiWidget rail, UiDrawerOptions options, bool dismissOnEscape,
            bool dismissOnBack, bool allowMouseBackGesture, string? expandLabel, Material3WideNavigationRailOptions? surface = null)
            : base(title, rail, options, new(24, 24, 48, allowMouseBackGesture), dismissOnBack)
        {
            _dismissOnEscape = dismissOnEscape;
            _surface = surface;
            OverlaySwipeArea = expandLabel is null ? UiDrawerSwipeArea.Surface : UiDrawerSwipeArea.None;
            OverlaySwipeWithMouse = allowMouseBackGesture;
            if (expandLabel is null)
                return;
            _expandButton = IconButton(expandLabel, Material3Symbol.Menu, () =>
            {
                _openingFromCompact = true;
                Show();
            });
            _compactViewport = Dux.ScrollView(new CompactRailContent(rail));
            OwnChild("expand", _expandButton);
            OwnChild("compact-viewport", _compactViewport);
        }

        internal override bool ShouldCloseOnEscape() => _dismissOnEscape;

        internal override UiEdgeInsets GetBodyInsets(UiControlContext context) =>
            WideRailWindowInsets(context.Immediate, _surface?.WindowInsets, includeIme: true);

        internal override float ResolveExtent(UiControlContext context, float available)
        {
            if (Content is not WideRailChildren rail || Options.Extent.HasValue)
                return base.ResolveExtent(context, available);

            if (_openingFromCompact || Open?.Value == true)
            {
                var maxWidth = MathF.Min(available, WideRailExpandedMaxWidth);
                var minWidth = MathF.Min(maxWidth, WideRailExpandedMinWidth);
                var metrics = DrawerSheetPresentation.Metrics;
                var insets = GetBodyInsets(context);
                var chrome = insets.Left + insets.Right + 2 * (metrics.Padding + metrics.BorderWidth);
                _openExtent = minWidth == maxWidth ? maxWidth : Math.Clamp(
                    chrome + rail.MeasureIntrinsicWidth(context, MathF.Max(0, maxWidth - chrome)), minWidth, maxWidth);
            }

            // Closing must use the open panel width even after its children return to compact layout.
            return MathF.Min(_openExtent, available);
        }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            if (_expandButton is null)
                return base.MeasureContent(context);
            var limits = context.LayoutConstraints;
            var insets = WideRailWindowInsets(context.Immediate, _surface?.WindowInsets);
            return limits.Constrain(new(WideRailCollapsedWidth + insets.Left + insets.Right,
                float.IsFinite(limits.MaxHeight) ? limits.MaxHeight : HeightWhenUnbounded));
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            if (_expandButton is null)
            {
                base.RenderControl(ui);
                return;
            }

            var wasOpen = IsOpen;
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
            if (_surface is { } surface)
                WideRailSurfaceStyle(context, bounds, surface, modal: false).Paint(context, bounds);
            else
                context.Frame(bounds, context.Theme.ForcedColors?.Canvas ?? Material3Theme.Colors(context.Theme).Surface,
                    default, 0, 0);
            var compact = !wasOpen && Open?.Value != true;
            var renderedItems = false;
            _openingFromCompact = false;
            var insets = WideRailWindowInsets(ui, _surface?.WindowInsets);
            var inside = Inset(bounds, insets);
            using (ui.BeginWindowInsetsConsumption(insets))
            {
                var headerHeight = MathF.Min(CompactHeaderHeight, inside.Height);
                var header = context.MeasureConstrained(_expandButton, UiBoxConstraints.Loose(new(inside.Width, headerHeight)));
                ui.RenderParentDataChild(_expandButton, null,
                    new(inside.X + (inside.Width - header.X) / 2, inside.Y + (headerHeight - header.Y) / 2, header.X, header.Y), inside);
                if (compact && !_openingFromCompact && Open?.Value != true && headerHeight < inside.Height)
                {
                    ui.RenderParentDataChild(_compactViewport!, null,
                        new(inside.X, inside.Y + headerHeight, inside.Width, inside.Height - headerHeight), inside);
                    renderedItems = true;
                }
            }
            ui.FinishLayoutBox(origin, size);

            // A destination can open the modal through its selection binding. Move the shared content on the next frame.
            if (renderedItems && Open?.Value == true)
            {
                ui.RequestFrameAt(ui.GetTime());
                return;
            }

            base.RenderControl(ui);
            if (wasOpen && !IsOpen)
                ui.RequestFrameAt(ui.GetTime());
        }

        // The drawer owns the destinations. Only one viewport renders that instance per input or presentation pass.
        private sealed class CompactRailContent(UiWidget rail) : UiControlWidget
        {
            protected override UiVector2 MeasureContent(UiControlContext context)
                => context.MeasureConstrained(rail, context.LayoutConstraints);

            protected override void RenderControl(UiImmediateContext ui) => rail.Render(ui);
        }

        internal override UiRoundedSurfaceStyle? GetSurfaceStyle(UiControlContext context, UiRect bounds)
            => WideRailSurfaceStyle(context, bounds, _surface, modal: true);
    }

    private sealed class DrawerLayout : UiArrangedChildrenWidget
    {
        private readonly float _heightWhenUnbounded;
        private readonly DismissibleNavigationSheet? _slidingDrawer;
        private UiDrawerHorizontalSwipe _swipe = new(screenSpace: false);

        internal DrawerLayout(UiWidget drawer, UiWidget body, float heightWhenUnbounded, bool gesturesEnabled = false)
            : base([drawer, body])
        {
            if (!float.IsFinite(heightWhenUnbounded) || heightWhenUnbounded <= 0)
                throw new ArgumentOutOfRangeException(nameof(heightWhenUnbounded));
            _heightWhenUnbounded = heightWhenUnbounded;
            _slidingDrawer = gesturesEnabled ? (DismissibleNavigationSheet)drawer : null;
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            if (_slidingDrawer is { } drawer)
            {
                var context = new UiControlContext(ui);
                var rightToLeft = context.RightToLeft;
                var open = drawer.Open!;
                var enabled = ui.IsHostWindowActive && ui.CanContinueViewportDrag && !ui.DirectContactCancelled;
                var id = ui.ResolveViewportId(PrimaryInputId("Navigation drawer swipe"));
                ref var motion = ref drawer.Input.InlineMotion;
                var reveal = motion.Sample(open.Value, drawer.IsMotionEnabled(context), context.TimeSeconds);
                if (_swipe.Update(ui, id, enabled, open.Value, rightToLeft, reveal) is { } drag)
                {
                    motion.DragTo(drag.Reveal);
                    if (drag.Finished)
                        motion.FinishDrag(drag.RevealVelocity);
                    if (drag.TargetOpen is { } target && open.Value != target)
                        open.Value = target;
                    // Pointer input arrives after the parent may already have measured this frame.
                    DiscardPreparedArrangement();
                }
            }
            base.RenderControl(ui);
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var revision = ui.ViewportClickRevision;
            if (Children[0] is DismissibleNavigationSheet)
            {
                // The drawn sheet may grow over the page during a Back preview, without moving it.
                for (var index = 1; index >= 0; index--)
                {
                    var bounds = layout[index] with { X = root.X + layout[index].X, Y = root.Y + layout[index].Y };
                    ui.RenderParentDataChild(Children[index], null, bounds, root);
                }
            }
            else base.RenderArrangedChildren(ui, layout, root);
            if (_slidingDrawer is { } drawer && ui.DragPointer.LeftMousePressed)
            {
                var eligible = ui.IsHostWindowActive && ui.CanTrackViewportDrag &&
                    ui.DragPointer.LeftMouseDown && ui.IsLayoutPointerInside(root, root);
                var width = eligible ? drawer.ResolveExtent(new UiControlContext(ui), root.Width) : 0;
                _swipe.Capture(ui, revision, eligible, width);
            }
        }

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var height = float.IsFinite(limits.MaxHeight) ? limits.MaxHeight : MathF.Max(limits.MinHeight, _heightWhenUnbounded);
            var rtl = context.RightToLeft;
            if (Children[0] is DismissibleNavigationSheet)
            {
                // Measure the page with the same constraints at every drawer offset.
                var page = context.MeasureConstrained(Children[1], new(0, limits.MaxWidth, 0, height));
                var pageWidth = float.IsFinite(limits.MaxWidth) ? limits.MaxWidth : MathF.Max(limits.MinWidth, page.X);
                var sheet = context.MeasureConstrained(Children[0], new(0, pageWidth, 0, height));
                bounds[0] = new(rtl ? pageWidth - sheet.X : 0, 0, sheet.X, height);
                bounds[1] = new(rtl ? -sheet.X : sheet.X, 0, pageWidth, height);
                return new(pageWidth, height);
            }
            var drawer = context.MeasureConstrained(Children[0], new(0, limits.MaxWidth, 0, height));
            var room = MathF.Max(0, limits.MaxWidth - drawer.X);
            var body = context.MeasureConstrained(Children[1], new(0, room, 0, height));
            var width = float.IsFinite(room) ? limits.MaxWidth : MathF.Max(limits.MinWidth, drawer.X + body.X);
            bounds[0] = new(rtl ? width - drawer.X : 0, 0, drawer.X, height);
            bounds[1] = new(rtl ? 0 : drawer.X, 0, width - drawer.X, height);
            return new(width, height);
        }
    }

    private sealed class PermanentDrawerContent(UiWidget content, float? width, Material3NavigationDrawerSheetOptions options)
        : UiContainerBox<PermanentDrawerContentLayout, UiPlainContainerPresentation>(content, new(Width: width))
    {
        protected override bool CanRetainArrangement => options.WindowInsets.HasValue;

        protected override UiContainerOptions ResolveLayoutOptions(UiControlContext context)
            => LayoutOptions with { Padding = NavigationDrawerInsets(context, options) };

        protected override void RenderControl(UiImmediateContext ui)
            => ui.RenderNavigationPage(ui.GetID(PrimaryInputId(options.PaneTitle)), null, options.PaneTitle, base.RenderControl,
                focusable: false);
    }

    private readonly struct PermanentDrawerContentLayout : IUiContainerLayout
    {
        public static bool CanRetainMeasurement => true;

        public static UiContainerLayoutResult Measure(UiControlContext context, UiWidget child,
            UiContainerOptions options, UiBoxConstraints constraints)
        {
            var limits = options.Width.HasValue ? constraints
                : constraints.Enforce(new(MinimumNavigationDrawerWidth, MaximumNavigationDrawerWidth, 0, float.PositiveInfinity));
            var measured = UiBoxContainerLayout.Measure(context, child, options, limits);
            var height = float.IsFinite(limits.MaxHeight) ? limits.MaxHeight : measured.Size.Y;
            var size = new UiVector2(measured.Size.X, height);
            var childBounds = measured.Child;
            if (context.RightToLeft)
            {
                var offset = size.X - options.Padding.Left - options.Padding.Right - childBounds.Width;
                childBounds = childBounds with { X = childBounds.X + MathF.Max(0, offset) };
            }
            return new(size, childBounds, measured.Surface with { Height = height });
        }
    }

    private readonly struct DrawerSheetPresentation : IUiDrawerPresentation
    {
        public static UiDialogMetrics Metrics => new(12, 8, 16, 0, 32);
        public static UiControlTypographyScope BeginBodyText(UiControlContext context) => default;
        public static UiVector2 MeasureTitle(UiControlContext context, string title) => BottomSheetPresentation.MeasureTitle(context, title);
        public static void PaintTitle(UiControlContext context, string title, UiColor? color) => BottomSheetPresentation.PaintTitle(context, title, color);
        public static UiBoxShadowOptions Shadow(UiControlContext context) => new(new(new(2, 0), 12, new(0, 0, 0, 40)));
        public static UiColor Background(UiControlContext context)
            => context.Theme.ForcedColors?.Canvas ?? Material3Theme.Colors(context.Theme).SurfaceContainerLow
                ?? Material3Theme.Colors(context.Theme).SurfaceContainer;
        public static UiColor Foreground(UiControlContext context)
            => context.Theme.ForcedColors?.CanvasText ?? Material3Theme.Colors(context.Theme).OnSurface;
        public static UiColor Backdrop(UiControlContext context) => BottomSheetPresentation.Backdrop(context);
        public static void PaintClose(UiControlContext context, UiRect bounds, UiButtonInteraction interaction)
            => BottomSheetPresentation.PaintClose(context, bounds, interaction);
    }
}
