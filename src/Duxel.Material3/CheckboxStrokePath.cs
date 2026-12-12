using Clipper2Lib;
using Duxel.Core;
using static Duxel.Core.UiStrokePathGeometry;

namespace Duxel.Material3;

internal sealed class CheckboxStrokePath
{
    private readonly Material3CheckboxStroke _style;
    private readonly Effect[] _effects;

    internal CheckboxStrokePath(Material3CheckboxStroke style)
    {
        _style = style;
        _effects = style.PathEffects?.Select(effect => new Effect(effect.CornerRadius, effect.Dashes?.ToArray(),
            effect.DashOffset, effect.Stamp is { } stamp ? new UiStrokeStampGeometry(ConvertStamp(stamp)) : null)).ToArray() ??
            (style.Dashes is { } dashes ? [new(null, dashes.ToArray(), style.DashOffset, null)] : []);
    }

    internal static void Validate(Material3CheckboxStroke? stroke)
    {
        if (stroke is null)
            return;
        if (stroke.Width is { } width && (!float.IsFinite(width) || width < 0) ||
            (uint)stroke.Cap > (uint)Material3StrokeCap.Square || (uint)stroke.Join > (uint)Material3StrokeJoin.Bevel ||
            !float.IsFinite(stroke.MiterLimit) || stroke.MiterLimit < 2 || !float.IsFinite(stroke.DashOffset))
            throw new ArgumentOutOfRangeException(nameof(stroke));
        if (stroke.PathEffects is { } effects)
        {
            if (stroke.Dashes is not null || stroke.DashOffset != 0)
                throw new ArgumentException("Specify a path-effect sequence or a dash pattern.", nameof(stroke));
            foreach (var effect in effects)
            {
                if (effect is null ||
                    (effect.CornerRadius.HasValue ? 1 : 0) + (effect.Dashes is null ? 0 : 1) + (effect.Stamp is null ? 0 : 1) != 1 ||
                    !float.IsFinite(effect.DashOffset) || effect.Dashes is null && effect.DashOffset != 0)
                    throw new ArgumentException("Each path effect must specify exactly one corner radius, dash pattern, or stamp.", nameof(stroke));
                if (effect.CornerRadius is { } radius && (!float.IsFinite(radius) || radius <= 0))
                    throw new ArgumentOutOfRangeException(nameof(stroke), "The corner radius must be finite and positive.");
                ValidateDashes(effect.Dashes);
                if (effect.Stamp is { } stamp)
                    _ = ConvertStamp(stamp);
            }
        }
        ValidateDashes(stroke.Dashes);
    }

    private static UiStrokePathStamp ConvertStamp(Material3CheckboxStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp.Shape);
        return UiStrokePathStamp.FromOutline(stamp.Shape.Outline, stamp.Width, stamp.Height, stamp.Advance,
            stamp.Phase, (UiStrokeStampStyle)stamp.Style, stamp.OriginX, stamp.OriginY);
    }

    internal Geometry Build(IReadOnlyList<UiVector2> points, float width, bool closed, bool rounded = false)
    {
        if (width <= 0 || points.Count < 2)
            return default;

        List<Contour> paths = [new(new(points.Select(p => new PointD(p.X, p.Y))), closed)];
        var fill = false;
        foreach (var effect in _effects)
        {
            if (effect.CornerRadius is { } radius && !rounded)
                paths = paths.Select(path => path with { Points = RoundCorners(path.Points, radius, path.Closed) }).ToList();
            else if (effect.Dashes is { } pattern && !fill)
                paths = paths.SelectMany(path => Dash(path.Points, pattern, effect.DashOffset, path.Closed)).ToList();
            else if (effect.Stamp is { } stamp)
            {
                paths = stamp.Place(paths);
                fill = true;
            }
            // An initially rounded box already has tangent corners. Clipped or stamped paths can have sharp turns.
            rounded &= effect.Stamp is null;
        }

        var outline = fill ? Clipper.Union(new PathsD(paths.Select(path => path.Points)), [], FillRule.NonZero, precision: 4)
            : Inflate(paths, width);
        return CreateGeometry(outline);
    }

    private PathsD Inflate(List<Contour> paths, float width)
    {
        var joins = _style.Join switch
        {
            Material3StrokeJoin.Round => JoinType.Round,
            Material3StrokeJoin.Bevel => JoinType.Bevel,
            _ => JoinType.Miter,
        };
        var ends = _style.Cap switch
        {
            Material3StrokeCap.Round => EndType.Round,
            Material3StrokeCap.Square => EndType.Square,
            _ => EndType.Butt,
        };
        return UiStrokePathGeometry.Inflate(paths, width, joins, ends, _style.MiterLimit);
    }

    internal static Geometry CreateGeometry(PathsD outline)
    {
        if (outline.Count == 0)
            return default;
        var limits = Clipper.GetBounds(outline);
        var bounds = new UiRect((float)limits.left, (float)limits.top, (float)limits.Width, (float)limits.Height);
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return default;
        var contours = new List<UiVector2[]>(outline.Count);
        foreach (var path in outline)
        {
            var contour = new List<UiVector2>(path.Count);
            foreach (var point in path)
            {
                var normalized = new UiVector2((float)Math.Clamp((point.x - limits.left) / limits.Width, 0, 1),
                    (float)Math.Clamp((point.y - limits.top) / limits.Height, 0, 1));
                if (contour.Count == 0 || contour[^1] != normalized)
                    contour.Add(normalized);
            }
            if (contour.Count > 1 && contour[0] == contour[^1])
                contour.RemoveAt(contour.Count - 1);
            var area = 0d;
            for (var i = 0; i < contour.Count; i++)
            {
                var a = contour[i];
                var b = contour[(i + 1) % contour.Count];
                area += (double)a.X * b.Y - (double)a.Y * b.X;
            }
            if (contour.Count >= 3 && area != 0)
                contours.Add(contour.ToArray());
        }
        return contours.Count == 0 ? default : new(bounds, UiPolygon.FromComputedContours(contours));
    }

    private readonly record struct Effect(float? CornerRadius, float[]? Dashes, float DashOffset, UiStrokeStampGeometry? Stamp);

    internal readonly record struct Geometry(UiRect Bounds, UiPolygon? Outline)
    {
        internal void Paint(UiControlContext context, UiRect origin, UiColor color)
        {
            if (Outline is null)
                return;
            var bounds = Bounds with { X = Bounds.X + origin.X, Y = Bounds.Y + origin.Y };
            using var clip = context.PolygonClip(bounds, Outline);
            context.Frame(bounds, color, default, 0, 0);
        }
    }
}
