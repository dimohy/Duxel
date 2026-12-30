using System.Text;

namespace Duxel.Core;

internal readonly record struct UiTextLocaleRange(int Start, int End, string LanguageTag);

internal static partial class UiTextLocaleList
{
    internal static string[] Parse(string localeList)
    {
        if (string.IsNullOrWhiteSpace(localeList))
            return ["und"];

        var tags = localeList.Split(',', StringSplitOptions.TrimEntries);
        foreach (var tag in tags)
            if (!IsValid(tag))
                throw new ArgumentException("Text locale lists must contain comma-separated language tags.", nameof(localeList));
        return tags;

        static bool IsValid(string tag)
        {
            if (tag.Length > 85) return false;
            int start = 0;
            for (int i = 0; i < tag.Length; ++i)
            {
                if (tag[i] == '-')
                {
                    if (start == i) return false;
                    start = i + 1;
                }
                else if (i - start >= 8 || !(char.IsAsciiLetter(tag[i]) || start != 0 && char.IsAsciiDigit(tag[i])))
                    return false;
            }
            return start < tag.Length;
        }
    }

    internal static UiTextLocaleRange[] Resolve(string text, ReadOnlySpan<PlatformTextParagraphStyle> styles)
    {
        List<UiTextLocaleRange>? ranges = null;
        string? previousList = null;
        string[]? tags = null;
        uint[]? scripts = null;
        Dictionary<uint, string>? resolved = null;
        foreach (var style in styles)
        {
            if (style.LocaleList is not { } list || style.Length == 0)
                continue;
            if (list != previousList)
            {
                tags = Parse(list);
                scripts = tags.Length > 1 ? Array.ConvertAll(tags, ResolveTagScript) : null;
                resolved = scripts is null ? null : [];
                previousList = list;
            }
            var end = style.Start + style.Length;
            if (scripts is null)
            {
                Add(style.Start, end, tags![0]);
                continue;
            }

            var start = style.Start;
            var position = start;
            uint current = 0;
            foreach (var rune in text.AsSpan(start, style.Length).EnumerateRunes())
            {
                var script = ScriptAt(rune.Value);
                if (script != 0)
                {
                    if (current != 0 && current != script)
                    {
                        Add(start, position, Choose(current));
                        start = position;
                    }
                    current = script;
                }
                position += rune.Utf16SequenceLength;
            }
            Add(start, end, Choose(current));
        }
        return ranges?.ToArray() ?? [];

        string Choose(uint script)
        {
            if (resolved!.TryGetValue(script, out var existing))
                return existing;
            var tag = tags![0];
            for (var index = 0; index < scripts!.Length; index++)
                if (Supports(scripts[index], script))
                {
                    tag = tags[index];
                    break;
                }
            return resolved[script] = tag;
        }

        void Add(int start, int end, string tag)
        {
            ranges ??= [];
            if (ranges.Count != 0 && ranges[^1].End == start && ranges[^1].LanguageTag == tag)
                ranges[^1] = ranges[^1] with { End = end };
            else
                ranges.Add(new(start, end, tag));
        }
    }

    // Two-letter and three-letter language codes occupy consecutive base-26 tables.
    // Parse reads only ASCII language tags; an unknown language can still have a region default.
    internal static uint ResolveTagScript(string tag)
    {
        ReadOnlySpan<char> rest = tag;
        int separator = rest.IndexOf('-');
        var language = separator < 0 ? rest : rest[..separator];
        int key = LanguageKey(language);
        int region = -1;
        while (separator >= 0)
        {
            rest = rest[(separator + 1)..];
            separator = rest.IndexOf('-');
            var part = separator < 0 ? rest : rest[..separator];
            if (part.Length == 1) break;
            if (part.Length == 4 && char.IsAsciiLetter(part[0]) && char.IsAsciiLetter(part[1]) &&
                char.IsAsciiLetter(part[2]) && char.IsAsciiLetter(part[3])) return PackScript(part);
            if (region >= 0) continue;
            if (part.Length == 2 && char.IsAsciiLetter(part[0]) && char.IsAsciiLetter(part[1]))
                region = Pair(part);
            else if (part.Length == 3 && part.IndexOfAnyExceptInRange('0', '9') < 0)
                region = 26 * 26 + (part[0] - '0') * 100 + (part[1] - '0') * 10 + (part[2] - '0');
        }

        if (key >= 0)
        {
            if (region >= 0 && RegionalScript(key, region) is > 0 and var script) return script;
            if (Languages[key] is > 0 and var id) return Scripts[id];
        }
        return region >= 0 ? RegionalScript(LanguageKey("und"), region) : 0;

        static int Letter(char value) => (value | 32) - 'a';
        static int Pair(ReadOnlySpan<char> pair) => Letter(pair[0]) * 26 + Letter(pair[1]);
        static int LanguageKey(ReadOnlySpan<char> language) => language.Length switch
        {
            2 => Pair(language),
            3 => 26 * 26 + Pair(language) * 26 + Letter(language[2]),
            _ => -1
        };
        static uint RegionalScript(int language, int region)
        {
            int index = RegionKeys.BinarySearch((uint)(language << 11 | region));
            return index < 0 ? 0 : Scripts[RegionScripts[index]];
        }
    }

    // Composite ISO 15924 tags cover the constituent Unicode scripts.
    private static bool Supports(uint locale, uint script)
        => locale == script || script == Han && (locale == SimplifiedHan || locale == TraditionalHan
            || locale == Japanese || locale == Korean || locale == HanBopomofo)
        || (script == Hiragana || script == Katakana) && (locale == Japanese || locale == Kana)
        || script == Hangul && locale == Korean || script == Bopomofo && locale == HanBopomofo;

    private static readonly uint Latin = PackScript("Latn"), Han = PackScript("Hani"),
        SimplifiedHan = PackScript("Hans"), TraditionalHan = PackScript("Hant"), Japanese = PackScript("Jpan"),
        Korean = PackScript("Kore"), HanBopomofo = PackScript("Hanb"), Hiragana = PackScript("Hira"),
        Katakana = PackScript("Kana"), Kana = PackScript("Hrkt"), Hangul = PackScript("Hang"), Bopomofo = PackScript("Bopo");

    private static uint PackScript(ReadOnlySpan<char> script) => (uint)(char.ToUpperInvariant(script[0])
        | char.ToLowerInvariant(script[1]) << 8 | char.ToLowerInvariant(script[2]) << 16 | char.ToLowerInvariant(script[3]) << 24);

    internal static uint ScriptAt(int scalar)
    {
        if (scalar < 128) return char.IsAsciiLetter((char)scalar) ? Latin : 0;
        // Each inclusive end has its script ID in the low byte. Gaps have ID zero.
        var ends = ScriptEnds;
        uint key = (uint)scalar << 8;
        int first = 0, last = ends.Length;
        while (first < last)
        {
            int middle = (first + last) >> 1;
            if (ends[middle] < key) first = middle + 1;
            else last = middle;
        }
        return first == ends.Length ? 0 : Scripts[(byte)ends[first]];
    }
}
