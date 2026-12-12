using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Surface colors, window insets and placement for a wide navigation rail.</summary>
[UiDslOptions]
public sealed record Material3WideNavigationRailOptions(UiColor? ContainerColor = null, UiColor? ContentColor = null,
    UiColor? ModalContainerColor = null, UiColor? ModalContentColor = null, UiColor? ModalScrimColor = null,
    UiEdgeInsets? WindowInsets = null, UiEdgeInsets? ContentPadding = null, UiWidget? Header = null,
    UiMainAxisAlignment Arrangement = UiMainAxisAlignment.Start, Material3SurfaceCorners? Corners = null,
    Material3SurfaceCorners? ModalCorners = null, float ExpandedHeaderTopPadding = 0);

public static partial class Material
{
    private const float WideRailCollapsedWidth = 96;
    private const float WideRailExpandedMinWidth = 220;
    private const float WideRailExpandedMaxWidth = 360;
    private const float WideRailTopPadding = 44;
    private const float WideRailHeaderGap = 40;

    /// <summary>Arranges directly supplied wide-rail destinations and an optional independent header.</summary>
    public static UiWidget WideNavigationRail(UiWidget[] children, UiBinding<bool>? expanded = null,
        Material3WideNavigationRailOptions? options = null, string? label = null, bool reducedMotion = false)
        => new WideRailChildren(children, label ?? "", expanded, ValidateWideRailOptions(options), reducedMotion, modal: false);

    private static Material3WideNavigationRailOptions ValidateWideRailOptions(Material3WideNavigationRailOptions? options)
    {
        options ??= new();
        new UiContainerOptions(Padding: options.WindowInsets ?? default).Validate();
        new UiContainerOptions(Padding: options.ContentPadding ?? default).Validate();
        if ((uint)options.Arrangement > (uint)UiMainAxisAlignment.SpaceEvenly ||
            !ValidSurfaceDimension(options.ExpandedHeaderTopPadding))
            throw new ArgumentOutOfRangeException(nameof(options));
        options.Corners?.Validate();
        options.ModalCorners?.Validate();
        return options;
    }

    private readonly record struct WideRailLayout(float Progress, float MinimumWidth, float FullWidth, float Gap)
    {
        internal float WidthFor(float intrinsic) => intrinsic <= WideRailExpandedMinWidth ? MinimumWidth : LimitWidth(intrinsic);

        internal float LimitWidth(float width) => Math.Clamp(width, MinimumWidth, MathF.Max(MinimumWidth, FullWidth));
    }

    private struct WideRailLayoutMotion
    {
        private UiFloatSpringAnimation _minimumWidth, _fullWidth, _gap;
        private float _previousWidth;

        internal float ResolveWidth(WideRailLayout layout, float expandedWidth, bool expanded)
            => _previousWidth = expanded ? expandedWidth : layout.LimitWidth(_previousWidth);

        internal WideRailLayout Advance(UiImmediateContext ui, bool expanded, bool reducedMotion, bool scheduleFrame)
        {
            var now = ui.GetTime();
            var theme = ui.GetStyle();
            var snap = reducedMotion || ui.HostPrefersReducedMotion || theme.ForcedColors.HasValue;
            var spring = Material3Theme.Spring(theme, Material3SpringRole.DefaultSpatial);
            var min = _minimumWidth.Advance(now, expanded ? WideRailExpandedMinWidth : WideRailCollapsedWidth, snap, spring);
            var full = _fullWidth.Advance(now, expanded ? WideRailExpandedMaxWidth : WideRailCollapsedWidth, snap, spring);
            var gap = _gap.Advance(now, expanded ? 0 : 4, snap, spring);
            if (scheduleFrame && (_minimumWidth.IsRunning || _fullWidth.IsRunning || _gap.IsRunning))
                ui.RequestFrameAt(now + 1d / 60);
            var scale = ui.ContentScale;
            var progress = Math.Clamp((min - WideRailCollapsedWidth) / (WideRailExpandedMinWidth - WideRailCollapsedWidth), 0, 1);
            return new(progress, Round(MathF.Max(WideRailCollapsedWidth, min)),
                Round(Math.Clamp(full, WideRailCollapsedWidth, WideRailExpandedMaxWidth)), MathF.Max(0, Round(gap)));

            float Round(float value) => MathF.Floor(value * scale + .5f) / scale;
        }
    }

