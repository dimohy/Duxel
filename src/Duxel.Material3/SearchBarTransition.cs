using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Controls whether the expanded search surface participates in window capture.</summary>
public enum Material3SearchSecurePolicy { Inherit, SecureOn, SecureOff }

/// <summary>Controls window obstructions, dismissal and the collapsed outline of full-screen search.</summary>
[UiDslOptions]
public sealed record Material3SearchWindowOptions(UiEdgeInsets? WindowInsets = null,
    bool DismissOnBack = true, bool AllowMouseBackGesture = false)
{
    [UiDslOptions] public Material3SearchSurfaceOptions? Surface { get; init; }
    [UiDslOptions] public Material3SearchOutline? CollapsedShape { get; init; }
    [UiDslOptions] public bool DismissOnOutsidePress { get; init; } = true;
    [UiDslOptions] public bool ShowCloseButton { get; init; }
    [UiDslOptions] public Material3SearchSecurePolicy SecurePolicy { get; init; }
    [UiDslOptions] public Material3SearchMotionOptions? Motion { get; init; }
}

/// <summary>Controls keyboard focus, dismissal and visible-area fitting for a docked search popup.</summary>
[UiDslOptions]
public sealed record Material3SearchPopupOptions(bool Focusable = true, bool DismissOnBack = true,
    bool DismissOnOutsidePress = true, bool ClippingEnabled = false, bool ShowCloseButton = false)
{
    [UiDslOptions] public Material3SearchSecurePolicy SecurePolicy { get; init; }
    [UiDslOptions] public Material3SearchMotionOptions? Motion { get; init; }
}

public sealed partial class Material3SearchBarState
{
    private object? _presentationOwner;
    private bool _openingDeferred;

    private void UpdateOpeningComposition(UiImmediateContext ui, bool opening, bool sharedInput)
    {
        if (_snapped || sharedInput)
            _openingDeferred = false;
        else if (opening && !PresentsEditor)
            _openingDeferred = ui.IsComposing(_inputPosition);
    }
    private TaskCompletionSource? _transition;
    private CancellationToken _transitionCancellation;

    /// <summary>Expands the search and waits for the layout and results fade to settle.</summary>
    public Task ExpandAsync(CancellationToken cancellationToken = default)
        => AnimateAsync(Material3SearchBarValue.Expanded, cancellationToken);

    /// <summary>Collapses the search and waits for the layout and results fade to settle.</summary>
    public Task CollapseAsync(CancellationToken cancellationToken = default)
        => AnimateAsync(Material3SearchBarValue.Collapsed, cancellationToken);

    private Task AnimateAsync(Material3SearchBarValue target, CancellationToken token)
    {
        if (token.IsCancellationRequested)
            return Task.FromCanceled(token);
        FinishTransition(cancel: true);
        if (_presentationOwner is null)
        {
            var fraction = target == Material3SearchBarValue.Expanded ? 1 : 0;
            Restore(new(fraction, fraction));
            return Task.CompletedTask;
        }
        if (TargetValue == target && IsAtTarget())
            return Task.CompletedTask;

        var transition = _transition = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _transitionCancellation = token;
        SetAnimationTarget(target);
        return transition.Task.WaitAsync(token);
    }

    private void AnimateTo(Material3SearchBarValue target)
    {
        if (!_snapped && TargetValue == target)
            return;
        FinishTransition(cancel: true);
        SetAnimationTarget(target);
    }

    private void SetAnimationTarget(Material3SearchBarValue target)
    {
        if (target == Material3SearchBarValue.Collapsed)
            _resultsFocusInput = null;
        _snapped = _holdContent = false;
        _target.Value = target;
        _requestFrame?.Invoke();
    }

    private bool IsAtTarget()
    {
        var target = TargetValue == Material3SearchBarValue.Expanded ? 1 : 0;
        return (target == 0 || !_openingDeferred) && !_spatial.IsRunning && !_content.IsRunning &&
            Progress == target && ContentOpacity == target;
    }

    private void FinishTransition(bool cancel)
    {
        var transition = _transition;
        _transition = null;
        _transitionCancellation = default;
        if (cancel)
            transition?.TrySetCanceled();
        else
            transition?.TrySetResult();
    }

    internal void BeginPresentation(object owner)
    {
        _presentationOwner = owner;
        if (_transitionCancellation.IsCancellationRequested)
            Restore(_openingDeferred ? default : CaptureSnapshot());
    }

    internal void CompleteTransition()
    {
        if (_transition is not null && IsAtTarget())
            FinishTransition(cancel: false);
    }

    internal void DetachPresentation(object owner)
    {
        if (!ReferenceEquals(owner, _presentationOwner))
            return;
        var openingDeferred = _openingDeferred;
        _presentationOwner = _motionContext = null;
        _openingDeferred = false;
        _requestFrame = null;
        _motionSample = null;
        if (_transition is not null)
            Restore(openingDeferred ? default : CaptureSnapshot());
    }
}

