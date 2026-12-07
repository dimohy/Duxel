namespace Duxel.Core;

public readonly partial struct UiControlContext
{
    public void Triangle(UiVector2 a, UiVector2 b, UiVector2 c, UiColor color) =>
        _ui.PaintControlTriangle(a, b, c, color);

    /// <summary>Fills a star-shaped contour whose boundary points are ordered around the supplied center.</summary>
    public void RadialPolygon(UiVector2 center, ReadOnlySpan<UiVector2> contour, UiColor color)
        => _ui.PaintRadialPolygon(center, contour, color);

    internal void ConcavePolygon(ReadOnlySpan<UiVector2> contour, UiColor color)
        => _ui.PaintControlConcavePolygon(contour, color);
}

public sealed partial class UiImmediateContext
{
    internal void PaintControlTriangle(UiVector2 a, UiVector2 b, UiVector2 c, UiColor color) =>
        _builder.AddTriangleFilled(a, b, c, color, _whiteTexture, CurrentClipRect);

    internal void PaintRadialPolygon(UiVector2 center, ReadOnlySpan<UiVector2> contour, UiColor color)
        => _builder.AddRadialPolygon(center, contour, color, _whiteTexture, CurrentClipRect);

    internal void PaintControlConcavePolygon(ReadOnlySpan<UiVector2> contour, UiColor color)
        => _builder.AddConcavePolyFilled(contour, color, _whiteTexture, CurrentClipRect, new(.5f, .5f));
}
