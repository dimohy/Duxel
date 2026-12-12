using System.Globalization;
using System.Text;
using Duxel.Core;

namespace Duxel.Material3;

internal static class MaterialLineBreaks
{
    internal enum Script { Arabic = 2, Armenian = 3, Kannada = 21, Latin = 25, Malayalam = 26, Tamil = 35, Telugu = 36, CanadianAboriginal = 40 }
    internal enum Joining { None, Causing, Dual, Left, Right, Transparent }

    private static readonly Lazy<bool> HasKoreanPhraseRules = new(() =>
        IcuUnicode.Instance.Value.Boundaries("한국어 문장", "ko@lw=phrase").AsSpan().SequenceEqual([4, 6]));

    internal static Script ScriptOf(Rune rune) => (Script)IcuUnicode.Instance.Value.Property(rune.Value, 0x100A);
    internal static Joining JoiningOf(Rune rune) => (Joining)IcuUnicode.Instance.Value.Property(rune.Value, 0x1007);
    internal static string? LikelyScript(string locale) => IcuUnicode.Instance.Value.LikelyScript(locale);

    internal static (UiParagraphBreakStrategy Strategy, Func<string, int[]>? FindBreaks) Resolve(
        Material3LineBreakOptions? options, UiParagraphBreakStrategy defaultStrategy)
    {
        if (options is null)
            return (defaultStrategy, null);

        var (defaultPresetStrategy, defaultStrictness, defaultWordStyle) = options.Preset switch
        {
            null => (defaultStrategy, Material3LineBreakStrictness.Default, Material3LineBreakWordStyle.Default),
            Material3LineBreakPreset.Simple => (UiParagraphBreakStrategy.Simple, Material3LineBreakStrictness.Normal, Material3LineBreakWordStyle.Default),
            Material3LineBreakPreset.Heading => (UiParagraphBreakStrategy.Balanced, Material3LineBreakStrictness.Loose, Material3LineBreakWordStyle.Phrase),
            Material3LineBreakPreset.Paragraph => (UiParagraphBreakStrategy.HighQuality, Material3LineBreakStrictness.Strict, Material3LineBreakWordStyle.Default),
            _ => throw new ArgumentOutOfRangeException(nameof(options), "Unknown line break preset.")
        };
        var strategy = options.Strategy ?? defaultPresetStrategy;
        var wordStyle = options.WordBreak ?? defaultWordStyle;
        if (!Enum.IsDefined(strategy) || !Enum.IsDefined(wordStyle))
            throw new ArgumentOutOfRangeException(nameof(options), "Unknown line break strategy or word style.");
        var strictness = (options.Strictness ?? defaultStrictness) switch
        {
            Material3LineBreakStrictness.Default => null,
            Material3LineBreakStrictness.Loose => "lb=loose",
            Material3LineBreakStrictness.Normal => "lb=normal",
            Material3LineBreakStrictness.Strict => "lb=strict",
            _ => throw new ArgumentOutOfRangeException(nameof(options), "Unknown line break strictness.")
        };
        var locale = options.Locale is null ? CultureInfo.CurrentCulture : CultureInfo.GetCultureInfo(options.Locale);
        var phrase = wordStyle == Material3LineBreakWordStyle.Phrase;
        var keywords = (strictness, phrase) switch
        {
            (null, false) => "",
            (null, true) => "@lw=phrase",
            (_, false) => "@" + strictness,
            (_, true) => "@" + strictness + ";lw=phrase"
        };
        var localeName = locale.Name;
        var koreanPhrase = phrase && locale.TwoLetterISOLanguageName == "ko";
        return (strategy, text =>
        {
            // Older ICU exposes the shared Japanese and Korean phrase rules only through Japanese.
            // The ICU dictionary engine still dispatches by the original text's script.
            var name = koreanPhrase && !HasKoreanPhraseRules.Value ? "ja" : localeName;
            return IcuUnicode.Instance.Value.Boundaries(text, name + keywords);
        });
    }
}
