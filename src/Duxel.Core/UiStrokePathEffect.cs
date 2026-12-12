namespace Duxel.Core;

public enum UiStrokeStampStyle { Translate, Rotate, Morph }

/// <summary>A filled stamp repeated along a stroked path. Dimensions and phase are in logical units.</summary>
[UiDslOptions]
public sealed class UiStrokePathStamp
{
    private const double MaximumExtent = 1e10;

    public UiStrokePathStamp(UiVector2[] points, float width, float height, float advance,
        float phase = 0, UiStrokeStampStyle style = UiStrokeStampStyle.Translate, float originX = .5f, float originY = .5f)
        : this(new UiPolygon(points), width, height, advance, phase, style, originX, originY) { }

    internal UiStrokePathStamp(UiPolygon shape, float width, float height, float advance, float phase,
        UiStrokeStampStyle style, float originX, float originY)
    {
        ArgumentNullException.ThrowIfNull(shape);
        if (!float.IsFinite(width) || width <= 0 || !float.IsFinite(height) || height <= 0 ||
            !float.IsFinite(advance) || advance < UiStrokePathGeometry.MinimumInterval || !float.IsFinite(phase) ||
            !float.IsFinite(originX) || !float.IsFinite(originY) || !Enum.IsDefined(style) ||
            ExceedsExtent(width, originX) || ExceedsExtent(height, originY))
            throw new ArgumentOutOfRangeException(nameof(UiStrokePathStamp), "Use finite positive stamp dimensions and an advance of at least 0.05 DIP.");
        Shape = shape;
        Width = width;
        Height = height;
        Advance = advance;
        Phase = phase;
        Style = style;
        OriginX = originX;
        OriginY = originY;
    }

    /// <summary>Uses a polygon, including one made from several contours or flattened curves.</summary>
    public static UiStrokePathStamp FromOutline(UiPolygon shape, float width, float height, float advance,
        float phase = 0, UiStrokeStampStyle style = UiStrokeStampStyle.Translate, float originX = .5f, float originY = .5f)
        => new(shape, width, height, advance, phase, style, originX, originY);

    internal UiPolygon Shape { get; }
    public float Width { get; }
    public float Height { get; }
    public float Advance { get; }
    public float Phase { get; }
    public UiStrokeStampStyle Style { get; }
    public float OriginX { get; }
    public float OriginY { get; }

    private static bool ExceedsExtent(float size, float origin)
        => Math.Max(Math.Abs((double)origin), Math.Abs(1d - origin)) * size > MaximumExtent;
}

/// <summary>Rounds, dashes or stamps a stroked path. A sequence applies the effects in order.</summary>
[UiDslOptions]
public sealed class UiStrokePathEffect
{
    private readonly UiStrokePathEffectStep[] _steps;

    public UiStrokePathEffect(float? cornerRadius = null, float[]? dashes = null, float dashOffset = 0,
        UiStrokePathStamp? stamp = null, UiStrokePathEffectStep[]? sequence = null)
    {
        if (sequence is null)
        {
            _steps = [new(cornerRadius, dashes, dashOffset, stamp)];
            return;
        }
        if (sequence.Length == 0 || sequence.Any(step => step is null) ||
            cornerRadius.HasValue || dashes is not null || dashOffset != 0 || stamp is not null)
            throw new ArgumentException("A nonempty effect sequence replaces the single effect settings.", nameof(sequence));
        _steps = sequence.ToArray();
    }

    internal List<UiStrokePathGeometry.Contour> Apply(List<UiStrokePathGeometry.Contour> paths, float scale, ref bool fill)
    {
        foreach (var step in _steps)
            paths = step.Apply(paths, scale, ref fill);
        return paths;
    }
}

/// <summary>One rounding, dashing, or stamping step in a stroke effect sequence.</summary>
[UiDslOptions]
public sealed class UiStrokePathEffectStep
{
    private readonly float[]? _dashes;
    private readonly UiStrokeStampGeometry? _stamp;

    public UiStrokePathEffectStep(float? cornerRadius = null, float[]? dashes = null, float dashOffset = 0,
        UiStrokePathStamp? stamp = null)
    {
        if ((cornerRadius.HasValue ? 1 : 0) + (dashes is null ? 0 : 1) + (stamp is null ? 0 : 1) != 1 ||
            !float.IsFinite(dashOffset) || dashes is null && dashOffset != 0)
            throw new ArgumentException("Specify a corner radius, dash pattern or stamp.");
        if (cornerRadius is { } radius && (!float.IsFinite(radius) || radius <= 0))
            throw new ArgumentOutOfRangeException(nameof(cornerRadius));
        UiStrokePathGeometry.ValidateDashes(dashes);
        CornerRadius = cornerRadius;
        _dashes = dashes?.ToArray();
        DashOffset = dashOffset;
        _stamp = stamp is null ? null : new(stamp);
    }

    public float? CornerRadius { get; }
    public float DashOffset { get; }

    internal List<UiStrokePathGeometry.Contour> Apply(List<UiStrokePathGeometry.Contour> paths, float scale, ref bool fill)
    {
        if (CornerRadius is { } radius)
            return paths.Select(path => path with
            {
                Points = UiStrokePathGeometry.RoundCorners(path.Points, radius * scale, path.Closed)
            }).ToList();
        if (_dashes is { } pattern && !fill)
            return paths.SelectMany(path => UiStrokePathGeometry.Dash(path.Points, pattern, DashOffset, path.Closed, scale)).ToList();
        if (_stamp is null)
            return paths;
        fill = true;
        return _stamp.Place(paths, scale);
    }
}
