using Duxel.Core;

namespace Duxel.Material3;

public enum Material3MenuAnchorPosition
{
    Below, Above, Left, Right, Start, End
}

/// <summary>Parameters for computing a custom menu position in window coordinates.</summary>
public readonly record struct Material3MenuPlacementContext(UiRect Anchor, UiVector2 MenuSize, UiRect Window, bool RightToLeft);

/// <summary>Position, offsets and dismissal for a Material menu.</summary>
[UiDslOptions]
public sealed record Material3MenuPopupOptions(Material3MenuAnchorPosition Position = Material3MenuAnchorPosition.Below,
    float OffsetX = 0, float OffsetY = 0, bool DismissOnOutsidePress = true, bool DismissOnEscape = true, bool Focusable = true,
    UiBinding<float>? ScrollOffset = null, UiMenuScrollOptions? Scroll = null)
{
    private Func<Material3MenuPlacementContext, UiVector2>? CustomPlacement { get; init; }

    /// <summary>Uses a custom window-relative top-left position. The configured offsets are still applied.</summary>
    public Material3MenuPopupOptions WithPlacement(Func<Material3MenuPlacementContext, UiVector2> placement)
        => this with { CustomPlacement = placement ?? throw new ArgumentNullException(nameof(placement)) };

    internal UiMenuOptions Apply(UiMenuOptions existing, bool anchored)
    {
        if ((uint)Position > (uint)Material3MenuAnchorPosition.End || !float.IsFinite(OffsetX) || !float.IsFinite(OffsetY))
            throw new ArgumentOutOfRangeException(nameof(Material3MenuPopupOptions));
        if (existing.Positioning is not null)
            throw new ArgumentException("Specify either Material popup options or Core positioning.", nameof(existing));
        return existing with
        {
            ArrangePopup = (target, size, window, rtl) =>
            {
                var offset = new UiVector2(rtl ? -OffsetX : OffsetX, OffsetY);
                if (CustomPlacement is not { } place)
                    return MaterialMenuPlacement.Arrange(target, size, window, rtl, Position, offset, anchored ? 8 : 0);
                var origin = place(new(target, size, window, rtl));
                var bounds = new UiRect(origin.X + offset.X, origin.Y + offset.Y, size.X, size.Y);
                UiPopupPlacement.ValidateRect(bounds);
                return bounds;
            },
            KeepOpenOnOutsidePress = !DismissOnOutsidePress,
            KeepOpenOnEscape = !DismissOnEscape,
            PointerOnly = !Focusable,
            ScrollOffsetBinding = ScrollOffset,
            Scroll = Scroll
        };
    }
}

internal static class MaterialMenuPlacement
{
    private const float VerticalMargin = 48;

    internal static UiRect Dropdown(UiRect target, UiVector2 size, UiRect window, bool rightToLeft)
        => Arrange(target, size, window, rightToLeft, Material3MenuAnchorPosition.Below, default, 0);

    internal static UiRect Anchored(UiRect target, UiVector2 size, UiRect window, bool rightToLeft)
        => Arrange(target, size, window, rightToLeft, Material3MenuAnchorPosition.Below, default, 8);

    internal static UiRect Exposed(UiRect target, UiVector2 size, UiRect window, bool rightToLeft)
        => Arrange(target, size, window, rightToLeft, Material3MenuAnchorPosition.Below, default, 0, exposed: true);

    internal static float ExposedHeightLimit(UiRect anchor, UiRect window)
    {
        var end = window.Y + window.Height;
        var anchorEnd = anchor.Y + anchor.Height;
        if (anchor.Y > end || anchorEnd < window.Y)
            return MathF.Max(0, window.Height - 2 * VerticalMargin);
        var above = anchor.Y - (window.Y + VerticalMargin);
        var below = end - VerticalMargin - anchorEnd;
        return MathF.Max(0, MathF.Max(above, below));
    }

    internal static UiRect Arrange(UiRect target, UiVector2 size, UiRect window, bool rtl,
        Material3MenuAnchorPosition position, UiVector2 offset, float horizontalMargin, bool exposed = false)
    {
        var end = window.X + window.Width;
        var bottom = window.Y + window.Height;
        var targetEnd = target.X + target.Width;
        var targetBottom = target.Y + target.Height;
        var nearLeft = target.X + target.Width * .5f < window.X + window.Width * .5f;
        var nearTop = target.Y + target.Height * .5f < window.Y + window.Height * .5f;
        var edgeX = nearLeft ? window.X : end - size.X;
        var edgeY = nearTop ? window.Y : bottom - size.Y;
        var left = target.X - size.X;
        var right = targetEnd;
        var alignLeft = target.X;
        var alignRight = targetEnd - size.X;
        var above = target.Y - size.Y;
        var below = targetBottom;
        var verticalPosition = position is Material3MenuAnchorPosition.Above or Material3MenuAnchorPosition.Below;
        var preferLeft = position == Material3MenuAnchorPosition.Left ||
            position == (rtl ? Material3MenuAnchorPosition.End : Material3MenuAnchorPosition.Start);
        ReadOnlySpan<float> xCandidates = verticalPosition
            ? [rtl ? alignRight : alignLeft, rtl ? alignLeft : alignRight]
            : [preferLeft ? left : right, preferLeft ? right : left];
        var x = FindAxis(xCandidates, edgeX, size.X, window.X, end, horizontalMargin, horizontalMargin, offset.X);
        ReadOnlySpan<float> yCandidates = position switch
        {
            Material3MenuAnchorPosition.Above => [above, below, target.Y - size.Y * .5f],
            Material3MenuAnchorPosition.Below when exposed => [below, above],
            Material3MenuAnchorPosition.Below => [below, above, target.Y - size.Y * .5f],
            _ => [target.Y, targetBottom - size.Y]
        };
        var y = FindAxis(yCandidates, edgeY, size.Y, window.Y, bottom, exposed ? 0 : VerticalMargin, VerticalMargin, offset.Y);
        return new(x, y, size.X, size.Y);
    }

    private static float FindAxis(ReadOnlySpan<float> candidates, float edge, float size, float start, float end,
        float fitMargin, float edgeMargin, float offset)
    {
        foreach (var position in candidates)
        {
            var candidate = position + offset;
            if (candidate >= start + fitMargin && candidate <= end - fitMargin - size)
                return candidate;
        }
        var first = start + edgeMargin;
        var last = end - edgeMargin - size;
        return last <= first ? start + (end - start - size) * .5f : Math.Clamp(edge + offset, first, last);
    }
}
