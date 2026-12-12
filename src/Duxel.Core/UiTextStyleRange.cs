namespace Duxel.Core;

/// <summary>Overrides text style from Start (inclusive) to End (exclusive), in UTF-16 offsets.
/// Later ranges override earlier ones property by property.</summary>
[UiDslOptions]
public readonly record struct UiTextStyleRange(int Start, int End, UiTextDefaults Style)
{
    private readonly record struct Boundary(int Offset, int RangeIndex, UiTextDefaults Style);

    internal static UiInlineTextRun[] Resolve(string text, IReadOnlyList<UiTextStyleRange> ranges)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(ranges);
        var boundaries = new List<Boundary>();
        for (var index = 0; index < ranges.Count; index++)
        {
            var range = ranges[index];
            if (range.Start < 0 || range.End < range.Start || range.End > text.Length)
                throw new ArgumentOutOfRangeException(nameof(ranges), $"Range {index} must fit within the text.");
            range.Style.Validate();
            if (range.Start == range.End || range.Style == default)
                continue;
            boundaries.Add(new(range.Start, index, range.Style));
            boundaries.Add(new(range.End, index, default));
        }

        if (boundaries.Count == 0)
            return [new(text)];

        boundaries.Sort(static (left, right) => left.Offset.CompareTo(right.Offset));
        // Merge active ranges in declaration order. Updating a boundary only changes one leaf and its ancestors.
        var leaves = 1;
        while (leaves < ranges.Count)
            leaves = checked(leaves * 2);
        var styles = new UiTextDefaults[checked(2 * leaves)];
        var runs = new List<UiInlineTextRun>();
        var start = 0;
        foreach (var boundary in boundaries)
        {
            if (boundary.Offset > start)
            {
                runs.Add(new(text[start..boundary.Offset]) { Defaults = styles[1] });
                start = boundary.Offset;
            }
            var node = leaves + boundary.RangeIndex;
            styles[node] = boundary.Style;
            while (node > 1)
            {
                node /= 2;
                styles[node] = styles[node * 2 + 1].Merge(styles[node * 2]);
            }
        }
        if (start < text.Length)
            runs.Add(new(text[start..]) { Defaults = styles[1] });
        return runs.ToArray();
    }
}
