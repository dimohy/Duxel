using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Surface appearance and insets for a Material navigation drawer sheet.</summary>
[UiDslOptions]
public sealed record Material3NavigationDrawerSheetOptions(Material3SurfaceOptions? Surface = null,
    UiEdgeInsets? WindowInsets = null, UiEdgeInsets? ContentPadding = null, string PaneTitle = "Navigation menu");

public static partial class Material
{
    public static UiWidget ModalNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, float width = 360, string closeLabel = "Close")
        => Dux.Stack(new UiStackOptions(), content, ModalDrawerSheet(title, open, drawerContent, width, closeLabel));

    public static UiWidget ModalNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, Material3NavigationDrawerSheetOptions options, float width = 360, string closeLabel = "Close",
        bool allowMouseBackGesture = false, UiColor? scrimColor = null)
        => Dux.Stack(new UiStackOptions(), content,
            ModalDrawerSheet(title, open, drawerContent, options, width, closeLabel, allowMouseBackGesture, scrimColor));

    public static UiWidget DismissibleNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, float width = 360, string closeLabel = "Close", float heightWhenUnbounded = 320)
        => DismissibleNavigationDrawer(title, open, drawerContent, content, new(PaneTitle: title), true,
            width, closeLabel, heightWhenUnbounded);

    public static UiWidget DismissibleNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, Material3NavigationDrawerSheetOptions options, float width = 360, string closeLabel = "Close",
        float heightWhenUnbounded = 320)
        => DismissibleNavigationDrawer(title, open, drawerContent, content, options, true, width, closeLabel, heightWhenUnbounded);

    /// <summary>Places a sliding drawer beside the page and controls whether it accepts horizontal gestures.</summary>
    public static UiWidget DismissibleNavigationDrawer(string title, UiBinding<bool> open, UiWidget drawerContent,
        UiWidget content, Material3NavigationDrawerSheetOptions options, bool gesturesEnabled, float width = 360,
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
        float width = 360, string closeLabel = "Close")
        => ModalDrawerSheet(title, open, content, allowMouseBackGesture: false, width, closeLabel);

    public static UiWidget ModalDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        bool allowMouseBackGesture, float width = 360, string closeLabel = "Close")
        => ModalDrawerSheet(title, open, content, new(PaneTitle: title), width, closeLabel, allowMouseBackGesture);

    public static UiWidget ModalDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        Material3NavigationDrawerSheetOptions options, float width = 360, string closeLabel = "Close",
        bool allowMouseBackGesture = false, UiColor? scrimColor = null)
    {
        ArgumentNullException.ThrowIfNull(open);
        var surface = ValidateNavigationDrawerSheet(options, width, modal: true);
        return new ModalNavigationSheet(title, content, new(Extent: width, CloseLabel: closeLabel), options,
            surface, allowMouseBackGesture, scrimColor) { Open = open, AccessibleName = options.PaneTitle };
    }

    public static UiWidget DismissibleDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        float width = 360, string closeLabel = "Close")
        => DismissibleDrawerSheet(title, open, content, new(PaneTitle: title), width, closeLabel);

    public static UiWidget DismissibleDrawerSheet(string title, UiBinding<bool> open, UiWidget content,
        Material3NavigationDrawerSheetOptions options, float width = 360, string closeLabel = "Close")
        => CreateDismissibleDrawerSheet(title, open, content, options, width, closeLabel);

    private static DismissibleNavigationSheet CreateDismissibleDrawerSheet(string title, UiBinding<bool> open,
        UiWidget content, Material3NavigationDrawerSheetOptions options, float width, string closeLabel)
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

    private static UiEdgeInsets AddDrawerInsets(UiEdgeInsets window, UiEdgeInsets content)
        => new(window.Left + content.Left, window.Top + content.Top, window.Right + content.Right, window.Bottom + content.Bottom);

    private static UiEdgeInsets NavigationDrawerInsets(UiControlContext context, Material3NavigationDrawerSheetOptions options)
    {
        var bars = context.Immediate.WindowInsets.SystemBars;
        var window = options.WindowInsets ?? new(context.RightToLeft ? 0 : bars.Left, bars.Top,
            context.RightToLeft ? bars.Right : 0, bars.Bottom);
        return AddDrawerInsets(window, options.ContentPadding.GetValueOrDefault());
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
        var shape = options.Corners;
        if (modal && shape is null && options.Polygon is null && options.CornerRadius == 0)
            shape = ModalNavigationDrawerCorners;
        var corners = shape?.Resolve(new(bounds.Width, bounds.Height), context.RightToLeft);
        var radius = corners is { Uniform: true } equal ? equal.TopLeft : options.CornerRadius;
        return new(fill, ink, radius, forced.HasValue ? default : MaterialSurfaceShadow(options.ShadowElevation),
            modal ? scrim ?? ScrimColor(theme) : default, RoundBottomCorners: true,
            BorderColor: options.Border?.Color ?? scheme.Outline, BorderWidth: options.Border?.Width ?? 0,
            Polygon: options.Polygon?.Outline, Corners: corners is { Uniform: false } ? corners : null);
    }

    private sealed class ModalNavigationSheet(string title, UiWidget content, UiDrawerOptions drawer,
        Material3NavigationDrawerSheetOptions sheet, Material3SurfaceOptions surface, bool allowMouseBackGesture,
        UiColor? scrimColor)
        : NavigationOverlayDrawer(title, content, drawer, new(12, 24, 48, allowMouseBackGesture), dismissOnBack: true)
    {
        internal override UiRoundedSurfaceStyle? GetSurfaceStyle(UiControlContext context, UiRect bounds)
            => NavigationDrawerSurface(context, bounds, surface, modal: true, scrimColor);

        internal override UiEdgeInsets GetBodyInsets(UiControlContext context) => NavigationDrawerInsets(context, sheet);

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

        internal override UiRoundedSurfaceStyle? GetSurfaceStyle(UiControlContext context, UiRect bounds)
            => NavigationDrawerSurface(context, bounds, surface, modal: false);

        internal override UiEdgeInsets GetBodyInsets(UiControlContext context) => NavigationDrawerInsets(context, sheet);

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

    private class NavigationOverlayDrawer(string title, UiWidget content, UiDrawerOptions options,
        UiDrawerBackMotion backMotion, bool dismissOnBack) : UiOverlayDrawer<DrawerSheetPresentation>(title, content, options: options)
    {
        internal override UiDrawerBackMotion? PredictiveBackMotion => dismissOnBack ? backMotion : null;

        internal override bool IsAdditionalDismissKey(UiKeyEvent key) => dismissOnBack && UiDrawerBackGesture.IsBackKey(key);
    }

    private sealed class ModalRailDrawer : NavigationOverlayDrawer
    {
        private const float CompactWidth = 96;
        private const float CompactHeaderHeight = 56;
        private const float HeightWhenUnbounded = 320;
        private readonly bool _dismissOnEscape;
        private readonly UiWidget? _expandButton, _compactViewport;
        private bool _openingFromCompact;

        internal ModalRailDrawer(string title, UiWidget rail, UiDrawerOptions options, bool dismissOnEscape,
            bool dismissOnBack, bool allowMouseBackGesture, string? expandLabel)
            : base(title, rail, options, new(24, 24, 48, allowMouseBackGesture), dismissOnBack)
        {
            _dismissOnEscape = dismissOnEscape;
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

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            if (_expandButton is null)
                return base.MeasureContent(context);
            var limits = context.LayoutConstraints;
            return limits.Constrain(new(CompactWidth,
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
            context.Frame(bounds, context.Theme.ForcedColors?.Canvas ?? Material3Theme.Colors(context.Theme).Surface,
                default, 0, 0);
            var compact = !wasOpen && Open?.Value != true;
            var renderedItems = false;
            _openingFromCompact = false;
            var headerHeight = MathF.Min(CompactHeaderHeight, size.Y);
            var header = context.MeasureConstrained(_expandButton, UiBoxConstraints.Loose(new(size.X, headerHeight)));
            ui.RenderParentDataChild(_expandButton, null,
                new(bounds.X + (size.X - header.X) / 2, bounds.Y + (headerHeight - header.Y) / 2, header.X, header.Y), bounds);
            if (compact && !_openingFromCompact && Open?.Value != true && headerHeight < size.Y)
            {
                ui.RenderParentDataChild(_compactViewport!, null,
                    new(bounds.X, bounds.Y + headerHeight, size.X, size.Y - headerHeight), bounds);
                renderedItems = true;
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
        {
            var forced = context.Theme.ForcedColors;
            ref readonly var colors = ref Material3Theme.Colors(context.Theme);
            return new(forced?.Canvas ?? colors.SurfaceContainer, forced?.CanvasText ?? colors.OnSurface, 28,
                forced.HasValue ? default : MaterialSurfaceShadow(3), ScrimColor(context.Theme), RoundBottomCorners: true,
                BorderColor: forced?.CanvasText ?? default, BorderWidth: forced.HasValue ? 1 : 0);
        }
    }

    private sealed class DrawerLayout : UiArrangedChildrenWidget
    {
        private readonly float _heightWhenUnbounded;
        private readonly DismissibleNavigationSheet? _slidingDrawer;
        private UiAxisDragTracker _drag = new(screenSpace: false);
        private float _gestureWidth, _gestureStart;
        private bool _openAtStart, _rightToLeftAtStart;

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
                var direction = rightToLeft ? -1 : 1;
                var open = drawer.Open!;
                var enabled = ui.IsHostWindowActive && ui.CanContinueViewportDrag && !ui.DirectContactCancelled &&
                    (!_drag.IsActive || _openAtStart == open.Value && _rightToLeftAtStart == rightToLeft);
                var id = ui.ResolveViewportId(PrimaryInputId("Navigation drawer swipe"));
                ref var motion = ref drawer.Input.InlineMotion;
                var movement = _drag.Update(ui, id, enabled, horizontal: true, coalesce: false);
                if (movement is null && _gestureWidth > 0 &&
                    _drag.StartDisplacement(ui, enabled, horizontal: true) is { } displacement)
                {
                    var reveal = motion.Sample(open.Value, drawer.Options.MotionEnabled, context.TimeSeconds);
                    var inward = displacement * direction > 0;
                    if ((inward ? reveal < 1 : reveal > 0) &&
                        _drag.TryStart(ui, id, displacement, coalesce: false) is { } started)
                    {
                        _gestureStart = reveal;
                        _openAtStart = open.Value;
                        _rightToLeftAtStart = rightToLeft;
                        movement = started;
                    }
                }
                if (movement is { } drag)
                {
                    var reveal = Math.Clamp(_gestureStart + drag.Total * direction / _gestureWidth, 0, 1);
                    motion.DragTo(reveal);
                    if (drag.Phase is UiDragPhase.Released or UiDragPhase.Cancelled)
                    {
                        motion.FinishDrag();
                        if (drag.Phase == UiDragPhase.Released)
                        {
                            var velocity = drag.Velocity * direction;
                            var target = MathF.Abs(velocity) >= 400 ? velocity > 0
                                : reveal > .5f || reveal == .5f && !_openAtStart;
                            if (open.Value != target)
                                open.Value = target;
                        }
                    }
                    // Pointer input arrives after the parent may already have measured this frame.
                    DiscardPreparedArrangement();
                }
            }
            base.RenderControl(ui);
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var revision = ui.ViewportClickRevision;
            base.RenderArrangedChildren(ui, layout, root);
            if (_slidingDrawer is { } drawer &&
                _drag.Capture(ui, revision, ui.IsHostWindowActive && ui.CanTrackViewportDrag &&
                    ui.DragPointer.LeftMouseDown && ui.IsLayoutPointerInside(root, root)))
                _gestureWidth = drawer.Options.ResolveExtent(root.Width);
        }

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var height = float.IsFinite(limits.MaxHeight) ? limits.MaxHeight : MathF.Max(limits.MinHeight, _heightWhenUnbounded);
            var drawer = context.MeasureConstrained(Children[0], new(0, limits.MaxWidth, 0, height));
            var room = MathF.Max(0, limits.MaxWidth - drawer.X);
            var body = context.MeasureConstrained(Children[1], new(0, room, 0, height));
            var width = float.IsFinite(room) ? limits.MaxWidth : MathF.Max(limits.MinWidth, drawer.X + body.X);
            var rtl = context.RightToLeft;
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
        private const float MinWidth = 240;
        private const float MaxWidth = 360;
        public static bool CanRetainMeasurement => true;

        public static UiContainerLayoutResult Measure(UiControlContext context, UiWidget child,
            UiContainerOptions options, UiBoxConstraints constraints)
        {
            var limits = options.Width.HasValue ? constraints
                : constraints.Enforce(new(MinWidth, MaxWidth, 0, float.PositiveInfinity));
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
