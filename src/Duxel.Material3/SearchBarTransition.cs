using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Controls window obstructions and edge Back input for stateful full-screen search.</summary>
[UiDslOptions]
public sealed record Material3SearchWindowOptions(UiEdgeInsets? WindowInsets = null,
    bool DismissOnBack = true, bool AllowMouseBackGesture = false)
{
    [UiDslOptions] public Material3SearchSurfaceOptions? Surface { get; init; }
}

/// <summary>Overrides the colors and elevation of an expanded search surface.</summary>
[UiDslOptions]
public sealed record Material3SearchSurfaceOptions(UiColor? ContainerColor = null, UiColor? ContentColor = null,
    UiColor? DividerColor = null, float TonalElevation = 0, float ShadowElevation = 0,
    UiColor? ResultsContainerColor = null, UiColor? ScrimColor = null, UiColor? ResultsContentColor = null)
{
    internal void Validate()
    {
        if (!float.IsFinite(TonalElevation) || !float.IsFinite(ShadowElevation) ||
            TonalElevation < 0 || ShadowElevation < 0)
            throw new ArgumentOutOfRangeException(nameof(Material3SearchSurfaceOptions), "Search elevation must be finite and nonnegative.");
    }
}

public static partial class Material
{
    private static readonly Material3SearchSurfaceOptions DefaultSearchSurface = new();
    /// <summary>Records the collapsed input bounds for an expanded search surface that shares this state.</summary>
    public static UiWidget SearchBar(Material3SearchBarState state, UiWidget inputField,
        Material3SurfaceOptions? surface = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new SearchTransitionAnchor(SearchBar(inputField, surface), state);
    }

