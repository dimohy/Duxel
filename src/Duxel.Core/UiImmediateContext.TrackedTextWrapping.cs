using System.Globalization;
using System.Text;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private string WrapTextWithLetterSpacing(string text, float width)
    {
        if (text.Length <= 256 && !text.Contains('\n') && MeasureTextWidthSpan(text) <= width)
            return text;

        var result = new StringBuilder(text.Length);
        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            if (index > 0)
                result.Append('\n');
            var line = lines[index];
            if (line.Length <= 256 && MeasureTextWidthSpan(line) <= width)
            {
                result.Append(line);
                continue;
            }

            var starts = StringInfo.ParseCombiningCharacters(line);
            var count = starts.Length;
            var begin = 0;
            while (begin < count)
            {
                var end = FindFittingPrefix(line, starts, begin, width);
                if (end == count)
                {
                    result.Append(line.AsSpan(starts[begin]));
                    break;
                }

                var wordEnd = end;
                while (wordEnd > begin && !CanBreakAtSpace(line[starts[wordEnd]]))
                    wordEnd--;
                var breakAt = wordEnd > begin ? wordEnd : end;
                var part = line.AsSpan(starts[begin], starts[breakAt] - starts[begin]);
                result.Append(part.TrimEnd(' '));
                begin = breakAt;
                while (begin < count && CanBreakAtSpace(line[starts[begin]]))
                    begin++;
                if (begin < count)
                    result.Append('\n');
            }
        }
        return result.ToString();
    }

    private static bool CanBreakAtSpace(char character) => character is ' ' or '\t' or '\u3000';

    // Whole candidates share shaping with paint, including kerning and tracking at both word joins.
    // Grow the search window from each line start to avoid shaping the entire remaining paragraph.
    private int FindFittingPrefix(string line, int[] starts, int begin, float width)
    {
        var low = begin + 1; // An oversized grapheme is kept intact.
        var high = begin + Math.Min(16, starts.Length - begin);
        while (high > low && Fits(high))
        {
            low = high;
            if (high == starts.Length)
                return high;
            high += Math.Min(high - begin, starts.Length - high);
        }
        while (low + 1 < high)
        {
            var middle = low + (high - low) / 2;
            if (Fits(middle))
                low = middle;
            else
                high = middle;
        }
        return low;

        bool Fits(int end)
        {
            var sourceEnd = end == starts.Length ? line.Length : starts[end];
            return MeasureTextWidthSpan(line.AsSpan(starts[begin], sourceEnd - starts[begin])) <= width;
        }
    }
}
