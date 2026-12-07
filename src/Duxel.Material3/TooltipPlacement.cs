using Duxel.Core;

namespace Duxel.Material3;

/// <summary>The preferred side of a Material tooltip. Start and End follow the writing direction.</summary>
public enum Material3TooltipAnchorPosition
{
    Above, Below, Left, Right, Start, End
}

internal static class MaterialTooltipPlacement
{
    internal static UiPopupPositionProvider? Resolve(UiPopupPositionProvider? custom, Material3TooltipAnchorPosition? side)
    {
        if (side is not { } preferred)
            return custom;
        if ((uint)preferred > (uint)Material3TooltipAnchorPosition.End)
            throw new ArgumentOutOfRangeException(nameof(side));
        return new() { Calculate = request => custom?.Calculate?.Invoke(request) ?? Arrange(request, preferred) };
    }

    // Material measures the gap from the anchor to the body. The caret is painted in addition to the body.
    private static UiPopupPositionResult Arrange(UiPopupPositionRequest request, Material3TooltipAnchorPosition side)
    {
        var (anchor, size, viewport, options) = request;
        var vertical = side is Material3TooltipAnchorPosition.Above or Material3TooltipAnchorPosition.Below;
        var rtl = options.RightToLeft;
        var preferLeading = side is Material3TooltipAnchorPosition.Above or Material3TooltipAnchorPosition.Left ||
            side == (rtl ? Material3TooltipAnchorPosition.End : Material3TooltipAnchorPosition.Start);
        var gap = options.Gap ?? 4;
        var anchorStart = vertical ? anchor.Y : anchor.X;
        var anchorLength = vertical ? anchor.Height : anchor.Width;
        var viewportStart = vertical ? viewport.Y : viewport.X;
        var viewportLength = vertical ? viewport.Height : viewport.Width;
        var popupLength = vertical ? size.Y : size.X;
        var leading = anchorStart - popupLength - gap;
        var trailing = anchorStart + anchorLength + gap;
        var useLeading = preferLeading ? leading >= viewportStart
            : trailing + popupLength > viewportStart + viewportLength;
        var primary = useLeading ? leading : trailing;
        var cross = vertical ? anchor.X + (anchor.Width - size.X) * .5f : anchor.Y + (anchor.Height - size.Y) * .5f;
        var x = ClampToViewport(vertical ? cross : primary, viewport.X, viewport.Width, size.X);
        var y = ClampToViewport(vertical ? primary : cross, viewport.Y, viewport.Height, size.Y);
        var onLeadingSide = vertical ? y <= anchor.Y : x <= anchor.X;
        var direction = vertical
            ? onLeadingSide ? UiPopupPosition.Above : UiPopupPosition.Below
            : onLeadingSide != rtl ? UiPopupPosition.Before : UiPopupPosition.After;
        return new(new(x, y), direction)
        {
            CaretCenter = vertical ? null : size.Y * .5f,
        };
    }

    private static float ClampToViewport(float value, float start, float length, float popupLength) =>
        Math.Clamp(value, start, start + MathF.Max(0, length - popupLength));
}
