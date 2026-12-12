using System.Buffers;
using System.Globalization;
using System.Text;
using Duxel.Core;
using Joining = Duxel.Material3.MaterialLineBreaks.Joining;
using Script = Duxel.Material3.MaterialLineBreaks.Script;

namespace Duxel.Material3;

internal static class MaterialHyphenationEdits
{
    private static readonly SearchValues<char> AuthoredMarks = SearchValues.Create("\u00ad");
    private static readonly SearchValues<char> CatalanMarks = SearchValues.Create("\u00ad\u00b7");
    private static readonly SearchValues<char> RepeatedMarks = SearchValues.Create("\u00ad-\u2010");

    internal static Func<string, UiDiscretionaryBreak[]> Resolve(bool automatic, string? locale)
    {
        var dictionary = automatic ? MaterialHyphenation.Resolve(locale) : null;
        var language = locale?.Split('-', 2)[0].ToLowerInvariant();
        return text => Collect(text, automatic ? language ?? CultureInfo.CurrentCulture.TwoLetterISOLanguageName : null,
            dictionary?.Invoke(text) ?? []);
    }

    private static UiDiscretionaryBreak[] Collect(string text, string? language, UiDiscretionaryBreak[] dictionary)
    {
        var catalan = language == "ca";
        var repeat = language is "pl" or "sl";
        var marks = catalan ? CatalanMarks : repeat ? RepeatedMarks : AuthoredMarks;
        if (!text.AsSpan().ContainsAny(marks))
            return dictionary;

        List<UiDiscretionaryBreak>? edits = null;
        var start = 0;
        while (start < text.Length)
        {
            if (!char.IsLetter(text[start]))
            {
                start++;
                continue;
            }
            var end = start + 1;
            while (end < text.Length && IsWordCharacter(text[end]))
                end++;
            for (var position = start + 2; position < end; position++)
            {
                var mark = text[position - 1];
                var next = text[position];
                if (mark == '\u00ad')
                {
                    var script = next < 128 ? Script.Latin : MaterialLineBreaks.ScriptOf(ReadRune(text.AsSpan(position)));
                    var marker = script switch
                    {
                        Script.Armenian => '\u058a',
                        Script.CanadianAboriginal => '\u1400',
                        Script.Kannada or Script.Malayalam or Script.Tamil or Script.Telugu => '\0',
                        _ => '\u2010'
                    };
                    var edit = script == Script.Arabic && CanJoin(text.AsSpan(start, position - start - 1),
                        text.AsSpan(position, end - position)) ? UiHyphenationEdit.JoinAcross : UiHyphenationEdit.ReplaceEnd;
                    Add(new(position, start, end, marker, edit));
                }
                else if (catalan && mark == '\u00b7' && position - start > 2 && end - position >= 2 &&
                    next is 'l' or 'L' && text[position - 2] == next)
                    Add(new(position, start, end, '\u2010', UiHyphenationEdit.ReplaceEnd));
                else if (repeat && mark is '-' or '\u2010' && IsLatin(next))
                    Add(new(position, start, end, '\u2010', UiHyphenationEdit.InsertStart));
            }
            start = end;
        }
        return edits?.ToArray() ?? dictionary;

        void Add(UiDiscretionaryBreak edit)
        {
            edits ??= new List<UiDiscretionaryBreak>(dictionary);
            edits.Add(edit);
        }
    }

    private static bool IsWordCharacter(char character) =>
        char.IsLetter(character) || character is '\u00ad' or '\u00b7' or '-' or '\u2010' or '\'' or '\u2019' ||
        char.GetUnicodeCategory(character) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;

    private static bool IsLatin(char character) => char.IsAsciiLetter(character) ||
        character >= 128 && MaterialLineBreaks.ScriptOf(new Rune(character)) == Script.Latin;

    private static Rune ReadRune(ReadOnlySpan<char> text)
    {
        Rune.DecodeFromUtf16(text, out var rune, out _);
        return rune;
    }

    private static bool CanJoin(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
    {
        while (!right.IsEmpty && Rune.DecodeFromUtf16(right, out var next, out var length) == OperationStatus.Done)
        {
            var joining = MaterialLineBreaks.JoiningOf(next);
            if (joining == Joining.Transparent)
            {
                right = right[length..];
                continue;
            }
            if (joining is not (Joining.Dual or Joining.Right or Joining.Causing))
                return false;
            while (!left.IsEmpty && Rune.DecodeLastFromUtf16(left, out var previous, out var consumed) == OperationStatus.Done)
            {
                joining = MaterialLineBreaks.JoiningOf(previous);
                if (joining != Joining.Transparent)
                    return joining is Joining.Dual or Joining.Left or Joining.Causing;
                left = left[..^consumed];
            }
            return false;
        }
        return false;
    }
}