    private static UiEdgeInsets WideRailWindowInsets(UiImmediateContext ui, UiEdgeInsets? requested, bool includeIme = false)
    {
        var bars = ui.WindowInsets.SystemBars;
        var system = requested ?? (ui.RightToLeft ? bars with { Left = 0 } : bars with { Right = 0 });
        return ui.RemainingWindowInsets(includeIme ? new UiWindowInsets(system, ui.WindowInsets.Ime).SafeDrawing : system);
    }

    private sealed class WideRailChildren(UiWidget[] children, string label, UiBinding<bool>? expanded,
        Material3WideNavigationRailOptions options, bool reducedMotion, bool modal)
        : DirectNavigationChildren(WideRailSlots(children, options.Header), label)
    {
        private readonly int _firstItem = options.Header is null ? 0 : 1;
        private WideRailLayoutMotion _expansionMotion;

        protected override bool CanRetainArrangement => expanded is null && base.CanRetainArrangement;
        protected override bool ShouldRenderChild(int index) => index >= _firstItem;
        private UiEdgeInsets ContentPadding => options.ContentPadding ?? new(0, WideRailTopPadding, 0, 0);

        internal float MeasureIntrinsicWidth(UiControlContext context, float available)
        {
            var ui = context.Immediate;
            var insets = WideRailWindowInsets(ui, options.WindowInsets, includeIme: true);
            using var window = ui.BeginWindowInsetsConsumption(insets);
            var padding = ContentPadding;
            var horizontal = padding.Left + padding.Right;
            var width = MathF.Max(0, available - horizontal);
            return MathF.Min(available, horizontal + MeasureWidestChild(context, width, float.PositiveInfinity, intrinsic: true));
        }

        private float MeasureWidestChild(UiControlContext context, float width, float height, bool intrinsic = false)
        {
            var widest = 0f;
            foreach (var child in Children)
            {
                var childWidth = intrinsic && child is NavigationChild<WideRailDestinations> item
                    ? item.MeasureExpandedRailItemWidth(context, width)
                    : context.MeasureConstrained(child, new(0, width, 0, height)).X;
                widest = MathF.Max(widest, childWidth);
            }
            return widest;
        }

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var ui = context.Immediate;
            var isExpanded = expanded?.Value == true;
            var railLayout = _expansionMotion.Advance(ui, isExpanded, reducedMotion || modal,
                scheduleFrame: !ui.IsMeasuring);
            var limits = context.LayoutConstraints;
            var remaining = WideRailWindowInsets(ui, options.WindowInsets, includeIme: modal && isExpanded);
            using var window = ui.BeginWindowInsetsConsumption(remaining);
            // The compact host and the drawer body already reserve the modal rail's window insets.
            var insets = modal ? default : remaining;
            var contentPadding = ContentPadding;
            var left = insets.Left + contentPadding.Left;
            var right = insets.Right + contentPadding.Right;
            var top = insets.Top + contentPadding.Top;
            var bottom = insets.Bottom + contentPadding.Bottom;
            var surfaceWidth = MathF.Min(WideRailExpandedMaxWidth, limits.MaxWidth - insets.Left - insets.Right);
            var maxWidth = MathF.Max(0, surfaceWidth - contentPadding.Left - contentPadding.Right);
            var maxHeight = MathF.Max(0, limits.MaxHeight - top - bottom);
            var widest = isExpanded && railLayout.FullWidth > railLayout.MinimumWidth && limits.MinWidth < limits.MaxWidth
                ? MeasureWidestChild(context, maxWidth, maxHeight, intrinsic: true)
                : railLayout.MinimumWidth;
            var width = limits.Constrain(new(
                MathF.Min(maxWidth, _expansionMotion.ResolveWidth(railLayout, railLayout.WidthFor(widest), isExpanded)) + left + right,
                0)).X;
            var innerWidth = MathF.Max(0, width - left - right);
            var occupied = 0f;
            if (_firstItem != 0)
            {
                var headerTop = MathF.Min(maxHeight, modal && isExpanded ? options.ExpandedHeaderTopPadding : 0);
                var header = context.MeasureConstrained(Children[0], new(0, innerWidth, 0, maxHeight - headerTop));
                bounds[0] = new(context.RightToLeft ? width - right - header.X : left, top + headerTop, header.X, header.Y);
                occupied = MathF.Min(maxHeight, headerTop + header.Y + (header.Y > 0 && bounds.Length > 1 ? WideRailHeaderGap : 0));
            }

            var gap = railLayout.Gap;
            var itemsStart = occupied;
            for (var index = _firstItem; index < bounds.Length; index++)
            {
                var minWidth = Children[index] is NavigationChild<WideRailDestinations> ? innerWidth : 0;
                var size = context.MeasureConstrained(Children[index], new(minWidth, innerWidth, 0, maxHeight - occupied));
                bounds[index] = new(context.RightToLeft ? width - right - size.X : left, top + occupied, size.X, size.Y);
                occupied = MathF.Min(maxHeight, occupied + size.Y + (index + 1 < bounds.Length ? gap : 0));
            }

            var height = float.IsFinite(limits.MaxHeight) ? limits.MaxHeight
                : limits.Constrain(new(width, top + occupied + bottom)).Y;
            var free = MathF.Max(0, height - top - bottom - occupied);
            var itemCount = bounds.Length - _firstItem;
            if (itemCount > 0)
            {
                var (offset, extraGap) = UiLayoutDistribution.Distribute(options.Arrangement, free, itemCount, 0);
                if (options.Arrangement == UiMainAxisAlignment.Center)
                {
                    var center = (height + insets.Top - insets.Bottom - (occupied - itemsStart)) / 2;
                    offset = Math.Clamp(center - top - itemsStart, 0, free);
                }
                for (var index = _firstItem; index < bounds.Length; index++)
                    bounds[index] = bounds[index] with { Y = bounds[index].Y + offset + (index - _firstItem) * extraGap };
            }
            return new(width, height);
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var context = new UiControlContext(ui);
            var useModalColors = modal && expanded?.Value == true;
            var style = WideRailSurfaceStyle(context, root, options, useModalColors);
            if (!modal)
                style.Paint(context, root);
            using var clip = modal ? default : style.ClipContents(context, root, 1);
            using var insets = ui.BeginWindowInsetsConsumption(WideRailWindowInsets(ui, options.WindowInsets, useModalColors));
            using var text = ui.BeginTextDefaults(new(Color: style.Foreground));
            ui.PushStyleColor(UiStyleColor.Text, style.Foreground);
            try
            {
                if (_firstItem != 0)
                {
                    var header = layout[0] with { X = root.X + layout[0].X, Y = root.Y + layout[0].Y };
                    ui.RenderParentDataChild(Children[0], null, header, root);
                }
                base.RenderArrangedChildren(ui, layout, root);
            }
            finally { ui.PopStyleColor(); }
        }
    }

    private static UiWidget[] WideRailSlots(UiWidget[] children, UiWidget? header)
    {
        ArgumentNullException.ThrowIfNull(children);
        return header is null ? children : [header, .. children];
    }

    private static UiRoundedSurfaceStyle WideRailSurfaceStyle(UiControlContext context, UiRect bounds,
        Material3WideNavigationRailOptions? options, bool modal)
    {
        ref readonly var palette = ref Material3Theme.Colors(context.Theme);
        var forced = context.Theme.ForcedColors;
        var container = modal ? options?.ModalContainerColor ?? palette.SurfaceContainer : options?.ContainerColor ?? palette.Surface;
        var content = modal && options is null ? palette.OnSurface : (modal ? options?.ModalContentColor : options?.ContentColor) ??
            SurfaceContentColor(in palette, container, context.TextDefaults.Color ?? context.Theme.Text);
        var explicitCorners = modal ? options?.ModalCorners : options?.Corners;
        var themeShape = modal && explicitCorners is null ? Material3Theme.Shapes(context.Theme)?.Large : null;
        var size = new UiVector2(bounds.Width, bounds.Height);
        var corners = explicitCorners?.Resolve(size, context.RightToLeft) ?? themeShape?.Resolve(size, context.RightToLeft);
        return new(forced?.Canvas ?? container, forced?.CanvasText ?? content,
            modal && corners is null ? 16 : 0,
            modal && forced is null ? MaterialSurfaceShadow(3) : default,
            options?.ModalScrimColor ?? ScrimColor(context.Theme), RoundBottomCorners: true,
            BorderColor: modal ? forced?.CanvasText ?? default : default,
            BorderWidth: modal && forced.HasValue ? 1 : 0, Corners: corners, CutCorners: themeShape?.CutCorners == true);
    }
}
