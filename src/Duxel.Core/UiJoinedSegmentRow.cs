namespace Duxel.Core;

internal readonly struct UiJoinedSegmentRow(float width, int count, float space)
{
    internal float Overlap { get; } = count <= 1 ? 0 : MathF.Min(space, width / (count + 1));

    internal static float NaturalWidth(float widest, int count, float space) =>
        widest * count - MathF.Min(space, widest / 2) * Math.Max(0, count - 1);

    internal UiRect Slot(int index, float height, float rowHeight, bool rightToLeft)
    {
        var step = (width - Overlap) / count;
        // Split the shared stroke at its midpoint so no two items compete for the same hit.
        var start = index == 0 ? 0 : step * index + Overlap / 2;
        var end = index == count - 1 ? width : step * (index + 1) + Overlap / 2;
        height = MathF.Min(height, rowHeight);
        return new(rightToLeft ? width - end : start, (rowHeight - height) / 2, end - start, height);
    }
}
