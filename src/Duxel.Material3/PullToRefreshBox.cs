using Duxel.Core;

namespace Duxel.Material3;

public enum Material3RefreshIndicatorStyle { Circular, Expressive }

/// <summary>Overrides the refresh indicator's surface and travel. IndicatorColor applies to the built-in marks.</summary>
[UiDslOptions]
public sealed record Material3RefreshIndicatorOptions(float? Elevation = null, float? MaxDistance = null,
    UiColor? ContainerColor = null, UiColor? IndicatorColor = null, Material3SurfacePolygon? Shape = null)
{
    /// <summary>Overrides the natural width of the built-in or caller-supplied indicator.</summary>
    [UiDslOptions] public float? Width { get; init; }
    /// <summary>Overrides the natural height of the built-in or caller-supplied indicator.</summary>
    [UiDslOptions] public float? Height { get; init; }
}

public static partial class Material
{
    private const float DefaultRefreshThreshold = 80;
    private const float DefaultRefreshTravel = 80;
    private const float CircularRefreshSize = 40;

    /// <summary>Pans scrollable content and uses the unconsumed downward pull at the top to request a refresh.</summary>
    public static UiWidget PullToRefreshBox(UiWidget content, UiBinding<bool> isRefreshing, Action onRefresh, string label,
        float height = 240, float width = 0, bool enabled = true, float threshold = DefaultRefreshThreshold, UiWidget? indicator = null,
        bool reducedMotion = false, UiBinding<float>? distanceFraction = null, string? keyHint = null,
        Material3RefreshIndicatorStyle indicatorStyle = Material3RefreshIndicatorStyle.Circular)
        => PullToRefreshBox(content, isRefreshing, onRefresh, label, false, height, width, enabled, threshold,
            indicator, reducedMotion, distanceFraction, keyHint, indicatorStyle);

    /// <summary>Optionally lets content with its own vertical viewport manage its layout and scrolling.</summary>
    public static UiWidget PullToRefreshBox(UiWidget content, UiBinding<bool> isRefreshing, Action onRefresh, string label,
        bool contentHandlesScroll, float height = 240, float width = 0, bool enabled = true, float threshold = DefaultRefreshThreshold,
        UiWidget? indicator = null, bool reducedMotion = false, UiBinding<float>? distanceFraction = null,
        string? keyHint = null, Material3RefreshIndicatorStyle indicatorStyle = Material3RefreshIndicatorStyle.Circular)
        => CreateRefreshViewport(content, isRefreshing, onRefresh, label, contentHandlesScroll, height, width,
            enabled, threshold, indicator, reducedMotion, distanceFraction, keyHint, indicatorStyle, null);

    /// <summary>Configures the built-in indicator or provides a clipped surface for custom indicator content.</summary>
    public static UiWidget PullToRefreshBox(UiWidget content, UiBinding<bool> isRefreshing, Action onRefresh, string label,
        Material3RefreshIndicatorOptions indicatorOptions, bool contentHandlesScroll = false, float height = 240,
        float width = 0, bool enabled = true, float threshold = DefaultRefreshThreshold, UiWidget? indicator = null,
        bool reducedMotion = false, UiBinding<float>? distanceFraction = null, string? keyHint = null,
        Material3RefreshIndicatorStyle indicatorStyle = Material3RefreshIndicatorStyle.Circular)
    {
        ArgumentNullException.ThrowIfNull(indicatorOptions);
        if (indicatorOptions.Elevation is { } elevation && !ValidSurfaceDimension(elevation) ||
            indicatorOptions.MaxDistance is { } travel && !ValidSurfaceDimension(travel) ||
            indicatorOptions.Width is { } indicatorWidth && (!ValidSurfaceDimension(indicatorWidth) || indicatorWidth == 0) ||
            indicatorOptions.Height is { } indicatorHeight && (!ValidSurfaceDimension(indicatorHeight) || indicatorHeight == 0))
            throw new ArgumentOutOfRangeException(nameof(indicatorOptions),
                "Elevation and travel must be finite and nonnegative. Indicator dimensions must be finite and positive.");
        return CreateRefreshViewport(content, isRefreshing, onRefresh, label, contentHandlesScroll, height, width,
            enabled, threshold, indicator, reducedMotion, distanceFraction, keyHint, indicatorStyle, indicatorOptions);
    }

