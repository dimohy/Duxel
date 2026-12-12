using Duxel.Core;

namespace Duxel.Material3;

/// <summary>The logical end of the toolbar that holds the FAB. Vertical toolbars use top and bottom.</summary>
public enum Material3FloatingToolbarFabPosition { Start, End }

/// <summary>Configures the spring for the shared FAB and actions expansion progress.</summary>
[UiDslOptions]
public sealed record Material3FloatingToolbarSpring(float Stiffness = 1500, float DampingRatio = 1,
    float VisibilityThreshold = .01f)
{
    internal void Validate()
    {
        if (!float.IsFinite(Stiffness) || Stiffness <= 0)
            throw new ArgumentOutOfRangeException(nameof(Stiffness));
        if (!float.IsFinite(DampingRatio) || DampingRatio < 0)
            throw new ArgumentOutOfRangeException(nameof(DampingRatio));
        if (!float.IsFinite(VisibilityThreshold) || VisibilityThreshold <= 0)
            throw new ArgumentOutOfRangeException(nameof(VisibilityThreshold));
    }
}

/// <summary>Configures a floating toolbar's slots, colors, outline and expansion.</summary>
[UiDslOptions]
public sealed record Material3FloatingToolbarOptions(
    UiWidget[]? Leading = null, UiWidget[]? Trailing = null, UiWidget? FloatingActionButton = null,
    Material3FloatingToolbarFabPosition FabPosition = Material3FloatingToolbarFabPosition.End,
    UiEdgeInsets? Padding = null, bool Vibrant = false, UiColor? ContainerColor = null, UiColor? ContentColor = null,
    UiColor? FabContainerColor = null, UiColor? FabContentColor = null,
    float? CornerRadius = null, Material3SurfaceCorners? Corners = null,
    float? ExpandedElevation = null, float? CollapsedElevation = null, bool ScrollableActions = true,
    bool ReducedMotion = false, Material3FabMotionTiming? Timing = null, UiBinding<bool>? TouchExploration = null)
{
    /// <summary>Optional caller-owned collapse override that can be restored when the toolbar is recreated.</summary>
    /// <remarks>Touch exploration saves this choice separately from the normal expansion binding.</remarks>
    [UiDslOptions]
    public UiBinding<bool>? AccessibilityCollapsed { get; init; }

    /// <summary>Overrides the toolbar outline with polygon vertices or path contours.</summary>
    [UiDslOptions]
    public Material3SurfacePolygon? Polygon { get; init; }

    /// <summary>Uses straight cuts for the configured corner sizes.</summary>
    [UiDslOptions]
    public bool CutCorners { get; init; }

    /// <summary>Overrides expansion for a toolbar with a FAB. Use instead of <see cref="Timing"/>.</summary>
    [UiDslOptions]
    public Material3FloatingToolbarSpring? Spring { get; init; }
}

public static partial class Material
{
    private static readonly UiBinding<bool> AlwaysExpandedToolbar = new(static () => true, static _ => { });

    /// <summary>Creates a horizontal floating toolbar with expandable side actions or a persistent FAB.</summary>
    public static UiWidget HorizontalFloatingToolbar(string label, UiWidget[] actions, UiBinding<bool> expanded,
        Material3FloatingToolbarOptions? options = null)
        => CreateAdaptiveToolbar(label, actions, expanded, options, vertical: false);

    /// <summary>Creates a vertical floating toolbar with expandable bottom and top actions or a persistent FAB.</summary>
    public static UiWidget VerticalFloatingToolbar(string label, UiWidget[] actions, UiBinding<bool> expanded,
        Material3FloatingToolbarOptions? options = null)
        => CreateAdaptiveToolbar(label, actions, expanded, options, vertical: true);

