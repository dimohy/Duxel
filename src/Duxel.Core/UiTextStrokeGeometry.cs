using Clipper2Lib;

namespace Duxel.Core;

internal sealed class UiTextStrokeGeometry(PlatformTextMeshResult mesh)
{
    private const double CurveTolerance = UiStrokePathGeometry.CurveTolerance;
    internal UiVectorGlyphSource Coverage { get; } = UiVectorGlyphSource.Create(mesh, 1);
    private UiVectorGlyphSource? _blurredShadow;
    private float _shadowSigma;

    internal UiVectorGlyphSource GetShadowCoverage(float sigma)
    {
        if (Coverage.Scene is null || sigma == 0)
            return Coverage;
        if (_blurredShadow is null || _shadowSigma != sigma)
        {
            _blurredShadow = UiVectorGlyphSource.CreateBlurredOutline(mesh, sigma);
            _shadowSigma = sigma;
        }
        return _blurredShadow;
    }

    internal static UiTextStrokeGeometry Create(in PlatformTextMeshResult mesh, UiTextDrawStyle style,
        float width, float effectScale, UiTextGeometricTransform? transform, bool transformGlyphPositions)
    {
        var uniqueGlyphs = new Dictionary<ReadOnlyMemory<UiVectorCurve>, UiVectorCurve[]>();
        var glyphs = new List<PlatformTextGlyphMesh>(mesh.Glyphs.Length);
        foreach (var glyph in mesh.Glyphs.Span)
        {
            var outline = glyph.Outline.Curves;
            if (outline.IsEmpty)
                continue;
            if (!uniqueGlyphs.TryGetValue(outline, out var stroked))
            {
                stroked = StrokeGlyph(outline.Span, style, width, effectScale, transform);
                uniqueGlyphs.Add(outline, stroked);
            }
            if (stroked.Length == 0)
                continue;
            var offset = glyph.Offset;
            if (transformGlyphPositions && transform is not null)
                offset = offset with { X = transform.Apply(new(offset.X, offset.Y - mesh.Baseline)).X };
            glyphs.Add(new(default, default, offset) { Outline = new(stroked) });
        }
        return new(mesh with { TriangleVertices = default, Glyphs = glyphs.ToArray() });
    }

    private static UiVectorCurve[] StrokeGlyph(ReadOnlySpan<UiVectorCurve> curves, UiTextDrawStyle style,
        float width, float effectScale, UiTextGeometricTransform? transform)
    {
        var contours = FlattenContours(curves, transform);
        var join = style.Join switch
        {
            UiTextStrokeJoin.Round => JoinType.Round,
            UiTextStrokeJoin.Bevel => JoinType.Bevel,
            _ => JoinType.Miter,
        };
        var cap = style.Cap switch
        {
            UiTextStrokeCap.Round => EndType.Round,
            UiTextStrokeCap.Square => EndType.Square,
            _ => EndType.Butt,
        };
        var fill = false;
        if (style.PathEffect is { } effect)
            contours = effect.Apply(contours, effectScale, ref fill);
        var stroke = fill ? Clipper.Union(new PathsD(contours.Select(path => path.Points)), [], FillRule.NonZero, precision: 4)
            : UiStrokePathGeometry.Inflate(contours, width, join, cap, style.MiterLimit);
        var result = new List<UiVectorCurve>();
        foreach (var path in stroke)
        {
            var previous = path[^1];
            foreach (var point in path)
            {
                result.Add(UiVectorCurve.Line(new((float)previous.x, (float)previous.y), new((float)point.x, (float)point.y)));
                previous = point;
            }
        }
        return result.ToArray();
    }

    internal static List<UiStrokePathGeometry.Contour> FlattenContours(ReadOnlySpan<UiVectorCurve> curves,
        UiTextGeometricTransform? transform = null)
    {
        var contours = new List<UiStrokePathGeometry.Contour>();
        var contour = new PathD();
        foreach (var curve in curves)
        {
            var start = Position(curve.Start);
            var end = Position(curve.End);
            if (contour.Count == 0)
                contour.Add(start);
            if (curve.IsCubic)
                Flatten(contour, start, Position(curve.Control1), Position(curve.Control2), end);
            else
                contour.Add(end);
            if (end == contour[0])
            {
                contour.RemoveAt(contour.Count - 1);
                if (contour.Count >= 2)
                    contours.Add(new(contour, true));
                contour = new();
            }
        }
        return contours;

        PointD Position(UiVector2 point)
        {
            var painted = transform?.Apply(point) ?? point;
            return new(painted.X, painted.Y);
        }
    }

    private static void Flatten(PathD path, PointD a, PointD b, PointD c, PointD d, int depth = 0)
    {
        // Compare the controls to the chord with its linear cubic parameterization.
        // This also subdivides cusps and collinear curves that reverse direction.
        if (depth == 16 || (Near(b, a, d, 1d / 3) && Near(c, a, d, 2d / 3)))
        {
            path.Add(d);
            return;
        }
        var ab = Midpoint(a, b);
        var bc = Midpoint(b, c);
        var cd = Midpoint(c, d);
        var abc = Midpoint(ab, bc);
        var bcd = Midpoint(bc, cd);
        var middle = Midpoint(abc, bcd);
        Flatten(path, a, ab, abc, middle, depth + 1);
        Flatten(path, middle, bcd, cd, d, depth + 1);
    }

    private static bool Near(PointD control, PointD start, PointD end, double fraction)
    {
        var x = control.x - double.Lerp(start.x, end.x, fraction);
        var y = control.y - double.Lerp(start.y, end.y, fraction);
        return x * x + y * y <= CurveTolerance * CurveTolerance;
    }

    private static PointD Midpoint(PointD a, PointD b) => new((a.x + b.x) / 2, (a.y + b.y) / 2);
}
