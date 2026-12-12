using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Appearance and motion settings for a standalone short-bar destination.</summary>
[UiDslOptions]
public sealed record Material3ShortNavigationBarItemOptions(
    Material3NavigationIconPosition IconPosition = Material3NavigationIconPosition.Top,
    Material3NavigationItemColors? Colors = null, bool IconOnly = false, bool ReducedMotion = false);

public static partial class Material
{
    /// <summary>Creates a destination whose selection is read from the caller and whose activation invokes the caller's action.</summary>
    public static UiWidget ShortNavigationBarItem(string label, UiBinding<bool> selected, Action onClick, UiWidget icon,
        UiWidget? labelContent = null, bool enabled = true, Material3ShortNavigationBarItemOptions? options = null,
        UiInteractionSource? interactionSource = null)
    {
        var position = options?.IconPosition ?? Material3NavigationIconPosition.Top;
        if ((uint)position > (uint)Material3NavigationIconPosition.Start)
            throw new ArgumentOutOfRangeException(nameof(options));
        return CreateNavigationChild<ShortDestinations>(label, selected, onClick, icon, labelContent, enabled,
            alwaysShowLabel: true, options?.IconOnly ?? false, options?.Colors, options?.ReducedMotion ?? false,
            interactionSource, position);
    }

    private sealed class ShortNavigationChildren(UiWidget[] children, Material3ShortNavigationBarArrangement arrangement,
        string label) : DirectNavigationChildren(children, label)
    {
        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var limits = context.LayoutConstraints;
            var bounded = float.IsFinite(limits.MaxWidth);
            if (bounds.IsEmpty)
                return limits.Constrain(new(bounded ? limits.MaxWidth : 0, ShortNavigationBarMinHeight));

            var (minimum, maximum) = bounded ? ShortNavigationLaneWidths(limits.MaxWidth, bounds.Length, arrangement)
                : (0, float.PositiveInfinity);
            var occupied = 0f;
            var height = ShortNavigationBarMinHeight;
            for (var index = 0; index < bounds.Length; index++)
            {
                var child = Children[index];
                var measured = context.MeasureConstrained(child, new(0, maximum, 0, limits.MaxHeight));
                var width = bounded ? Math.Clamp(measured.X, minimum, maximum) : measured.X;
                var measuredHeight = minimum == maximum || !bounded ? measured.Y
                    : context.MeasureConstrained(child, new(0, minimum, 0, limits.MaxHeight)).Y;
                height = MathF.Max(height, measuredHeight);
                bounds[index] = new(occupied, 0, width, 0);
                occupied += width;
            }

            var size = limits.Constrain(new(bounded ? limits.MaxWidth : occupied, height));
            return PlaceShortNavigationLanes(bounds, occupied, size, context.RightToLeft);
        }

    }
}