    private static UiWidget CreateAdaptiveToolbar(string label, UiWidget[] actions, UiBinding<bool> expanded,
        Material3FloatingToolbarOptions? options, bool vertical)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(actions);
        ArgumentNullException.ThrowIfNull(expanded);
        options ??= new();
        var padding = options.Padding ?? new UiEdgeInsets(8, 8, 8, 8);
        if (options.FabPosition is not (Material3FloatingToolbarFabPosition.Start or Material3FloatingToolbarFabPosition.End)
            || !ValidSurfaceDimension(padding.Left) || !ValidSurfaceDimension(padding.Top)
            || !ValidSurfaceDimension(padding.Right) || !ValidSurfaceDimension(padding.Bottom)
            || !ValidSurfaceDimension(padding.Left + padding.Right) || !ValidSurfaceDimension(padding.Top + padding.Bottom)
            || !ValidSurfaceDimension(options.CornerRadius ?? 0) || !ValidSurfaceDimension(options.ExpandedElevation ?? 0)
            || !ValidSurfaceDimension(options.CollapsedElevation ?? 0))
            throw new ArgumentOutOfRangeException(nameof(options));
        if (options.CornerRadius.HasValue && options.Corners is not null || options.Polygon is not null &&
            (options.CornerRadius.HasValue || options.Corners is not null || options.CutCorners))
            throw new ArgumentException("Specify one toolbar outline.", nameof(options));
        var leading = options.Leading ?? [];
        var trailing = options.Trailing ?? [];
        var fab = options.FloatingActionButton;
        if (fab is not null && (leading.Length != 0 || trailing.Length != 0))
            throw new ArgumentException("A floating toolbar with a FAB has one actions slot.", nameof(options));
        if (options.Spring is { } spring)
        {
            if (fab is null || options.Timing is not null)
                throw new ArgumentException("A toolbar spring requires a FAB and replaces timed easing.", nameof(options));
            spring.Validate();
        }
        options.Corners?.Validate();
        var timing = options.Timing?.ToTransition();
        var widgets = new HashSet<UiWidget>(ReferenceEqualityComparer.Instance);
        if (fab is not null)
            widgets.Add(fab);
        foreach (var group in new[] { leading, actions, trailing })
            foreach (var widget in group)
            {
                ArgumentNullException.ThrowIfNull(widget);
                if (!widgets.Add(widget))
                    throw new ArgumentException("Each toolbar slot requires a distinct widget.", nameof(actions));
            }

        var content = Group(actions);
        if (fab is null)
        {
            return new AdaptiveFloatingToolbar(label, expanded, options, timing, padding, vertical,
                [Group(leading), content, Group(trailing)], content, null, canCollapse: leading.Length + trailing.Length != 0);
        }
        var main = options.ScrollableActions ? new UiScrollView(content,
            new UiScrollOptions(vertical ? UiScrollAxis.Vertical : UiScrollAxis.Horizontal) { HideScrollbars = true }) : content;
        var toolbar = new AdaptiveFloatingToolbar(label, expanded, options, timing, padding, vertical,
            [main, fab], content, fab, canCollapse: true);
        if (fab is FabActionButton button)
            button.SetToolbarColors(options.Vibrant, options.FabContainerColor, options.FabContentColor);
        return toolbar;

