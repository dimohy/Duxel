using System.Globalization;
using System.Text;

namespace Duxel.Core;

internal static class UnicodeParagraphDirection
{
    internal const string InformationSeparators = "\u001c\u001d\u001e";
    internal const string ParagraphBreaks = "\r\n" + InformationSeparators + "\u0085\u2029";
    internal const string LineBreaks = ParagraphBreaks + "\u2028";

    internal static string NormalizeInformationSeparators(string text)
    {
        var first = text.AsSpan().IndexOfAny(InformationSeparators);
        if (first < 0)
            return text;

        // Native layout engines do not consistently break on class B information separators.
        // Normalize only the shaping text, maintaining a one-to-one mapping of UTF-16 offsets.
        return string.Create(text.Length, (text, first), static (characters, source) =>
        {
            source.text.AsSpan().CopyTo(characters);
            for (var index = source.first; index < characters.Length; index++)
                if (InformationSeparators.Contains(characters[index]))
                    characters[index] = '\u2029';
        });
    }

    internal static (bool? FixedDirection, UiParagraphDirectionResolver? ResolveContent) Resolve(
        UiTextParagraphDirection direction, bool? rightToLeft) => direction switch
    {
        UiTextParagraphDirection.Unspecified => (rightToLeft, null),
        UiTextParagraphDirection.Ltr => (false, null),
        UiTextParagraphDirection.Rtl => (true, null),
        UiTextParagraphDirection.Content => (null, ResolveContentDirection),
        UiTextParagraphDirection.ContentOrLtr => (null, static (paragraph, _) => ResolveContentDirection(paragraph, false)),
        UiTextParagraphDirection.ContentOrRtl => (null, static (paragraph, _) => ResolveContentDirection(paragraph, true)),
        _ => throw new ArgumentOutOfRangeException(nameof(direction)),
    };

    internal static bool LocaleRightToLeft(string? locales) =>
        (locales is null ? CultureInfo.CurrentCulture : CultureInfo.GetCultureInfo(UiTextLocaleList.Parse(locales)[0]))
            .TextInfo.IsRightToLeft;

    // UAX #9 P2/P3 skips isolate boundaries and their contents when the paragraph direction is unknown.
    internal static bool ResolveContentDirection(ReadOnlySpan<char> paragraph, bool fallbackRightToLeft)
    {
        var isolateDepth = 0;
        var icu = IcuUnicode.Instance.Value;
        foreach (var rune in paragraph.EnumerateRunes())
        {
            if (rune.Value is >= 0x2066 and <= 0x2068)
                isolateDepth++;
            else if (rune.Value == 0x2069 && isolateDepth > 0)
                isolateDepth--;
            else if (isolateDepth == 0)
            {
                var bidiClass = icu.Property(rune.Value, 0x1000);
                if (bidiClass is 0 or 1 or 13) // L, R or AL
                    return bidiClass != 0;
            }
        }
        return fallbackRightToLeft;
    }

    internal static string ResolveBidiIsolates(string paragraph)
    {
        // First-strong isolates must be resolved with the whole original paragraph.
        // Nested isolates do not decide the direction of an enclosing isolate.
        var normalized = paragraph.ToCharArray();
        var isolates = new List<int>();
        var offset = 0;
        foreach (var rune in paragraph.EnumerateRunes())
        {
            switch (rune.Value)
            {
                case 0x2066: // LRI
                case 0x2067: // RLI
                    isolates.Add(-1);
                    break;
                case 0x2068: // FSI
                    isolates.Add(offset);
                    normalized[offset] = '\u2066';
                    break;
                case 0x2069 when isolates.Count > 0: // PDI
                    isolates.RemoveAt(isolates.Count - 1);
                    break;
                default:
                    if (isolates.Count == 0 || isolates[^1] < 0)
                        break;
                    var bidiClass = IcuUnicode.Instance.Value.Property(rune.Value, 0x1000);
                    if (bidiClass is 1 or 13) // R or AL
                    {
                        normalized[isolates[^1]] = '\u2067';
                        isolates[^1] = -1;
                    }
                    else if (bidiClass == 0) // L
                        isolates[^1] = -1;
                    break;
            }
            offset += rune.Utf16SequenceLength;
        }
        return new string(normalized);
    }
}