    /// <summary>Expands a search surface from the bounds of the collapsed search bar bound to the same state.</summary>
    public static UiWidget ExpandedFullScreenSearchBar(string label, UiWidget inputField, Material3SearchBarState state,
        UiWidget results, string closeLabel = "Close", bool reducedMotion = false)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion, MaterialSearchPresentation.FullScreen, 0, 0);

    public static UiWidget ExpandedFullScreenSearchBar(string label, UiWidget inputField, Material3SearchBarState state,
        UiWidget results, Material3SearchWindowOptions window, string closeLabel = "Close", bool reducedMotion = false)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion,
            MaterialSearchPresentation.FullScreen, 0, 0, window ?? throw new ArgumentNullException(nameof(window)));

    /// <summary>Fades in a full-screen surface with a centered search column and animated input placement.</summary>
    public static UiWidget ExpandedFullScreenContainedSearchBar(string label, UiWidget inputField, Material3SearchBarState state,
        UiWidget results, string closeLabel = "Close", bool reducedMotion = false, float maximumContentWidth = 640)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion,
            MaterialSearchPresentation.Contained, maximumContentWidth, 0);

    public static UiWidget ExpandedFullScreenContainedSearchBar(string label, UiWidget inputField, Material3SearchBarState state,
        UiWidget results, Material3SearchWindowOptions window, string closeLabel = "Close", bool reducedMotion = false,
        float maximumContentWidth = 640)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion,
            MaterialSearchPresentation.Contained, maximumContentWidth, 0, window ?? throw new ArgumentNullException(nameof(window)));

    /// <summary>Expands an attached result surface without moving the search field away from its anchor.</summary>
    public static UiWidget ExpandedDockedSearchBar(string label, UiWidget inputField, Material3SearchBarState state,
        UiWidget results, float? resultsHeight = null, string closeLabel = "Close", bool reducedMotion = false)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion,
            MaterialSearchPresentation.Docked, resultsHeight, 0);

    public static UiWidget ExpandedDockedSearchBar(string label, UiWidget inputField, Material3SearchBarState state,
        Material3SearchSurfaceOptions surface, UiWidget results, float? resultsHeight = null, string closeLabel = "Close",
        bool reducedMotion = false)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion,
            MaterialSearchPresentation.Docked, resultsHeight, 0, surface: surface ?? throw new ArgumentNullException(nameof(surface)));

    /// <summary>Expands a separate rounded result surface beside the anchored search field.</summary>
    public static UiWidget ExpandedDockedSearchBarWithGap(string label, UiWidget inputField, Material3SearchBarState state,
        UiWidget results, float? resultsHeight = null, float gap = 2, string closeLabel = "Close", bool reducedMotion = false)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion,
            MaterialSearchPresentation.DockedWithGap, resultsHeight, gap);

    public static UiWidget ExpandedDockedSearchBarWithGap(string label, UiWidget inputField, Material3SearchBarState state,
        Material3SearchSurfaceOptions surface, UiWidget results, float? resultsHeight = null, float gap = 2,
        string closeLabel = "Close", bool reducedMotion = false)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion,
            MaterialSearchPresentation.DockedWithGap, resultsHeight, gap, surface: surface ?? throw new ArgumentNullException(nameof(surface)));

    private static UiWidget CreateSearchTransition(string label, UiWidget inputField, Material3SearchBarState state,
        UiWidget results, string closeLabel, bool reducedMotion, MaterialSearchPresentation presentation, float? sizeLimit, float gap,
        Material3SearchWindowOptions? window = null, Material3SearchSurfaceOptions? surface = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(closeLabel);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(inputField);
        ArgumentNullException.ThrowIfNull(results);
        if (presentation != MaterialSearchPresentation.FullScreen && sizeLimit is { } limit && (!float.IsFinite(limit) || limit <= 0))
            throw new ArgumentOutOfRangeException(presentation == MaterialSearchPresentation.Contained ? "maximumContentWidth" : "resultsHeight");
        if (!float.IsFinite(gap) || gap < 0)
            throw new ArgumentOutOfRangeException(nameof(gap));
        if (window?.WindowInsets is { } insets)
            new UiContainerOptions(Padding: insets).Validate();
        surface = window?.Surface ?? surface ?? DefaultSearchSurface;
        surface.Validate();
        var close = IconButton(closeLabel, Material3Symbol.ArrowBack, state.Collapse);
        var body = new ExpandedSearchLayout(inputField, close, Dux.ScrollView(results), state, presentation, surface);
        return new SearchTransitionDrawer(label, body, state, reducedMotion, presentation,
            sizeLimit ?? float.PositiveInfinity, gap, window, surface);
    }

    private static float InterpolateSearch(float start, float end, float progress)
        => start + (end - start) * progress;

    private sealed class SearchTransitionAnchor(UiWidget input, Material3SearchBarState state)
        : UiContainerBox<UiBoxContainerLayout, UiPlainContainerPresentation>(input)
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            var context = new UiControlContext(ui);
            var layout = GetLayout(context, render: true);
            var origin = ui.GetCursorScreenPos();
            if (layout.Size.X > 0 && layout.Size.Y > 0)
                state.TrackAnchor(context, ui.WidgetScreenBounds(new(origin.X, origin.Y, layout.Size.X, layout.Size.Y)));
            base.RenderControl(ui);
        }
    }

    private sealed class SearchTransitionDrawer : UiOverlayDrawer<SearchTransitionPresentation>
    {
        private readonly Material3SearchBarState _state;
        private readonly bool _reducedMotion;
        private readonly MaterialSearchPresentation _presentation;
        private readonly ExpandedSearchLayout _layout;
        private readonly float _sizeLimit;
        private readonly float _gap;
        private readonly Material3SearchWindowOptions? _window;
        private readonly Material3SearchSurfaceOptions _surface;
        private UiDrawerBackPreview _liveBack;
        private UiDrawerBackPreview _committedBack;
        private UiRect _separatedResults;
        private bool FullScreen => _presentation is MaterialSearchPresentation.FullScreen or MaterialSearchPresentation.Contained;
        private bool DismissOnBack => _window?.DismissOnBack ?? true;

        internal SearchTransitionDrawer(string label, ExpandedSearchLayout body, Material3SearchBarState state, bool reducedMotion,
            MaterialSearchPresentation presentation, float sizeLimit, float gap, Material3SearchWindowOptions? window,
            Material3SearchSurfaceOptions surface)
            : base(label, body, options: new(Position: UiDrawerPosition.Bottom, Size: UiDrawerSize.Full,
                Modal: presentation != MaterialSearchPresentation.Docked, MotionEnabled: false, ShowCloseButton: false, ScrollBody: false))
        {
            _state = state;
            _reducedMotion = reducedMotion;
            _presentation = presentation;
            _layout = body;
            _sizeLimit = sizeLimit;
            _gap = gap;
            _window = window;
            _surface = surface;
            // Keep the portal modal while its geometry returns to the anchor. All dismissal paths request the same state.
            Open = new(() => _state.TargetValue == Material3SearchBarValue.Expanded || _state.Progress > 0 || _state.IsAnimating,
                expanded => { if (expanded) _state.Expand(); else _state.Collapse(); });
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            _state.Advance(ui, _reducedMotion, _presentation);
            if (_state.TargetValue == Material3SearchBarValue.Expanded || _state.Progress == 0)
                _committedBack = default;
            using var tonal = ui.BeginSurfaceTonalScope(AddSurfaceElevation(ui, _surface.TonalElevation));
            base.RenderControl(ui);
            if (_state.TargetValue == Material3SearchBarValue.Collapsed && !IsOpen)
                _state.ResetInputNavigation();
        }

        internal override bool RestoreFocusOnControlledClose => _state.RestoreTriggerFocus;

        internal override UiRect ArrangeOverlay(UiImmediateContext ui, UiRect viewport, UiRect bounds)
            => ArrangeBackOverlay(ui, viewport, bounds, default);

        internal override UiRect ArrangeBackOverlay(UiImmediateContext ui, UiRect viewport, UiRect bounds, UiDrawerBackPreview preview)
        {
            var anchor = _state.GetAnchor(new(ui));
            var width = Math.Clamp(anchor?.Width ?? 360, MathF.Min(1, viewport.Width), viewport.Width);
            var height = Math.Clamp(anchor?.Height ?? 56, MathF.Min(1, viewport.Height), viewport.Height);
            var x = Math.Clamp(anchor?.X ?? viewport.X + (viewport.Width - width) * .5f, viewport.X, viewport.X + (viewport.Width - width));
            var y = Math.Clamp(anchor?.Y ?? viewport.Y, viewport.Y, viewport.Y + (viewport.Height - height));
            var progress = _state.Progress;
            if (FullScreen)
                return ArrangeFullScreen(ui, viewport, new(x, y, width, height), preview);

            // Keep the input on its anchor. The result list can use the space above it near the bottom of a window.
            var below = MathF.Max(0, viewport.Y + viewport.Height - y - height);
            var above = MathF.Max(0, y - viewport.Y);
            var cap = viewport.Height * (_presentation == MaterialSearchPresentation.DockedWithGap ? .5f : 2f / 3);
            var maxResults = MathF.Min(_sizeLimit, MathF.Max(0, cap - height - _gap));
            var naturalResults = _layout.MeasureResults(new(ui), width, maxResults);
            var target = maxResults > 0
                ? Math.Clamp(MathF.Max(naturalResults, 240 - height - _gap), 0, maxResults) + _gap
                : 0;
            var placeAbove = below < target && above > below;
            var extension = MathF.Min(target, placeAbove ? above : below) * progress;
            var gap = MathF.Min(_gap, extension);
            _layout.SetPlacement(new(0, placeAbove ? extension : 0, width, height), 0, width, gap, placeAbove);
            _separatedResults = new(x, placeAbove ? y - extension : y + height + gap, width, extension - gap);
            return new(x, placeAbove ? y - extension : y, width, height + extension);
        }

        private UiRect ArrangeFullScreen(UiImmediateContext ui, UiRect viewport, UiRect anchor, UiDrawerBackPreview preview)
        {
            _liveBack = preview;
            var back = _committedBack.Progress > 0 ? _committedBack : preview;
            var progress = _state.Progress;
            var contained = _presentation == MaterialSearchPresentation.Contained;
            var windowInsets = _window?.WindowInsets is { } edges ? new UiWindowInsets(edges, default) : ui.WindowInsets;
            var visible = windowInsets.GetVisibleBounds(viewport);
            var expanded = SearchBackBounds(viewport, anchor, visible.Y, back);
            var surface = contained ? expanded : new UiRect(Lerp(anchor.X, expanded.X), Lerp(anchor.Y, expanded.Y),
                Lerp(anchor.Width, expanded.Width), Lerp(anchor.Height, expanded.Height));

            var safeLeft = Math.Clamp(visible.X - expanded.X, 0, expanded.Width);
            var safeRight = Math.Clamp(expanded.X + expanded.Width - visible.X - visible.Width, 0, expanded.Width - safeLeft);
            var safeTop = Math.Clamp(visible.Y - expanded.Y, 0, expanded.Height);
            var safeBottom = Math.Clamp(expanded.Y + expanded.Height - visible.Y - visible.Height, 0, expanded.Height - safeTop);
            var top = (safeTop + (contained ? 4 : 8)) * MathF.Min(progress, 1 - back.Progress);
            var bottom = safeBottom * progress;
            var availableWidth = MathF.Max(0, expanded.Width - safeLeft - safeRight);
            var columnWidth = contained ? MathF.Min(availableWidth, _sizeLimit) : availableWidth;
            var columnX = safeLeft + (availableWidth - columnWidth) * .5f;
            var headerWidth = Math.Clamp(Lerp(anchor.Width, columnWidth), 0, surface.Width);
            var headerX = Math.Clamp(Lerp(anchor.X, expanded.X + columnX) - surface.X, 0, surface.Width - headerWidth);
            var headerY = Math.Clamp(Lerp(anchor.Y, expanded.Y) - surface.Y + top, 0, surface.Height);
            var resultsWidth = contained ? columnWidth : headerWidth;
            _layout.SetPlacement(new(headerX, headerY, headerWidth, surface.Height), contained ? columnX : headerX,
                resultsWidth, gap: 8 * progress, above: false, bottom);
            return surface;

            float Lerp(float start, float end) => InterpolateSearch(start, end, progress);
        }

        private static UiRect SearchBackBounds(UiRect viewport, UiRect anchor, float safeTop, UiDrawerBackPreview back)
        {
            if (back.Progress <= 0)
                return viewport;
            var endWidth = MathF.Max(anchor.Width, viewport.Width * .9f);
            var endHeight = MathF.Max(anchor.Height, viewport.Height * .9f);
            var marginX = MathF.Min(8, viewport.Width - endWidth);
            var x = back.FromLeft ? viewport.X + viewport.Width - endWidth - marginX : viewport.X + marginX;
            x = Math.Clamp(x, anchor.X - (endWidth - anchor.Width), anchor.X);
            var maxY = MathF.Min(24, MathF.Max(0, (viewport.Height - endHeight) * .5f - 8));
            var vertical = viewport.Height > 0 ? Math.Clamp(back.VerticalDelta / viewport.Height, -1, 1) : 0;
            var y = MathF.Min(anchor.Y, safeTop + vertical * maxY);
            return new(InterpolateSearch(viewport.X, MathF.Max(viewport.X, x), back.Progress),
                InterpolateSearch(viewport.Y, Math.Clamp(y, viewport.Y, viewport.Y + (viewport.Height - endHeight)), back.Progress),
                InterpolateSearch(viewport.Width, endWidth, back.Progress), InterpolateSearch(viewport.Height, endHeight, back.Progress));
        }

        internal override UiRoundedSurfaceStyle? GetSurfaceStyle(UiControlContext context, UiRect bounds)
        {
            var (anchorWidth, anchorHeight) = _state.GetAnchor(context) is { } anchor
                ? (anchor.Width, anchor.Height) : (360f, 56f);
            var radius = MathF.Min(anchorWidth, anchorHeight) * .5f;
            var contained = _presentation == MaterialSearchPresentation.Contained;
            var (background, foreground) = SearchSurfaceColors(context, _surface, contained);
            var progress = _state.Progress;
            var back = _committedBack.Progress > 0 ? _committedBack : _liveBack;
            var scrim = Material3Theme.WithOpacity(_surface.ScrimColor ?? ScrimColor(context.Theme), progress);
            var shadow = context.Theme.ForcedColors.HasValue ? default : MaterialSurfaceShadow(_surface.ShadowElevation);
            return _presentation switch
            {
                MaterialSearchPresentation.Contained => new(Material3Theme.WithOpacity(background, progress), foreground,
                    radius * back.Progress, FadeShadow(shadow, progress), default, RoundBottomCorners: true),
                MaterialSearchPresentation.Docked => new(background, foreground, InterpolateSearch(radius, 28, progress),
                    shadow, default, RoundBottomCorners: true),
                MaterialSearchPresentation.DockedWithGap => new(default, foreground, 0, shadow, scrim),
                _ => new(background, foreground, radius * MathF.Max(1 - progress, back.Progress), shadow, scrim, RoundBottomCorners: true)
            };
        }

        internal override (UiRect Bounds, UiRoundedSurfaceStyle? Style) ArrangeOverlayShadow(UiRect surface, UiRoundedSurfaceStyle? style)
        {
            if (_presentation != MaterialSearchPresentation.DockedWithGap || style is not { } paint)
                return (surface, style);
            var shadow = _separatedResults is { Width: > 0, Height: > 0 }
                ? FadeShadow(paint.Shadow, _state.ContentOpacity) : default;
            return (_separatedResults, paint with { Radius = 12, Shadow = shadow, RoundBottomCorners = true });
        }

        internal override bool IsAdditionalDismissKey(UiKeyEvent key) => DismissOnBack && UiDrawerBackGesture.IsBackKey(key);
        internal override UiDrawerBackMotion? PredictiveBackMotion => FullScreen && DismissOnBack
            ? new(0, 0, 0, _window?.AllowMouseBackGesture ?? false, ArrangeLayout: true, AnimateLayout: !_reducedMotion) : null;
        internal override bool ShouldCloseOnBack()
        {
            _committedBack = _liveBack;
            return true;
        }
    }

    private sealed class ExpandedSearchLayout(UiWidget editor, UiWidget close, UiScrollView results, Material3SearchBarState state,
        MaterialSearchPresentation presentation, Material3SearchSurfaceOptions surfaceOptions)
        : UiArrangedChildrenWidget([editor, close, results])
    {
        private (UiRect Header, float ResultsX, float ResultsWidth, float Gap, bool Above, float Bottom)? _placement;
        private UiPaintGroup? _resultsPaint;

        internal float MeasureResults(UiControlContext context, float width, float maximumHeight)
            => maximumHeight > 0 ? context.MeasureConstrained(results, new(width, width, 0, maximumHeight)).Y : 0;

        internal void SetPlacement(UiRect header, float resultsX, float resultsWidth, float gap, bool above, float bottom = 0)
        {
            var placement = (header, resultsX, resultsWidth, gap, above, bottom);
            if (_placement == placement)
                return;
            _placement = placement;
            InvalidateRetainedMeasurement();
        }

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var width = limits.MaxWidth;
            var height = limits.MaxHeight;
            var placement = _placement ?? (new UiRect(0, 0, width, height), 0, width, 0, false, 0);
            var header = placement.Header;
            var availableHeaderHeight = MathF.Min(header.Height, MathF.Max(0, height - header.Y - placement.Bottom));
            if (header.Width <= 0 || availableHeaderHeight <= 0)
            {
                bounds.Clear();
                return new(width, height);
            }
            var closeWidth = MathF.Min(48, header.Width / 3);
            var editorWidth = header.Width - closeWidth;
            var editorSize = context.MeasureConstrained(editor, new(editorWidth, editorWidth, 0, availableHeaderHeight));
            var closeSize = context.MeasureConstrained(close, new(closeWidth, closeWidth, 0, availableHeaderHeight));
            var docked = presentation is MaterialSearchPresentation.Docked or MaterialSearchPresentation.DockedWithGap;
            var headerHeight = docked ? availableHeaderHeight : MathF.Max(editorSize.Y, closeSize.Y);
            bounds[0] = new(header.X + (context.RightToLeft ? 0 : closeWidth), header.Y + (headerHeight - editorSize.Y) * .5f, editorWidth, editorSize.Y);
            bounds[1] = new(header.X + (context.RightToLeft ? editorWidth : 0), header.Y + (headerHeight - closeSize.Y) * .5f, closeWidth, closeSize.Y);
            var bodyY = placement.Above ? 0 : header.Y + headerHeight + placement.Gap;
            var bodyEnd = placement.Above ? header.Y - placement.Gap : height - placement.Bottom;
            bounds[2] = new(placement.ResultsX, bodyY, placement.ResultsWidth, MathF.Max(0, bodyEnd - bodyY));
            return new(width, height);
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var input = Offset(layout[0], root);
            var back = Offset(layout[1], root);
            var resultBounds = Offset(layout[2], root);
            var context = new UiControlContext(ui);
            var gapped = presentation == MaterialSearchPresentation.DockedWithGap;
            if (gapped && _placement is { } placement)
            {
                var header = Offset(placement.Header, root);
                var pill = Style(context, header.Height * .5f, resultsPanel: false);
                pill.Paint(context, header);
                ui.RenderMaskedLayoutChild(editor, input, header, pill);
                ui.RenderMaskedLayoutChild(close, back, header, pill);
            }
            else
            {
                if (input.Width > 0 && input.Height > 0)
                    ui.RenderParentDataChild(editor, null, input, root);
                if (back.Width > 0 && back.Height > 0)
                    ui.RenderParentDataChild(close, null, back, root);
            }
            var focusResults = state.TakeResultsFocusRequest();
            if (resultBounds.Width <= 0 || resultBounds.Height <= 0 ||
                gapped && state.ResultSlide <= 0 && state.Progress <= .1f)
                return;
            var opacity = presentation is MaterialSearchPresentation.Contained or MaterialSearchPresentation.DockedWithGap
                ? state.ContentOpacity : 1;
            var resultStart = ui.CurrentControlTabStopCount;
            if (opacity >= 1 || !ui.IsPresentationPass && opacity > 0)
                RenderResults(ui, resultBounds);
            else if (opacity > 0)
                ui.PaintInteractiveContent(_resultsPaint ??= new(), resultBounds, opacity, (Owner: this, Ui: ui, Bounds: resultBounds),
                    static args => args.Owner.RenderResults(args.Ui, args.Bounds));
            if (focusResults)
                ui.FocusFirstControlSince(resultStart);
        }

        private void RenderResults(UiImmediateContext ui, UiRect bounds)
        {
            if (presentation != MaterialSearchPresentation.DockedWithGap)
            {
                if (presentation is MaterialSearchPresentation.FullScreen or MaterialSearchPresentation.Docked)
                {
                    var height = MathF.Min(1, bounds.Height);
                    var atEnd = _placement is { Above: true };
                    var divider = bounds with { Y = atEnd ? bounds.Y + bounds.Height - height : bounds.Y, Height = height };
                    var theme = ui.GetStyle();
                    var color = theme.ForcedColors?.CanvasText ?? surfaceOptions.DividerColor ?? Material3Theme.Colors(theme).Outline;
                    new UiControlContext(ui).Frame(divider, color, default, 0, 0);
                    bounds = bounds with { Y = atEnd ? bounds.Y : bounds.Y + height, Height = bounds.Height - height };
                    if (bounds.Height <= 0)
                        return;
                }
                ui.RenderClippedLayoutChild(results, bounds, bounds);
                return;
            }
            var context = new UiControlContext(ui);
            var surface = Style(context, 12, resultsPanel: true);
            surface.Paint(context, bounds);
            var direction = _placement is { Above: true } ? 1 : -1;
            var offset = direction * bounds.Height * .5f * (1 - state.ResultSlide);
            ui.PushStyleColor(UiStyleColor.Text, surface.Foreground);
            try { ui.RenderMaskedLayoutChild(results, bounds with { Y = bounds.Y + offset }, bounds, surface); }
            finally { ui.PopStyleColor(); }
        }

        private UiRoundedSurfaceStyle Style(UiControlContext context, float radius, bool resultsPanel)
        {
            var (fill, ink) = SearchSurfaceColors(context, surfaceOptions, contained: false, resultsPanel);
            return new(fill, ink, radius, default, default, RoundBottomCorners: true);
        }

        private static UiRect Offset(UiRect rect, UiRect root) => rect with { X = rect.X + root.X, Y = rect.Y + root.Y };

        protected override void OnDispose()
        {
            _resultsPaint?.Dispose();
            base.OnDispose();
        }
    }

    private static (UiColor Fill, UiColor Ink) SearchSurfaceColors(UiControlContext context,
        Material3SearchSurfaceOptions options, bool contained, bool resultsPanel = false)
    {
        var theme = context.Theme;
        if (theme.ForcedColors is { } forced)
            return (forced.Canvas, forced.CanvasText);
        ref readonly var colors = ref Material3Theme.Colors(theme);
        var container = (resultsPanel ? options.ResultsContainerColor : null) ?? options.ContainerColor ??
            (contained ? colors.SurfaceContainerLow : colors.SurfaceContainerHigh) ?? colors.SurfaceContainer;
        return (ElevatedSurfaceColor(in colors, container, context.SurfaceTonalState),
            (resultsPanel ? options.ResultsContentColor : null) ?? options.ContentColor ??
            SurfaceContentColor(in colors, container, colors.OnSurface));
    }

    private static UiBoxShadowOptions FadeShadow(UiBoxShadowOptions shadow, float opacity)
        => opacity <= 0 || shadow == default ? default : shadow with
        {
            First = shadow.First with { Opacity = shadow.First.Opacity * opacity },
            Second = shadow.Second with { Opacity = shadow.Second.Opacity * opacity }
        };

    private readonly struct SearchTransitionPresentation : IUiDrawerPresentation
    {
        public static UiDialogMetrics Metrics => default;
        public static UiControlTypographyScope BeginBodyText(UiControlContext context) => default;
        public static UiVector2 MeasureTitle(UiControlContext context, string title) => default;
        public static void PaintTitle(UiControlContext context, string title, UiColor? color) { }
        public static UiBoxShadowOptions Shadow(UiControlContext context) => default;
        public static UiColor Background(UiControlContext context)
        {
            ref readonly var colors = ref Material3Theme.Colors(context.Theme);
            return context.Theme.ForcedColors?.Canvas ?? colors.SurfaceContainerHigh ?? colors.SurfaceContainer;
        }
        public static UiColor Foreground(UiControlContext context)
            => context.Theme.ForcedColors?.CanvasText ?? Material3Theme.Colors(context.Theme).OnSurface;
        public static UiColor Backdrop(UiControlContext context) => default;
        public static void PaintClose(UiControlContext context, UiRect bounds, UiButtonInteraction interaction) { }
    }
}