        UiWidget Group(UiWidget[] children)
        {
            var layout = new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min, CrossAxisAlignment: UiCrossAxisAlignment.Center)
                { MirrorInRightToLeft = true };
            return vertical ? Dux.Column(layout, children) : Dux.Row(layout, children);
        }
    }

    private sealed class AdaptiveFloatingToolbar(string label, UiBinding<bool> expanded, Material3FloatingToolbarOptions options,
        UiTransitionOptions? timing, UiEdgeInsets padding, bool vertical, UiWidget[] slots, UiWidget content, UiWidget? fab,
        bool canCollapse) : UiArrangedChildrenWidget(slots)
    {
        private const float ToolbarSize = 64, ExpandedFab = 56, CollapsedFab = 80, FabGap = 8;
        private readonly UiToolbarInputState _input = new();
        private readonly UiRect[] _clips = new UiRect[slots.Length];
        private readonly float _expandedElevation = MathF.Min(24, options.ExpandedElevation ?? (fab is null ? 0 : 1));
        private readonly float _collapsedElevation = MathF.Min(24, options.CollapsedElevation ?? 0);
        private MotionChannel _visibility, _balance, _standaloneElevation, _sideAlignmentOffset;
        private UiBoxShadow? _polygonShadow;
        private UiRect _surface;
        private bool _initialized, _forceCollapsed, _leadingFromEnd;

        internal override bool AllowsVisualOverflow => true;
        internal bool ExploreByTouch(UiImmediateContext ui) => ui.HostScreenReaderEnabled || options.TouchExploration?.Value == true;
        internal bool HasFab => fab is not null;
        internal UiBinding<bool>? ScrollExpansion => canCollapse ? expanded : null;
        private bool AccessibilityCollapsed => options.AccessibilityCollapsed?.Value ?? _forceCollapsed;
        private bool IsOpen(UiImmediateContext ui) => !canCollapse || !AccessibilityCollapsed && (ExploreByTouch(ui) || expanded.Value);
        private bool Reduced(UiImmediateContext ui) => options.ReducedMotion || ui.HostPrefersReducedMotion || ui.ButtonTheme.ForcedColors.HasValue;
        private UiTransitionOptions? SpatialTiming(UiImmediateContext ui) =>
            options.Spring is null ? timing ?? Material3Theme.CustomMotion(ui.ButtonTheme)?.Spatial : null;
        private float MotionProgress(UiImmediateContext ui) => !_initialized || Reduced(ui)
            || SpatialTiming(ui) is { ReducedMotion: true } or { TotalDurationSeconds: 0 }
            ? IsOpen(ui) ? 1 : 0
            : _visibility.Sample(ui.GetTime());

        protected override void RenderControl(UiImmediateContext ui)
        {
            var theme = ui.ButtonTheme;
            var reduced = Reduced(ui);
            var open = IsOpen(ui);
            var spring = options.Spring;
            var fallback = Material3Theme.Spring(theme, Material3SpringRole.FastSpatial);
            var damping = spring?.DampingRatio ?? fallback.DampingRatio;
            var stiffness = spring?.Stiffness ?? fallback.Stiffness;
            var motion = Material3Theme.CustomMotion(theme);
            var spatial = spring is null ? timing ?? motion?.Spatial : null;
            if (fab is null && canCollapse && !vertical)
            {
                // Keep the original alignment while a transition is visible. An interrupted
                // entrance moves the clip towards the exit edge from its displayed position.
                var atEndpoint = !_initialized || reduced || _visibility.Sample(ui.GetTime()) is <= 0 or >= 1;
                if (atEndpoint)
                    _leadingFromEnd = !open;
                _sideAlignmentOffset.Advance(ui, !_leadingFromEnd && !open ? 1 : 0, atEndpoint, damping, stiffness, spatial);
            }
            // Bound both displacement and velocity so a custom spring settles within its visibility threshold.
            var positionTolerance = spring is null ? .001 : spring.VisibilityThreshold / Math.Sqrt(2);
            var velocityTolerance = spring is null ? .02 : positionTolerance * Math.Sqrt(stiffness);
            var measuredProgress = fab is not null ? MotionProgress(ui) : 0;
            var visibleProgress = _visibility.Advance(ui, open ? 1 : 0, reduced, damping, stiffness, spatial, positionTolerance,
                velocityTolerance);
            // The parent can measure just before the spring snaps. Keep its stable outer box and update the inner geometry.
            if (fab is not null && measuredProgress != visibleProgress)
                DiscardPreparedArrangement();
            if (fab is null && canCollapse)
            {
                var effects = Material3Theme.Spring(theme, Material3SpringRole.DefaultEffects);
                _balance.Advance(ui, open ? 0 : 1, reduced, effects.DampingRatio, effects.Stiffness, motion?.Effects);
                if (!timing.HasValue && _expandedElevation != _collapsedElevation)
                    _standaloneElevation.Advance(ui, open ? _expandedElevation : _collapsedElevation, reduced, damping, stiffness,
                        motion?.Spatial, .05, .5);
            }
            _initialized = true;
            base.RenderControl(ui);
        }

        private float ShadowElevation(UiImmediateContext ui)
        {
            if (!canCollapse || _expandedElevation == _collapsedElevation)
                return _expandedElevation;
            if (Reduced(ui))
                return IsOpen(ui) ? _expandedElevation : _collapsedElevation;
            // The FAB variant uses the same progress for its layout and its toolbar's shadow.
            if (fab is not null)
                return Math.Clamp(float.Lerp(_collapsedElevation, _expandedElevation, Math.Clamp(MotionProgress(ui), -1, 1)), 0, 24);
            if (timing.HasValue)
                return float.Lerp(_collapsedElevation, _expandedElevation, Math.Clamp(MotionProgress(ui), 0, 1));
            return MathF.Max(0, _standaloneElevation.Sample(ui.GetTime()));
        }

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var box = context.LayoutConstraints;
            var max = new UiVector2(box.MaxWidth, box.MaxHeight);
            var rtl = !vertical && context.RightToLeft;
            var before = vertical ? padding.Top : rtl ? padding.Right : padding.Left;
            var after = vertical ? padding.Bottom : rtl ? padding.Left : padding.Right;
            var crossStart = vertical ? padding.Left : padding.Top;
            var crossEnd = vertical ? padding.Right : padding.Bottom;
            var crossMax = MathF.Max(0, Cross(max) - (crossStart + crossEnd));
            var innerMax = MathF.Max(0, Main(max) - (before + after));
            // Keep action groups at natural length while the viewport animates. Measuring a rigid
            // flex row at its visible length would make it throw as soon as a slot starts closing.
            var constraints = ChildConstraints(float.PositiveInfinity, crossMax);
            var motionProgress = MotionProgress(context.Immediate);
            var progress = Math.Clamp(motionProgress, 0, 1);
            if (fab is not null)
            {
                var actionMax = MathF.Max(0, innerMax - (ExpandedFab + FabGap));
                var natural = context.MeasureConstrained(content, constraints);
                var naturalMain = Main(natural);
                var naturalCross = Cross(natural);
                var full = MathF.Min(Main(max), MathF.Min(naturalMain, actionMax) + before + after);
                var barCross = MathF.Max(ToolbarSize, naturalCross + crossStart + crossEnd);
                var size = box.Constrain(Vector(MathF.Max(CollapsedFab, full + ExpandedFab + FabGap), MathF.Max(CollapsedFab, barCross)));
                var main = Main(size);
                var cross = Cross(size);
                // Size follows the spring beyond the resting values; the viewport and its footprint stay bounded.
                var edge = float.Lerp(CollapsedFab, ExpandedFab, Math.Clamp(motionProgress, -1, 2));
                var available = MathF.Min(main, cross);
                if (available < CollapsedFab)
                    edge = MathF.Min(available, edge);
                var start = options.FabPosition == Material3FloatingToolbarFabPosition.Start;
                bounds[1] = Rect(start ? 0 : main - edge, edge, (cross - edge) * .5f, edge);
                // The toolbar animates around its expanded edge while the FAB grows independently.
                var extent = full * progress;
                var barStart = start ? main - full : full - extent;
                var barHeight = MathF.Min(barCross, cross);
                var barY = (cross - barHeight) * .5f;
                _surface = Rect(barStart, extent, barY, barHeight);
                var actionLength = MathF.Max(0, extent - before - after);
                var actionHeight = MathF.Min(naturalCross, MathF.Max(0, barHeight - crossStart - crossEnd));
                var actionY = barY + MathF.Min(crossStart, barHeight) +
                    MathF.Max(0, barHeight - crossStart - crossEnd - actionHeight) * .5f;
                var actionOrigin = barStart + MathF.Min(extent, before);
                bounds[0] = Rect(actionOrigin, options.ScrollableActions ? actionLength : naturalMain, actionY, actionHeight);
                _clips[0] = Intersect(Rect(actionOrigin, actionLength, actionY, actionHeight), _surface);
                return size;

                UiRect Rect(float x, float w, float y, float h) => LocalRect(x, w, y, h, main, rtl);
            }

            var center = context.MeasureConstrained(content, constraints);
            var first = progress > 0 ? context.MeasureConstrained(Children[0], constraints) : default;
            var last = progress > 0 ? context.MeasureConstrained(Children[2], constraints) : default;
            var balance = BalancedPadding(context, center);
            var centerLength = MathF.Min(innerMax, Main(center));
            var mainBalance = MathF.Min(innerMax - centerLength, Main(balance));
            var sideSpace = innerMax - centerLength - mainBalance;
            var firstLength = MathF.Min(sideSpace, Main(first) * progress);
            var lastLength = MathF.Min(sideSpace - firstLength, Main(last) * progress);
            var maxChildCross = MathF.Max(Cross(center) + Cross(balance), MathF.Max(Cross(first), Cross(last)));
            var centerStart = before + firstLength;
            var contentLength = centerStart + centerLength + mainBalance + lastLength + after;
            var total = box.Constrain(Vector(contentLength,
                MathF.Max(ToolbarSize, crossStart + maxChildCross + crossEnd)));
            var mainOffset = MathF.Max(0, Main(total) - contentLength) * .5f;
            _surface = new(0, 0, total.X, total.Y);
            var alignmentOffset = Math.Clamp(_sideAlignmentOffset.Sample(context.Immediate.GetTime()), 0, 1);
            SetSlot(bounds, 0, first, before, firstLength, ClipFromEnd(first, firstLength));
            SetSlot(bounds, 1, center, centerStart + MathF.Floor(mainBalance * .5f), centerLength, 0);
            SetSlot(bounds, 2, last, centerStart + centerLength + mainBalance, lastLength,
                Main(last) - lastLength - ClipFromEnd(last, lastLength));
            return total;

            float ClipFromEnd(UiVector2 natural, float visible)
            {
                var length = Main(natural);
                var hidden = length - visible;
                return vertical || _leadingFromEnd ? hidden : MathF.Min(hidden, length * alignmentOffset);
            }

            void SetSlot(Span<UiRect> positions, int index, UiVector2 natural, float x, float visible, float hiddenStart)
            {
                var cross = MathF.Min(Cross(natural), MathF.Max(0, Cross(total) - crossStart - crossEnd));
                var y = MathF.Min(crossStart, Cross(total)) + MathF.Max(0, Cross(total) - crossStart - crossEnd - cross) * .5f;
                var length = Main(natural);
                positions[index] = LocalRect(mainOffset + x - hiddenStart, length, y, cross, Main(total), rtl);
                _clips[index] = Intersect(LocalRect(mainOffset + x, visible, y, cross, Main(total), rtl), _surface);
            }
        }

        private UiVector2 BalancedPadding(UiControlContext context, UiVector2 center)
        {
            // When both side slots are present, the center uses the regular group spacing.
            var ui = context.Immediate;
            var hasVisibleSideActions = canCollapse && IsOpen(ui);
            if (hasVisibleSideActions && options.Leading is { Length: > 0 } && options.Trailing is { Length: > 0 })
                return default;
            var progress = !_initialized || !canCollapse || Reduced(ui)
                || Material3Theme.CustomMotion(ui.ButtonTheme)?.Effects is { ReducedMotion: true } or { DurationSeconds: 0 }
                ? hasVisibleSideActions ? 0 : 1
                : Math.Clamp(_balance.Sample(ui.GetTime()), 0, 1);
            if (progress <= 0 || content.GetInteractiveContentOffset(center, context.RightToLeft) is not { } offset)
                return default;
            var difference = (offset.Y - offset.X) * (2 * progress);
            return new(MathF.Floor(MathF.Max(0, difference) + .5f), MathF.Floor(MathF.Max(0, -difference) + .5f));
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var visibleSurface = Offset(_surface, root);
            var controls = new UiToolbarOptions(Vertical: vertical).WithInheritedDirection(ui.RightToLeft);
            var scope = ui.BeginToolbar<UiDefaultToolbarBehavior>(label, root, _input, controls);
            try
            {
                if (canCollapse && ui.ApplyAccessibilityExpansion(UiControlWidget.PrimaryControlId, root, IsOpen(ui)) is { } request)
                    ApplyExpansion(ui, request);

                var fabFirst = fab is not null && options.FabPosition == Material3FloatingToolbarFabPosition.Start;
                var traversalStart = fabFirst ? ui.CaptureTraversalPosition() : default;
                if (visibleSurface is { Width: > 0, Height: > 0 })
                    DrawSurface(ui, visibleSurface, layout, root);
                if (fab is not null)
                {
                    var traversalSplit = fabFirst ? ui.CaptureTraversalPosition() : default;
                    DrawFab(ui, layout[1], root);
                    if (fabFirst)
                        ui.PromoteTrailingTraversal(traversalStart, traversalSplit);
                }
            }
            finally { ui.EndToolbar(scope, _input); }
        }

        private void ApplyExpansion(UiImmediateContext ui, bool open)
        {
            if (ExploreByTouch(ui))
                SetAccessibilityCollapsed(!open);
            else
            {
                if (open && AccessibilityCollapsed)
                    SetAccessibilityCollapsed(false);
                expanded.Value = open;
            }
            RequestFrame();
        }

        private void SetAccessibilityCollapsed(bool value)
        {
            if (options.AccessibilityCollapsed is { } binding)
                binding.Value = value;
            else
                _forceCollapsed = value;
        }

        private void DrawSurface(UiImmediateContext ui, UiRect surface, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var context = new UiControlContext(ui);
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var defaultFill = options.Vibrant ? colors.PrimaryContainer : colors.SurfaceContainer;
            var fill = options.ContainerColor ?? defaultFill;
            var ink = theme.ForcedColors?.CanvasText ?? options.ContentColor ?? SurfaceContentColor(colors, defaultFill, theme.Text);
            var open = IsOpen(ui);
            var polygon = options.Polygon?.ForDirection(context.RightToLeft);
            var corners = options.Corners?.Resolve(new(surface.Width, surface.Height), context.RightToLeft);
            var radius = polygon is not null ? 0 : corners is { } contour
                ? contour.Uniform ? contour.TopLeft : 0
                : options.CornerRadius ?? MathF.Min(surface.Width, surface.Height) * .5f;
            if (options.CutCorners)
                corners ??= new UiCornerRadii(radius, radius, radius, radius).Fit(new(surface.Width, surface.Height));
            var style = new UiRoundedSurfaceStyle(theme.ForcedColors?.Canvas ?? fill, ink, radius, default, default,
                RoundBottomCorners: true, Polygon: polygon,
                Corners: options.CutCorners || corners is { Uniform: false } ? corners : null, CutCorners: options.CutCorners);
            if (theme.ForcedColors is null && context.IsPresentationPass && ShadowElevation(ui) is > 0 and var elevation)
            {
                var shadow = MaterialSurfaceShadow(elevation);
                if (polygon is null)
                    context.SoftBoxShadow(shadow, surface, style.FitRadius(surface), style.Corners, style.CutCorners);
                else
                {
                    _polygonShadow ??= new(shadow);
                    _polygonShadow.Options = shadow;
                    style.PaintShadow(context, surface, _polygonShadow);
                }
            }
            style.Paint(context, surface);
            using var shape = style.ClipContents(context, surface);
            using var text = context.BeginTextDefaults(new(Color: ink));
            var pointerBlocked = !style.ContainsPointer(surface, ui.GetMousePos()) ||
                fab is not null && ui.IsLayoutPointerInside(Offset(layout[1], root), surface);
            ui.PushStyleColor(UiStyleColor.Text, ink);
            try
            {
                for (var i = 0; i < (fab is null ? 3 : 1); i++)
                {
                    var clip = Offset(_clips[i], root);
                    if (clip.Width <= 0 || clip.Height <= 0)
                        continue;
                    var bounds = Offset(layout[i], root);
                    using var paintClip = context.Clip(clip);
                    if (open || fab is null && i == 1)
                    {
                        var actionTarget = canCollapse && fab is null && i == 1;
                        var start = actionTarget ? ui.StagedAccessibilityCount : 0;
                        ui.RenderParentDataChild(Children[i], null, bounds, clip, pointerBlocked);
                        if (actionTarget)
                            ShareExpansionWithActions(ui, start);
                    }
                    else
                        ui.RenderLayoutDecoration(Children[i], bounds, paintClip: clip);
                }
            }
            finally { ui.PopStyleColor(); }
        }

        private void DrawFab(UiImmediateContext ui, UiRect local, UiRect root)
        {
            if (local.Width > 0 && local.Height > 0)
            {
                var bounds = Offset(local, root);
                var left = MathF.Min(root.X, bounds.X);
                var top = MathF.Min(root.Y, bounds.Y);
                var right = MathF.Max(root.X + root.Width, bounds.X + bounds.Width);
                var bottom = MathF.Max(root.Y + root.Height, bounds.Y + bounds.Height);
                var start = ui.StagedAccessibilityCount;
                ui.RenderParentDataChild(fab!, null, bounds, new(left, top, right - left, bottom - top), clipToAllocation: false);
                ShareExpansionWithActions(ui, start);
            }
        }

        private void ShareExpansionWithActions(UiImmediateContext ui, int start)
        {
            if (ui.ApplyAccessibilityChildExpansion(PrimaryControlId, start, IsOpen(ui)) is { } open)
                ApplyExpansion(ui, open);
        }

        protected override void OnDispose()
        {
            _polygonShadow?.Dispose();
            base.OnDispose();
        }

        private UiVector2 Vector(float main, float cross) => vertical ? new(cross, main) : new(main, cross);
        private float Main(UiVector2 size) => vertical ? size.Y : size.X;
        private float Cross(UiVector2 size) => vertical ? size.X : size.Y;
        private UiBoxConstraints ChildConstraints(float main, float cross) => vertical ? new(0, cross, 0, main) : new(0, main, 0, cross);
        private UiRect LocalRect(float x, float width, float y, float height, float parent, bool rtl)
            => vertical ? new(y, x, height, width) : new(rtl ? parent - x - width : x, y, width, height);
        private static UiRect Offset(UiRect local, UiRect root) => local with { X = root.X + local.X, Y = root.Y + local.Y };
        private static UiRect Intersect(UiRect a, UiRect b)
        {
            var x = MathF.Max(a.X, b.X);
            var y = MathF.Max(a.Y, b.Y);
            return new(x, y, MathF.Max(0, MathF.Min(a.X + a.Width, b.X + b.Width) - x),
                MathF.Max(0, MathF.Min(a.Y + a.Height, b.Y + b.Height) - y));
        }

    }
}
