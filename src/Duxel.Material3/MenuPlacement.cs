using Duxel.Core;

namespace Duxel.Material3;

public enum Material3MenuAnchorPosition
{
    Below, Above, Left, Right, Start, End
}

/// <summary>Parameters for computing a custom menu position in window coordinates.</summary>
public readonly record struct Material3MenuPlacementContext(UiRect Anchor, UiVector2 MenuSize, UiRect Window, bool RightToLeft);

/// <summary>Ordered window-relative coordinates for the two independent placement axes.</summary>
public readonly record struct Material3MenuPlacementCandidates(ReadOnlyMemory<float> Horizontal, ReadOnlyMemory<float> Vertical);

/// <summary>An explicit top-left position measured from the available window area's origin.</summary>
[UiDslOptions]
public readonly record struct Material3MenuWindowPosition(float X, float Y);

/// <summary>Position, offsets and dismissal for a Material menu.</summary>
[UiDslOptions]
public sealed record Material3MenuPopupOptions(Material3MenuAnchorPosition Position = Material3MenuAnchorPosition.Below,
    float OffsetX = 0, float OffsetY = 0, bool DismissOnOutsidePress = true, bool DismissOnEscape = true, bool Focusable = true,
    UiBinding<float>? ScrollOffset = null, UiMenuScrollOptions? Scroll = null)
{
    private Func<Material3MenuPlacementContext, UiVector2>? CustomPlacement { get; init; }
    private Func<Material3MenuPlacementContext, Material3MenuPlacementCandidates>? CandidateProvider { get; init; }

    /// <summary>Caps the measured menu width in logical units before laying out its rows.</summary>
    [UiDslOptions] public float? MaximumWidth { get; init; }

    /// <summary>Sets ordered horizontal coordinates relative to the available window area.</summary>
    [UiDslOptions] public float[]? HorizontalCandidates { get; init; }

    /// <summary>Sets ordered vertical coordinates relative to the available window area.</summary>
    [UiDslOptions] public float[]? VerticalCandidates { get; init; }

    /// <summary>Uses the host work area and excludes system and keyboard insets from the popup viewport.</summary>
    [UiDslOptions] public bool UseWindowWorkArea { get; init; }

    /// <summary>Uses the top-left position before applying the offsets and clipping settings.</summary>
    [UiDslOptions] public Material3MenuWindowPosition? WindowPosition { get; init; }

    /// <summary>Fits explicit positions inside the available area and clips menu paint to that area.</summary>
    [UiDslOptions] public bool ClippingEnabled { get; init; } = true;

    /// <summary>Fits the menu on one side of the anchor within the usable window. True matches the anchor width; false measures the content.</summary>
    [UiDslOptions] public bool? MatchExposedAnchorWidth { get; init; }

    /// <summary>Requests dismissal on the desktop Back command independently of Escape.</summary>
    [UiDslOptions] public bool DismissOnBack { get; init; } = true;

    /// <summary>Handles outside presses, Escape, Back and accessible collapse. For a controlled menu, update its open binding to accept the request.</summary>
    [UiDslOptions] public Action? OnDismissRequest { get; init; }

    /// <summary>Uses a custom window-relative top-left position. The configured offsets are still applied.</summary>
    public Material3MenuPopupOptions WithPlacement(Func<Material3MenuPlacementContext, UiVector2> placement)
        => this with { CustomPlacement = placement ?? throw new ArgumentNullException(nameof(placement)), CandidateProvider = null, WindowPosition = null };

    /// <summary>Recalculates ordered placement candidates from the current anchor, menu and window bounds.</summary>
    public Material3MenuPopupOptions WithPlacementCandidates(
        Func<Material3MenuPlacementContext, Material3MenuPlacementCandidates> candidates)
        => this with { CandidateProvider = candidates ?? throw new ArgumentNullException(nameof(candidates)), CustomPlacement = null, WindowPosition = null };

    internal UiMenuOptions Apply(UiMenuOptions existing, bool anchored)
    {
        if ((uint)Position > (uint)Material3MenuAnchorPosition.End || !float.IsFinite(OffsetX) || !float.IsFinite(OffsetY))
            throw new ArgumentOutOfRangeException(nameof(Material3MenuPopupOptions));
        if (existing.Positioning is not null)
            throw new ArgumentException("Specify either Material popup options or Core positioning.", nameof(existing));
        var horizontal = HorizontalCandidates?.ToArray();
        var vertical = VerticalCandidates?.ToArray();
        if ((horizontal is not null || vertical is not null) && (CustomPlacement is not null || CandidateProvider is not null))
            throw new ArgumentException("Specify static placement candidates or a placement callback.");
        if (WindowPosition is { } position &&
            (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || CustomPlacement is not null ||
                CandidateProvider is not null || horizontal is not null || vertical is not null))
            throw new ArgumentException("Specify one finite window position or a candidate-based placement.", nameof(WindowPosition));
        MaterialMenuPlacement.ValidateCandidates(horizontal);
        MaterialMenuPlacement.ValidateCandidates(vertical);
        var exposed = MatchExposedAnchorWidth.HasValue;
        return existing.WithWidthLimit(MaximumWidth) with
        {
            ArrangePopup = (target, size, window, rtl) =>
            {
                var offset = new UiVector2(rtl ? -OffsetX : OffsetX, OffsetY);
                var context = new Material3MenuPlacementContext(target, size, window, rtl);
                if (CustomPlacement is not null || WindowPosition.HasValue)
                {
                    var origin = CustomPlacement is { } place ? place(context)
                        : new UiVector2(window.X + WindowPosition!.Value.X, window.Y + WindowPosition.Value.Y);
                    var bounds = new UiRect(origin.X + offset.X, origin.Y + offset.Y, size.X, size.Y);
                    UiPopupPlacement.ValidateRect(bounds);
                    return ClippingEnabled ? MaterialMenuPlacement.Fit(bounds, window) : bounds;
                }
                var margin = anchored && !exposed ? 8 : 0;
                var fallback = MaterialMenuPlacement.Arrange(target, size, window, rtl, Position, offset, margin, exposed);
                if (CandidateProvider is { } provider)
                {
                    var candidates = provider(context);
                    return MaterialMenuPlacement.ApplyCandidates(fallback, window, offset, margin, candidates.Horizontal, candidates.Vertical);
                }
                if (horizontal is null && vertical is null)
                    return fallback;
                return MaterialMenuPlacement.ApplyCandidates(fallback, window, offset, margin,
                    horizontal is null ? null : new ReadOnlyMemory<float>(horizontal),
                    vertical is null ? null : new ReadOnlyMemory<float>(vertical));
            },
            KeepOpenOnOutsidePress = !DismissOnOutsidePress,
            KeepOpenOnEscape = !DismissOnEscape,
            DismissOnBack = DismissOnBack,
            PointerOnly = !Focusable,
            ScrollOffsetBinding = ScrollOffset,
            Scroll = Scroll,
            UseWindowWorkArea = UseWindowWorkArea,
            AllowPopupOutsideWorkArea = !ClippingEnabled,
            MatchAnchorWidth = MatchExposedAnchorWidth == true,
            MeasurePopupHeightLimit = exposed ? MaterialMenuPlacement.ExposedHeightLimit : existing.MeasurePopupHeightLimit,
            AllowMenusWithOnlyDisabledItems = exposed || existing.AllowMenusWithOnlyDisabledItems,
            OnDismissRequest = OnDismissRequest
        };
    }
}

