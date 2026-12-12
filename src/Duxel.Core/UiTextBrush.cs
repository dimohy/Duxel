namespace Duxel.Core;

public enum UiTextGradientKind { Linear, Radial, Sweep }

/// <summary>Solid, gradient or shader foreground paint in text-local logical coordinates.</summary>
[UiDslOptions]
public sealed class UiTextBrush
{
    private readonly UiShaderBrush? _shader;
    public static UiTextBrush None { get; } = new();

    public UiTextBrush(UiColor? color = null, UiGradientStop[]? stops = null,
        UiTextGradientKind kind = UiTextGradientKind.Linear, UiVector2? start = null, UiVector2? end = null,
        float? radius = null, UiGradientTileMode tileMode = UiGradientTileMode.Clamp, float opacity = 1)
    {
        if (!Enum.IsDefined(kind) || !Enum.IsDefined(tileMode) || !float.IsFinite(opacity) || opacity is < 0 or > 1 ||
            radius is { } value && (!float.IsFinite(value) || value <= 0) ||
            start is { } first && !Finite(first) || end is { } last && !Finite(last))
            throw new ArgumentOutOfRangeException(nameof(UiTextBrush));
        if (color.HasValue && stops is not null || kind != UiTextGradientKind.Linear && end.HasValue ||
            kind != UiTextGradientKind.Radial && radius.HasValue || kind == UiTextGradientKind.Sweep && tileMode != UiGradientTileMode.Clamp)
            throw new ArgumentException("Text brush settings must match the selected paint.");
        Color = color;
        Stops = stops is null ? null : new UiGradientStops(stops);
        Kind = kind;
        Start = start;
        End = end;
        Radius = radius;
        TileMode = tileMode;
        Opacity = opacity;
    }

    public UiColor? Color { get; }
    internal UiGradientStops? Stops { get; }
    /// <summary>App-owned shader. May be assigned in place of solid color or gradient stops.</summary>
    [UiDslOptions]
    public UiShaderBrush? Shader
    {
        get => _shader;
        init
        {
            if (value is not null && (Color.HasValue || Stops is not null))
                throw new ArgumentException("A text shader cannot be combined with a solid color or gradient.");
            _shader = value;
        }
    }
    internal bool UsesMask => Stops is not null || Shader is not null;
    public UiTextGradientKind Kind { get; }
    public UiVector2? Start { get; }
    public UiVector2? End { get; }
    public float? Radius { get; }
    public UiGradientTileMode TileMode { get; }
    public float Opacity { get; }

    /// <summary>Uses an app-owned shader as text foreground. The caller retains ownership of the brush.</summary>
    public static UiTextBrush FromShader(UiShaderBrush shader, float opacity = 1) =>
        new(opacity: opacity) { Shader = shader ?? throw new ArgumentNullException(nameof(shader)) };

    private static bool Finite(UiVector2 point) => float.IsFinite(point.X) && float.IsFinite(point.Y);

    internal UiColor ResolveColor(UiColor fallback) => UsesMask ? fallback : ApplyOpacity(Color ?? fallback);

    internal UiTextBrushPaint? ResolveGradient(UiVector2 origin, UiVector2 size)
    {
        if (Stops is not { } stops)
            return null;
        var start = Start ?? (Kind == UiTextGradientKind.Linear ? default : new(size.X / 2, size.Y / 2));
        var end = End ?? size;
        var direction = new UiVector2(end.X - start.X, end.Y - start.Y);
        var radius = Radius ?? MathF.Min(size.X, size.Y) / 2;
        var absolute = new UiVector2(origin.X + start.X, origin.Y + start.Y);
        return Kind switch
        {
            UiTextGradientKind.Linear when direction == default => new(ApplyOpacity(stops.LastColor)),
            UiTextGradientKind.Linear => new(UiRectGeometryVariant.LinearGradient, absolute, direction, stops, TileMode, Opacity),
            UiTextGradientKind.Radial when radius <= 0 => new(ApplyOpacity(stops.LastColor)),
            UiTextGradientKind.Radial => new(UiRectGeometryVariant.RadialGradient, absolute, new(radius, 0), stops, TileMode, Opacity),
            _ => new(UiRectGeometryVariant.SweepGradient, absolute, default, stops, TileMode, Opacity),
        };
    }

    private UiColor ApplyOpacity(UiColor color) => Opacity == 1 ? color
        : new((color.Rgba & 0x00ffffff) | ((uint)MathF.Round((color.Rgba >> 24) * Opacity) << 24));
}

internal readonly record struct UiTextBrushPaint(UiRectGeometryVariant Kind, UiVector2 Origin, UiVector2 Parameters,
    UiGradientStops? Stops, UiGradientTileMode TileMode, float Opacity, UiColor? Solid = null,
    UiTextureId? ShaderTexture = null, UiVector2 ShaderUvOrigin = default)
{
    internal UiTextBrushPaint(UiColor solid) : this(default, default, default, null, default, 1, solid) { }
}
