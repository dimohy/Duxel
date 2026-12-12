using Duxel.Core;

namespace Duxel.Material3;

public enum Material3AppBarScrollMode { Pinned, EnterAlways, ExitUntilCollapsed }

/// <summary>Controls how a partially visible app bar settles after a direct drag.</summary>
public enum Material3AppBarMotion { FlingAndSnap, SnapOnly, FlingOnly, None }

public static partial class Material
{
    /// <summary>Connects a Material top app bar and an optional bottom bar to a shared vertical scroll view.</summary>
    public static UiWidget ScrollableAppBars(UiWidget topBar, UiWidget content,
        Material3AppBarScrollMode scrollMode, float height = 360, UiWidget? bottomBar = null,
        bool hideBottomBarOnScroll = false, bool reducedMotion = false)
        => ScrollableAppBars(topBar, content, scrollMode, height, Material3AppBarMotion.FlingAndSnap,
            bottomBar, hideBottomBarOnScroll, reducedMotion);

    /// <summary>Connects the bars to scrolling and specifies which motions follow a drag release.</summary>
    public static UiWidget ScrollableAppBars(UiWidget topBar, UiWidget content,
        Material3AppBarScrollMode scrollMode, float height, Material3AppBarMotion motion,
        UiWidget? bottomBar = null, bool hideBottomBarOnScroll = false, bool reducedMotion = false,
        bool allowMouseContentDrag = false)
        => CreateScrollableAppBars(topBar, content, scrollMode, height, motion, null, bottomBar,
            hideBottomBarOnScroll, reducedMotion, allowMouseContentDrag, reverseLayout: false);

    /// <summary>Starts content at its bottom when reversed and shares EnterAlways scroll movement with the list.</summary>
    public static UiWidget ScrollableAppBars(UiWidget topBar, UiWidget content, Material3AppBarScrollMode scrollMode,
        bool reverseLayout, float height = 360, Material3AppBarMotion motion = Material3AppBarMotion.FlingAndSnap,
        UiWidget? bottomBar = null, bool hideBottomBarOnScroll = false, bool reducedMotion = false,
        bool allowMouseContentDrag = false)
        => CreateScrollableAppBars(topBar, content, scrollMode, height, motion, null, bottomBar,
            hideBottomBarOnScroll, reducedMotion, allowMouseContentDrag, reverseLayout);

    /// <summary>Connects the bars to scrolling with independently configured release animations.</summary>
    public static UiWidget ScrollableAppBars(UiWidget topBar, UiWidget content,
        Material3AppBarScrollMode scrollMode, float height, Material3AppBarAnimations animations,
        UiWidget? bottomBar = null, bool hideBottomBarOnScroll = false, bool reducedMotion = false,
        bool allowMouseContentDrag = false)
        => ScrollableAppBars(topBar, content, scrollMode, height, animations, reverseLayout: false, bottomBar,
            hideBottomBarOnScroll, reducedMotion, allowMouseContentDrag);

    /// <summary>Configures scrolling from the bottom and custom release animations.</summary>
    public static UiWidget ScrollableAppBars(UiWidget topBar, UiWidget content,
        Material3AppBarScrollMode scrollMode, float height, Material3AppBarAnimations animations, bool reverseLayout,
        UiWidget? bottomBar = null, bool hideBottomBarOnScroll = false, bool reducedMotion = false,
        bool allowMouseContentDrag = false)
    {
        ArgumentNullException.ThrowIfNull(animations);
        animations.Validate();
        return CreateScrollableAppBars(topBar, content, scrollMode, height, Material3AppBarMotion.FlingAndSnap,
            animations, bottomBar, hideBottomBarOnScroll, reducedMotion, allowMouseContentDrag, reverseLayout);
    }

    /// <summary>Connects app bars to a scroll view with externally observable height and position.</summary>
    public static UiWidget ScrollableAppBars(UiWidget topBar, UiWidget content, Material3AppBarScrollMode scrollMode,
        Material3AppBarScrollOptions options, float height = 360, UiWidget? bottomBar = null,
        bool hideBottomBarOnScroll = false, bool reducedMotion = false, bool allowMouseContentDrag = false,
        bool reverseLayout = false, Material3AppBarMotion motion = Material3AppBarMotion.FlingAndSnap,
        Material3AppBarAnimations? animations = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        animations?.Validate();
        return CreateScrollableAppBars(topBar, content, scrollMode, height, motion, animations, bottomBar,
            hideBottomBarOnScroll, reducedMotion, allowMouseContentDrag, reverseLayout, options);
    }

