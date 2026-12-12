namespace Duxel.Core;

public enum UiTextStrokeJoin { Miter, Round, Bevel }
public enum UiTextStrokeCap { Butt, Round, Square }

/// <summary>Glyph paint mode. Omit StrokeWidth for fill, or use zero for a one-pixel outline.</summary>
[UiDslOptions]
public readonly record struct UiTextDrawStyle(float? StrokeWidth = null,
    UiTextStrokeJoin Join = UiTextStrokeJoin.Miter, float MiterLimit = 4)
{
    [UiDslOptions] public UiTextStrokeCap Cap { get; init; }
    [UiDslOptions] public UiStrokePathEffect? PathEffect { get; init; }

    public static UiTextDrawStyle Fill => default;
    public static UiTextDrawStyle Stroke(float width = 0, UiTextStrokeJoin join = UiTextStrokeJoin.Miter, float miterLimit = 4)
        => new(width, join, miterLimit);

    internal bool IsStroke => StrokeWidth.HasValue;

    internal void Validate()
    {
        if (StrokeWidth is { } width && (!float.IsFinite(width) || width < 0
            || !Enum.IsDefined(Join) || !Enum.IsDefined(Cap) || !float.IsFinite(MiterLimit) || MiterLimit < 2))
            throw new ArgumentOutOfRangeException(nameof(UiTextDrawStyle));
    }
}