internal static class MaterialMenuPlacement
{
    private const float VerticalMargin = 48;

    internal static UiRect Fit(UiRect bounds, UiRect window)
        => bounds with
        {
            X = Math.Clamp(bounds.X, window.X, window.X + MathF.Max(0, window.Width - bounds.Width)),
            Y = Math.Clamp(bounds.Y, window.Y, window.Y + MathF.Max(0, window.Height - bounds.Height))
        };

    internal static void ValidateCandidates(ReadOnlySpan<float> candidates)
    {
        foreach (var candidate in candidates)
            if (!float.IsFinite(candidate))
                throw new ArgumentOutOfRangeException(nameof(candidates), "Menu placement coordinates must be finite.");
    }

    internal static UiRect ApplyCandidates(UiRect proposed, UiRect window, UiVector2 offset, float horizontalMargin,
        ReadOnlyMemory<float>? horizontal, ReadOnlyMemory<float>? vertical) => proposed with
    {
        X = horizontal is { } xs ? ResolveCandidates(xs.Span, window.X, window.Width, proposed.Width, horizontalMargin, offset.X) : proposed.X,
        Y = vertical is { } ys ? ResolveCandidates(ys.Span, window.Y, window.Height, proposed.Height, VerticalMargin, offset.Y) : proposed.Y
    };

    private static float ResolveCandidates(ReadOnlySpan<float> candidates, float origin, float extent, float size, float margin, float offset)
    {
        ValidateCandidates(candidates);
        if (candidates.IsEmpty)
            return origin;
        var maximum = extent - margin - size;
        if (maximum <= margin)
            return origin + (extent - size) * .5f;
        foreach (var position in candidates)
        {
            var candidate = position + offset;
            if (candidate >= margin && candidate <= maximum)
                return origin + candidate;
        }
        return origin + Math.Clamp(candidates[^1] + offset, margin, maximum);
    }

    internal static UiRect Dropdown(UiRect target, UiVector2 size, UiRect window, bool rightToLeft)
        => Arrange(target, size, window, rightToLeft, Material3MenuAnchorPosition.Below, default, 0);

    internal static UiRect Anchored(UiRect target, UiVector2 size, UiRect window, bool rightToLeft)
        => Arrange(target, size, window, rightToLeft, Material3MenuAnchorPosition.Below, default, 8);

    internal static UiRect Exposed(UiRect target, UiVector2 size, UiRect window, bool rightToLeft)
        => Arrange(target, size, window, rightToLeft, Material3MenuAnchorPosition.Below, default, 0, exposed: true);

    internal static float ExposedHeightLimit(UiRect anchor, UiRect window, float verticalScale)
    {
        var margin = UiMenuOptions.RoundLayoutLength(VerticalMargin, verticalScale);
        var end = window.Y + window.Height;
        var anchorEnd = anchor.Y + anchor.Height;
        if (anchor.Y > end || anchorEnd < window.Y)
            return MathF.Max(0, window.Height - 2 * margin);
        var above = anchor.Y - (window.Y + margin);
        var below = end - margin - anchorEnd;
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
