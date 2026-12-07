using Duxel.Core;

namespace Duxel.Material3;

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
        => new Carousel(label, selected, items, width, height, new(CarouselKind.Hero, preferredItemWidth,
            itemSpacing, minSmallItemWidth, maxSmallItemWidth, contentPadding), userScrollEnabled, reducedMotion);

    /// <summary>Fits multiple large and progressively masked items across the available width.</summary>
    public static UiWidget HorizontalMultiBrowseCarousel(string label, UiBinding<int> selected, UiWidget[] items,
        float preferredItemWidth, float width = 0, float height = 160, float itemSpacing = 0,
        float minSmallItemWidth = 40, float maxSmallItemWidth = 56, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false)
        => new Carousel(label, selected, items, width, height, new(CarouselKind.MultiBrowse, preferredItemWidth,
            itemSpacing, minSmallItemWidth, maxSmallItemWidth, contentPadding), userScrollEnabled, reducedMotion);

    /// <summary>Uses a fixed focal width and allows free scrolling with a masked item at the viewport edge.</summary>
    public static UiWidget HorizontalUncontainedCarousel(string label, UiBinding<int> selected, UiWidget[] items,
        float itemWidth, float width = 0, float height = 160, float itemSpacing = 0, float contentPadding = 0,
        bool userScrollEnabled = true, bool reducedMotion = false)
        => new Carousel(label, selected, items, width, height, new(CarouselKind.Uncontained, itemWidth,
            itemSpacing, 0, 0, contentPadding), userScrollEnabled, reducedMotion);

    private enum CarouselKind { Hero, MultiBrowse, Uncontained }

    private readonly record struct CarouselSettings(CarouselKind Kind, float Preferred, float Gap,
        float MinimumSmall, float MaximumSmall, float Padding)
    {
        internal CarouselSettings Validate()
        {
            if (!float.IsFinite(Preferred) || Preferred < 0 || Preferred == 0 && Kind != CarouselKind.Hero)
                throw new ArgumentOutOfRangeException(nameof(Preferred));
            if (!float.IsFinite(Gap) || Gap < 0)
                throw new ArgumentOutOfRangeException(nameof(Gap));
            if (!float.IsFinite(Padding) || Padding < 0)
                throw new ArgumentOutOfRangeException(nameof(Padding));
            if (!float.IsFinite(MinimumSmall) || MinimumSmall < 0 || !float.IsFinite(MaximumSmall) || MaximumSmall < MinimumSmall)
                throw new ArgumentOutOfRangeException(nameof(MinimumSmall));
            return this;
        }
    }

    private sealed class Carousel(string label, UiBinding<int> selected, UiWidget[] items, float width, float height,
        CarouselSettings settings, bool enabled, bool reducedMotion) : UiPagingViewport(label, selected, items,
            width, height, settings.Validate().Kind != CarouselKind.Uncontained, enabled, reducedMotion)
    {
        private const float Radius = 24;
        private const double SnapStiffness = 400;
        private float _fittedWidth = -1;
        private CarouselGeometry _geometry;
        private MaterialEffectsSpring _snapSpring;
        private UiSplineFling _fling;
        private UiImmediateContext.HorizontalFlingRoute _flingRoute;
        private double _flingStarted;
        private float _flingPage, _flingTarget, _flingVelocity;
        private int _flingDirection;
        private bool _geometryChanged;

        private bool IsUncontained => settings.Kind == CarouselKind.Uncontained;

        protected override float PageStride(float viewportWidth)
        {
            if (_fittedWidth != viewportWidth)
            {
                _fittedWidth = viewportWidth;
                _geometry = CarouselGeometry.Create(viewportWidth, Children.Length, settings);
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

        protected override bool StopPageMotionOnPress()
        {
            if (_fling.Duration == 0 && _flingRoute.Owner is null)
                return false;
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
            if (!IsUncontained)
            {
                _flingTarget = _geometry.SnapAfterDrag(page, distance, reduceMotion ? initialVelocity : _flingVelocity);
                return _flingTarget;
            }

            _fling = new(_flingVelocity);
            _flingStarted = ui.GetTime();
            _flingPage = page;
            _flingTarget = (float)Math.Clamp(page + _fling.Distance / stride, 0, maximum);
            if (_fling.Duration == 0)
            {
                ui.AfterHorizontalFling(_flingRoute, _flingVelocity * _flingDirection, 0);
                _flingRoute = default;
            }
            return _flingTarget;
        }

        private void ClearFling()
        {
            _fling = default;
            _flingRoute = default;
            _flingVelocity = 0;
        }

        protected override void ResetPageMotion(UiImmediateContext ui, float page, float target, float velocity)
        {
            if (IsUncontained)
            {
                base.ResetPageMotion(ui, page, target, velocity);
                return;
            }

            var position = _geometry.ScrollAtPage(page);
            var distance = _geometry.ScrollAtPage(target) - position;
            // A critically damped spring stays on its side of the target when the initial
            // velocity toward it is at most sqrt(stiffness) times the remaining distance.
            var limit = (float)Math.Sqrt(SnapStiffness) * distance;
            var initialSpeed = _flingRoute.Owner is not null && target == _flingTarget ? _flingVelocity : velocity * _geometry.Stride;
            var speed = Math.Clamp(initialSpeed, MathF.Min(0, limit), MathF.Max(0, limit));
            _snapSpring.Reset(position, ui.GetTime(), stiffness: SnapStiffness, velocity: speed);
        }

        protected override float AnimatePage(UiImmediateContext ui, float target, bool reduceMotion)
        {
            if (IsUncontained)
                return AnimateFreeScroll(ui, target, reduceMotion);

            if (_flingRoute.Owner is not null &&
                (reduceMotion || _geometryChanged || target != _flingTarget || _flingDirection != (ui.RightToLeft ? -1 : 1)))
                ClearFling();

            var time = ui.GetTime();
            var destination = _geometry.ScrollAtPage(target);
            var position = _snapSpring.Advance(time, destination, reduceMotion || _geometryChanged,
                damping: 1, stiffness: SnapStiffness, positionTolerance: .01, velocityTolerance: .1);
            _geometryChanged = false;
            if (!_snapSpring.Settled)
                ui.RequestFrameAt(time + 1d / 60);
            else if (_flingRoute.Owner is not null)
            {
                // Reaching a snap position consumes the accepted velocity at this axis.
                ui.AfterHorizontalFling(_flingRoute, _flingVelocity * _flingDirection, 0);
                ClearFling();
            }
            return _geometry.PageAtScroll(position, target);
        }

        private float AnimateFreeScroll(UiImmediateContext ui, float target, bool reduceMotion)
        {
            if (_geometryChanged || target != _flingTarget || _flingDirection != (ui.RightToLeft ? -1 : 1))
                ClearFling();
            _geometryChanged = false;
            if (_fling.Duration == 0)
                return base.AnimatePage(ui, target, reduceMotion);

            var now = ui.GetTime();
            var elapsed = now - _flingStarted;
            var displacement = _fling.Displacement(elapsed);
            var page = (float)(_flingPage + displacement / _geometry.Stride);
            var boundary = ((double)target - _flingPage) * _geometry.Stride;
            var atLimit = _fling.Distance > 0 ? displacement >= boundary : displacement <= boundary;
            if (reduceMotion || elapsed >= _fling.Duration || atLimit)
            {
                if (!reduceMotion)
                {
                    var hitEdge = Math.Abs(_fling.Distance) > Math.Abs(boundary) &&
                        (target == 0 || target == _geometry.MaxScroll / _geometry.Stride);
                    if (hitEdge && ui.CanRouteHorizontalDrag)
                        HandoffFreeFling(ui, boundary);
                    else
                        ui.AfterHorizontalFling(_flingRoute, _flingVelocity * _flingDirection, 0);
                }
                ClearFling();
                base.ResetPageMotion(ui, target, target, 0);
                return target;
            }

            // Retain the displayed position if a wheel, key, or external selection changes the target.
            base.ResetPageMotion(ui, page, page, 0);
            ui.RequestFrameAt(Math.Min(_flingStarted + _fling.Duration, now + 1d / 60));
            return page;
        }

        private void HandoffFreeFling(UiImmediateContext ui, double boundary)
        {
            if (_flingRoute.Owner is null)
            {
                ui.RouteHorizontalFling(new(_fling, _flingStarted, boundary, _flingDirection));
                return;
            }
            if (!ui.MatchesHorizontalFlingRoute(_flingRoute))
                return;

            var edgeTime = _fling.TimeAtDisplacement(boundary);
            var velocity = boundary == 0 ? _flingVelocity : _fling.Velocity(edgeTime);
            velocity = Math.Clamp(velocity, Math.Min(0, _flingVelocity), Math.Max(0, _flingVelocity));
            var available = velocity * _flingDirection;
            var remaining = ui.AfterHorizontalFling(_flingRoute, (_flingVelocity - velocity) * _flingDirection, available);
            if (remaining == available)
                ui.RouteHorizontalFling(new(_fling, _flingStarted, boundary, _flingDirection));
            else if (new UiSplineFling((float)(remaining * _flingDirection)) is { Duration: > 0 } next)
                ui.RouteHorizontalFling(new(next, _flingStarted + edgeTime, 0, _flingDirection));
        }

        protected override void RenderPages(UiImmediateContext ui, UiRect viewport, float page, bool rightToLeft)
        {
            var area = new UiRect(viewport.X, viewport.Y + settings.Padding, viewport.Width,
                MathF.Max(0, viewport.Height - 2 * settings.Padding));
            if (area is not { Width: > 0, Height: > 0 } || Children.IsEmpty)
                return;

            var scroll = IsUncontained ? Math.Min(page * _geometry.Stride, _geometry.MaxScroll) : _geometry.ScrollAtPage(page);
            var keylines = _geometry.At(scroll);
            var origin = keylines.FirstUnadjustedCenter;
            var stride = _geometry.Stride;
            var full = _geometry.Large;
            var first = (int)Math.Clamp(Math.Floor(((double)origin + scroll - full / 2) / stride), 0, Children.Length);
            var last = (int)Math.Clamp((long)first + keylines.Slots + 2, first, Children.Length);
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
                    if (Children[index] is MaskedCarouselItem masked)
                        RenderPage(ui, index, content, mask, masked.ResolveMask(new UiControlContext(ui).Theme, mask, rightToLeft));
                    else
                        RenderPage(ui, index, content, mask, Radius);
                }
            }
            finally { ui.PopClipRect(); }
        }
    }
}
