namespace Duxel.Core;

/// <summary>Controls how a paragraph wraps when its content exceeds the available width.</summary>
[UiDslOptions]
public readonly record struct UiParagraphWrapping
{
    public UiParagraphWrapping(UiParagraphBreakStrategy strategy)
    {
        if (!Enum.IsDefined(strategy))
            throw new ArgumentOutOfRangeException(nameof(strategy));
        Strategy = strategy;
    }

    public UiParagraphBreakStrategy Strategy { get; }

    internal Func<string, int[]>? FindBreaks { get; init; }
    internal Func<string, UiDiscretionaryBreak[]>? Hyphenate { get; init; }
    internal bool HyphenationOnlyWithAuthoredMark { get; init; }
    internal bool IgnoreAuthoredSoftHyphens { get; init; }
    internal bool SuppressNativeHyphens { get; init; }
    internal bool UseAddressWordBreaks { get; init; }
    internal Func<string, string>? ResolveBidiIsolates { get; init; }
    internal bool InheritLineBreak { get; init; }
    internal bool InheritHyphenation { get; init; }

    internal UiParagraphWrapping WithDefaults(UiParagraphWrapping? defaults)
    {
        if (defaults is not { } parent || !InheritLineBreak && !InheritHyphenation)
            return this;

        return new(InheritLineBreak ? parent.Strategy : Strategy)
        {
            FindBreaks = InheritLineBreak ? parent.FindBreaks : FindBreaks,
            Hyphenate = InheritHyphenation ? parent.Hyphenate : Hyphenate,
            HyphenationOnlyWithAuthoredMark = InheritHyphenation ? parent.HyphenationOnlyWithAuthoredMark : HyphenationOnlyWithAuthoredMark,
            IgnoreAuthoredSoftHyphens = InheritHyphenation ? parent.IgnoreAuthoredSoftHyphens : IgnoreAuthoredSoftHyphens,
            SuppressNativeHyphens = SuppressNativeHyphens || parent.SuppressNativeHyphens,
            UseAddressWordBreaks = UseAddressWordBreaks || parent.UseAddressWordBreaks,
            ResolveBidiIsolates = ResolveBidiIsolates ?? parent.ResolveBidiIsolates,
            InheritLineBreak = InheritLineBreak && parent.InheritLineBreak,
            InheritHyphenation = InheritHyphenation && parent.InheritHyphenation
        };
    }

    internal Func<string, UiDiscretionaryBreak[]>? HyphenationFor(string text) =>
        HyphenationOnlyWithAuthoredMark && !text.Contains('\u00ad') ? null : Hyphenate;
}
