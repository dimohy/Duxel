using System.Globalization;
using Duxel.Core;

namespace Duxel.Platform.Windows;

internal static class DirectWriteParagraphLocales
{
    internal static UiTextLocaleRange[] PreserveEuropeanNumbers(PlatformTextParagraphRequest request)
    {
        var ranges = request.LocaleRanges;
        if (request.Direction != PlatformTextParagraphDirection.RightToLeft || ranges.Length == 0 ||
            request.Text.AsSpan().IndexOfAnyInRange('0', '9') < 0)
            return ranges;

        var text = request.Text;
        byte[]? levels = null;
        List<UiTextLocaleRange>? adjusted = null;
        for (var rangeIndex = 0; rangeIndex < ranges.Length; rangeIndex++)
        {
            var range = ranges[rangeIndex];
            var start = range.Start;
            if (CultureInfo.GetCultureInfo(range.LanguageTag).TextInfo.IsRightToLeft)
            {
                for (var separator = start + 1; separator < range.End - 1; separator++)
                {
                    if (!char.IsAsciiDigit(text[separator - 1]) || !char.IsAsciiDigit(text[separator + 1]) ||
                        !DirectWriteBidiIsolates.IsNumericSeparator(text[separator]))
                        continue;
                    levels ??= DirectWriteBidiIsolates.ResolveLevels(text, rightToLeft: true);
                    if (levels is null)
                        return ranges;
                    var level = levels[separator];
                    if ((level & 1) != 0 || levels[separator - 1] != level || levels[separator + 1] != level)
                        continue;

                    // A localized DirectWrite range can split European digits at a numeric separator.
                    // Keep an invariant locale over the run that Unicode places at one left-to-right level.
                    var first = separator - 1;
                    while (first > start && levels[first - 1] == level && char.IsAsciiDigit(text[first - 1]))
                        first--;
                    var end = separator + 2;
                    while (end < range.End && levels[end] == level &&
                        (char.IsAsciiDigit(text[end]) || end + 1 < range.End && char.IsAsciiDigit(text[end + 1]) &&
                            DirectWriteBidiIsolates.IsNumericSeparator(text[end])))
                        end++;
                    adjusted ??= [.. ranges.AsSpan(0, rangeIndex)];
                    if (first > start)
                        adjusted.Add(range with { Start = start, End = first });
                    adjusted.Add(new(first, end, "und"));
                    start = end;
                    separator = end;
                }
            }
            if (start < range.End)
                adjusted?.Add(range with { Start = start });
        }
        return adjusted?.ToArray() ?? ranges;
    }
}
