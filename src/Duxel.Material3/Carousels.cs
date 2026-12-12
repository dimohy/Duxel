using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Chooses how a released carousel drag continues and comes to rest.</summary>
public enum Material3CarouselFlingMode { Default, SingleAdvance, MultiBrowse, NoSnap }

/// <summary>Carousel padding in reading order, with independent vertical sides.</summary>
[UiDslOptions]
public readonly record struct Material3CarouselPadding(float Start = 0, float Top = 0, float End = 0, float Bottom = 0)
{
    internal void Validate()
    {
        ValidateSide(Start, nameof(Start));
        ValidateSide(Top, nameof(Top));
        ValidateSide(End, nameof(End));
        ValidateSide(Bottom, nameof(Bottom));

        static void ValidateSide(float value, string name)
        {
            if (!float.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(name);
        }
    }
}

public static partial class Material
{
    /// <summary>Applies an outline and optional border to this item as its visible carousel bounds change.</summary>
    public static UiWidget CarouselItem(UiWidget content, float? cornerRadius = null, Material3SurfaceBorder? border = null,
        Material3SurfacePolygon? polygon = null, Material3SurfaceCorners? corners = null)
        => CreateCarouselItem(content, cornerRadius, border, polygon, corners, parallax: false, axis: null);

    /// <summary>Clips and translates an item at the edge of its scrolling viewport.</summary>
    public static UiWidget CarouselParallaxScrollEffect(UiWidget content, UiScrollAxis? axis = null, float? cornerRadius = null,
        Material3SurfaceBorder? border = null, Material3SurfacePolygon? polygon = null, Material3SurfaceCorners? corners = null)
    {
        if (axis is not (null or UiScrollAxis.Horizontal or UiScrollAxis.Vertical))
            throw new ArgumentOutOfRangeException(nameof(axis));
        return CreateCarouselItem(content, cornerRadius, border, polygon, corners, parallax: true, axis: axis);
    }

    private static UiWidget CreateCarouselItem(UiWidget content, float? cornerRadius, Material3SurfaceBorder? border,
        Material3SurfacePolygon? polygon, Material3SurfaceCorners? corners, bool parallax, UiScrollAxis? axis)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (cornerRadius is { } radius && !ValidSurfaceDimension(radius))
            throw new ArgumentOutOfRangeException(nameof(cornerRadius));
        if (border is { } stroke && !ValidSurfaceDimension(stroke.Width))
            throw new ArgumentOutOfRangeException(nameof(border));
        if (polygon is not null && corners is not null || cornerRadius.HasValue && (polygon is not null || corners is not null))
            throw new ArgumentException("Specify one carousel item outline.");
        corners?.Validate();
        return new MaskedCarouselItem(content, cornerRadius ?? 24, border, polygon, corners, parallax, axis);
    }

    private sealed class MaskedCarouselItem(UiWidget content, float radius, Material3SurfaceBorder? border,
        Material3SurfacePolygon? polygon, Material3SurfaceCorners? corners, bool parallax, UiScrollAxis? axis)
        : UiSingleChildBox<UiPaddingLayout, UiEdgeInsets, UiPlainContainerPresentation>(content, default)
    {
        protected override void RenderControl(UiImmediateContext ui)
        {
            if (!parallax)
            {
                base.RenderControl(ui);
                return;
            }

            var context = new UiControlContext(ui);
            var layout = GetLayout(context, render: true);
            var origin = ui.AllocateLayoutBox(layout.Size);
            var item = layout.Child with { X = origin.X + layout.Child.X, Y = origin.Y + layout.Child.Y };
            var mask = item;
            if (ui.CurrentScrollContentViewport is { } viewport)
            {
                var direction = axis ?? viewport.Axis;
                if (direction != UiScrollAxis.Both && (direction == viewport.Axis || viewport.Axis == UiScrollAxis.Both))
                    (mask, item) = MaterialCarouselParallax.Resolve(item, viewport.Bounds, direction == UiScrollAxis.Horizontal);
            }
            if (Child is { } child && mask is { Width: > 0, Height: > 0 })
                ui.RenderMaskedLayoutChild(child, item, mask, ResolveMask(context.Theme, mask, context.RightToLeft));
            ui.FinishLayoutBox(origin, layout.Size);
        }

        internal UiRoundedSurfaceStyle ResolveMask(UiTheme theme, UiRect bounds, bool rightToLeft)
        {
            var resolved = corners?.Resolve(new(bounds.Width, bounds.Height), rightToLeft);
            return new(default, default, resolved is { Uniform: true } uniform ? uniform.TopLeft : radius,
                default, default, RoundBottomCorners: true,
                BorderColor: border is null ? default : border.Color ?? Material3Theme.Colors(theme).Outline,
                BorderWidth: border?.Width ?? 0, Polygon: polygon?.ForDirection(rightToLeft),
                Corners: resolved is { Uniform: false } ? resolved : null);
        }
    }

    /// <summary>Centers the focal items between masked previews when the viewport has room.</summary>
    public static UiWidget HorizontalCenteredHeroCarousel(string label, UiBinding<int> selected, UiWidget[] items,
        float preferredItemWidth = 0, float width = 0, float height = 160, float itemSpacing = 0,
        float minSmallItemWidth = 40, float maxSmallItemWidth = 56, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false)
        => HorizontalCenteredHeroCarousel(label, selected, items, directionalPadding: null, preferredItemWidth, width, height,
            itemSpacing, minSmallItemWidth, maxSmallItemWidth, contentPadding, userScrollEnabled, reducedMotion);

    public static UiWidget HorizontalCenteredHeroCarousel(string label, UiBinding<int> selected, UiWidget[] items,
        Material3CarouselPadding? directionalPadding, float preferredItemWidth = 0, float width = 0, float height = 160,
        float itemSpacing = 0, float minSmallItemWidth = 40, float maxSmallItemWidth = 56, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false)
        => new Carousel(label, selected, items, width, height, new(CarouselKind.Hero, preferredItemWidth,
            itemSpacing, minSmallItemWidth, maxSmallItemWidth, contentPadding, DirectionalPadding: directionalPadding), userScrollEnabled, reducedMotion);

    public static UiWidget HorizontalCenteredHeroCarousel(string label, Material3CarouselState state, UiWidget[] items,
        float preferredItemWidth = 0, float width = 0, float height = 160, float itemSpacing = 0,
        float minSmallItemWidth = 40, float maxSmallItemWidth = 56, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false, Material3CarouselFlingMode flingMode = Material3CarouselFlingMode.Default,
        Material3CarouselPadding? directionalPadding = null, Material3CarouselMotionOptions? motion = null)
        => CreateStatefulCarousel(label, state, items, width, height, new(CarouselKind.Hero, preferredItemWidth,
            itemSpacing, minSmallItemWidth, maxSmallItemWidth, contentPadding, flingMode, directionalPadding, motion), userScrollEnabled, reducedMotion);

    /// <summary>Fits multiple large and progressively masked items across the available width.</summary>
    public static UiWidget HorizontalMultiBrowseCarousel(string label, UiBinding<int> selected, UiWidget[] items,
        float preferredItemWidth, float width = 0, float height = 160, float itemSpacing = 0,
        float minSmallItemWidth = 40, float maxSmallItemWidth = 56, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false)
        => HorizontalMultiBrowseCarousel(label, selected, items, preferredItemWidth, directionalPadding: null, width, height,
            itemSpacing, minSmallItemWidth, maxSmallItemWidth, contentPadding, userScrollEnabled, reducedMotion);

    public static UiWidget HorizontalMultiBrowseCarousel(string label, UiBinding<int> selected, UiWidget[] items,
        float preferredItemWidth, Material3CarouselPadding? directionalPadding, float width = 0, float height = 160, float itemSpacing = 0,
        float minSmallItemWidth = 40, float maxSmallItemWidth = 56, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false)
        => new Carousel(label, selected, items, width, height, new(CarouselKind.MultiBrowse, preferredItemWidth,
            itemSpacing, minSmallItemWidth, maxSmallItemWidth, contentPadding, DirectionalPadding: directionalPadding), userScrollEnabled, reducedMotion);

    public static UiWidget HorizontalMultiBrowseCarousel(string label, Material3CarouselState state, UiWidget[] items,
        float preferredItemWidth, float width = 0, float height = 160, float itemSpacing = 0,
        float minSmallItemWidth = 40, float maxSmallItemWidth = 56, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false, Material3CarouselFlingMode flingMode = Material3CarouselFlingMode.Default,
        Material3CarouselPadding? directionalPadding = null, Material3CarouselMotionOptions? motion = null)
        => CreateStatefulCarousel(label, state, items, width, height, new(CarouselKind.MultiBrowse, preferredItemWidth,
            itemSpacing, minSmallItemWidth, maxSmallItemWidth, contentPadding, flingMode, directionalPadding, motion), userScrollEnabled, reducedMotion);

    /// <summary>Uses a fixed focal width and allows free scrolling with a masked item at the viewport edge.</summary>
    public static UiWidget HorizontalUncontainedCarousel(string label, UiBinding<int> selected, UiWidget[] items,
        float itemWidth, float width = 0, float height = 160, float itemSpacing = 0, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false)
        => HorizontalUncontainedCarousel(label, selected, items, itemWidth, directionalPadding: null, width, height, itemSpacing,
            contentPadding, userScrollEnabled, reducedMotion);

    public static UiWidget HorizontalUncontainedCarousel(string label, UiBinding<int> selected, UiWidget[] items,
        float itemWidth, Material3CarouselPadding? directionalPadding, float width = 0, float height = 160, float itemSpacing = 0,
        float contentPadding = 0, bool userScrollEnabled = true, bool reducedMotion = false)
        => new Carousel(label, selected, items, width, height, new(CarouselKind.Uncontained, itemWidth,
            itemSpacing, 0, 0, contentPadding, DirectionalPadding: directionalPadding), userScrollEnabled, reducedMotion);

    public static UiWidget HorizontalUncontainedCarousel(string label, Material3CarouselState state, UiWidget[] items,
        float itemWidth, float width = 0, float height = 160, float itemSpacing = 0, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false, Material3CarouselFlingMode flingMode = Material3CarouselFlingMode.Default,
        Material3CarouselPadding? directionalPadding = null, Material3CarouselMotionOptions? motion = null)
        => CreateStatefulCarousel(label, state, items, width, height, new(CarouselKind.Uncontained, itemWidth,
            itemSpacing, 0, 0, contentPadding, flingMode, directionalPadding, motion), userScrollEnabled, reducedMotion);

    private static UiWidget CreateStatefulCarousel(string label, Material3CarouselState state, UiWidget[] items,
        float width, float height, CarouselSettings settings, bool enabled, bool reducedMotion)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.EnsureAvailable();
        return new Carousel(label, state.Selection, items, width, height, settings, enabled, reducedMotion, state);
    }

    private enum CarouselKind { Hero, MultiBrowse, Uncontained }

    private readonly record struct CarouselSettings(CarouselKind Kind, float Preferred, float Gap,
        float MinimumSmall, float MaximumSmall, float Padding,
        Material3CarouselFlingMode FlingMode = Material3CarouselFlingMode.Default, Material3CarouselPadding? DirectionalPadding = null,
        Material3CarouselMotionOptions? Motion = null)
    {
        internal Material3CarouselPadding EffectivePadding => DirectionalPadding ?? new(Padding, Padding, Padding, Padding);
        internal Material3CarouselFlingMode EffectiveFling => FlingMode == Material3CarouselFlingMode.Default
            ? Kind == CarouselKind.Uncontained ? Material3CarouselFlingMode.NoSnap : Material3CarouselFlingMode.SingleAdvance
            : FlingMode;

        internal CarouselSettings Validate()
        {
            if (!float.IsFinite(Preferred) || Preferred < 0 || Preferred == 0 && Kind != CarouselKind.Hero)
                throw new ArgumentOutOfRangeException(nameof(Preferred));
            if (!float.IsFinite(Gap) || Gap < 0)
                throw new ArgumentOutOfRangeException(nameof(Gap));
            if (!float.IsFinite(Padding) || Padding < 0)
                throw new ArgumentOutOfRangeException(nameof(Padding));
            DirectionalPadding?.Validate();
            Motion?.Validate();
            if (!float.IsFinite(MinimumSmall) || MinimumSmall < 0 || !float.IsFinite(MaximumSmall) || MaximumSmall < MinimumSmall)
                throw new ArgumentOutOfRangeException(nameof(MinimumSmall));
            if (FlingMode is < Material3CarouselFlingMode.Default or > Material3CarouselFlingMode.NoSnap)
                throw new ArgumentOutOfRangeException(nameof(FlingMode));
            return this;
        }
    }

    private sealed class Carousel : UiPagingViewport
    {
        private const float Radius = 24;
        private const float SnapVelocityThreshold = 400;
        private const double SnapStiffness = 400;
        private static readonly IUiView EmptyCarouselView = Dux.Empty();
        private readonly CarouselSettings _settings;
        private readonly Material3CarouselState? _state;
        private CarouselItemWindow? _itemWindow;
        private float _fittedWidth = -1;
        private int _fittedCount = -1;
        private CarouselGeometry _geometry;
        private MaterialEffectsSpring _snapSpring;
        private UiFloatTransition _snapTween;
        private Material3CarouselSnapOptions? _pendingSnap, _explicitSnap;
        private float _explicitTarget;
        private MaterialScrollDecay _fling;
        private UiImmediateContext.HorizontalFlingRoute _flingRoute;
        private double _flingStarted;
        private float _flingTarget, _flingVelocity;
        private double _decayOrigin, _decayDistance;
        private int _flingDirection;
        private bool _geometryChanged;

        internal Carousel(string label, UiBinding<int> selected, UiWidget[] items, float width, float height,
            CarouselSettings settings, bool enabled, bool reducedMotion, Material3CarouselState? state = null,
            Material3CarouselItems? source = null)
            : base(label, selected, items, width, height, settings.Validate().EffectiveFling != Material3CarouselFlingMode.NoSnap,
                enabled, reducedMotion)
        {
            _settings = settings;
            _state = state;
            if (source is not null)
            {
                _itemWindow = new(source);
                source.Changed += RefreshCards;
            }
            _state?.Attach(PageCount, RequestFrame, QueueRawScroll);
        }

        private bool IsUncontained => _settings.Kind == CarouselKind.Uncontained;
        private bool SnapsAfterFling => _settings.EffectiveFling != Material3CarouselFlingMode.NoSnap;
        private Material3CarouselSnapOptions? Snap => _explicitSnap ?? _settings.Motion?.Snap;

        protected override int PageCount => _itemWindow?.ItemCount ?? base.PageCount;

        protected override IUiView Build(UiBuildContext context)
        {
            if (_itemWindow is null)
                return base.Build(context);
            _itemWindow.Build(context);
            return EmptyCarouselView;
        }

        private void RefreshCards()
        {
            _itemWindow!.Refresh();
            RequestFrame();
        }

        private void RealizeCards(int first, int last)
        {
            if (_itemWindow is null)
                return;
            if (_itemWindow.SetRange(first, last))
                RequestRebuild(invalidateOwnMeasurement: false);
            _ = PrepareBuiltContent();
        }

        protected override bool TryReadPositionRequest(out int item, out bool animate)
            => _state is null ? base.TryReadPositionRequest(out item, out animate) : _state.TryReadRequest(out item, out animate, out _pendingSnap);

        protected override float InitialPageOffsetFraction => _state?.CurrentItemOffsetFraction ?? 0;

        protected override float PreparePositionAnimation(float page, float target)
        {
            _explicitSnap = _pendingSnap;
            _explicitTarget = target;
            _pendingSnap = null;
            if (_itemWindow is null)
                return page;
            var distance = Math.Max(3, _itemWindow.RealizedCount);
            return Math.Abs(target - page) > distance ? target + MathF.CopySign(distance, page - target) : page;
        }

        protected override void ObservePage(float page, bool scrolling)
        {
            if (_state is null)
                return;
            var item = (int)Math.Clamp(Math.Round((double)page, MidpointRounding.AwayFromZero), 0, Math.Max(0, _fittedCount - 1));
            var snap = IsUncontained ? MathF.Min(item, _geometry.MaxScroll / _geometry.Stride) : item;
            var fraction = Math.Clamp((ScrollOffset(page) - ScrollOffset(snap)) / _geometry.Stride, -.5f, .5f);
            _state.ObservePage(item, fraction, scrolling, _fittedCount);
        }

        protected override void OnDispose()
        {
            if (_itemWindow is not null)
            {
                _itemWindow.Model.Changed -= RefreshCards;
                _itemWindow = null;
            }
            _state?.Detach();
            base.OnDispose();
        }

        protected override float PageStride(float viewportWidth)
        {
            var count = PageCount;
            if (_fittedWidth != viewportWidth || _fittedCount != count)
            {
                _fittedWidth = viewportWidth;
                _fittedCount = count;
                _geometry = CarouselGeometry.Create(viewportWidth, count, _settings);
                _geometryChanged = true;
            }
            return _geometry.Stride;
        }

        protected override float MaximumPage(float viewportWidth, float stride)
            => IsUncontained ? _geometry.MaxScroll / stride : base.MaximumPage(viewportWidth, stride);

        protected override float DragPage(float anchor, float distance, float stride, float maximum)
            => IsUncontained ? base.DragPage(anchor, distance, stride, maximum)
                : _geometry.PageAtScroll(_geometry.ScrollAtPage(anchor) + distance, anchor);

        protected override float DragScrollOffset(float page, float stride)
            => IsUncontained ? base.DragScrollOffset(page, stride) : _geometry.ScrollAtPage(page);

        private float ScrollOffset(float page) => DragScrollOffset(page, _geometry.Stride);

        private float PageAtOffset(double offset, float hint) => IsUncontained
            ? (float)Math.Clamp(offset, 0, _geometry.MaxScroll) / _geometry.Stride
            : _geometry.PageAtScroll((float)offset, hint);

        protected override bool StopPageMotionOnPress()
        {
            if (_fling.Duration == 0 && _flingRoute.Owner is null && _explicitSnap is null)
                return false;
            _explicitSnap = null;
            ClearFling();
            return true;
        }

        protected override float ReleasePage(UiImmediateContext ui, float page, float anchor, float distance,
            float velocity, float stride, float maximum, bool reduceMotion)
        {
            ClearFling();
            _flingDirection = ui.RightToLeft ? -1 : 1;
            var initialVelocity = velocity * stride;
            if (!reduceMotion && float.IsFinite(initialVelocity))
                _flingVelocity = (float)(ui.BeforeHorizontalFling(initialVelocity * _flingDirection, out _flingRoute) * _flingDirection);
            var releaseSpeed = reduceMotion ? initialVelocity : _flingVelocity;
            if (_settings.EffectiveFling == Material3CarouselFlingMode.SingleAdvance ||
                SnapsAfterFling && MathF.Abs(releaseSpeed) < SnapVelocityThreshold)
            {
                _flingTarget = IsUncontained ? SnapUncontained(page, releaseSpeed, maximum) : _geometry.SnapAfterDrag(page, distance, releaseSpeed);
                return _flingTarget;
            }

            var velocityForDecay = SnapsAfterFling ? releaseSpeed : _flingVelocity;
            var decay = _settings.Motion?.Decay?.Create(velocityForDecay) ?? new MaterialScrollDecay(velocityForDecay);
            _decayOrigin = ScrollOffset(page);
            _flingStarted = ui.GetTime();
            var projected = PageAtOffset(_decayOrigin + decay.Distance, page);
            if (SnapsAfterFling)
            {
                _flingTarget = IsUncontained ? SnapUncontained(projected, 0, maximum)
                    : Math.Clamp(MathF.Round(projected, MidpointRounding.AwayFromZero), 0, maximum);
                // Decay toward the last snap interval, then use its remaining velocity to settle.
                var direction = Math.Sign(decay.Distance);
                var approach = ScrollOffset(Math.Clamp(_flingTarget - direction, 0, maximum));
                var available = Math.Max(0, (approach - _decayOrigin) * direction);
                _decayDistance = Math.CopySign(Math.Min(available, Math.Abs(decay.Distance)), decay.Distance);
            }
            else
            {
                _flingTarget = projected;
                _decayDistance = Math.Clamp(_decayOrigin + decay.Distance, 0, _geometry.MaxScroll) - _decayOrigin;
            }
            if (!reduceMotion && decay.Duration > 0 && (_decayDistance != 0 || !SnapsAfterFling))
                _fling = decay;
            else if (!SnapsAfterFling)
            {
                ui.AfterHorizontalFling(_flingRoute, _flingVelocity * _flingDirection, 0);
                _flingRoute = default;
            }
            return _flingTarget;
        }

        private static float SnapUncontained(float page, float velocity, float maximum)
        {
            var lower = MathF.Floor(page);
            var upper = MathF.Min(MathF.Ceiling(page), maximum);
            return MathF.Abs(velocity) >= SnapVelocityThreshold ? velocity > 0 ? upper : lower
                : page - lower < upper - page ? lower : upper;
        }

        private void ClearFling()
        {
            _fling = default;
            _flingRoute = default;
            _flingVelocity = 0;
        }

        protected override void ResetPageMotion(UiImmediateContext ui, float page, float target, float velocity)
        {
            if (!SnapsAfterFling && Snap is null)
            {
                base.ResetPageMotion(ui, page, target, velocity);
                return;
            }

            ResetSnapMotion(ui, ScrollOffset(page), target, _flingRoute.Owner is not null && target == _flingTarget
                ? _flingVelocity : velocity * _geometry.Stride);
        }

        private void ResetSnapMotion(UiImmediateContext ui, float position, float target, float initialSpeed)
        {
            var snap = Snap;
            if (snap is { Kind: Material3CarouselSnap.Tween })
            {
                _snapTween.Reset(position);
                return;
            }
            var stiffness = snap?.Stiffness ?? SnapStiffness;
            var damping = snap?.DampingRatio ?? 1;
            var distance = ScrollOffset(target) - position;
            // A critically damped spring stays on its side of the target when the initial
            // velocity toward it is at most sqrt(stiffness) times the remaining distance.
            var limit = (float)Math.Sqrt(stiffness) * distance;
            var speed = Math.Clamp(initialSpeed, MathF.Min(0, limit), MathF.Max(0, limit));
            _snapSpring.Reset(position, ui.GetTime(), damping, stiffness, speed);
        }

        protected override float AnimatePage(UiImmediateContext ui, float target, bool reduceMotion)
        {
            if (_explicitSnap is not null && target != _explicitTarget)
            {
                _explicitSnap = null;
                ResetPageMotion(ui, DisplayedPage, target, 0);
            }
            if ((_fling.Duration > 0 || _flingRoute.Owner is not null) &&
                (reduceMotion || _geometryChanged || target != _flingTarget || _flingDirection != (ui.RightToLeft ? -1 : 1)))
                ClearFling();
            if (_fling.Duration > 0)
                return AnimateDecay(ui, target);
            var snap = Snap;
            if (!SnapsAfterFling && snap is null)
            {
                _geometryChanged = false;
                return base.AnimatePage(ui, target, reduceMotion);
            }

            var time = ui.GetTime();
            var destination = ScrollOffset(target);
            var immediate = reduceMotion || _geometryChanged;
            _geometryChanged = false;
            float position;
            bool settled;
            if (snap is { Kind: Material3CarouselSnap.Tween })
            {
                var frame = ui.AnimateFloatFrame(ref _snapTween, destination, snap.ToTween(immediate));
                position = frame.Value;
                settled = !frame.Running;
            }
            else
            {
                position = _snapSpring.Advance(time, destination, immediate, snap?.DampingRatio ?? 1,
                    snap?.Stiffness ?? SnapStiffness, positionTolerance: .01, velocityTolerance: .1);
                settled = _snapSpring.Settled;
                if (!settled)
                    ui.RequestFrameAt(time + 1d / 60);
            }
            if (settled)
                FinishSnap(ui, target);
            return position == destination ? target : PageAtOffset(position, target);
        }

        private void FinishSnap(UiImmediateContext ui, float target)
        {
            if (_explicitSnap is not null)
            {
                _explicitSnap = null;
                ResetPageMotion(ui, target, target, 0);
            }
            if (_flingRoute.Owner is null)
                return;
            // Reaching a snap position consumes the accepted velocity at this axis.
            ui.AfterHorizontalFling(_flingRoute, _flingVelocity * _flingDirection, 0);
            ClearFling();
        }

        private float AnimateDecay(UiImmediateContext ui, float target)
        {
            var now = ui.GetTime();
            var elapsed = now - _flingStarted;
            var displacement = _fling.Displacement(elapsed);
            var atLimit = _fling.Distance > 0 ? displacement >= _decayDistance : displacement <= _decayDistance;
            if (elapsed >= _fling.Duration || atLimit)
            {
                if (SnapsAfterFling)
                {
                    var position = (float)(_decayOrigin + _decayDistance);
                    ResetSnapMotion(ui, position, target, _fling.Velocity(_fling.TimeAtDisplacement(_decayDistance)));
                    _fling = default;
                    ui.RequestFrameAt(now + 1d / 60);
                    return PageAtOffset(position, target);
                }
                var hitEdge = Math.Abs(_fling.Distance) > Math.Abs(_decayDistance);
                if (hitEdge && ui.CanRouteHorizontalDrag)
                    HandoffFreeFling(ui, _decayDistance);
                else
                    ui.AfterHorizontalFling(_flingRoute, _flingVelocity * _flingDirection, 0);
                ClearFling();
                ResetPageMotion(ui, target, target, 0);
                return target;
            }

            var scroll = _decayOrigin + displacement;
            var page = PageAtOffset(scroll, target);
            // Retain the displayed position if input or a binding retargets the carousel mid-decay.
            if (SnapsAfterFling || Snap is not null)
                ResetSnapMotion(ui, (float)scroll, page, 0);
            else
                base.ResetPageMotion(ui, page, page, 0);
            ui.RequestFrameAt(Math.Min(_flingStarted + _fling.Duration, now + 1d / 60));
            return page;
        }

        private void HandoffFreeFling(UiImmediateContext ui, double boundary)
        {
            var spline = _fling.Spline;
            if (_flingRoute.Owner is null && spline.Duration > 0)
            {
                ui.RouteHorizontalFling(new(spline, _flingStarted, boundary, _flingDirection));
                return;
            }
            if (_flingRoute.Owner is not null && !ui.MatchesHorizontalFlingRoute(_flingRoute))
                return;

            var edgeTime = _fling.TimeAtDisplacement(boundary);
            var velocity = boundary == 0 ? _flingVelocity : _fling.Velocity(edgeTime);
            velocity = Math.Clamp(velocity, Math.Min(0, _flingVelocity), Math.Max(0, _flingVelocity));
            var available = velocity * _flingDirection;
            var remaining = _flingRoute.Owner is null ? available
                : ui.AfterHorizontalFling(_flingRoute, (_flingVelocity - velocity) * _flingDirection, available);
            if (spline.Duration > 0 && remaining == available)
                ui.RouteHorizontalFling(new(spline, _flingStarted, boundary, _flingDirection));
            else if (new UiSplineFling((float)(remaining * _flingDirection)) is { Duration: > 0 } next)
                ui.RouteHorizontalFling(new(next, _flingStarted + edgeTime, 0, _flingDirection));
        }

        protected override void RenderPages(UiImmediateContext ui, UiRect viewport, float page, bool rightToLeft)
        {
            var padding = _settings.EffectivePadding;
            var top = MathF.Min(padding.Top, viewport.Height);
            var area = new UiRect(viewport.X, viewport.Y + top, viewport.Width,
                MathF.Max(0, viewport.Height - top - padding.Bottom));
            var count = _fittedCount;
            if (area is not { Width: > 0, Height: > 0 } || count == 0)
            {
                RealizeCards(0, 0);
                return;
            }

            var scroll = IsUncontained ? Math.Min(page * _geometry.Stride, _geometry.MaxScroll) : _geometry.ScrollAtPage(page);
            var keylines = _geometry.At(scroll);
            var origin = keylines.FirstUnadjustedCenter;
            var stride = _geometry.Stride;
            var full = _geometry.Large;
            var first = (int)Math.Clamp(Math.Floor(((double)origin + scroll - full / 2) / stride), 0, count);
            var last = (int)Math.Clamp((long)first + keylines.Slots + 2, first, count);
            RealizeCards(first, last);
            ui.PushClipRect(area, true);
            try
            {
                for (var index = first; index < last; index++)
                {
                    var unadjusted = (float)(index * (double)stride + full / 2 - scroll);
                    var item = keylines.Sample(unadjusted);
                    if (item.Width <= 0 || item.Center + item.Width / 2 <= 0 || item.Center - item.Width / 2 >= area.Width)
                        continue;
                    var center = area.X + (rightToLeft ? area.Width - item.Center : item.Center);
                    var mask = new UiRect(center - item.Width / 2, area.Y, item.Width, area.Height);
                    var content = new UiRect(center - full / 2, area.Y, full, area.Height);
                    var card = _itemWindow is { } window ? window.GetCard(index) : Children[index];
                    if (card is MaskedCarouselItem masked)
                        ui.RenderMaskedLayoutChild(masked, content, mask, masked.ResolveMask(new UiControlContext(ui).Theme, mask, rightToLeft));
                    else if (card is MaterialCard surface)
                    {
                        // A full-width card can still be shorter than its text. Keep
                        // overflow clipped just as it is for partially masked cards.
                        if (mask.Width >= content.Width)
                            ui.RenderClippedLayoutChild(surface, content, area);
                        else
                            ui.RenderMaskedLayoutChild(surface, content, mask,
                                surface.ResolveOutline(new UiControlContext(ui).Theme, mask, rightToLeft));
                    }
                    else
                        RenderPage(ui, card, content, mask, Radius);
                }
            }
            finally { ui.PopClipRect(); }
        }
    }
}
