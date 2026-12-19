namespace Duxel.Speech;

public enum SpeechLanguage { Korean, English }
public enum SpeechBackend { Vulkan, WebGpu, Wasm }

/// <summary>Text decoded locally, mean token log probability, and whether decoding reached EOS.</summary>
public readonly record struct SpeechResult(string Text, float MeanLogProbability, bool Complete);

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