    private static UiWidget CreateScrollableAppBars(UiWidget topBar, UiWidget content,
        Material3AppBarScrollMode scrollMode, float height, Material3AppBarMotion motion,
        Material3AppBarAnimations? animations, UiWidget? bottomBar, bool hideBottomBarOnScroll,
        bool reducedMotion, bool allowMouseContentDrag, bool reverseLayout, Material3AppBarScrollOptions? options = null,
        bool search = false)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (topBar is not MaterialTopBar top)
            throw new ArgumentException("Pass a Material top app bar directly.", nameof(topBar));
        if (search && !top.IsSearchBar)
            throw new ArgumentException("Pass an AppBarWithSearch directly.", nameof(topBar));
        if (!float.IsFinite(height) || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));
        if (!Enum.IsDefined(scrollMode))
            throw new ArgumentOutOfRangeException(nameof(scrollMode));
        if (!Enum.IsDefined(motion))
            throw new ArgumentOutOfRangeException(nameof(motion));
        if (hideBottomBarOnScroll && bottomBar is null)
            throw new ArgumentException("A bottom app bar is required when scrolling can hide it.", nameof(bottomBar));
        if (options is not null)
        {
            if (options.TopState is not null && ReferenceEquals(options.TopState, options.BottomState))
                throw new ArgumentException("Top and bottom app bars require distinct states.", nameof(options));
            options.TopState?.ValidateAvailable();
            options.BottomState?.ValidateAvailable();
        }
        var state = new AppBarScrollState(scrollMode, hideBottomBarOnScroll, reducedMotion, motion, animations, reverseLayout, options,
            search: search);
        var body = CreateAppBarScrollViewport(content, state, reverseLayout, allowMouseContentDrag, options?.ContentPosition);
        if (hideBottomBarOnScroll)
            bottomBar = new BottomBarDragViewport(bottomBar!, state);
        var page = new ScrollingBarLayout(top, body, bottomBar, state, height);
        state.Attach(page.RequestFrame);
        top.ScrollState = state;
        return page;
    }

    private static UiWidget CreateTopBar(string title, string? subtitle, UiWidget? navigation, UiWidget? actions,
        float height, Material3TextStyle? titleStyle, bool centerTitle, UiWidget? extraRow = null,
        Material3TopAppBarOptions? options = null, float titleBottomPadding = 0,
        string? collapsedTitle = null, string? collapsedSubtitle = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        return BuildTopBar(new(title, subtitle), new(collapsedTitle ?? title, collapsedTitle is null ? subtitle : collapsedSubtitle),
            navigation, actions, height, titleStyle, centerTitle, extraRow, options, titleBottomPadding);
    }

    private static UiWidget CreateContentTopBar(Material3AppBarTitleContent expanded, Material3AppBarTitleContent? collapsed,
        UiWidget? navigation, UiWidget? actions, float height, Material3TextStyle? expandedStyle, bool centerTitle,
        Material3TopAppBarOptions? options, float titleBottomPadding = 0)
    {
        ArgumentNullException.ThrowIfNull(expanded);
        ArgumentNullException.ThrowIfNull(expanded.Title);
        if (expandedStyle.HasValue)
        {
            ArgumentNullException.ThrowIfNull(collapsed);
            ArgumentNullException.ThrowIfNull(collapsed.Title);
        }
        var owned = new HashSet<UiWidget>(ReferenceEqualityComparer.Instance);
        foreach (var child in new[] { expanded.Title, expanded.Subtitle, collapsed?.Title, collapsed?.Subtitle, navigation, actions })
            if (child is not null && !owned.Add(child))
                throw new ArgumentException("App bar slots require distinct widget instances.", nameof(expanded));

        return BuildTopBar(new(Widgets: expanded), new(Widgets: collapsed ?? expanded), navigation, actions,
            height, expandedStyle, centerTitle, null, options, titleBottomPadding);
    }

    private readonly record struct AppBarTitleDefinition(string? Text = null, string? Subtitle = null,
        Material3AppBarTitleContent? Widgets = null);

    private static UiWidget BuildTopBar(AppBarTitleDefinition title, AppBarTitleDefinition collapsedTitle, UiWidget? navigation,
        UiWidget? actions, float height, Material3TextStyle? titleStyle, bool centerTitle, UiWidget? extraRow,
        Material3TopAppBarOptions? options, float titleBottomPadding)
    {
        options ??= DefaultTopAppBarOptions;
        new UiContainerOptions(Padding: options.WindowInsets ?? default).Validate();
        new UiContainerOptions(Padding: options.ContentPadding ?? default).Validate();
        height = AppBarHeightOrDefault(options.ExpandedHeight, height);
        var toolbarHeight = titleStyle.HasValue ? AppBarHeightOrDefault(options.CollapsedHeight, 64) : height;
        if (!float.IsFinite(height) || !float.IsFinite(toolbarHeight) || toolbarHeight <= 0 || height < toolbarHeight)
            throw new ArgumentOutOfRangeException(nameof(options), "App bar heights must be positive and expanded height must cover collapsed height.");
        var alignment = options.TitleAlignment ??
            (centerTitle ? Material3AppBarTitleAlignment.Center : Material3AppBarTitleAlignment.Start);
        if ((uint)alignment > (uint)Material3AppBarTitleAlignment.End)
            throw new ArgumentOutOfRangeException(nameof(options), "App bar title alignment must be Start, Center, or End.");

        if (navigation is not null)
            navigation = new AppBarIconSlot(navigation, options.NavigationIconColor, actions: false);
        if (actions is not null)
            actions = new AppBarIconSlot(actions, options.ActionIconColor, actions: true);
        var titleNavigation = title.Widgets is null ? null : new UiLayoutSlotNavigation();
        var compact = CreateTitlePhase(collapsedTitle, Material3TextStyle.TitleLarge, Material3TextStyle.LabelMedium,
            options, alignment, titleNavigation);
        var toolbar = new TopBarLayout(navigation ?? EmptyBarSlot(), compact.Widget, actions ?? EmptyBarSlot(), alignment);
        if (titleStyle is not { } expandedStyle)
            return new MaterialTopBar(toolbar, compact, null, height, [toolbar],
                options: options, toolbarHeight: toolbarHeight, titleAlignment: alignment);

        var expanded = CreateTitlePhase(title, expandedStyle,
            expandedStyle == Material3TextStyle.DisplaySmall ? Material3TextStyle.TitleMedium : Material3TextStyle.LabelLarge,
            options, alignment, titleNavigation);
        return new MaterialTopBar(toolbar, compact, expanded, height,
            extraRow is null ? [toolbar, expanded.Widget] : [toolbar, expanded.Widget, extraRow], options: options,
            toolbarHeight: toolbarHeight, titleAlignment: alignment, titleBottomPadding: titleBottomPadding);
    }

    private static float AppBarHeightOrDefault(float? value, float fallback)
        => value is not { } height || float.IsNaN(height) || float.IsPositiveInfinity(height) ? fallback : height;

    private static AppBarTitlePhase CreateTitlePhase(AppBarTitleDefinition content, Material3TextStyle titleStyle,
        Material3TextStyle subtitleStyle, Material3TopAppBarOptions options, Material3AppBarTitleAlignment alignment,
        UiLayoutSlotNavigation? navigation)
    {
        if (content.Widgets is { } widgets)
        {
            var title = new AppBarStyledTitle(widgets.Title, titleStyle, options.TitleColor);
            UiWidget body = widgets.Subtitle is null ? title : new AppBarTitleGroup(title,
                new AppBarStyledTitle(widgets.Subtitle, subtitleStyle, options.SubtitleColor, secondary: true), alignment);
            return new(new AppBarCustomTitlePhase(body, navigation!));
        }

        var label = new AppBarTitle(content.Text!, titleStyle, options.TitleColor);
        var subtitle = content.Subtitle is null ? null :
            new AppBarTitle(content.Subtitle, subtitleStyle, options.SubtitleColor, secondary: true);
        return new(subtitle is null ? label : new AppBarTitleGroup(label, subtitle, alignment), label, subtitle);
    }

    private static UiColor AppBarContentInk(UiTheme theme, UiColor? color, bool secondary)
    {
        var palette = Material3Theme.Colors(theme);
        return theme.ForcedColors?.CanvasText ?? color ??
            (secondary ? palette.OnSurfaceVariant ?? palette.OnSurface : palette.OnSurface);
    }

    private sealed class AppBarIconSlot(UiWidget content, UiColor? color, bool actions)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(content)
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            var ink = AppBarContentInk(ui.GetStyle(), color, actions);
            using var text = ui.BeginTextDefaults(new(Color: ink));
            ui.PushStyleColor(UiStyleColor.Text, ink);
            try { base.RenderControl(ui); }
            finally { ui.PopStyleColor(); }
        }
    }

    private sealed class MaterialTopBar(UiWidget toolbar, AppBarTitlePhase? compact,
        AppBarTitlePhase? expanded, float height, UiWidget[] children, SearchToolbarInput? searchInput = null,
        Material3TopAppBarOptions? options = null, float toolbarHeight = 64,
        Material3AppBarTitleAlignment titleAlignment = Material3AppBarTitleAlignment.Start, float titleBottomPadding = 0)
        : UiDragViewport("Top app bar", children, horizontal: false)
    {
        private static readonly UiCubicBezier CompactTitleCurve = new(.8, 0, .8, .15);
        private static readonly UiCubicBezier ContainerColorCurve = new(.4, 0, 1, 1);
        private MaterialColorTransition? _singleRowColor;
        private MaterialColorInterpolation _twoRowColor;
        internal AppBarScrollState? ScrollState;
        internal bool IsSearchBar => compact is null;
        protected override bool DragEnabled => ScrollState is { CanDragTop: true };
        protected override bool KeyboardEnabled => false;
        protected override bool CanRetainMeasurement => compact is null && ChildrenRetainMeasurement;
        protected override bool ClipPaintToViewport => searchInput is null || ScrollState is not null;
        internal override bool AllowsVisualOverflow => searchInput?.Appearance.ShadowElevation > 0 || searchInput?.AllowsVisualOverflow == true;

        private UiEdgeInsets Insets(UiImmediateContext ui) => ui.RemainingWindowInsets(
            searchInput?.Appearance.WindowInsets ?? options?.WindowInsets ?? (ui.WindowInsets.SystemBars with { Bottom = 0 }));

        private UiEdgeInsets InteriorPadding(UiEdgeInsets insets)
        {
            var padding = searchInput?.Appearance.ContentPadding ?? options?.ContentPadding ?? default;
            return new(insets.Left + padding.Left, insets.Top + padding.Top, insets.Right + padding.Right, insets.Bottom + padding.Bottom);
        }

        private (float Compact, float Detail, UiVector2 Title, UiTextBaselines Baselines) MeasureRows(
            UiControlContext context, float innerWidth)
        {
            if (compact is null)
                return (context.MeasureConstrained(toolbar, new(innerWidth, innerWidth, 0, float.PositiveInfinity)).Y,
                    0, default, default);
            var detail = height - toolbarHeight;
            var compactSize = context.MeasureConstrained(toolbar, new(0, innerWidth, 0, float.PositiveInfinity));
            UiVector2 title = default;
            UiTextBaselines baselines = default;
            if (expanded is { } row)
            {
                title = context.MeasureConstrained(row.Widget,
                    new(0, TopBarTitleWidth(innerWidth, TopBarSlotPadding, TopBarSlotPadding), 0, float.PositiveInfinity),
                    out baselines);
                detail = MathF.Max(detail, title.Y);
            }
            return (MathF.Max(toolbarHeight, compactSize.Y), detail, title, baselines);
        }

        internal float FullHeight(UiControlContext context, float width, out float minimumHeight)
        {
            var insets = Insets(context.Immediate);
            var inside = InteriorPadding(insets);
            using var consumeInsets = context.Immediate.BeginWindowInsetsConsumption(insets);
            var innerWidth = MathF.Max(0, width - inside.Left - inside.Right);
            var rows = MeasureRows(context, innerWidth);
            var paddedHeight = inside.Top + inside.Bottom;
            minimumHeight = searchInput is null ? paddedHeight + (expanded is null ? 0 : rows.Compact) : 0;
            var fullHeight = rows.Compact + rows.Detail + paddedHeight;
            if (Children.Length < 3)
                return fullHeight;

            var extra = context.MeasureConstrained(Children[2], new(innerWidth, innerWidth, 0, float.PositiveInfinity)).Y;
            return fullHeight + extra;
        }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var limits = context.LayoutConstraints;
            var width = limits.MaxWidth;
            if (!float.IsFinite(width))
            {
                var insets = Insets(context.Immediate);
                using var consumeInsets = context.Immediate.BeginWindowInsetsConsumption(insets);
                var inside = InteriorPadding(insets);
                var loose = new UiBoxConstraints(0, float.PositiveInfinity, 0, float.PositiveInfinity);
                width = context.MeasureConstrained(toolbar, loose).X;
                if (Children.Length > 1)
                    width = MathF.Max(width, context.MeasureConstrained(Children[1], loose).X +
                        TopBarTitleInset + 3 * TopBarSlotPadding);
                if (Children.Length > 2)
                    width = MathF.Max(width, context.MeasureConstrained(Children[2], loose).X);
                width += inside.Left + inside.Right;
            }
            return limits.Constrain(new(width, FullHeight(context, width, out _)));
        }

        protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft)
            => ScrollState?.Drag(drag);

        protected override void OnDragPointerPressed() => ScrollState?.InterruptDragMotion(bottom: false);

        protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
        {
            var palette = Material3Theme.Colors(context.Theme);
            var forced = context.Theme.ForcedColors;
            var insets = Insets(ui);
            if (searchInput is not null)
            {
                RenderSearchViewport(ui, context, bounds, insets, searchInput.Appearance);
                return;
            }
            var interior = Inset(bounds, InteriorPadding(insets));
            var innerWidth = interior.Width;
            var x = interior.X;
            var fraction = ScrollState is { } state ? state.CollapsedFraction : 0;
            var atRest = options?.ContainerColor ?? palette.Surface;
            var scrolled = options?.ScrolledContainerColor ?? palette.SurfaceContainer;
            var fill = SurfaceColor(ui, context, atRest, scrolled, fraction);
            context.Frame(bounds, forced?.Canvas ?? fill, default, 0, 0);

            using var consumeInsets = ui.BeginWindowInsetsConsumption(insets);
            using var clip = context.Clip(interior);
            var compactRow = compact!.Value;
            var rows = MeasureRows(context, innerWidth);
            var bodyHeight = rows.Compact + rows.Detail;
            var compactActive = expanded is null || fraction >= .5f || interior.Height <= rows.Compact;
            compactRow.SetPresence(expanded is null ? 1 : (float)CompactTitleCurve.Evaluate(fraction), compactActive);
            var topOffset = expanded is null ? MathF.Min(0, interior.Height - rows.Compact) / 2 : 0;
            var top = new UiRect(x, interior.Y + topOffset, innerWidth, rows.Compact);
            ui.RenderClippedLayoutChild(toolbar, top, interior);
            if (expanded is not { } expandedRow || interior.Height <= rows.Compact)
                return;

            expandedRow.SetPresence(1 - fraction, !compactActive);

            var rowHeight = MathF.Min(bodyHeight, interior.Height) - rows.Compact;
            var detailViewport = new UiRect(x, interior.Y + rows.Compact, innerWidth, rowHeight);
            var belowBaseline = rows.Title.Y - (rows.Baselines.Last ?? 0);
            var padding = Math.Clamp(titleBottomPadding - belowBaseline, 0, rows.Detail - rows.Title.Y);
            var start = TopBarTitleStart(titleAlignment, innerWidth, rows.Title.X, TopBarSlotPadding, TopBarSlotPadding);
            var detailX = x + (context.RightToLeft ? innerWidth - rows.Title.X - start : start);
            var detailBox = new UiRect(detailX, detailViewport.Y + rowHeight - rows.Title.Y - padding, rows.Title.X, rows.Title.Y);
            ui.RenderParentDataChild(expandedRow.Widget, null, detailBox, detailViewport);
            if (Children.Length == 3 && interior.Height > bodyHeight)
            {
                var extra = Children[2];
                using var ink = ui.BeginTextDefaults(new(Color: forced?.CanvasText ?? options?.TitleColor ?? palette.OnSurface));
                var size = context.MeasureConstrained(extra, new(interior.Width, interior.Width, 0, float.PositiveInfinity));
                ui.RenderParentDataChild(extra, null, new(interior.X, interior.Y + bodyHeight, size.X, size.Y), interior);
            }
        }

        private void RenderSearchViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds,
            UiEdgeInsets insets, Material3AppBarWithSearchOptions appearance)
        {
            var theme = context.Theme;
            ref readonly var palette = ref Material3Theme.Colors(theme);
            var atRest = appearance.Colors?.AppBarContainer ?? palette.Surface;
            var scrolled = appearance.Colors?.ScrolledAppBarContainer ?? palette.SurfaceContainer;
            var color = SurfaceColor(ui, context, atRest, scrolled, 0);
            var tonal = AddSurfaceElevation(ui, appearance.TransparentBar ? 0 : appearance.TonalElevation);
            using var tonalScope = ui.BeginSurfaceTonalScope(tonal);
            var hidden = ScrollState?.TopHidden ?? 0;
            var full = bounds with { Y = bounds.Y - hidden, Height = bounds.Height + hidden };
            if (!theme.ForcedColors.HasValue && !appearance.TransparentBar && appearance.ShadowElevation > 0)
                context.SoftBoxShadow(MaterialSurfaceShadow(appearance.ShadowElevation), full, 0);
            context.Frame(bounds, theme.ForcedColors?.Canvas ?? ElevatedSurfaceColor(in palette, color, tonal), default, 0, 0);

            using var consumeInsets = ui.BeginWindowInsetsConsumption(insets);
            // Keep the measured toolbar at full height as its viewport shrinks and moves it upward.
            ui.RenderParentDataChild(toolbar, null, Inset(full, InteriorPadding(insets)), bounds);
        }

        private UiColor SurfaceColor(UiImmediateContext ui, UiControlContext context, UiColor atRest, UiColor scrolled, float fraction)
        {
            if (ScrollState is not { } scrolling)
                return atRest;
            if (expanded is not null)
                return _twoRowColor.Sample(atRest, scrolled, (float)ContainerColorCurve.Evaluate(fraction));

            var snap = context.Theme.ForcedColors.HasValue || scrolling.ReducedMotion;
            var overlapsContent = scrolling.TopOverlapsContent;
            if (searchInput is not null)
            {
                if (!scrolling.IsSearchBehavior)
                    overlapsContent = scrolling.ContentOffset > -scrolling.TopPosition.HeightOffsetLimit * .01f;
                searchInput.Scrolled = overlapsContent;
            }

            var target = overlapsContent ? scrolled : atRest;
            var transition = _singleRowColor ?? new(target, context.TimeSeconds);
            // DefaultEffects uses critical damping and a stiffness of 1600.
            var color = transition.Advance(context.TimeSeconds, target,
                Material3Theme.Spring(context.Theme, Material3SpringRole.DefaultEffects), snap);
            _singleRowColor = transition;
            if (!transition.Settled)
                ui.RequestFrameAt(context.TimeSeconds + 1d / 60);
            return color;
        }
    }

    private sealed class BottomBarDragViewport(UiWidget bar, AppBarScrollState state)
        : UiDragViewport("Bottom app bar", [bar], horizontal: false)
    {
        internal bool NeedsDragInput => HasActiveDrag;
        protected override bool DragEnabled => state.CanDragBottom;
        protected override bool KeyboardEnabled => false;
        protected override bool CanRetainMeasurement => ChildrenRetainMeasurement;

        protected override UiVector2 MeasureContent(UiControlContext context)
            => context.MeasureConstrained(bar, context.LayoutConstraints);

        protected override void OnDragPointerPressed() => state.InterruptDragMotion(bottom: true);

        protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft)
            => state.Drag(drag, bottom: true);

        protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
            => RenderChild(ui, 0, bounds, bounds);
    }

    private sealed class AppBarTitleGroup(UiWidget title, UiWidget subtitle, Material3AppBarTitleAlignment alignment)
        : UiArrangedChildrenWidget([title, subtitle])
    {
        private UiTextBaselines _baselines;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var size = base.MeasureContent(context);
            context.SetMeasuredTextBaselines(_baselines);
            return size;
        }

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var available = context.LayoutConstraints;
            var limits = new UiBoxConstraints(0, available.MaxWidth, 0, available.MaxHeight);
            var titleSize = context.MeasureConstrained(title, limits, out var titleLines);
            var subtitleSize = context.MeasureConstrained(subtitle, limits, out var subtitleLines);
            var size = available.Constrain(new(MathF.Max(titleSize.X, subtitleSize.X), titleSize.Y + subtitleSize.Y));
            var rtl = context.RightToLeft;
            var titleFree = size.X - titleSize.X;
            var subtitleFree = size.X - subtitleSize.X;
            var titleStart = TitleOffset(alignment, titleFree);
            var subtitleStart = TitleOffset(alignment, subtitleFree);
            bounds[0] = new(rtl ? titleFree - titleStart : titleStart, 0, titleSize.X, titleSize.Y);
            bounds[1] = new(rtl ? subtitleFree - subtitleStart : subtitleStart, titleSize.Y, subtitleSize.X, subtitleSize.Y);
            _baselines = new(titleLines.First ?? subtitleLines.First + titleSize.Y, subtitleLines.Last + titleSize.Y ?? titleLines.Last);
            return size;
        }
    }

    private sealed class AppBarTitle : UiControlWidget
    {
        private readonly string _text;
        private readonly Material3TextStyle _style;
        private readonly UiColor? _color;
        private readonly bool _secondary;
        private string? _identity;
        internal float Alpha;
        internal bool Publish;

        internal AppBarTitle(string text, Material3TextStyle style, UiColor? color, bool secondary = false)
        {
            _text = text;
            _color = color;
            _secondary = secondary;
            _style = style;
        }

        protected override bool CanRetainMeasurement => true;
        protected override UiVector2 MeasureContent(UiControlContext context) => context.MeasureTypography(_text, ToTextDefaults(context.Theme, _style));

        protected override void RenderControl(UiImmediateContext ui)
        {
            if (Alpha <= 0 && !Publish)
                return;
            var context = new UiControlContext(ui);
            var position = ui.GetCursorScreenPos();
            var ink = AppBarContentInk(context.Theme, _color, _secondary);
            var size = MeasureContent(context);
            context.TypographyWrapped(_text, ToTextDefaults(context.Theme, _style), Material3Theme.WithOpacity(ink, Alpha));
            if (Publish && _text.Length != 0)
                ui.ExposePassiveText(ref _identity, _text, new(position.X, position.Y, size.X, size.Y));
        }
    }

    private sealed class ScrollingBarLayout(MaterialTopBar top, AppBarContentViewport body, UiWidget? bottom,
        AppBarScrollState state, float height) : UiMultiChildWidget(bottom is null ? [top, body] : [top, body, bottom])
    {
        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var width = context.LayoutConstraints.MaxWidth;
            return context.ConstrainToLayout(new(float.IsFinite(width) ? width : 320, height));
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var size = MeasureContent(context);
            var origin = ui.AllocateLayoutBox(size);
            var root = new UiRect(origin.X, origin.Y, size.X, size.Y);
            var fullTop = MathF.Min(size.Y, top.FullHeight(context, size.X, out var minimumTop));
            var fullBottom = bottom is null ? 0 :
                context.MeasureConstrained(bottom, new(size.X, size.X, 0, size.Y - fullTop)).Y;
            state.ObserveTouchExploration(ui);
            state.Configure(MathF.Max(0, fullTop - minimumTop), fullBottom);
            state.ReadHeightBindings();
            state.Sample(ui, context.Theme);
            var revision = state.Revision;
            var topHeight = fullTop - state.TopHidden;
            var bottomHeight = fullBottom - state.BottomHidden;
            var bodyHeight = MathF.Max(0, size.Y - topHeight - bottomHeight);
            context.Frame(root, context.Theme.ForcedColors?.Canvas ?? Material3Theme.Colors(context.Theme).Surface, default, 0, 0);
            ui.RenderParentDataChild(top, null, root with { Height = topHeight }, root);
            ui.RenderParentDataChild(body, null, root with { Y = root.Y + topHeight, Height = bodyHeight }, root);
            if (bottom is not null && (bottomHeight > 0 || bottom is BottomBarDragViewport { NeedsDragInput: true }))
            {
                // Move the full bar below the viewport without reflowing its controls.
                var bottomBox = root with { Y = root.Y + topHeight + bodyHeight, Height = fullBottom };
                ui.RenderParentDataChild(bottom, null, bottomBox, root);
            }
            if (revision != state.Revision)
                ui.RequestFrameAt(ui.GetTime());
            state.WriteHeightBindings();
            ui.FinishLayoutBox(origin, size);
        }

        private protected override void ReleaseOwnedResources()
        {
            state.Detach();
            base.ReleaseOwnedResources();
        }
    }

    internal sealed class AppBarScrollState(Material3AppBarScrollMode mode, bool hideBottom, bool reducedMotion,
        Material3AppBarMotion motion, Material3AppBarAnimations? animations, bool reverseLayout,
        Material3AppBarScrollOptions? options, bool standalone = false, bool search = false)
        : IUiVerticalScrollConnection
    {
        private readonly AppBarMotionState _top = new(options?.TopState ?? new());
        private readonly AppBarMotionState _bottom = new(options?.BottomState ?? new());
        private float? _lastTopHeight, _lastBottomHeight;
        private Action? _topFrame, _bottomFrame;
        private bool _bottomTouchExploration;

        internal float TopHidden => _top.Hidden;
        internal float BottomHidden => _bottomTouchExploration ? 0 : _bottom.Hidden;
        internal float ContentOffset { get; private set; }
        internal bool TopOverlapsContent => (search ? SearchOverlap : _top.Position.OverlappedFraction) > .01f;
        internal bool IsSearchBehavior => search;
        internal float SearchOverlap => _top.Limit > 0 ? Math.Clamp(-TopPosition.ContentOffset / _top.Limit, 0, 1) : 0;
        internal int Revision { get; private set; }
        internal bool CanDragTop => TopActive && mode != Material3AppBarScrollMode.Pinned && _top.Limit > 0 &&
            (!search || TopCanScroll);
        internal bool CanDragBottom => BottomActive && hideBottom && _bottom.Limit > 0;
        internal bool ReducedMotion { get; private set; }
        internal float CollapsedFraction => _top.Fraction;
        private bool SharesReverseScroll => reverseLayout && mode == Material3AppBarScrollMode.EnterAlways &&
            (options?.ShareReverseScroll ?? true);
        private bool TopActive => !standalone || _topFrame is not null;
        private bool BottomActive => !_bottomTouchExploration && (!standalone || _bottomFrame is not null);
        private bool TopCanScroll => TopActive && (options?.TopCanScroll?.Value ?? true);
        private bool BottomCanScroll => BottomActive && (options?.BottomCanScroll?.Value ?? true);
        private bool CanCollapse => CanDragTop && TopCanScroll;
        private bool CanHideBottom => CanDragBottom && BottomCanScroll;

        internal Material3AppBarState TopPosition => _top.Position;
        internal Material3AppBarState BottomPosition => _bottom.Position;

        internal void ObserveTouchExploration(UiImmediateContext ui)
        {
            var enabled = ui.HostScreenReaderEnabled || options?.BottomTouchExploration?.Value == true;
            if (_bottomTouchExploration == enabled)
                return;
            _bottomTouchExploration = enabled;
            if (enabled)
                _bottom.Stop();
        }

        internal void Attach(Action requestFrame)
        {
            _top.Position.ContentAtStart = _bottom.Position.ContentAtStart = ContentOffset == 0;
            _top.Position.Attach(requestFrame);
            _bottom.Position.Attach(requestFrame);
        }

        internal void Detach()
        {
            _top.Position.Detach();
            _bottom.Position.Detach();
        }

        internal void AttachBar(bool bottom, Action requestFrame)
        {
            var position = bottom ? BottomPosition : TopPosition;
            position.ContentAtStart = ContentOffset == 0;
            position.Attach(requestFrame);
            if (bottom)
                _bottomFrame = requestFrame;
            else
                _topFrame = requestFrame;
        }

        internal void DetachBar(bool bottom)
        {
            if (bottom)
            {
                _bottom.Stop();
                BottomPosition.Detach();
                _bottomFrame = null;
            }
            else
            {
                _top.Stop();
                TopPosition.Detach();
                _topFrame = null;
            }
        }

        internal void Configure(float? topLimit, float? bottomLimit)
        {
            if (topLimit is { } top)
            {
                _top.Configure(top);
                if (mode == Material3AppBarScrollMode.Pinned)
                    _top.MoveTo(0);
            }
            if (bottomLimit is { } bottom)
            {
                _bottom.Configure(bottom);
                if (!hideBottom)
                    _bottom.MoveTo(0);
            }
        }

        internal void ReadHeightBindings(bool top = true, bool bottom = true)
        {
            if (top && mode != Material3AppBarScrollMode.Pinned)
                ReadHeightBinding(options?.TopHeightOffset, _top.Position, _lastTopHeight);
            if (bottom && hideBottom && !_bottomTouchExploration)
                ReadHeightBinding(options?.BottomHeightOffset, _bottom.Position, _lastBottomHeight);
        }

        internal void WriteHeightBindings(bool top = true, bool bottom = true)
        {
            if (top)
                WriteHeightBinding(options?.TopHeightOffset, _top.Position.HeightOffset, ref _lastTopHeight);
            if (bottom && !_bottomTouchExploration)
                WriteHeightBinding(options?.BottomHeightOffset, _bottom.Position.HeightOffset, ref _lastBottomHeight);
        }

        private static void ReadHeightBinding(UiBinding<float>? binding, Material3AppBarState position, float? last)
        {
            if (binding is not { } current)
                return;
            var value = current.Value;
            if (value != last)
                position.HeightOffset = value;
        }

        private static void WriteHeightBinding(UiBinding<float>? binding, float offset, ref float? last)
        {
            if (binding is not { } current)
                return;
            last = offset;
            if (current.Value != offset)
                current.Value = offset;
        }

        internal void InterruptDragMotion(bool bottom)
        {
            if (bottom)
                _bottom.Stop();
            else
                _top.Stop();
        }

        double IUiNestedScrollConnection.OnPreScroll(UiScrollAxis axis, UiNestedScrollSource source, double available)
        {
            if (axis != UiScrollAxis.Vertical || !CanCollapse || mode == Material3AppBarScrollMode.ExitUntilCollapsed && available < 0)
                return 0;
            // The reference consumes the full input event when the top bar moves.
            var moved = MoveBar(_top, (float)available);
            return moved != 0 && !SharesReverseScroll ? available : 0;
        }

        double IUiNestedScrollConnection.OnPostScroll(UiScrollAxis axis, UiNestedScrollSource source, double consumed, double available)
        {
            if (axis != UiScrollAxis.Vertical)
                return 0;
            if (search)
                return ScrollSearchBarAfterContent(consumed, available);
            if (consumed != 0)
            {
                if (TopCanScroll)
                    _top.Position.AccumulateContent(-consumed);
                if (BottomCanScroll)
                    _bottom.Position.AccumulateContent(-consumed);
                _topFrame?.Invoke();
                if (CanHideBottom)
                    MoveBar(_bottom, (float)consumed);
            }
            if (CanCollapse && mode == Material3AppBarScrollMode.ExitUntilCollapsed)
            {
                // Collapse by the distance used by the child. Only unused reverse motion can expand the bar.
                if (available > 0 || consumed > 0)
                {
                    var moved = consumed == 0 ? 0 : MoveBar(_top, (float)consumed);
                    return available > 0 ? Math.Clamp(moved, 0, available) : 0;
                }
                if (available < 0)
                    return MoveBar(_top, (float)available);
            }
            return 0;
        }

        private double ScrollSearchBarAfterContent(double consumed, double available)
        {
            if (!TopCanScroll)
                return 0;
            var remainingPullDown = reverseLayout && available < 0;
            var delta = remainingPullDown ? available : reverseLayout ? 0 : consumed;
            if (delta != 0)
            {
                _top.Position.AccumulateContent(-delta);
                if (MoveBar(_top, (float)delta) == 0)
                    Changed();
            }
            return remainingPullDown ? available : 0;
        }

        void IUiVerticalScrollConnection.ContentOffsetChanged(float offset)
        {
            if (offset == ContentOffset)
                return;
            ContentOffset = offset;
            if (TopActive)
                _top.Position.ContentAtStart = offset == 0;
            if (BottomActive)
                _bottom.Position.ContentAtStart = offset == 0;
            Changed();
        }

        internal void Drag(UiAxisDrag drag, bool bottom = false)
        {
            if (bottom ? !CanDragBottom : !CanDragTop)
                return;
            var bar = bottom ? _bottom : _top;
            var direction = bottom ? 1 : -1;
            if (drag.Phase != UiDragPhase.Cancelled)
                MoveBar(bar, direction * drag.Delta);

            if (drag.Phase is UiDragPhase.Released or UiDragPhase.Cancelled)
            {
                // Both AndroidX settle functions add pointer velocity to the signed height offset.
                // The bottom bar subtracts pointer delta only while the pointer is down.
                var velocity = drag.Phase == UiDragPhase.Released && !ReducedMotion ? -drag.Velocity : 0;
                if (bar.Settle(velocity, motion, bottom ? animations?.Bottom : animations?.Top, search))
                    Changed();
            }
        }

        internal void BeginContentDrag()
        {
            _top.Stop();
            _bottom.Stop();
        }

        double IUiNestedScrollConnection.OnPostFling(UiScrollAxis axis, double consumedVelocity, double availableVelocity)
        {
            if (axis != UiScrollAxis.Vertical)
                return 0;

            // A negative residual means the content was flung toward the physical start.
            if (!search && availableVelocity < 0)
            {
                if (TopActive && (!SharesReverseScroll || _top.AtEndpoint))
                    _top.Position.ContentOffset = 0;
                if (CanDragBottom && _bottom.AtEndpoint)
                    _bottom.Position.ContentOffset = 0;
            }
            var velocity = ReducedMotion ? 0 : (float)availableVelocity;
            // The can-scroll callbacks gate deltas; release still settles an attached bar.
            var topMoving = CanDragTop && _top.Settle(velocity, motion, animations?.Top, search);
            // The top bar is the first receiver. If it starts a decay, the bottom
            // bar may still snap using its own position but cannot reuse the speed.
            var bottomMoving = CanDragBottom && _bottom.Settle(_top.IsFlinging ? 0 : velocity, motion, animations?.Bottom);
            if (topMoving || bottomMoving)
                Changed();
            return _top.IsFlinging || _bottom.IsFlinging ? velocity : 0;
        }

        internal void Sample(UiImmediateContext ui, UiTheme theme, bool top = true, bool bottom = true)
        {
            ReducedMotion = reducedMotion || ui.HostPrefersReducedMotion || theme.ForcedColors.HasValue;
            if (top)
            {
                _top.ApplyExternalHeight();
                _top.Sample(ui, ReducedMotion, animations?.Top?.Snap, Material3Theme.Spring(theme, Material3SpringRole.DefaultEffects));
            }
            if (!bottom || _bottomTouchExploration)
                return;
            _bottom.ApplyExternalHeight();
            if (!_bottom.IsMoving)
                return;
            // Bottom app bars use FastSpatial, while top app bars use DefaultEffects.
            _bottom.Sample(ui, ReducedMotion, animations?.Bottom?.Snap, Material3Theme.Spring(theme, Material3SpringRole.FastSpatial));
        }

        private float MoveBar(AppBarMotionState bar, float delta)
        {
            bar.Stop();
            var previous = bar.Hidden;
            bar.MoveTo(previous + delta);
            var consumed = bar.Hidden - previous;
            if (consumed != 0)
                Changed();
            return consumed;
        }

        private void Changed()
        {
            Revision++;
            _topFrame?.Invoke();
            _bottomFrame?.Invoke();
        }
    }

    private sealed class AppBarMotionState(Material3AppBarState position)
    {
        private MaterialAppBarFling _fling;
        private MaterialEffectsSpring _spring;
        private double _flingDisplacement;
        private double? _flingStart;
        private float? _snapTarget;
        private double _snapTime;
        private float _snapFrom;
        private float? _releaseFraction;
        private bool _snapStarted, _snapAfterFling;
        private uint _heightRevision = position.ExternalHeightRevision;

        internal Material3AppBarState Position { get; } = position;
        internal float Hidden => -Position.HeightOffset;
        internal float Limit => -Position.HeightOffsetLimit;
        internal float Fraction => Limit > 0 ? Hidden / Limit : 0;
        internal bool AtEndpoint => Hidden == 0 || Hidden == Limit;
        internal bool IsMoving => _fling.Duration > 0 || _snapTarget.HasValue;
        internal bool IsFlinging => _fling.Duration > 0;

        internal void Configure(float limit)
        {
            if (Limit == limit)
                return;
            Stop();
            Position.SetHeightOffsetLimit(-limit);
        }

        internal void MoveTo(float hidden) => Position.SetHeightOffset(-hidden);

        internal bool ApplyExternalHeight()
        {
            if (_heightRevision == Position.ExternalHeightRevision)
                return false;
            _heightRevision = Position.ExternalHeightRevision;
            Stop();
            return true;
        }

        internal void Stop()
        {
            _fling = default;
            _snapTarget = null;
        }

        internal bool Settle(float velocity, Material3AppBarMotion motion, Material3AppBarAnimation? animation,
            bool snapFromRelease = false)
        {
            Stop();
            var fraction = Fraction;
            if (fraction is < .01f or >= 1)
                return false;

            _releaseFraction = snapFromRelease ? fraction : null;
            motion = animation?.Mode ?? motion;
            _snapAfterFling = motion is Material3AppBarMotion.FlingAndSnap or Material3AppBarMotion.SnapOnly;
            if (motion is Material3AppBarMotion.FlingAndSnap or Material3AppBarMotion.FlingOnly)
                _fling = new(velocity, animation?.Fling);
            if (_fling.Duration > 0)
            {
                _flingStart = null;
                _flingDisplacement = 0;
            }
            else
                BeginSnap();
            return IsMoving;
        }

        private void BeginSnap()
        {
            if (!_snapAfterFling || Hidden <= 0 || Hidden >= Limit)
                return;
            _snapTarget = (_releaseFraction ?? Fraction) >= .5f ? Limit : 0;
            _snapStarted = false;
        }

        internal void Sample(UiImmediateContext ui, bool reduce, Material3AppBarSnapOptions? snap, Material3SpringSpec spring)
        {
            var now = ui.GetTime();
            if (_fling.Duration > 0)
            {
                _flingStart ??= now;
                var elapsed = now - _flingStart.Value;
                if (!reduce)
                {
                    var displacement = _fling.Displacement(elapsed);
                    var delta = displacement - _flingDisplacement;
                    _flingDisplacement = displacement;
                    var previous = Hidden;
                    MoveTo((float)(Hidden + delta));
                    // AndroidX compares the signed height-offset delta with the absolute amount consumed.
                    var remainder = Math.Abs(-delta - Math.Abs(Hidden - previous));
                    if (elapsed < _fling.Duration && remainder <= .5)
                    {
                        ui.RequestFrameAt(Math.Min(_flingStart.Value + _fling.Duration, now + 1d / 60));
                        return;
                    }
                }
                _fling = default;
                BeginSnap();
            }

            if (_snapTarget is not { } target)
                return;
            if (reduce)
            {
                MoveTo(target);
                _snapTarget = null;
                return;
            }
            if (snap is { Kind: Material3AppBarSnap.Tween })
            {
                SampleTween(ui, snap, target, now);
                return;
            }
            var resolvedSpring = new Material3SpringSpec(snap?.DampingRatio ?? spring.DampingRatio,
                snap?.Stiffness ?? spring.Stiffness);
            if (!_snapStarted)
            {
                _snapStarted = true;
                _spring.Reset(Hidden, now, resolvedSpring);
            }
            MoveTo(_spring.Update(ui, target, false, resolvedSpring));
            if (_spring.Settled)
                _snapTarget = null;
        }

        private void SampleTween(UiImmediateContext ui, Material3AppBarSnapOptions snap, float target, double now)
        {
            if (!_snapStarted)
            {
                _snapStarted = true;
                _snapFrom = Hidden;
                _snapTime = now;
            }
            var duration = (double)(snap.DurationSeconds ?? .24f);
            var elapsed = now - _snapTime;
            if (elapsed >= duration)
            {
                MoveTo(target);
                _snapTarget = null;
                return;
            }
            if (elapsed > 0)
            {
                var progress = elapsed / duration;
                var fraction = snap.Progress?.Invoke(progress) ?? UiAnimationCurve.Evaluate((float)progress, snap.Easing);
                var position = _snapFrom + ((double)target - _snapFrom) * fraction;
                if (!double.IsFinite(position))
                    throw new InvalidOperationException("An app bar tween must return finite positions.");
                MoveTo((float)Math.Clamp(position, 0, Limit));
            }
            ui.RequestFrameAt(Math.Min(_snapTime + duration, now + 1d / 60));
        }
    }
}
