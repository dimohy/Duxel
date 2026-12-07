using Duxel.Core;

namespace Duxel.Material3;

/// <summary>The logical end of the toolbar that holds the FAB. Vertical toolbars use top and bottom.</summary>
public enum Material3FloatingToolbarFabPosition { Start, End }

/// <summary>Configures a floating toolbar's slots, colors, outline and expansion.</summary>
[UiDslOptions]
public sealed record Material3FloatingToolbarOptions(
    UiWidget[]? Leading = null, UiWidget[]? Trailing = null, UiWidget? FloatingActionButton = null,
    Material3FloatingToolbarFabPosition FabPosition = Material3FloatingToolbarFabPosition.End,
    UiEdgeInsets? Padding = null, bool Vibrant = false, UiColor? ContainerColor = null, UiColor? ContentColor = null,
    UiColor? FabContainerColor = null, UiColor? FabContentColor = null,
    float? CornerRadius = null, Material3SurfaceCorners? Corners = null,
    float? ExpandedElevation = null, float? CollapsedElevation = null, bool ScrollableActions = false,
    bool ReducedMotion = false, Material3FabMotionTiming? Timing = null, UiBinding<bool>? TouchExploration = null);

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
        if (options.CornerRadius.HasValue && options.Corners is not null)
            throw new ArgumentException("Specify one toolbar outline.", nameof(options));
        var leading = options.Leading ?? [];
        var trailing = options.Trailing ?? [];
        var fab = options.FloatingActionButton;
        if (fab is not null && (leading.Length != 0 || trailing.Length != 0))
            throw new ArgumentException("A floating toolbar with a FAB has one actions slot.", nameof(options));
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
            // The vertical leading slot is at the bottom. Render slots in keyboard traversal order.
            var before = vertical ? trailing : leading;
            var after = vertical ? leading : trailing;
            return new AdaptiveFloatingToolbar(label, expanded, options, timing, padding, vertical,
                [Group(before), content, Group(after)], content, null, canCollapse: before.Length + after.Length != 0);
        }
        var main = options.ScrollableActions ? new UiScrollView(content,
            new UiScrollOptions(vertical ? UiScrollAxis.Vertical : UiScrollAxis.Horizontal)) : content;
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
        private VisibilityChannel _visibility = new(timing);
        private VisibilityChannel _balance = new(null);
        private MaterialEffectsSpring _standaloneElevation;
        private UiRect _surface;
        private bool _initialized, _forceCollapsed;

        internal override bool AllowsVisualOverflow => true;
        internal bool TouchExploration => options.TouchExploration?.Value == true;
        internal UiBinding<bool>? ScrollExpansion => canCollapse ? expanded : null;
        private bool IsOpen => !canCollapse || (TouchExploration ? !_forceCollapsed : expanded.Value);
        private bool HasVisibleSideActions => canCollapse && IsOpen;
        private bool Reduced(UiImmediateContext ui) => options.ReducedMotion || ui.HostPrefersReducedMotion || ui.ButtonTheme.ForcedColors.HasValue;
        private float Progress(UiImmediateContext ui) => !_initialized || Reduced(ui) ? IsOpen ? 1 : 0 : _visibility.Sample(ui.GetTime());

        protected override void RenderControl(UiImmediateContext ui)
        {
            if (!TouchExploration)
                _forceCollapsed = false;
            var expressive = Material3Theme.IsExpressive(ui.ButtonTheme);
            var reduced = Reduced(ui);
            var open = IsOpen;
            var damping = expressive ? .6 : .9;
            var stiffness = expressive ? 800 : 1400;
            _visibility.Advance(ui, open ? 1 : 0, reduced, damping, stiffness);
            if (fab is null && canCollapse)
            {
                _balance.Advance(ui, open ? 0 : 1, reduced, 1, 1600);
                if (!timing.HasValue && _expandedElevation != _collapsedElevation)
                    _standaloneElevation.Update(ui, open ? _expandedElevation : _collapsedElevation, reduced, damping, stiffness);
            }
            _initialized = true;
            base.RenderControl(ui);
        }

        private float ShadowElevation(UiImmediateContext ui)
        {
            if (!canCollapse || _expandedElevation == _collapsedElevation)
                return _expandedElevation;
            if (Reduced(ui))
                return IsOpen ? _expandedElevation : _collapsedElevation;
            // The FAB variant uses the same progress for its layout and its toolbar's shadow.
            if (fab is not null || timing.HasValue)
                return float.Lerp(_collapsedElevation, _expandedElevation, Progress(ui));
            return MathF.Max(0, _standaloneElevation.SamplePosition(ui.GetTime()));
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
            var progress = Progress(context.Immediate);
            if (fab is not null)
            {
                var actionMax = MathF.Max(0, innerMax - (ExpandedFab + FabGap));
                var natural = context.MeasureConstrained(content, constraints);
                var naturalMain = Main(natural);
                var naturalCross = Cross(natural);
                if (options.ScrollableActions && naturalMain > actionMax)
                    naturalCross += context.ScrollViewScrollbarThickness;
                var full = MathF.Min(Main(max), MathF.Min(naturalMain, actionMax) + before + after);
                var barCross = MathF.Max(ToolbarSize, naturalCross + crossStart + crossEnd);
                var size = box.Constrain(Vector(MathF.Max(CollapsedFab, full + ExpandedFab + FabGap), MathF.Max(CollapsedFab, barCross)));
                var main = Main(size);
                var cross = Cross(size);
                var edge = MathF.Min(MathF.Min(main, cross), float.Lerp(CollapsedFab, ExpandedFab, progress));
                var start = options.FabPosition == Material3FloatingToolbarFabPosition.Start;
                bounds[1] = Rect(start ? 0 : main - edge, edge, (cross - edge) * .5f, edge);
                var gap = MathF.Min(FabGap, main - edge);
                var extent = MathF.Min(full * progress, main - edge - gap);
                var barStart = start ? edge + gap : main - edge - gap - extent;
                var barHeight = MathF.Min(barCross, cross);
                var barY = (cross - barHeight) * .5f;
                _surface = Rect(barStart, extent, barY, barHeight);
                var actionLength = MathF.Max(0, full - before - after);
                var actionHeight = MathF.Min(naturalCross, MathF.Max(0, barHeight - crossStart - crossEnd));
                var actionY = barY + MathF.Min(crossStart, barHeight) +
                    MathF.Max(0, barHeight - crossStart - crossEnd - actionHeight) * .5f;
                var actionOrigin = (start ? barStart : barStart + extent - full) + before;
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
            var total = box.Constrain(Vector(centerStart + centerLength + mainBalance + lastLength + after,
                MathF.Max(ToolbarSize, crossStart + maxChildCross + crossEnd)));
            _surface = new(0, 0, total.X, total.Y);
            SetSlot(bounds, 0, first, before, firstLength, !IsOpen && !vertical);
            SetSlot(bounds, 1, center, centerStart + MathF.Floor(mainBalance * .5f), centerLength, false);
            SetSlot(bounds, 2, last, centerStart + centerLength + mainBalance, lastLength, IsOpen || vertical);
            return total;

            void SetSlot(Span<UiRect> positions, int index, UiVector2 natural, float x, float visible, bool endAnchor)
            {
                var cross = MathF.Min(Cross(natural), MathF.Max(0, Cross(total) - crossStart - crossEnd));
                var y = MathF.Min(crossStart, Cross(total)) + MathF.Max(0, Cross(total) - crossStart - crossEnd - cross) * .5f;
                var length = Main(natural);
                var leadingClip = endAnchor ? visible - length : 0;
                positions[index] = LocalRect(x + leadingClip, length, y, cross, Main(total), rtl);
                _clips[index] = Intersect(LocalRect(x, visible, y, cross, Main(total), rtl), _surface);
            }
        }

        private UiVector2 BalancedPadding(UiControlContext context, UiVector2 center)
        {
            // When both side slots are present, the center uses the regular group spacing.
            if (HasVisibleSideActions && options.Leading is { Length: > 0 } && options.Trailing is { Length: > 0 })
                return default;
            var ui = context.Immediate;
            var progress = !_initialized || !canCollapse || Reduced(ui)
                ? HasVisibleSideActions ? 0 : 1
                : _balance.Sample(ui.GetTime());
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
                if (canCollapse && ui.ApplyToolbarExpansion(root, IsOpen) is { } request)
                {
                    if (TouchExploration)
                        _forceCollapsed = !request;
                    expanded.Value = request;
                    RequestFrame();
                }

                var fabFirst = fab is not null && options.FabPosition == Material3FloatingToolbarFabPosition.Start;
                if (fabFirst)
                    DrawFab(ui, layout[1], root);
                if (visibleSurface is { Width: > 0, Height: > 0 })
                    DrawSurface(ui, visibleSurface, layout, root);
                if (fab is not null && !fabFirst)
                    DrawFab(ui, layout[1], root);
            }
            finally { ui.EndToolbar(scope, _input); }
        }

        private void DrawSurface(UiImmediateContext ui, UiRect surface, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var context = new UiControlContext(ui);
            var theme = context.Theme;
            var colors = Material3Theme.Colors(theme);
            var defaultFill = options.Vibrant ? colors.PrimaryContainer : colors.SurfaceContainer;
            var fill = options.ContainerColor ?? defaultFill;
            var ink = theme.ForcedColors?.CanvasText ?? options.ContentColor ?? SurfaceContentColor(colors, defaultFill, theme.Text);
            var open = IsOpen;
            var corners = options.Corners?.Resolve(new(surface.Width, surface.Height), context.RightToLeft);
            var radius = corners is { } contour
                ? contour.Uniform ? contour.TopLeft : 0
                : options.CornerRadius ?? MathF.Min(surface.Width, surface.Height) * .5f;
            var style = new UiRoundedSurfaceStyle(theme.ForcedColors?.Canvas ?? fill, ink, radius, default, default,
                RoundBottomCorners: true, Corners: corners is { Uniform: false } ? corners : null);
            if (theme.ForcedColors is null && ShadowElevation(ui) is > 0 and var elevation)
                context.SoftBoxShadow(MaterialSurfaceShadow(elevation), surface, style.FitRadius(surface), style.Corners);
            style.Paint(context, surface);
            using var shape = style.ClipContents(context, surface);
            using var text = context.BeginTextDefaults(new(Color: ink));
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
                        ui.RenderParentDataChild(Children[i], null, bounds, clip, !style.ContainsPointer(surface, ui.GetMousePos()));
                    else
                        ui.RenderLayoutDecoration(Children[i], bounds, paintClip: clip);
                }
            }
            finally { ui.PopStyleColor(); }
        }

        private void DrawFab(UiImmediateContext ui, UiRect local, UiRect root)
        {
            if (local.Width > 0 && local.Height > 0)
                ui.RenderParentDataChild(fab!, null, Offset(local, root), root, clipToAllocation: false);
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