public static partial class Material
{
    private const float FullScreenSearchCollapsedRadius = 28;
    private static readonly Material3SearchSurfaceOptions DefaultSearchSurface = new();
    private static readonly Material3SearchPopupOptions DefaultSearchPopup = new();
    private static readonly Material3SearchWindowOptions BoundSearchWindow = new() { ShowCloseButton = true };
    /// <summary>Records the collapsed input bounds for an expanded search surface that shares this state.</summary>
    public static UiWidget SearchBar(Material3SearchBarState state, UiWidget inputField,
        Material3SurfaceOptions? surface = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return CreateCollapsedSearchBar(inputField, surface, state);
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
        UiWidget results, string closeLabel = "Close", bool reducedMotion = false, float maximumContentWidth = float.PositiveInfinity)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion,
            MaterialSearchPresentation.Contained, float.IsPositiveInfinity(maximumContentWidth) ? null : maximumContentWidth, 0);

    public static UiWidget ExpandedFullScreenContainedSearchBar(string label, UiWidget inputField, Material3SearchBarState state,
        UiWidget results, Material3SearchWindowOptions window, string closeLabel = "Close", bool reducedMotion = false,
        float maximumContentWidth = float.PositiveInfinity)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion,
            MaterialSearchPresentation.Contained, float.IsPositiveInfinity(maximumContentWidth) ? null : maximumContentWidth,
            0, window ?? throw new ArgumentNullException(nameof(window)));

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

    public static UiWidget ExpandedDockedSearchBar(string label, UiWidget inputField, Material3SearchBarState state,
        Material3SearchPopupOptions popup, UiWidget results, Material3SearchSurfaceOptions? surface = null,
        float? resultsHeight = null, string closeLabel = "Close", bool reducedMotion = false)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion,
            MaterialSearchPresentation.Docked, resultsHeight, 0, surface: surface,
            popup: popup ?? throw new ArgumentNullException(nameof(popup)));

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

    public static UiWidget ExpandedDockedSearchBarWithGap(string label, UiWidget inputField, Material3SearchBarState state,
        Material3SearchPopupOptions popup, UiWidget results, Material3SearchSurfaceOptions? surface = null,
        float? resultsHeight = null, float gap = 2, string closeLabel = "Close", bool reducedMotion = false)
        => CreateSearchTransition(label, inputField, state, results, closeLabel, reducedMotion,
            MaterialSearchPresentation.DockedWithGap, resultsHeight, gap, surface: surface,
            popup: popup ?? throw new ArgumentNullException(nameof(popup)));

    private static SearchTransitionDrawer CreateSearchTransition(string label, UiWidget inputField, Material3SearchBarState state,
        UiWidget results, string closeLabel, bool reducedMotion, MaterialSearchPresentation presentation, float? sizeLimit, float gap,
        Material3SearchWindowOptions? window = null, Material3SearchSurfaceOptions? surface = null,
        Material3SearchPopupOptions? popup = null, bool keepAnchorSize = false)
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
        window?.CollapsedShape?.Validate();
        if (window is not null && !Enum.IsDefined(window.SecurePolicy))
            throw new ArgumentOutOfRangeException(nameof(window), "Invalid search capture policy.");
        if (popup is not null && !Enum.IsDefined(popup.SecurePolicy))
            throw new ArgumentOutOfRangeException(nameof(popup), "Invalid search capture policy.");
        (window?.Motion ?? popup?.Motion)?.Validate();
        surface = window?.Surface ?? surface ?? DefaultSearchSurface;
        surface.Validate();
        if (presentation is MaterialSearchPresentation.Docked or MaterialSearchPresentation.DockedWithGap)
            popup ??= DefaultSearchPopup;
        var showClose = popup?.ShowCloseButton ?? window?.ShowCloseButton ?? false;
        var close = showClose ? IconButton(closeLabel, Material3Symbol.ArrowBack, state.Collapse) : null;
        var body = new ExpandedSearchLayout(inputField, close, Dux.ScrollView(results), state, presentation, surface, window?.CollapsedShape);
        return new SearchTransitionDrawer(label, body, state, reducedMotion, presentation,
            sizeLimit ?? float.PositiveInfinity, gap, window, surface, popup, keepAnchorSize);
    }

    private static float InterpolateSearch(float start, float end, float progress)
        => start + (end - start) * progress;

    private static float RoundSearchPixel(float length, float scale)
        => MathF.Floor(length * scale + .5f) / scale;

    private static bool HasDockedScrim(MaterialSearchPresentation presentation, Material3SearchSurfaceOptions surface)
        => presentation == MaterialSearchPresentation.DockedWithGap &&
            surface.ScrimColor != new UiColor(0);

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
        private readonly Material3SearchPopupOptions? _popup;
        private readonly bool _keepAnchorSize;
        private readonly Material3SearchMotionOptions? _motion;
        private readonly UiOwnedPopupCapturePolicy _capturePolicy;
        private UiDrawerBackPreview _liveBack;
        private UiDrawerBackPreview _committedBack;
        private UiRect _separatedResults;
        private UiEdgeInsets _consumedWindowInsets;
        private bool FullScreen => _presentation is MaterialSearchPresentation.FullScreen or MaterialSearchPresentation.Contained;
        private bool DismissOnBack => _popup?.DismissOnBack ?? _window?.DismissOnBack ?? true;

        internal SearchTransitionDrawer(string label, ExpandedSearchLayout body, Material3SearchBarState state, bool reducedMotion,
            MaterialSearchPresentation presentation, float sizeLimit, float gap, Material3SearchWindowOptions? window,
            Material3SearchSurfaceOptions surface, Material3SearchPopupOptions? popup, bool keepAnchorSize)
            : base(label, body, options: new(Position: UiDrawerPosition.Bottom, Size: UiDrawerSize.Full,
                Modal: popup?.Focusable != false || HasDockedScrim(presentation, surface),
                LightDismiss: (popup?.DismissOnOutsidePress ?? window?.DismissOnOutsidePress ?? true) || HasDockedScrim(presentation, surface),
                MotionEnabled: false, ShowCloseButton: false, ScrollBody: false))
        {
            _state = state;
            _reducedMotion = reducedMotion;
            _presentation = presentation;
            _layout = body;
            _sizeLimit = sizeLimit;
            _gap = gap;
            _window = window;
            _surface = surface;
            _popup = popup;
            _motion = window?.Motion ?? popup?.Motion;
            Input.EndsTextInputOnClose = !PointerOnlyOverlay;
            _keepAnchorSize = keepAnchorSize;
            _capturePolicy = (popup?.SecurePolicy ?? window?.SecurePolicy) switch
            {
                Material3SearchSecurePolicy.SecureOn => UiOwnedPopupCapturePolicy.Exclude,
                Material3SearchSecurePolicy.SecureOff => UiOwnedPopupCapturePolicy.Allow,
                _ => UiOwnedPopupCapturePolicy.Inherit
            };
            // Keep the portal modal while its geometry returns to the anchor. All dismissal paths request the same state.
            Open = new(() => _state.PresentsEditor,
                expanded => { if (expanded) _state.Expand(); else _state.Collapse(); });
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            Advance(ui);
            // Keep the policy through the last visible closing frame.
            Input.RequestedCapturePolicy = PresentsEditor
                ? ui.ResolveOwnedCapturePolicy(_capturePolicy, "an expanded search")
                : UiOwnedPopupCapturePolicy.Inherit;
            if (_state.TargetValue == Material3SearchBarValue.Expanded || _state.Progress == 0)
                _committedBack = default;
            using var tonal = ui.BeginSurfaceTonalScope(AddSurfaceElevation(ui, _surface.TonalElevation));
            var wasClosing = _state.IsClosing;
            base.RenderControl(ui);
            if (_state.IsClosing)
            {
                // A dismissal delivered by the drawer starts the same transition at this frame's time.
                if (!wasClosing)
                    Advance(ui);
                if (!IsOpen)
                    _state.ResetInputNavigation();
            }
        }

        internal void Advance(UiImmediateContext ui)
        {
            _state.BeginPresentation(this);
            _state.Advance(ui, _reducedMotion, _presentation, _motion, sharedInput: _keepAnchorSize);
            _state.CompleteTransition();
        }

        protected override void OnDispose()
        {
            _state.DetachPresentation(this);
            base.OnDispose();
        }

        internal bool PresentsEditor => _state.PresentsEditor;
        internal bool WantsEditor => _state.TargetValue == Material3SearchBarValue.Expanded;

        internal override bool RestoreTriggerFocusOnClose => _state.RestoreTriggerFocus;
        internal override UiEdgeInsets? ConsumedBodyWindowInsets => _consumedWindowInsets;
        internal override bool PointerOnlyOverlay => _popup is { Focusable: false };
        internal override bool DismissOnOutsidePointerDown => !FullScreen && !HasDockedScrim(_presentation, _surface);
        internal override bool CaptureOverlayBackdropWithSurface => true;
        internal override bool SuspendOverlayContentInput => _state.IsClosing;
        internal override bool ShouldCloseOnEscape() => DismissOnBack;
        internal override bool KeyboardBackTakesPriority => FullScreen;
        internal override UiRect GetOverlayClip(UiImmediateContext ui, UiRect hostClip)
            => FullScreen ? hostClip : ui.WindowInsets.GetVisibleBounds(hostClip);

        internal override UiRect? GetOverlayOverflowClip(UiImmediateContext ui, UiRect viewport)
        {
            if (FullScreen || _popup?.ClippingEnabled != false || !ui.HostSupportsBitmapPopups ||
                ui.HostPopupWorkArea is not { Width: > 0, Height: > 0 } desktop)
                return null;

            var safe = ui.WindowInsets.SafeDrawing;
            var left = safe.Left > 0 ? MathF.Max(desktop.X, viewport.X + safe.Left) : desktop.X;
            var top = safe.Top > 0 ? MathF.Max(desktop.Y, viewport.Y + safe.Top) : desktop.Y;
            var right = desktop.X + desktop.Width;
            var bottom = desktop.Y + desktop.Height;
            if (safe.Right > 0)
                right = MathF.Min(right, viewport.X + viewport.Width - safe.Right);
            if (safe.Bottom > 0)
                bottom = MathF.Min(bottom, viewport.Y + viewport.Height - safe.Bottom);
            return right > left && bottom > top ? new(left, top, right - left, bottom - top) : null;
        }

        internal override UiRect ArrangeOverlay(UiImmediateContext ui, UiRect viewport, UiRect bounds)
            => ArrangeBackOverlay(ui, viewport, bounds, default);

        internal override UiRect ArrangeBackOverlay(UiImmediateContext ui, UiRect viewport, UiRect bounds, UiDrawerBackPreview preview)
        {
            var context = new UiControlContext(ui);
            var anchor = _state.GetAnchor(context);
            if (FullScreen)
            {
                var anchorWidth = Math.Clamp(anchor?.Width ?? 360, 0, viewport.Width);
                var anchorHeight = Math.Clamp(anchor?.Height ?? 56, 0, viewport.Height);
                var anchorX = Math.Clamp(anchor?.X ?? viewport.X + (viewport.Width - anchorWidth) * .5f,
                    viewport.X, viewport.X + viewport.Width - anchorWidth);
                var anchorY = Math.Clamp(anchor?.Y ?? viewport.Y, viewport.Y, viewport.Y + viewport.Height - anchorHeight);
                return ArrangeFullScreen(ui, viewport, new(anchorX, anchorY, anchorWidth, anchorHeight), preview);
            }
            // The popup is already clipped to the window's usable area. Nested layouts should
            // only add insets beyond those bounds, regardless of the anchor's parent.
            _consumedWindowInsets = ui.WindowInsets.SafeDrawing;
            using var windowInsets = ui.BeginOverlayWindowInsets(_consumedWindowInsets);
            var visible = GetOverlayOverflowClip(ui, viewport) ?? GetOverlayClip(ui, viewport);
            var fit = _popup?.ClippingEnabled != false;
            var area = fit ? visible : viewport;
            var joined = _presentation == MaterialSearchPresentation.Docked;
            var scale = ui.DisplayFramebufferScale.Y;
            var cap = RoundSearchPixel(viewport.Height * (joined ? 2f / 3 : .5f), scale);
            var anchorHeightLimit = MathF.Min(anchor?.Height ?? 0, area.Height);
            var maximumWidth = MathF.Min(anchor?.Width ?? area.Width, area.Width);
            // Docked search keeps the spring's opening overshoot in its height constraint.
            var layoutProgress = MathF.Max(0, _state.LayoutProgress);
            var animatedHeight = RoundSearchPixel(InterpolateSearch(anchorHeightLimit, cap, layoutProgress), scale);
            var attached = _keepAnchorSize && anchor.HasValue;
            var headerLimit = MathF.Min(attached ? anchorHeightLimit : animatedHeight, area.Height);
            var sizes = _layout.MeasureHeader(context, maximumWidth, headerLimit, stretch: attached);
            var width = sizes.Input.X + sizes.Close.X;
            var height = attached ? anchorHeightLimit : MathF.Max(sizes.Input.Y, sizes.Close.Y);
            var x = anchor?.X ?? area.X;
            var y = anchor?.Y ?? area.Y;
            var available = MathF.Max(0, visible.Height - height);
            var roundedGap = RoundSearchPixel(_gap, scale);
            var maxResults = MathF.Min(_sizeLimit, MathF.Max(0, MathF.Min(animatedHeight - height, available) - roundedGap));
            var measureHeight = joined ? maxResults : MathF.Min(_sizeLimit,
                MathF.Max(0, MathF.Min(MathF.Max(cap, animatedHeight) - height, available) - roundedGap));
            var naturalResults = _layout.MeasureResults(context, width, measureHeight, joined);
            var minimumHeight = MathF.Min(RoundSearchPixel(240, scale), area.Height);
            var resultHeight = MathF.Min(maxResults, joined ? MathF.Max(minimumHeight - height, naturalResults) : naturalResults);
            var gap = resultHeight > 0 ? roundedGap : 0;
            var extension = resultHeight + gap;
            if (!joined)
                _state.PlaceSlidingResults(ui, naturalResults);
            var naturalHeight = height + extension;
            var unusedHeight = joined ? 0 : MathF.Max(0, MathF.Min(animatedHeight, minimumHeight) - naturalHeight);
            var popupHeight = naturalHeight + unusedHeight;
            if (fit)
            {
                // The editor and the results move together when the popup would cross an edge.
                x = Math.Clamp(x, area.X, area.X + MathF.Max(0, area.Width - width));
                y = Math.Clamp(y, area.Y, area.Y + MathF.Max(0, area.Height - popupHeight));
            }
            _layout.SetPlacement(new(0, 0, width, height), 0, width, gap, bottom: unusedHeight, sizes: sizes);
            _separatedResults = new(x, y + height + gap, width, resultHeight);
            _separatedResultsStyle = _surface.ResultsShape?.Apply(default, new(ui), _separatedResults);
            return new(x, y, width, popupHeight);
        }

        private UiRect ArrangeFullScreen(UiImmediateContext ui, UiRect viewport, UiRect anchor, UiDrawerBackPreview preview)
        {
            _liveBack = preview;
            var back = _committedBack.Progress > 0 ? _committedBack : preview;
            var progress = _state.Progress;
            var contained = _presentation == MaterialSearchPresentation.Contained;
            var scale = ui.DisplayFramebufferScale;
            // Gesture previews remain continuous at fractional positions.
            var snap = back.Progress <= 0;
            var windowInsets = _window?.WindowInsets is { } edges ? ui.WindowInsets with { SystemBars = edges } : ui.WindowInsets;
            _consumedWindowInsets = windowInsets.SafeDrawing;
            var visible = windowInsets.GetVisibleBounds(viewport);
            var topPadding = visible.Y - viewport.Y + SnapY(contained ? 4 : 8);
            var expanded = SearchBackBounds(viewport, anchor, topPadding, back);
            var surface = contained ? expanded : new UiRect(
                Horizontal(anchor.X, expanded.X), Vertical(anchor.Y, expanded.Y),
                Horizontal(anchor.Width, expanded.Width), Vertical(anchor.Height, expanded.Height));

            var safeLeft = Math.Clamp(visible.X - viewport.X, 0, surface.Width);
            var safeRight = Math.Clamp(viewport.X + viewport.Width - visible.X - visible.Width, 0, surface.Width - safeLeft);
            // The desktop keyboard obstruction is reported in window coordinates even while the preview moves.
            var safeBottom = Math.Clamp(surface.Y + surface.Height - visible.Y - visible.Height, 0, surface.Height);
            var top = SnapY(topPadding * MathF.Min(progress, 1 - back.Progress));
            var availableWidth = surface.Width - safeLeft - safeRight;
            var columnWidth = contained ? MathF.Min(availableWidth, _sizeLimit) : availableWidth;
            var columnX = safeLeft + (availableWidth - columnWidth) * .5f;
            var padding = contained ? MathF.Min(SnapX(8), columnWidth * .5f) : 0;
            // The editor follows the spring's raw width and center while the surface stops at the viewport.
            // The overlay clips the editor where it temporarily crosses the window edge.
            var editorProgress = MathF.Max(0, _state.LayoutProgress);
            var headerOuterWidth = MathF.Max(0, SnapX(InterpolateSearch(anchor.Width,
                columnWidth + safeLeft + safeRight - 2 * padding, editorProgress)));
            var headerCenter = InterpolateSearch(anchor.X + anchor.Width * .5f, surface.X + surface.Width * .5f, editorProgress);
            var headerOuterX = SnapX(headerCenter - headerOuterWidth * .5f) - surface.X;
            var headerInset = MathF.Min(safeLeft, headerOuterWidth);
            var headerWidth = MathF.Max(0, headerOuterWidth - headerInset - safeRight);
            var headerY = Math.Clamp(Vertical(anchor.Y, expanded.Y) - surface.Y + top, 0, surface.Height);
            var bottomPadding = SnapY(8);
            _layout.SetPlacement(new(headerOuterX + headerInset, headerY, headerWidth, anchor.Height), columnX,
                columnWidth, gap: contained ? bottomPadding : Vertical(0, bottomPadding), bottom: safeBottom);
            return surface;

            float SnapX(float length) => snap ? RoundSearchPixel(length, scale.X) : length;
            float SnapY(float length) => snap ? RoundSearchPixel(length, scale.Y) : length;
            float Horizontal(float start, float end) => SnapX(InterpolateSearch(start, end, progress));
            float Vertical(float start, float end) => SnapY(InterpolateSearch(start, end, progress));
        }

        private static UiRect SearchBackBounds(UiRect viewport, UiRect anchor, float topPadding, UiDrawerBackPreview back)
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
            var y = MathF.Min(anchor.Y, viewport.Y + topPadding + vertical * maxY);
            return new(InterpolateSearch(viewport.X, MathF.Max(viewport.X, x), back.Progress),
                InterpolateSearch(viewport.Y, y, back.Progress),
                InterpolateSearch(viewport.Width, endWidth, back.Progress), InterpolateSearch(viewport.Height, endHeight, back.Progress));
        }

        internal override UiRoundedSurfaceStyle? GetSurfaceStyle(UiControlContext context, UiRect bounds)
        {
            var contained = _presentation == MaterialSearchPresentation.Contained;
            var (background, foreground) = SearchSurfaceColors(context, _surface, contained);
            if (context.Theme.ForcedColors is null)
            {
                ref readonly var colors = ref Material3Theme.Colors(context.Theme);
                background = ElevatedSurfaceColor(in colors, background, context.SurfaceTonalState);
            }
            var progress = _state.Progress;
            var back = _committedBack.Progress > 0 ? _committedBack : _liveBack;
            var fullScreenRadius = FullScreenSearchCollapsedRadius * MathF.Max(1 - progress, back.Progress);
            var scrimColor = _surface.ScrimColor ??
                (_presentation == MaterialSearchPresentation.DockedWithGap ? ScrimColor(context.Theme) : default);
            var scrim = Material3Theme.WithOpacity(scrimColor, progress);
            var shadow = context.Theme.ForcedColors.HasValue ? default : MaterialSurfaceShadow(_surface.ShadowElevation);
            UiRoundedSurfaceStyle frame = _presentation switch
            {
                MaterialSearchPresentation.Contained => new UiRoundedSurfaceStyle(Material3Theme.WithOpacity(background, progress), foreground,
                    fullScreenRadius, FadeShadow(shadow, progress), default, RoundBottomCorners: true),
                MaterialSearchPresentation.Docked => DockedStyle(new(background, foreground, 28,
                    shadow, default, RoundBottomCorners: true)),
                MaterialSearchPresentation.DockedWithGap => new(default, foreground, 0, shadow, scrim),
                _ => new(background, foreground, fullScreenRadius, shadow, scrim, RoundBottomCorners: true)
            };
            var collapsedShape = _window?.CollapsedShape ?? (FullScreen ? _surface.Shape : null);
            if (collapsedShape is not null)
                frame = progress < .5f ? collapsedShape.Apply(frame, context, bounds) : frame with { Radius = 0 };
            return frame;

            UiRoundedSurfaceStyle DockedStyle(UiRoundedSurfaceStyle style)
                => _surface.Shape?.Apply(style, context, bounds) ?? ApplyDockedSearchShape(style, context, bounds);
        }

        internal override (UiRect Bounds, UiRoundedSurfaceStyle? Style) ArrangeOverlayShadow(UiRect surface, UiRoundedSurfaceStyle? style)
        {
            if (_presentation != MaterialSearchPresentation.DockedWithGap || style is not { } paint)
                return (surface, style);
            var shadow = _state.ShowsSlidingResults && _separatedResults is { Width: > 0, Height: > 0 }
                ? paint.Shadow : default;
            var outline = _separatedResultsStyle ?? (paint with { Radius = 12 });
            return (_separatedResults, outline with { Shadow = shadow, RoundBottomCorners = true });
        }

        private UiRoundedSurfaceStyle? _separatedResultsStyle;

        internal override bool IsAdditionalDismissKey(UiKeyEvent key) => (FullScreen || DismissOnBack) && UiDrawerBackGesture.IsBackKey(key);
        internal override UiDrawerBackMotion? PredictiveBackMotion => FullScreen && DismissOnBack
            ? new(0, 0, 0, _window?.AllowMouseBackGesture ?? false, ArrangeLayout: true, AnimateLayout: !_reducedMotion) : null;
        internal override bool ShouldCloseOnBack()
        {
            if (!DismissOnBack)
                return false;
            _committedBack = _liveBack;
            return true;
        }
    }

    private sealed class ExpandedSearchLayout(UiWidget editor, UiWidget? close, UiScrollView results, Material3SearchBarState state,
        MaterialSearchPresentation presentation, Material3SearchSurfaceOptions surfaceOptions, Material3SearchOutline? collapsedShape)
        : UiArrangedChildrenWidget(close is null ? [editor, results] : [editor, close, results])
    {
        private (UiRect Header, float ResultsX, float ResultsWidth, float Gap, float Bottom, SearchHeaderSize? Sizes)? _placement;
        private UiPaintGroup? _resultsPaint;
        private UiVector2? _scrimPress;

        internal SearchHeaderSize MeasureHeader(UiControlContext context, float width, float height, bool stretch, bool fixedHeight = false)
        {
            var closeWidth = close is null ? 0 : MathF.Min(48, width / 3);
            var editorLimit = width - closeWidth;
            var inputSize = context.MeasureConstrained(editor, new(stretch ? editorLimit : 0, editorLimit, fixedHeight ? height : 0, height));
            if (!stretch)
                closeWidth = MathF.Min(closeWidth, inputSize.X / 2);
            var closeSize = close is null ? default : context.MeasureConstrained(close, new(closeWidth, closeWidth, 0, height));
            return new(inputSize, closeSize);
        }

        internal float MeasureResults(UiControlContext context, float width, float maximumHeight, bool joined)
        {
            var divider = joined ? MathF.Min(1, maximumHeight) : 0;
            if (maximumHeight <= divider)
                return divider;
            // ScrollView fills its viewport. Measure its content to size the results before allocating that viewport.
            var content = context.MeasureConstrained(results.Child, new(width, width, 0, float.PositiveInfinity));
            return MathF.Min(maximumHeight, content.Y + divider);
        }

        internal void SetPlacement(UiRect header, float resultsX, float resultsWidth, float gap, float bottom = 0,
            SearchHeaderSize? sizes = null)
        {
            var placement = (header, resultsX, resultsWidth, gap, bottom, sizes);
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
            var placement = _placement ?? (new UiRect(0, 0, width, height), 0, width, 0, 0, null);
            var header = placement.Header;
            var availableHeaderHeight = MathF.Min(header.Height, MathF.Max(0, height - header.Y));
            if (header.Width <= 0 || availableHeaderHeight <= 0)
            {
                bounds.Clear();
                return new(width, height);
            }
            var (editorSize, closeSize) = placement.Sizes ??
                MeasureHeader(context, header.Width, availableHeaderHeight, stretch: true, fixedHeight: true);
            var headerHeight = placement.Sizes.HasValue ? availableHeaderHeight : MathF.Max(editorSize.Y, closeSize.Y);
            bounds[0] = new(header.X + (context.RightToLeft ? 0 : closeSize.X), header.Y + (headerHeight - editorSize.Y) * .5f, editorSize.X, editorSize.Y);
            if (close is not null)
                bounds[1] = new(header.X + (context.RightToLeft ? editorSize.X : 0), header.Y + (headerHeight - closeSize.Y) * .5f, closeSize.X, closeSize.Y);
            var bodyY = header.Y + headerHeight + placement.Gap;
            var bodyEnd = height - placement.Bottom;
            bounds[^1] = new(placement.ResultsX, bodyY, placement.ResultsWidth, MathF.Max(0, bodyEnd - bodyY));
            return new(width, height);
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var input = Offset(layout[0], root);
            var back = close is null ? default : Offset(layout[1], root);
            var resultBounds = Offset(layout[^1], root);
            var context = new UiControlContext(ui);
            var gapped = presentation == MaterialSearchPresentation.DockedWithGap;
            if (gapped && _placement is { } placement)
            {
                var header = Offset(placement.Header, root);
                var pill = Style(context, header, 28, resultsPanel: false);
                pill.Paint(context, header);
                ui.RenderMaskedLayoutChild(editor, input, header, pill);
                if (close is not null)
                    ui.RenderMaskedLayoutChild(close, back, header, pill);
            }
            else
            {
                if (input.Width > 0 && input.Height > 0)
                {
                    if (presentation is MaterialSearchPresentation.FullScreen or MaterialSearchPresentation.Contained)
                    {
                        var outline = collapsedShape ?? surfaceOptions.Shape;
                        var radius = MathF.Min(input.Width, input.Height) / 2;
                        var contained = presentation == MaterialSearchPresentation.Contained;
                        var fill = contained ? SearchEditorFrame.Fill(context.Theme) : default;
                        var mask = new UiRoundedSurfaceStyle(fill, default, radius, default, default, RoundBottomCorners: true);
                        mask = outline?.Apply(mask, context, input) ?? mask;
                        if (contained)
                            mask.Paint(context, input);
                        ui.RenderMaskedLayoutChild(editor, input, input, mask);
                    }
                    else
                        ui.RenderParentDataChild(editor, null, input, root);
                }
                if (close is not null && back.Width > 0 && back.Height > 0)
                    ui.RenderParentDataChild(close, null, back, root);
            }
            using var focus = state.BeginResultsFocus(ui, input);
            if (resultBounds.Width > 0 && resultBounds.Height > 0 &&
                (!gapped || state.ShowsSlidingResults))
            {
                UiRoundedSurfaceStyle? panel = null;
                if (gapped)
                {
                    // The panel is the backdrop for the sliding, fading results.
                    panel = Style(context, resultBounds, 12, resultsPanel: true);
                    panel.Value.Paint(context, resultBounds);
                }
                var opacity = presentation switch
                {
                    MaterialSearchPresentation.Contained or MaterialSearchPresentation.DockedWithGap => state.ContentOpacity,
                    MaterialSearchPresentation.FullScreen => state.Progress,
                    _ => 1
                };
                if (opacity >= 1 || !ui.IsPresentationPass && opacity > 0)
                    RenderResults(ui, resultBounds, panel);
                else if (opacity > 0)
                    ui.PaintInteractiveContent(_resultsPaint ??= new(), resultBounds, opacity,
                        (Owner: this, Ui: ui, Bounds: resultBounds, Panel: panel),
                        static args => args.Owner.RenderResults(args.Ui, args.Bounds, args.Panel));
            }
            state.ApplyResultsFocus(ui, focus);
            if (HasDockedScrim(presentation, surfaceOptions) && !state.IsClosing &&
                ui.TakeUnclaimedTap("##searchScrim", root, ref _scrimPress))
                state.Collapse();
        }

        private void RenderResults(UiImmediateContext ui, UiRect bounds, UiRoundedSurfaceStyle? panel)
        {
            var context = new UiControlContext(ui);
            if (panel is not { } surface)
            {
                if (presentation is MaterialSearchPresentation.FullScreen or MaterialSearchPresentation.Docked)
                {
                    var height = MathF.Min(1, bounds.Height);
                    var divider = bounds with { Height = height };
                    var theme = ui.GetStyle();
                    var color = theme.ForcedColors?.CanvasText ?? surfaceOptions.DividerColor ?? Material3Theme.Colors(theme).Outline;
                    new UiControlContext(ui).Frame(divider, color, default, 0, 0);
                    bounds = bounds with { Y = bounds.Y + height, Height = bounds.Height - height };
                    if (bounds.Height <= 0)
                        return;
                }
                if (presentation == MaterialSearchPresentation.Docked)
                    bounds = VisibleResultViewport(bounds, context.ClipRect);
                if (bounds.Height > 0)
                    ui.RenderClippedLayoutChild(results, bounds, bounds);
                return;
            }
            var offset = state.ResultSlideOffset;
            var viewport = VisibleResultViewport(bounds, context.ClipRect);
            if (viewport.Height <= 0)
                return;
            ui.PushStyleColor(UiStyleColor.Text, surface.Foreground);
            try { ui.RenderMaskedLayoutChild(results, viewport with { Y = viewport.Y + offset }, bounds, surface); }
            finally { ui.PopStyleColor(); }
        }

        private static UiRect VisibleResultViewport(UiRect bounds, UiRect clip)
        {
            var top = MathF.Max(bounds.Y, clip.Y);
            var bottom = MathF.Min(bounds.Y + bounds.Height, clip.Y + clip.Height);
            return bounds with { Y = top, Height = MathF.Max(0, bottom - top) };
        }

        private UiRoundedSurfaceStyle Style(UiControlContext context, UiRect bounds, float radius, bool resultsPanel)
        {
            // The separate panels use background fills. The overlay still provides tonal elevation to nested surfaces.
            var (fill, ink) = SearchSurfaceColors(context, surfaceOptions, contained: false, resultsPanel);
            var style = new UiRoundedSurfaceStyle(fill, ink, radius, default, default, RoundBottomCorners: true);
            var outline = resultsPanel ? surfaceOptions.ResultsShape : surfaceOptions.Shape;
            return outline?.Apply(style, context, bounds) ?? (resultsPanel ? style : ApplyDockedSearchShape(style, context, bounds));
        }

        private static UiRect Offset(UiRect rect, UiRect root) => rect with { X = rect.X + root.X, Y = rect.Y + root.Y };

        protected override void OnDispose()
        {
            _resultsPaint?.Dispose();
            base.OnDispose();
        }
    }

    private readonly record struct SearchHeaderSize(UiVector2 Input, UiVector2 Close);

    private static (UiColor Fill, UiColor Ink) SearchSurfaceColors(UiControlContext context,
        Material3SearchSurfaceOptions options, bool contained, bool resultsPanel = false)
    {
        var theme = context.Theme;
        if (theme.ForcedColors is { } forced)
            return (forced.Canvas, forced.CanvasText);
        ref readonly var colors = ref Material3Theme.Colors(theme);
        var container = (resultsPanel ? options.ResultsContainerColor : null) ?? options.ContainerColor ??
            (contained ? colors.SurfaceContainerLow : colors.SurfaceContainerHigh) ?? colors.SurfaceContainer;
        return (container,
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
