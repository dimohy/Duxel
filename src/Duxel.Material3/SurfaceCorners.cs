using Duxel.Core;

namespace Duxel.Material3;

/// <summary>A corner radius in layout units or as a percentage of the shorter side.</summary>
[UiDslOptions]
public sealed record Material3CornerSize(float? Radius = null, float? Percent = null)
{
    internal void Validate()
    {
        if (Radius is { } radius && (!float.IsFinite(radius) || radius < 0 || Percent.HasValue)
            || Percent is { } percent && (!float.IsFinite(percent) || percent < 0 || percent > 100))
            throw new ArgumentOutOfRangeException(nameof(Material3CornerSize), "Specify a nonnegative radius or a percentage between 0 and 100.");
    }

    internal float Resolve(float shortSide) => Radius ?? (Percent.GetValueOrDefault() / 100) * shortSide;
}

/// <summary>Independent circular corner sizes in logical reading order.</summary>
[UiDslOptions]
public sealed record Material3SurfaceCorners(Material3CornerSize? TopStart = null, Material3CornerSize? TopEnd = null,
    Material3CornerSize? BottomEnd = null, Material3CornerSize? BottomStart = null, bool MirrorInRightToLeft = true)
{
    internal void Validate()
    {
        TopStart?.Validate();
        TopEnd?.Validate();
        BottomEnd?.Validate();
        BottomStart?.Validate();
    }

    internal UiCornerRadii Resolve(UiVector2 size, bool rightToLeft)
        => Fit(ResolveUnfitted(size, rightToLeft), size);

    internal UiCornerRadii ResolveUnfitted(UiVector2 size, bool rightToLeft)
    {
        var edge = MathF.Min(size.X, size.Y);
        var topStart = TopStart?.Resolve(edge) ?? 0;
        var bottomStart = BottomStart?.Resolve(edge) ?? 0;
        var topEnd = TopEnd?.Resolve(edge) ?? 0;
        var bottomEnd = BottomEnd?.Resolve(edge) ?? 0;
        return rightToLeft && MirrorInRightToLeft
            ? new(topEnd, topStart, bottomStart, bottomEnd)
            : new(topStart, topEnd, bottomEnd, bottomStart);
    }

    internal static UiCornerRadii Fit(UiCornerRadii corners, UiVector2 size)
    {
        var edge = MathF.Min(size.X, size.Y);
        var (topLeft, topRight, bottomRight, bottomLeft) = corners;
        // Compose fits the paired corners on each vertical edge to the shorter extent.
        FitSide(edge, ref topLeft, ref bottomLeft);
        FitSide(edge, ref topRight, ref bottomRight);
        return new UiCornerRadii(topLeft, topRight, bottomRight, bottomLeft).Fit(size);
    }

    private static void FitSide(float edge, ref float top, ref float bottom)
    {
        var sum = (double)top + bottom;
        if (sum <= edge)
            return;
        var scale = edge / sum;
        top = (float)(top * scale);
        bottom = (float)(bottom * scale);
    }
}
