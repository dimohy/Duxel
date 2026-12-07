namespace Duxel.Core;

/// <summary>An explicit color stop, or an evenly spaced color when every position is omitted.</summary>
[UiDslOptions]
public sealed record UiGradientStop(UiColor Color, float? Position = null);

/// <summary>Immutable color stops for a linear, radial or sweep gradient.</summary>
public sealed class UiGradientStops
{
    private readonly UiRectFilledPrimitive[] _records;

    public UiGradientStops(params UiGradientStop[] stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        if (stops.Length < 2)
            throw new ArgumentException("A gradient needs at least two colors.", nameof(stops));
        ArgumentNullException.ThrowIfNull(stops[0]);
        var positioned = stops[0].Position.HasValue;
        Count = stops.Length;
        _records = new UiRectFilledPrimitive[checked((Count + 1) / 2)];
        var previousPosition = 0f;
        var opaque = true;
        for (var index = 0; index < Count; index++)
        {
            var stop = stops[index];
            ArgumentNullException.ThrowIfNull(stop);
            if (stop.Position.HasValue != positioned || stop.Position is { } value && !float.IsFinite(value))
                throw new ArgumentException("Supply a finite position for every color or omit all positions.", nameof(stops));
            var position = stop.Position is { } explicitPosition
                ? Math.Clamp(explicitPosition, previousPosition, 1f)
                : (float)index / (Count - 1);
            ref var record = ref _records[index / 2];
            // Each GPU record carries two positions and their packed RGBA colors.
            record = index % 2 == 0
                ? new(new(position, 0, 0, 0), stop.Color)
                : record with { Rect = record.Rect with { Y = position }, BorderColor = stop.Color };
            previousPosition = position;
            opaque &= stop.Color.Rgba >> 24 == 255;
        }
        IsOpaque = opaque;
    }

    internal int Count { get; }
    internal bool IsOpaque { get; }
    internal ReadOnlySpan<UiRectFilledPrimitive> Records => _records;

    internal UiColor LastColor => ColorAt(Count - 1);

    internal UiColor AverageColor()
    {
        byte Channel(int shift)
        {
            double previous = (ColorAt(0).Rgba >> shift) & 255u;
            double position = PositionAt(0);
            var area = previous * position;
            for (var index = 1; index < Count; index++)
            {
                double next = (ColorAt(index).Rgba >> shift) & 255u;
                double nextPosition = PositionAt(index);
                area += .5 * (previous + next) * (nextPosition - position);
                previous = next;
                position = nextPosition;
            }
            return (byte)Math.Round(area + previous * (1 - position));
        }

        return new(Channel(0), Channel(8), Channel(16), Channel(24));
    }

    private UiColor ColorAt(int index) => index % 2 == 0 ? _records[index / 2].Color : _records[index / 2].BorderColor;

    private float PositionAt(int index) => index % 2 == 0 ? _records[index / 2].Rect.X : _records[index / 2].Rect.Y;
}
