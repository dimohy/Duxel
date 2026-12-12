using Duxel.Core;

namespace Duxel.Material3;

/// <summary>A list outline. Corners may be circular or cut, and a polygon can supply an independent outline.</summary>
[UiDslOptions]
public sealed record Material3ListItemShape(float? CornerRadius = null, Material3SurfaceCorners? Corners = null,
    Material3SurfacePolygon? Polygon = null, bool CutCorners = false)
{
    internal void Validate()
    {
        if (CornerRadius is { } radius && (!float.IsFinite(radius) || radius < 0))
            throw new ArgumentOutOfRangeException(nameof(CornerRadius));
        if (Corners is not null && CornerRadius.HasValue || Polygon is not null && (Corners is not null || CornerRadius.HasValue || CutCorners))
            throw new ArgumentException("Specify one outline for a list item shape.");
        Corners?.Validate();
    }
}

/// <summary>List outlines in resting, selected and interactive states.</summary>
[UiDslOptions]
public sealed record Material3ListItemShapes(Material3ListItemShape? Resting = null, Material3ListItemShape? Selected = null,
    Material3ListItemShape? Pressed = null, Material3ListItemShape? Focused = null, Material3ListItemShape? Hovered = null,
    Material3ListItemShape? Dragged = null)
{
    internal void Validate()
    {
        Resting?.Validate();
        Selected?.Validate();
        Pressed?.Validate();
        Focused?.Validate();
        Hovered?.Validate();
        Dragged?.Validate();
    }
}

/// <summary>Optional color overrides for the corresponding slots of a list row.</summary>
[UiDslOptions]
public sealed record Material3ListItemPalette(UiColor? Container = null, UiColor? Headline = null,
    UiColor? Leading = null, UiColor? Trailing = null, UiColor? Overline = null, UiColor? Supporting = null);

/// <summary>Palettes for a list row's resting, selected, disabled and dragged states.</summary>
[UiDslOptions]
public sealed record Material3ListItemColors(Material3ListItemPalette? Resting = null, Material3ListItemPalette? Selected = null,
    Material3ListItemPalette? Disabled = null, Material3ListItemPalette? Dragged = null);

/// <summary>Shadow elevation in logical units when resting and dragging.</summary>
[UiDslOptions]
public sealed record Material3ListItemElevation(float Resting = 0, float Dragged = 8);

public static partial class Material
{
    private readonly record struct ListItemPaint(UiColor Container, UiColor Headline, UiColor Leading, UiColor Trailing,
        UiColor Overline, UiColor Supporting)
    {
        internal ListItemPaint With(Material3ListItemPalette? style) => style is null ? this :
            new(style.Container ?? Container, style.Headline ?? Headline, style.Leading ?? Leading,
                style.Trailing ?? Trailing, style.Overline ?? Overline, style.Supporting ?? Supporting);
    }

    private sealed class ListItemColorMotion(ListItemPaint initial, double time)
    {
        private MaterialColorTransition _container = new(initial.Container, time);
        private MaterialColorTransition _headline = new(initial.Headline, time);
        private MaterialColorTransition _leading = new(initial.Leading, time);
        private MaterialColorTransition _trailing = new(initial.Trailing, time);
        private MaterialColorTransition _overline = new(initial.Overline, time);
        private MaterialColorTransition _supporting = new(initial.Supporting, time);

        internal ListItemPaint Sample(UiImmediateContext ui, ListItemPaint target, bool snap)
        {
            var spring = Material3Theme.Spring(new UiControlContext(ui).Theme, Material3SpringRole.DefaultEffects);
            var now = ui.GetTime();
            var painted = new ListItemPaint(_container.Advance(now, target.Container, spring, snap),
                _headline.Advance(now, target.Headline, spring, snap), _leading.Advance(now, target.Leading, spring, snap),
                _trailing.Advance(now, target.Trailing, spring, snap), _overline.Advance(now, target.Overline, spring, snap),
                _supporting.Advance(now, target.Supporting, spring, snap));
            if (!_container.Settled || !_headline.Settled || !_leading.Settled || !_trailing.Settled ||
                !_overline.Settled || !_supporting.Settled)
                ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
            return painted;
        }
    }
}
