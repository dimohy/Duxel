using System.IO.Compression;
using System.Text;

namespace Duxel.Core;

internal readonly record struct UiTextLocaleRange(int Start, int End, string LanguageTag);

internal static class UiTextLocaleList
{
    internal static string[] Parse(string localeList)
    {
        if (string.IsNullOrWhiteSpace(localeList))
            return ["und"];

        var tags = localeList.Split(',', StringSplitOptions.TrimEntries);
        foreach (var tag in tags)
        {
            var subtags = tag.Split('-');
            if (tag.Length > 85 || !subtags[0].All(char.IsAsciiLetter) ||
                subtags.Any(static part => part.Length is < 1 or > 8 || !part.All(char.IsAsciiLetterOrDigit)))
                throw new ArgumentException("Text locale lists must contain comma-separated language tags.", nameof(localeList));
        }
        return tags;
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
                var script = ScriptData.Instance.ScriptAt(rune.Value);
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

    private static uint ResolveTagScript(string tag)
    {
        var subtags = tag.Split('-');
        string? region = null;
        foreach (var subtag in subtags.AsSpan(1))
        {
            if (subtag.Length == 1)
                break;
            if (subtag.Length == 4 && subtag.All(char.IsAsciiLetter))
                return PackScript(subtag);
            if (subtag.Length == 2 && subtag.All(char.IsAsciiLetter) || subtag.Length == 3 && subtag.All(char.IsAsciiDigit))
                region ??= subtag;
        }

        var defaults = ScriptData.Instance.Locales;
        if (region is not null && defaults.TryGetValue(subtags[0] + "-" + region, out var script))
            return script;
        if (defaults.TryGetValue(subtags[0], out script))
            return script;
        return region is not null && defaults.TryGetValue("und-" + region, out script) ? script : 0;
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

    private static uint PackScript(string script) => (uint)(char.ToUpperInvariant(script[0])
        | char.ToLowerInvariant(script[1]) << 8 | char.ToLowerInvariant(script[2]) << 16 | char.ToLowerInvariant(script[3]) << 24);

    private readonly record struct ScriptRange(int Start, int End, uint Script);

    private sealed class ScriptData(ScriptRange[] ranges, Dictionary<string, uint> locales)
    {
        internal static readonly ScriptData Instance = Load();
        internal Dictionary<string, uint> Locales { get; } = locales;

        internal uint ScriptAt(int scalar)
        {
            if (scalar < 128)
                return char.IsAsciiLetter((char)scalar) ? Latin : 0;
            var first = 0;
            var last = ranges.Length;
            while (first < last)
            {
                var middle = first + (last - first) / 2;
                if (ranges[middle].End < scalar)
                    first = middle + 1;
                else
                    last = middle;
            }
            return first < ranges.Length && ranges[first].Start <= scalar ? ranges[first].Script : 0;
        }

        private static ScriptData Load()
        {
            using var resource = OperatingSystem.IsBrowser()
                ? File.OpenRead("/.duxel/Duxel.Core.TextLocaleScripts")
                : typeof(UiTextLocaleList).Assembly.GetManifestResourceStream("Duxel.Core.TextLocaleScripts")
                ?? throw new InvalidOperationException("The Unicode locale script data is unavailable.");
            using var reader = new BinaryReader(new GZipStream(resource, CompressionMode.Decompress));
            if (!reader.ReadBytes(4).AsSpan().SequenceEqual("DLS1"u8))
                throw new InvalidOperationException("Unrecognized locale script data.");
            var ranges = new ScriptRange[reader.ReadInt32()];
            var count = reader.ReadInt32();
            for (var index = 0; index < ranges.Length; index++)
                ranges[index] = new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadUInt32());
            var scripts = new Dictionary<string, uint>(count, StringComparer.OrdinalIgnoreCase);
            for (var index = 0; index < count; index++)
                scripts.Add(reader.ReadString(), reader.ReadUInt32());
            return new(ranges, scripts);
        }
    }
}
