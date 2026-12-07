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

    /// <summary>Starts content at its bottom when reversed. EnterAlways moves the bar without taking movement away from the list.</summary>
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

    private static UiWidget CreateScrollableAppBars(UiWidget topBar, UiWidget content,
        Material3AppBarScrollMode scrollMode, float height, Material3AppBarMotion motion,
        Material3AppBarAnimations? animations, UiWidget? bottomBar, bool hideBottomBarOnScroll,
        bool reducedMotion, bool allowMouseContentDrag, bool reverseLayout)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (topBar is not MaterialTopBar top)
            throw new ArgumentException("Pass a Material top app bar directly.", nameof(topBar));
        if (!float.IsFinite(height) || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));
        if (!Enum.IsDefined(scrollMode))
            throw new ArgumentOutOfRangeException(nameof(scrollMode));
        if (!Enum.IsDefined(motion))
            throw new ArgumentOutOfRangeException(nameof(motion));
        if (hideBottomBarOnScroll && bottomBar is null)
            throw new ArgumentException("A bottom app bar is required when scrolling can hide it.", nameof(bottomBar));
        var state = new AppBarScrollState(scrollMode, hideBottomBarOnScroll, reducedMotion, motion, animations, reverseLayout);
        var scroll = new UiScrollView(content, new UiScrollOptions { ReverseVertical = reverseLayout })
        {
            VerticalScrollConnection = state
        };
        var body = new AppBarContentViewport(scroll, state, allowMouseContentDrag);
        if (hideBottomBarOnScroll)
            bottomBar = new BottomBarDragViewport(bottomBar!, state);
        var page = new ScrollingBarLayout(top, body, bottomBar, state, height);
        top.ScrollState = state;
        return page;
    }

    private static UiWidget CreateTopBar(string title, string? subtitle, UiWidget? navigation, UiWidget? actions,
        float height, Material3TextStyle? titleStyle, bool centerTitle, UiWidget? extraRow = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        var compact = new AppBarTitle(title, Material3TextStyle.TitleLarge);
        var compactSubtitle = subtitle is null ? null : new AppBarTitle(subtitle, Material3TextStyle.LabelMedium);
        UiWidget compactContent = compactSubtitle is null ? compact :
            Dux.Column(new UiFlexOptions(Spacing: 0), compact, compactSubtitle);
        var toolbar = centerTitle
            ? new CenteredBarLayout(navigation ?? EmptyBarSlot(), compactContent, actions ?? EmptyBarSlot())
            : BarSlots(compactContent, navigation, actions);
        if (titleStyle is not { } expandedStyle)
            return new MaterialTopBar(toolbar, compact, null, null, null, height, [toolbar]);

        var largeTitle = new AppBarTitle(title, expandedStyle);
        var subtitleText = subtitle is null ? null : new AppBarTitle(subtitle,
            expandedStyle == Material3TextStyle.DisplaySmall ? Material3TextStyle.TitleMedium : Material3TextStyle.LabelLarge);
        UiWidget expanded = subtitleText is null ? largeTitle :
            Dux.Column(new UiFlexOptions(Spacing: 2), largeTitle, subtitleText);
        return new MaterialTopBar(toolbar, compact, compactSubtitle, largeTitle, subtitleText, height,
            extraRow is null ? [toolbar, expanded] : [toolbar, expanded, extraRow]);
    }

    private sealed class MaterialTopBar(UiWidget toolbar, AppBarTitle? compact, AppBarTitle? compactSubtitle,
        AppBarTitle? expanded, AppBarTitle? subtitle, float height, UiWidget[] children, SearchToolbarInput? searchInput = null,
        Material3AppBarWithSearchColors? searchColors = null)
        : UiDragViewport("Top app bar", children, horizontal: false)
    {
        private const float ToolbarHeight = 64;
        private static readonly UiCubicBezier CompactTitleCurve = new(.8, 0, .8, .15);
        private UiFloatTransition _smallSurface = new(0);
        internal AppBarScrollState? ScrollState;
        internal float MinimumHeight => expanded is null ? 0 : ToolbarHeight;

        protected override bool DragEnabled => ScrollState is { CanCollapse: true };
        protected override bool KeyboardEnabled => false;
        protected override bool CanRetainMeasurement => ChildrenRetainMeasurement;

        internal float FullHeight(UiControlContext context, float width) => height +
            (Children.Length < 3 ? 0 : context.MeasureConstrained(Children[2], new(width, width, 0, float.PositiveInfinity)).Y);

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var limits = context.LayoutConstraints;
            var width = limits.MaxWidth;
            if (!float.IsFinite(width))
            {
                var loose = new UiBoxConstraints(0, float.PositiveInfinity, 0, float.PositiveInfinity);
                width = context.MeasureConstrained(toolbar, loose).X + 24;
                if (Children.Length > 1)
                    width = MathF.Max(width, context.MeasureConstrained(Children[1], loose).X + 24);
                if (Children.Length > 2)
                    width = MathF.Max(width, context.MeasureConstrained(Children[2], loose).X);
            }
            return limits.Constrain(new(width, FullHeight(context, width)));
        }

        protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft)
            => ScrollState?.Drag(drag);

        protected override void OnDragPointerPressed() => ScrollState?.InterruptDragMotion(bottom: false);

        protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
        {
            var palette = Material3Theme.Colors(context.Theme);
            var forced = context.Theme.ForcedColors;
            var innerWidth = MathF.Max(0, bounds.Width - 24);
            var x = bounds.X + MathF.Min(12, bounds.Width / 2);
            var fraction = ScrollState is { } state ? state.CollapsedFraction : 0;
            float surfaceFraction;
            if (expanded is null && ScrollState is { } scrolling)
            {
                var hasScrolled = scrolling.ContentOffset > (compact is null ? height * .01f : .01f);
                if (searchInput is not null)
                    searchInput.Scrolled = hasScrolled;
                var target = hasScrolled ? 1 : 0;
                var motion = _smallSurface.Update(target, context.TimeSeconds,
                    new UiTransitionOptions(.16, ReducedMotion: forced.HasValue || scrolling.ReducedMotion));
                surfaceFraction = motion.Value;
                if (motion.NextFrameTimeSeconds is { } next)
                    ui.RequestFrameAt(next);
            }
            else
                surfaceFraction = fraction;
            var atRest = searchColors?.AppBarContainer ?? palette.Surface;
            var scrolled = searchColors?.ScrolledAppBarContainer ?? palette.SurfaceContainer;
            context.Frame(bounds, forced?.Canvas ?? Material3Theme.Blend(atRest, scrolled, surfaceFraction), default, 0, 0);

            if (compact is null)
            {
                // Keep the search editor at full height and translate it behind the scrolling viewport.
                var y = bounds.Y - (ScrollState?.TopHidden ?? 0);
                ui.RenderParentDataChild(toolbar, null, new(x, y, innerWidth, height), bounds);
                return;
            }
            compact.Publish = expanded is null || fraction >= .5f;
            compact.Alpha = expanded is null ? 1 : (float)CompactTitleCurve.Evaluate(fraction);
            if (compactSubtitle is not null)
            {
                compactSubtitle.Publish = compact.Publish;
                compactSubtitle.Alpha = compact.Alpha;
            }
            var top = new UiRect(x, bounds.Y, innerWidth, ToolbarHeight);
            ui.RenderParentDataChild(toolbar, null, top, bounds);
            if (expanded is null || bounds.Height <= ToolbarHeight)
                return;

            expanded.Publish = fraction < .5f;
            expanded.Alpha = 1 - fraction;
            if (subtitle is not null)
            {
                subtitle.Publish = expanded.Publish;
                subtitle.Alpha = expanded.Alpha;
            }

            var detail = Children[1];
            var detailSize = context.MeasureConstrained(detail, new(0, innerWidth, 0, float.PositiveInfinity));
            var rowHeight = height - ToolbarHeight;
            var offset = MathF.Max(0, (MathF.Min(rowHeight, bounds.Height - ToolbarHeight) - detailSize.Y) / 2);
            var detailX = context.RightToLeft ? x + innerWidth - detailSize.X : x;
            var detailBox = new UiRect(detailX, bounds.Y + ToolbarHeight + offset, detailSize.X, detailSize.Y);
            ui.RenderParentDataChild(detail, null, detailBox, bounds);
            if (Children.Length == 3 && bounds.Height > height)
            {
                var extra = Children[2];
                var size = context.MeasureConstrained(extra, new(bounds.Width, bounds.Width, 0, float.PositiveInfinity));
                ui.RenderParentDataChild(extra, null, new(bounds.X, bounds.Y + height, size.X, size.Y), bounds);
            }
        }
    }

    private sealed class BottomBarDragViewport(UiWidget bar, AppBarScrollState state)
        : UiDragViewport("Bottom app bar", [bar], horizontal: false)
    {
        internal bool NeedsDragInput => HasActiveDrag;
        protected override bool DragEnabled => state.CanHideBottom;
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

    private sealed class AppBarTitle : UiControlWidget
    {
        private readonly string _text;
        private readonly UiTextDefaults _style;
        private string? _identity;
        internal float Alpha;
        internal bool Publish;

        internal AppBarTitle(string text, Material3TextStyle style)
        {
            _text = text;
            var metrics = Material3Typography.GetMetrics(style);
            _style = new(metrics.Size, metrics.LineHeight, metrics.Weight == Material3FontWeight.Medium
                ? UiTextWeight.Semibold : UiTextWeight.Regular) { LetterSpacing = metrics.LetterSpacing };
        }

        protected override bool CanRetainMeasurement => true;
        protected override UiVector2 MeasureContent(UiControlContext context) => context.MeasureTypography(_text, _style);

        protected override void RenderControl(UiImmediateContext ui)
        {
            if (Alpha <= 0 && !Publish)
                return;
            var context = new UiControlContext(ui);
            var position = ui.GetCursorScreenPos();
            var ink = context.Theme.ForcedColors?.CanvasText ?? Material3Theme.Colors(context.Theme).OnSurface;
            var size = MeasureContent(context);
            context.TypographyWrapped(_text, _style, Material3Theme.WithOpacity(ink, Alpha));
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
            var fullTop = MathF.Min(size.Y, top.FullHeight(context, size.X));
            var fullBottom = bottom is null ? 0 :
                context.MeasureConstrained(bottom, new(size.X, size.X, 0, size.Y - fullTop)).Y;
            state.Configure(MathF.Max(0, fullTop - top.MinimumHeight), fullBottom);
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
            ui.FinishLayoutBox(origin, size);
        }
    }

    private sealed class AppBarScrollState(Material3AppBarScrollMode mode, bool hideBottom, bool reducedMotion,
        Material3AppBarMotion motion, Material3AppBarAnimations? animations, bool reverseLayout)
        : IUiVerticalScrollConnection
    {
        private AppBarMotionState _top, _bottom;

        internal float TopHidden => _top.Hidden;
        internal float BottomHidden => _bottom.Hidden;
        internal float ContentOffset { get; private set; }
        internal int Revision { get; private set; }
        internal bool CanCollapse => mode != Material3AppBarScrollMode.Pinned && _top.Limit > 0;
        internal bool CanHideBottom => hideBottom && _bottom.Limit > 0;
        internal bool ReducedMotion { get; private set; }
        internal float CollapsedFraction => _top.Fraction;
        private bool ReversedEnterAlways => reverseLayout && mode == Material3AppBarScrollMode.EnterAlways;

        internal void Configure(float topLimit, float bottomLimit)
        {
            _top.Configure(topLimit);
            _bottom.Configure(bottomLimit);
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
            if (!CanCollapse || mode == Material3AppBarScrollMode.ExitUntilCollapsed && available < 0)
                return 0;
            // The reference consumes the full input event when the top bar moves.
            var moved = MoveBar(ref _top, (float)available);
            return moved != 0 && !ReversedEnterAlways ? available : 0;
        }

        double IUiNestedScrollConnection.OnPostScroll(UiScrollAxis axis, UiNestedScrollSource source, double consumed, double available)
        {
            if (CanHideBottom && consumed != 0)
                MoveBar(ref _bottom, (float)consumed);
            if (CanCollapse && ReversedEnterAlways && available < 0)
            {
                MoveBar(ref _top, (float)available);
                return available;
            }
            if (CanCollapse && mode == Material3AppBarScrollMode.ExitUntilCollapsed && available < 0)
                return MoveBar(ref _top, (float)available);
            return 0;
        }

        void IUiVerticalScrollConnection.ContentOffsetChanged(float offset)
        {
            if (offset == ContentOffset)
                return;
            ContentOffset = offset;
            Revision++;
        }

        internal void Drag(UiAxisDrag drag, bool bottom = false)
        {
            if (bottom ? !CanHideBottom : !CanCollapse)
                return;
            ref var bar = ref (bottom ? ref _bottom : ref _top);
            var direction = bottom ? 1 : -1;
            if (drag.Phase != UiDragPhase.Cancelled)
                MoveBar(ref bar, direction * drag.Delta);

            if (drag.Phase is UiDragPhase.Released or UiDragPhase.Cancelled)
            {
                // Both AndroidX settle functions add pointer velocity to the signed height offset.
                // The bottom bar subtracts pointer delta only while the pointer is down.
                var velocity = drag.Phase == UiDragPhase.Released && !ReducedMotion ? -drag.Velocity : 0;
                if (bar.Settle(velocity, motion, bottom ? animations?.Bottom : animations?.Top))
                    Revision++;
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

            var velocity = ReducedMotion ? 0 : (float)availableVelocity;
            var topMoving = CanCollapse && _top.Settle(velocity, motion, animations?.Top);
            // The top bar is the first receiver. If it starts a decay, the bottom
            // bar may still snap using its own position but cannot reuse the speed.
            var bottomMoving = CanHideBottom && _bottom.Settle(_top.IsFlinging ? 0 : velocity, motion, animations?.Bottom);
            if (topMoving || bottomMoving)
                Revision++;
            return _top.IsFlinging || _bottom.IsFlinging ? velocity : 0;
        }

        internal void Sample(UiImmediateContext ui, UiTheme theme)
        {
            ReducedMotion = reducedMotion || ui.HostPrefersReducedMotion || theme.ForcedColors.HasValue;
            _top.Sample(ui, ReducedMotion, animations?.Top?.Snap);
            if (!_bottom.IsMoving)
                return;
            // Bottom app bars use FastSpatial, while top app bars use DefaultEffects.
            var expressive = Material3Theme.IsExpressive(theme);
            _bottom.Sample(ui, ReducedMotion, animations?.Bottom?.Snap, expressive ? .6 : .9, expressive ? 800 : 1400);
        }

        private float MoveBar(ref AppBarMotionState bar, float delta)
        {
            bar.Stop();
            var previous = bar.Hidden;
            bar.MoveTo(previous + delta);
            var consumed = bar.Hidden - previous;
            if (consumed != 0)
                Revision++;
            return consumed;
        }
    }

    private struct AppBarMotionState
    {
        private MaterialAppBarFling _fling;
        private MaterialEffectsSpring _spring;
        private double _flingDisplacement;
        private double? _flingStart;
        private float? _snapTarget;
        private double _snapTime;
        private float _snapFrom;
        private bool _snapStarted, _snapAfterFling;

        internal float Hidden { get; private set; }
        internal float Limit { get; private set; }
        internal float Fraction => Limit > 0 ? Hidden / Limit : 0;
        internal bool IsMoving => _fling.Duration > 0 || _snapTarget.HasValue;
        internal bool IsFlinging => _fling.Duration > 0;

        internal void Configure(float limit)
        {
            if (Limit == limit)
                return;
            Stop();
            Limit = limit;
            MoveTo(Hidden);
        }

        internal void MoveTo(float hidden) => Hidden = Math.Clamp(hidden, 0, Limit);

        internal void Stop()
        {
            _fling = default;
            _snapTarget = null;
        }

        internal bool Settle(float velocity, Material3AppBarMotion motion, Material3AppBarAnimation? animation)
        {
            Stop();
            if (Fraction is < .01f or >= 1)
                return false;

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
            _snapTarget = Fraction >= .5f ? Limit : 0;
            _snapStarted = false;
        }

        internal void Sample(UiImmediateContext ui, bool reduce, Material3AppBarSnapOptions? snap,
            double damping = 1, double stiffness = 1600)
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
            if (!_snapStarted)
            {
                _snapStarted = true;
                _spring.Reset(Hidden, now, snap?.DampingRatio ?? damping, snap?.Stiffness ?? stiffness);
            }
            MoveTo(_spring.Update(ui, target, false));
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
