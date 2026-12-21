namespace Duxel.Speech;

public enum SpeechLanguage { Korean, English }
public enum SpeechBackend { Vulkan, WebGpu, Wasm }

/// <summary>Local text, mean token log probability under the selected decoding
/// grammar, and whether decoding reached EOS. Scores are not word accuracy.</summary>
public readonly record struct SpeechResult(string Text, float MeanLogProbability, bool Complete)
{
    // Log probabilities are natural logs, not percentages of correct words.
    internal const float MinimumMean = -.7f;

    /// <summary>Whether this is a complete, readable draft with sufficient decoder confidence.</summary>
    public bool IsUsable() => Complete && MeanLogProbability is >= MinimumMean and <= 0 &&
        !string.IsNullOrEmpty(Text) && !Text.Contains('\uFFFD') && Text.Any(char.IsLetterOrDigit);
}

public sealed partial class MoonshineTiny
{
    public const int SampleRate = 16_000, MinSamples = 4_000, MaxSamples = 8 * SampleRate;
    internal const int VocabularyBytes = 209_857;

    internal static (int Bytes, string Digest) Source(SpeechLanguage language) => language switch
    {
        SpeechLanguage.English => (27712172, "0712c1960c2dd4d43540014d484736a17b90f3dcf0004cfa5e78767fd324c461"),
        SpeechLanguage.Korean => (27722704, "adc588d0bda87bc4631553db955e7e2635f6020b54a37e653a503aef7fb71c79"),
        _ => throw new ArgumentOutOfRangeException(nameof(language))
    };
}
