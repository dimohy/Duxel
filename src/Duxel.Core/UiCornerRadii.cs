namespace Duxel.Core;

/// <summary>Circular corner radii in physical order, starting at the top left.</summary>
public readonly record struct UiCornerRadii(float TopLeft, float TopRight, float BottomRight, float BottomLeft)
{
    internal bool Uniform => TopLeft == TopRight && TopLeft == BottomRight && TopLeft == BottomLeft;

    /// <summary>Scales the radii together so no pair overlaps along an edge.</summary>
    public UiCornerRadii Fit(UiVector2 size)
    {
        if (!IsRadius(TopLeft) || !IsRadius(TopRight) || !IsRadius(BottomRight) || !IsRadius(BottomLeft))
            throw new ArgumentOutOfRangeException(nameof(UiCornerRadii));
        if (!IsRadius(size.X) || !IsRadius(size.Y))
            throw new ArgumentOutOfRangeException(nameof(size));

        var scale = Math.Min(
            EdgeScale(size.X, Math.Max((double)TopLeft + TopRight, (double)BottomLeft + BottomRight)),
            EdgeScale(size.Y, Math.Max((double)TopLeft + BottomLeft, (double)TopRight + BottomRight)));
        return scale == 1 ? this :
            new((float)(TopLeft * scale), (float)(TopRight * scale), (float)(BottomRight * scale), (float)(BottomLeft * scale));
    }

    /// <summary>Tests the resolved circular outline. Call Fit for the target size before using it.</summary>
    public bool Contains(UiRect bounds, UiVector2 point)
    {
        var x = point.X - bounds.X;
        var y = point.Y - bounds.Y;
        if (bounds.Width <= 0 || bounds.Height <= 0 || x < 0 || y < 0 || x > bounds.Width || y > bounds.Height)
            return false;
        var (left, right) = RowInsets(y, bounds.Height);
        return x >= left && x <= bounds.Width - right;
    }

    internal (float Left, float Right) RowInsets(float y, float height, bool cutCorners = false)
        => (MathF.Max(CornerInset(TopLeft, y, cutCorners), CornerInset(BottomLeft, height - y, cutCorners)),
            MathF.Max(CornerInset(TopRight, y, cutCorners), CornerInset(BottomRight, height - y, cutCorners)));

    private static float CornerInset(float radius, float awayFromEdge, bool cutCorner)
    {
        if (awayFromEdge >= radius)
            return 0;
        if (cutCorner)
            return radius - awayFromEdge;
        var distance = (double)radius - awayFromEdge;
        return (float)(radius - Math.Sqrt(Math.Max(0, radius * (double)radius - distance * distance)));
    }

    private static bool IsRadius(float radius) => float.IsFinite(radius) && radius >= 0;

    private static double EdgeScale(double length, double sum) => sum <= length ? 1 : length / sum;
}
