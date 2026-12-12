using System.Globalization;
using System.Text.Json;
using Duxel.Core;

namespace Duxel.Material3;

internal static class MaterialHyphenation
{
    private static readonly Lazy<Dictionary<string, Lazy<AndroidHyphenationDictionary>>> Dictionaries = new(Load);

    internal static Func<string, UiDiscretionaryBreak[]> Resolve(string? language)
    {
        if (language is null)
            return CollectForCulture;
        var dictionary = Select(language);
        return dictionary is null ? static _ => [] : text => dictionary.Value.Collect(text);
    }

    private static UiDiscretionaryBreak[] CollectForCulture(string text) =>
        Select(CultureInfo.CurrentCulture.Name)?.Value.Collect(text) ?? [];

    private static Lazy<AndroidHyphenationDictionary>? Select(string locale)
    {
        if (locale.Length == 0)
            return null;
        var dictionaries = Dictionaries.Value;
        if (dictionaries.TryGetValue(locale, out var direct))
            return direct;

        var subtags = locale.Split('-');
        var language = subtags[0];
        if (language.Length is < 2 or > 8 || !language.All(char.IsAsciiLetter) ||
            subtags.Skip(1).Any(part => part.Length is < 1 or > 8 || !part.All(char.IsAsciiLetterOrDigit)))
            throw new ArgumentException("Hyphenation locale must be a BCP 47 language tag.", nameof(locale));
        var script = string.Empty;
        var region = string.Empty;
        var variant = string.Empty;
        var index = 1;
        if (index < subtags.Length && subtags[index].Length == 4 && char.IsAsciiLetter(subtags[index][0]))
            script = "-" + subtags[index++];
        if (index < subtags.Length && (subtags[index].Length == 2 ||
            subtags[index].Length == 3 && char.IsAsciiDigit(subtags[index][0])))
            region = "-" + subtags[index++];
        for (; index < subtags.Length && subtags[index].Length != 1; index++)
            variant += "-" + subtags[index];

        var match = dictionaries.GetValueOrDefault(language + script + region + variant)
            ?? dictionaries.GetValueOrDefault(language + region + variant)
            ?? dictionaries.GetValueOrDefault(language + variant)
            ?? dictionaries.GetValueOrDefault(language);
        if (match is not null)
            return match;
        var fallbackScript = script.Length > 0 ? script[1..] : MaterialLineBreaks.LikelyScript(locale);
        return fallbackScript is null ? null : dictionaries.GetValueOrDefault("und-" + fallbackScript);
    }

    private static Dictionary<string, Lazy<AndroidHyphenationDictionary>> Load()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "Duxel.Material3.Hyphenation");
        using var file = File.OpenRead(Path.Combine(directory, "manifest.json"));
        using var json = JsonDocument.Parse(file);
        var root = json.RootElement;
        var dictionaries = new Dictionary<string, Lazy<AndroidHyphenationDictionary>>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in root.GetProperty("dictionaries").EnumerateArray())
        {
            var locale = item.GetProperty("locale").GetString()!;
            var name = item.GetProperty("binary").GetString()!;
            if (name != Path.GetFileName(name))
                throw new InvalidDataException($"Invalid hyphenation file name '{name}'.");
            var path = Path.Combine(directory, name);
            var prefix = item.GetProperty("minimumPrefix").GetInt32();
            var suffix = item.GetProperty("minimumSuffix").GetInt32();
            var hyphen = locale switch
            {
                "hy" => '\u058a',
                "kn" or "ml" or "ta" or "te" => '\0',
                _ => '\u2010'
            };
            dictionaries.Add(locale, new(() => new(path, prefix, suffix, hyphen, locale == "pt")));
        }
        foreach (var alias in root.GetProperty("aliases").EnumerateObject())
            dictionaries.Add(alias.Name, dictionaries[alias.Value.GetString()!]);
        return dictionaries;
    }
}
