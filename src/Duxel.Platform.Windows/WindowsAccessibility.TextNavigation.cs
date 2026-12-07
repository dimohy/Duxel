using System.Globalization;
using System.Text;
using Duxel.Core;

namespace Duxel.Platform.Windows;

internal sealed partial class UiaTextRangeProvider
{
    public int ExpandToEnclosingUnit(int unit)
    {
        if ((uint)unit > 6)
            return UiaNative.InvalidArgument;
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        var boundaries = GetBoundaries(unit, entry.Node.TextLayout);
        if (boundaries.Length > 1)
        {
            var first = Math.Min(Floor(boundaries, Range.Start), boundaries.Length - 2);
            Range = new(boundaries[first], boundaries[first + 1]);
        }
        return 0;
    }

    public int Move(int unit, int count, out int moved)
    {
        moved = 0;
        if ((uint)unit > 6)
            return UiaNative.InvalidArgument;
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        if (count == 0 || _content.CharacterCount == 0)
            return 0;
        var boundaries = GetBoundaries(unit, entry.Node.TextLayout);
        var range = Range;
        if (range.Start == range.End)
        {
            var offset = MoveBoundary(boundaries, range.Start, count, out moved);
            Range = new(offset, offset);
            return 0;
        }
        var first = Floor(boundaries, range.Start);
        var target = (int)Math.Clamp((long)first + count, 0, boundaries.Length - 2);
        moved = target - first;
        if (moved != 0)
            Range = new(boundaries[target], boundaries[target + 1]);
        return 0;
    }

    public int MoveEndpointByUnit(int endpoint, int unit, int count, out int moved)
    {
        moved = 0;
        if ((uint)unit > 6 || (uint)endpoint > 1)
            return UiaNative.InvalidArgument;
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        if (count == 0)
            return 0;
        var range = Range;
        var offset = endpoint == 0 ? range.Start : range.End;
        SetEndpoint(endpoint, MoveBoundary(GetBoundaries(unit, entry.Node.TextLayout), offset, count, out moved));
        return 0;
    }

    private static int Floor(int[] boundaries, int offset)
    {
        var index = Array.BinarySearch(boundaries, offset);
        return index >= 0 ? index : ~index - 1;
    }

    private static int MoveBoundary(int[] boundaries, int offset, int count, out int moved)
    {
        var index = Array.BinarySearch(boundaries, offset);
        if (index < 0)
            index = count > 0 ? ~index - 1 : ~index;
        var target = (int)Math.Clamp((long)index + count, 0, boundaries.Length - 1);
        moved = target - index;
        return boundaries[target];
    }

    private int[] GetBoundaries(int unit, UiAccessibilityTextLayout? layout)
    {
        var length = _content.CharacterCount;
        if (length == 0)
            return [0];
        List<int> starts = [0];
        switch (unit)
        {
            case 0: // Character
                foreach (var utf16 in StringInfo.ParseCombiningCharacters(_content.Text))
                    if (utf16 != 0)
                        starts.Add(_content.GetCharacterOffset(utf16));
                break;
            case 1: // Format falls forward to Word when a format run is unavailable.
            case 2:
                AddWordStarts(starts);
                break;
            case 3 when layout is not null: // Visual line
                for (var index = 1; index < layout.LineCount; index++)
                {
                    var start = layout.GetLine(index).Start;
                    if (start > starts[^1] && start < length)
                        starts.Add(start);
                }
                break;
            case 3:
            case 4: // Paragraph
                for (var index = 0; index + 1 < length; index++)
                {
                    var scalar = _content.GetUnicodeScalar(index);
                    if (scalar == '\r' && _content.GetUnicodeScalar(index + 1) == '\n')
                        continue;
                    if (scalar is '\r' or '\n' or 0x2028 or 0x2029)
                        starts.Add(index + 1);
                }
                break;
            // Page falls forward to Document, which has no internal boundaries.
        }
        starts.Add(length);
        return [.. starts];
    }

    private void AddWordStarts(List<int> starts)
    {
        var previous = WordClass(new(_content.GetUnicodeScalar(0)));
        for (var index = 1; index < _content.CharacterCount; index++)
        {
            var current = WordClass(new(_content.GetUnicodeScalar(index)));
            if (current != 0 && current != previous)
                starts.Add(index);
            previous = current;
        }
    }

    private static int WordClass(Rune rune)
    {
        if (Rune.IsWhiteSpace(rune))
            return 0;
        return Rune.IsLetterOrDigit(rune) || Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark or UnicodeCategory.ConnectorPunctuation ? 1 : 2;
    }
}