    private static UiWidget CreateRefreshViewport(UiWidget content, UiBinding<bool> isRefreshing, Action onRefresh,
        string label, bool contentHandlesScroll, float height, float width, bool enabled, float threshold,
        UiWidget? indicator, bool reducedMotion, UiBinding<float>? distanceFraction, string? keyHint,
        Material3RefreshIndicatorStyle indicatorStyle, Material3RefreshIndicatorOptions? indicatorOptions)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(isRefreshing);
        ArgumentNullException.ThrowIfNull(onRefresh);
        if (!float.IsFinite(height) || height <= 0 || !float.IsFinite(width) || width < 0)
            throw new ArgumentOutOfRangeException(nameof(height));
        if (!float.IsFinite(threshold) || threshold <= 0)
            throw new ArgumentOutOfRangeException(nameof(threshold));
        if (!Enum.IsDefined(indicatorStyle))
            throw new ArgumentOutOfRangeException(nameof(indicatorStyle));
        var scroll = contentHandlesScroll || content is IUiVerticalScrollNode ? content : Dux.ScrollView(content);
        return new RefreshViewport(label, scroll, isRefreshing, onRefresh,
            width, height, enabled, threshold, indicator, reducedMotion, distanceFraction, keyHint, indicatorStyle, indicatorOptions);
    }

    private sealed class RefreshViewport(string label, UiWidget scroll, UiBinding<bool> refreshing, Action refresh,
        float width, float height, bool enabled, float threshold, UiWidget? indicator, bool reducedMotion,
        UiBinding<float>? distance, string? hint, Material3RefreshIndicatorStyle style, Material3RefreshIndicatorOptions? appearance)
        : UiDragViewport(label, indicator is null ? [scroll] : [scroll, indicator], horizontal: false),
            IUiVerticalScrollNode, IUiNestedScrollConnection
    {
        private const float PullMultiplier = .5f;
        private const float PositionSpringStiffness = 1500;
        private const float MinimumArrowOpacity = .3f;
        private readonly string _indicatorId = label + "##refresh-progress";
        private readonly UiBoxShadowOptions _shadowStyle = MaterialSurfaceShadow(
            appearance?.Elevation ?? (style == Material3RefreshIndicatorStyle.Circular ? 3 : 0));
        private readonly UiPolygon? _shape = appearance?.Shape?.Outline;
        private readonly UiVerticalScrollRoute _route = new(allowsIndependentDrag: true);
        private UiBoxShadow? _shadow;
        private UiVerticalScrollFling _fling;
        private MaterialEffectsSpring _position, _indicatorFade, _arrowOpacity;
        private float _pulled, _displayed;
        private float? _releasedPosition;
        private double _spinnerStart;
        private bool _dragging, _motionReduced, _positionAnimating, _showingSpinner;

        // The content can still pan while refresh is disabled or in progress.
        protected override bool DragEnabled => true;
        protected override bool KeyboardEnabled => enabled;
        protected override bool Busy => refreshing.Value;
        protected override string? KeyHint => hint;
        protected override void OnDragPointerPressed() => _fling = default;

        IUiVerticalScrollNode? IUiVerticalScrollNode.ScrollParent { get; set; }
        IUiNestedScrollConnection IUiVerticalScrollNode.ScrollConnection => this;
        bool IUiVerticalScrollNode.ScrollEnabled => !IsDisposed;
        double IUiVerticalScrollNode.ScrollRange => 0;
        double IUiVerticalScrollNode.ScrollOffset { get => 0; set { } }

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var availableWidth = context.LayoutConstraints.MaxWidth;
            return context.ConstrainToLayout(new(width > 0 ? width : float.IsFinite(availableWidth) ? availableWidth : 420, height));
        }

        protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft)
        {
            if (drag.Phase != UiDragPhase.Cancelled && drag.Delta != 0)
                _route.Scroll(-drag.Delta);
            if (drag.Phase is UiDragPhase.Released or UiDragPhase.Cancelled)
                _fling = _route.FinishDrag(drag.Phase, -drag.Velocity, _motionReduced);
        }

        double IUiNestedScrollConnection.OnPreScroll(UiScrollAxis axis, UiNestedScrollSource source, double available)
            => source == UiNestedScrollSource.Drag && available > 0 ? ConsumePull(available) : 0;

        double IUiNestedScrollConnection.OnPostScroll(UiScrollAxis axis, UiNestedScrollSource source, double consumed, double available)
            => source == UiNestedScrollSource.Drag && available < 0 ? ConsumePull(available) : 0;

        double IUiNestedScrollConnection.OnPreFling(UiScrollAxis axis, double availableVelocity)
            => _motionReduced || _pulled > 0 && availableVelocity < 0 ? availableVelocity : 0;

        private double ConsumePull(double available)
        {
            if (!enabled || refreshing.Value || _positionAnimating)
                return 0;
            var previous = _pulled;
            _pulled = (float)Math.Clamp(previous - available, 0, float.MaxValue);
            var used = (double)previous - _pulled;
            if (used != 0)
            {
                _dragging = true;
                RequestFrame();
            }
            return used;
        }

        void IUiVerticalScrollNode.OnScrollDragEnded(bool cancelled)
        {
            if (!_dragging)
                return;
            _dragging = false;
            var pull = _pulled;
            _pulled = 0;
            if (pull > 0)
                _releasedPosition = PullFraction(pull);
            RequestFrame();
            if (!cancelled && enabled && !refreshing.Value && pull * PullMultiplier > threshold)
                refresh();
        }

        protected override void OnDispose()
        {
            _route.Clear();
            _shadow?.Dispose();
        }

        protected override void OnKeyboard(UiImmediateContext ui, UiRect bounds, bool rightToLeft)
        {
            if (enabled && !refreshing.Value && !_dragging && ui.GetKeyModifiers() == KeyModifiers.None &&
                ui.IsKeyPressed(UiKey.Enter, repeat: false))
                refresh();
        }

        protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
        {
            _motionReduced = reducedMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
            if (_fling.IsActive)
                _fling.Advance(ui, _route, _motionReduced, out _);
            using (_route.Track(ui, bounds, acceptsPress: true))
            using (ui.BeginVerticalNesting(this, bounds, null, press: false, enabled: ui.CanContinueViewportDrag))
                RenderChild(ui, 0, bounds, bounds);

            var busy = refreshing.Value;
            UpdatePosition(ui, busy);
            if (distance is not null && distance.Value != _displayed)
                distance.Value = _displayed;

            if (_displayed <= 0 && !busy)
            {
                _showingSpinner = false;
                if (indicator is null)
                {
                    var now = ui.GetTime();
                    var spring = Material3Theme.Spring(context.Theme, Material3SpringRole.DefaultEffects);
                    _indicatorFade.Reset(0, now, spring);
                    _arrowOpacity.Reset(MinimumArrowOpacity, now, spring);
                }
                return;
            }
            var naturalSize = indicator is null && style == Material3RefreshIndicatorStyle.Expressive
                ? LoadingContainerSize : CircularRefreshSize;
            var indicatorWidth = MathF.Min(appearance?.Width ?? naturalSize, bounds.Width);
            var indicatorHeight = appearance?.Height ?? MathF.Min(naturalSize, bounds.Width);
            if (indicatorWidth <= 0 || indicatorHeight <= 0)
                return;
            var y = bounds.Y + _displayed * (appearance?.MaxDistance ?? DefaultRefreshTravel) - indicatorHeight;
            var surface = new UiRect(bounds.X + (bounds.Width - indicatorWidth) / 2, y, indicatorWidth, indicatorHeight);
            var radius = MathF.Min(indicatorWidth, indicatorHeight) / 2;
            var forced = context.Theme.ForcedColors;
            if ((indicator is null || appearance is not null) && _shadowStyle != default && !forced.HasValue)
                context.BoxShadowFittingBudget(_shadow ??= new(_shadowStyle), surface, _shape is null ? radius : 0, _shape);
            using var silhouette = _shape is not null ? context.PolygonClip(surface, _shape)
                : indicator is not null && appearance is not null ? context.RoundedClip(surface, radius) : default;
            if (indicator is not null)
            {
                if (appearance?.ContainerColor is { } fill)
                    context.Frame(surface, forced?.Canvas ?? fill, default, 0, 0);
                RenderChild(ui, 1, surface, bounds, blockPointer: true);
                return;
            }
            ui.PublishProgressAccessibility(_indicatorId, surface, new(busy ? null : MathF.Min(1, _displayed)));
            if (busy && !_showingSpinner)
                _spinnerStart = ui.GetTime();
            _showingSpinner = busy;
            var effects = Material3Theme.Spring(context.Theme, Material3SpringRole.DefaultEffects);
            var spinnerOpacity = Math.Clamp(_indicatorFade.Update(ui, busy ? 1 : 0, _motionReduced, effects), 0, 1);
            var elapsed = ui.GetTime() - _spinnerStart;
            if (style == Material3RefreshIndicatorStyle.Expressive)
            {
                var ink = PaintLoadingContainer(context, surface, appearance?.IndicatorColor, appearance?.ContainerColor,
                    circular: _shape is null);
                if (spinnerOpacity < 1)
                    PaintLoadingMark(context, surface, Material3Theme.WithOpacity(ink, 1 - spinnerOpacity),
                        MathF.Min(1, _displayed), 0, _motionReduced, MathF.Max(0, _displayed - 1));
                if (spinnerOpacity > 0)
                    PaintLoadingMark(context, surface, Material3Theme.WithOpacity(ink, spinnerOpacity),
                        null, elapsed, _motionReduced);
            }
            else
            {
                var arrowOpacity = spinnerOpacity < 1
                    ? Math.Clamp(_arrowOpacity.Update(ui, _displayed >= 1 ? 1 : MinimumArrowOpacity, _motionReduced, effects), 0, 1)
                    : 0;
                PaintIndicator(context, surface, _displayed, arrowOpacity * (1 - spinnerOpacity), spinnerOpacity, elapsed,
                    _motionReduced, appearance?.ContainerColor, appearance?.IndicatorColor, _shape);
            }
        }

        private float PullFraction(float pull)
        {
            var adjusted = pull * PullMultiplier / threshold;
            return MathF.Min(adjusted, 1) + PullTension(adjusted);
        }

        private void UpdatePosition(UiImmediateContext ui, bool busy)
        {
            var time = ui.GetTime();
            if (!enabled || busy)
                _pulled = 0;
            if (_releasedPosition is { } start)
            {
                _position.Reset(start, time, stiffness: PositionSpringStiffness);
                _releasedPosition = null;
            }
            if (_dragging && !_positionAnimating && enabled && !busy)
            {
                _displayed = PullFraction(_pulled);
                _position.Reset(_displayed, time, stiffness: PositionSpringStiffness);
            }
            else
            {
                _displayed = _position.Advance(time, busy ? 1 : 0, _motionReduced, 1, PositionSpringStiffness, .01, .625);
            }
            _positionAnimating = !_position.Settled;
            if (_positionAnimating)
                ui.RequestFrameAt(time + 1d / 60);
        }
    }

    private static float PullTension(float fraction)
    {
        var overshoot = Math.Clamp(fraction - 1, 0, 2);
        return overshoot * (1 - overshoot / 4);
    }

    private static void PaintIndicator(UiControlContext context, UiRect bounds, float distance, float arrowOpacity,
        float spinnerOpacity, double spinnerTime, bool reducedMotion, UiColor? fill, UiColor? color, UiPolygon? shape)
    {
        if (bounds.Width <= 0)
            return;
        var colors = Material3Theme.Colors(context.Theme);
        var forced = context.Theme.ForcedColors;
        var center = new UiVector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var radius = MathF.Min(bounds.Width, bounds.Height) / 2;
        context.Frame(bounds, forced?.Canvas ?? fill ?? colors.SurfaceContainerHigh ?? colors.SurfaceContainer,
            forced?.CanvasText ?? default, shape is null ? radius : 0, forced.HasValue && shape is null ? 1 : 0);
        if (shape is not null && forced is { } contrast)
        {
            using var border = context.PolygonStrokeClip(bounds, shape, 1);
            context.Frame(bounds, contrast.CanvasText, default, 0, 0);
        }
        var ink = forced?.Highlight ?? color ?? colors.OnSurfaceVariant ?? colors.OnSurface;
        if (arrowOpacity > 0 && radius >= 8)
            PaintPullArrow(context, center, distance, Material3Theme.WithOpacity(ink, arrowOpacity));
        if (spinnerOpacity > 0 && radius > 3.5f)
        {
            if (!reducedMotion)
                context.RequestAnimation(bounds);
            PaintRefreshSpinner(context, center, MathF.Min(8, radius),
                Material3Theme.WithOpacity(ink, spinnerOpacity), reducedMotion ? 0 : spinnerTime);
        }
    }

    private static void PaintPullArrow(UiControlContext context, UiVector2 center, float distance, UiColor ink)
    {
        var scale = MathF.Max(MathF.Min(1, distance) - .4f, 0) * 5 / 3;
        if (scale <= 0)
            return;
        var rotation = (-.25f + .4f * scale + PullTension(distance)) * .5f;
        var start = (rotation + rotation / 360) * MathF.Tau + MathF.PI / 2;
        var sweep = scale * .8f * MathF.Tau;
        const float outerRadius = 8, stroke = 2.5f;
        context.AnnularSector(center, outerRadius, stroke, start, sweep, ink, ink);
        var angle = start + sweep - stroke * (MathF.PI / 180);
        var (sin, cos) = MathF.SinCos(angle);
        var radial = new UiVector2(sin, -cos);
        var tangent = new UiVector2(cos, sin);
        var foot = new UiVector2(center.X + radial.X * (outerRadius - stroke / 2) - tangent.X * stroke,
            center.Y + radial.Y * (outerRadius - stroke / 2) - tangent.Y * stroke);
        var tip = new UiVector2(foot.X + tangent.X * 5 * scale, foot.Y + tangent.Y * 5 * scale);
        var halfWidth = 5 * scale;
        context.Line(new(foot.X - radial.X * halfWidth, foot.Y - radial.Y * halfWidth), tip, ink, stroke);
        context.Line(tip, new(foot.X + radial.X * halfWidth, foot.Y + radial.Y * halfWidth), ink, stroke);
    }

    private static readonly UiCubicBezier RefreshSpinnerEasing = new(.2, 0, 0, 1);

    private static void PaintRefreshSpinner(UiControlContext context, UiVector2 center, float radius, UiColor color, double elapsed)
    {
        var cycle = Math.Max(0, elapsed) % 6;
        var turn = Math.Floor(cycle / 1.5);
        var additional = (turn + Math.Min((cycle - turn * 1.5) / .3, 1)) / 4;
        var arc = cycle < 3 ? .1 + .77 * cycle / 3 : .87 - .77 * RefreshSpinnerEasing.Evaluate((cycle - 3) / 3);
        var start = (float)((cycle / 2 + additional + .25) * Math.Tau);
        var sweep = (float)(arc * Math.Tau);
        var stroke = MathF.Min(2.5f, radius);
        context.AnnularSector(center, radius, stroke, start, sweep, color, color);
        var middle = radius - stroke / 2;
        PaintCap(start);
        PaintCap(start + sweep);

        void PaintCap(float angle)
        {
            var (sin, cos) = MathF.SinCos(angle);
            context.Circle(new(center.X + middle * sin, center.Y - middle * cos), stroke / 2, color);
        }
    }
}
