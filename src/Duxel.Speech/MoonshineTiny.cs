namespace Duxel.Speech;

/// <summary>
/// A single language model. Call from the UI thread on the web. Audio is never
/// included in a request. Dispose when the conversation becomes inactive.
/// </summary>
public sealed partial class MoonshineTiny : IAsyncDisposable
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private SpeechVocabulary? _vocabulary;
    private VulkanSpeech? _native;
    private int _worker;
    private int _disposed;
    public SpeechLanguage Language { get; }
    public SpeechBackend Backend { get; }
    public string DeviceName { get; }

    private MoonshineTiny(SpeechLanguage language, SpeechVocabulary vocabulary, VulkanSpeech native)
    {
        Language = language;
        Backend = SpeechBackend.Vulkan;
        _vocabulary = vocabulary;
        DeviceName = native.DeviceName;
        _native = native;
    }

    private MoonshineTiny(SpeechLanguage language, SpeechVocabulary vocabulary, SpeechBackend backend, int worker)
    {
        Language = language;
        Backend = backend;
        DeviceName = backend == SpeechBackend.WebGpu ? "WebGPU" : "WebAssembly SIMD";
        _vocabulary = vocabulary;
        _worker = worker;
    }

    /// <summary>Load a pinned DMS1 file. A relative URI is resolved against the document on the web.
    /// Desktop supports local files or HTTPS. The optional desktop cache contains only verified model data.</summary>
    public static Task<MoonshineTiny> OpenAsync(SpeechLanguage language, Uri pack,
        string? cacheDirectory = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pack);
        var source = Source(language);
        cancellationToken.ThrowIfCancellationRequested();
        if (OperatingSystem.IsBrowser()) return OpenWorker(language, pack, source.Bytes, source.Digest, cancellationToken);
        if (!pack.IsAbsoluteUri || (!pack.IsFile && pack.Scheme != Uri.UriSchemeHttps &&
            !(pack.Scheme == Uri.UriSchemeHttp && pack.IsLoopback)))
            throw new ArgumentException("Provide a local file, loopback server or HTTPS model URI.", nameof(pack));
        return Task.Run(() => OpenDesktop(language, pack, cacheDirectory, source.Bytes, source.Digest, cancellationToken), cancellationToken);
    }

    /// <summary>One utterance of 250 ms to 8 seconds. Supply signed 16-bit, mono, 16 kHz PCM.
    /// Do not modify the input before completion. Non-speech and unreliable
    /// predictions yield empty text. Check IsUsable() before displaying a draft.</summary>
    public async Task<SpeechResult> RecognizeAsync(ReadOnlyMemory<short> samples, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        MoonshinePlan.ValidateLength(samples.Length);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        CancellationToken cancel = linked.Token;
        await _gate.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            cancel.ThrowIfCancellationRequested();
            bool speech = SpeechActivity.HasSpeech(samples.Span, out bool uncertain);
            cancel.ThrowIfCancellationRequested();
            if (!speech) return new(string.Empty, float.NegativeInfinity, false);
            var result = await DecodeAsync(samples, cancel).ConfigureAwait(false);
            if (!result.Complete) return result;
            int letters = 0;
            foreach (char c in result.Text)
                if (char.IsLetterOrDigit(c) && ++letters > 3) break;
            if (letters is > 0 and <= 3 && result.MeanLogProbability < -.45f &&
                (uncertain || samples.Length > 2 * SampleRate))
                return result with { Text = string.Empty };
            // A single low-confidence word can come from a bark or a cough.
            // Accept a short, weak reply only if its letters survive a small
            // change in the alignment. Clear replies need no second pass.
            bool confirm = samples.Length > SampleRate && letters is > 0 and <= 3 &&
                result.MeanLogProbability < (letters == 1 ? -.28f : -.4f);
            // A short final syllable right at the input boundary can get a
            // low score. Retry only borderline speech once with a quiet tail.
            bool retryEnd = samples.Length <= 2 * SampleRate &&
                result.MeanLogProbability is >= -.9f and < SpeechResult.MinimumMean;
            if (!confirm && !retryEnd) return result;
            const int padding = SampleRate * 65 / 1000;
            if (samples.Length > MaxSamples - padding) return result with { Text = string.Empty };
            short[] padded = new short[samples.Length + padding];
            try
            {
                samples.Span.CopyTo(padded.AsSpan(confirm ? padding : 0));
                var retry = await DecodeAsync(padded, cancel).ConfigureAwait(false);
                if (confirm)
                    return retry.IsUsable() && SameLetters(result.Text, retry.Text) ? result : result with { Text = string.Empty };
                return retry.IsUsable() ? retry : result;
            }
            finally { Array.Clear(padded); }
        }
        finally { _gate.Release(); }
    }

    private static bool SameLetters(string first, string second) =>
        first.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)
            .SequenceEqual(second.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant));

    private async Task<SpeechResult> DecodeAsync(ReadOnlyMemory<short> samples, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var plan = new MoonshinePlan(samples.Length, Language);
        float[] pairs = await EvaluateAsync(plan, samples, cancel).ConfigureAwait(false);
        var draft = _vocabulary!.Decode(pairs, filter: true);
        if (Language != SpeechLanguage.Korean || KoreanReading.Candidate(draft) is not { } candidate)
            return draft;
        var reading = _vocabulary.Reading;
        if (reading.Path(candidate.Length).Length > plan.Limit) return draft;
        var check = new MoonshinePlan(samples.Length, Language, reading.Path(candidate.Length));
        float[] scores = await EvaluateAsync(check, samples, cancel).ConfigureAwait(false);
        var result = reading.Match(candidate, scores, draft, out bool provisional);
        if (result != draft)
        {
            if (!KoreanReading.FitsAudio(samples.Span, result.Text, scores[3] < -3)) return draft;
            if (!provisional && !reading.NeedsCheck(result.Text.Length, scores)) return result;
        }
        if (reading.WithSpaces(draft.Text, candidate, plan.Limit) is { } spaced)
        {
            var paused = new MoonshinePlan(samples.Length, Language, spaced.Path(candidate.Length));
            float[] evidence = await EvaluateAsync(paused, samples, cancel).ConfigureAwait(false);
            var match = spaced.Match(candidate, evidence, draft);
            if (match != draft && match.Text.Length == candidate.Length &&
                !spaced.NeedsCheck(candidate.Length, evidence) && KoreanReading.FitsAudio(samples.Span, match.Text, evidence[3] < -3))
                return match;
        }
        if (result == draft) return draft;

        // Change only the decoder alignment when the recording starts with
        // silence. Never discard a real onset. No copy or new PCM buffer.
        const int shift = SampleRate * 65 / 1000;
        if (!provisional && samples.Length >= MinSamples + shift &&
            samples.Span[..shift].IndexOfAnyExcept((short)0) < 0)
        {
            var trimmed = samples[shift..];
            if (reading.Path(candidate.Length).Length <= MoonshinePlan.LengthLimit(trimmed.Length, Language))
            {
                var aligned = new MoonshinePlan(trimmed.Length, Language, reading.Path(candidate.Length));
                float[] evidence = await EvaluateAsync(aligned, trimmed, cancel).ConfigureAwait(false);
                if (reading.Corroborates(result.Text.Length, scores, evidence)) return result;
            }
        }

        // Slightly stretch the entire utterance to change the alignment
        // without losing the first consonant. Check the same syllables again.
        const float rate = .96f;
        int length = (int)MathF.Ceiling(samples.Length / rate);
        if (length > MaxSamples) return draft;
        var shifted = new short[length];
        try
        {
            for (int i = 0; i < length; ++i)
            {
                float at = i * rate;
                int left = (int)at;
                if (left + 1 >= samples.Length) break;
                short value = samples.Span[left];
                shifted[i] = (short)(value + (samples.Span[left + 1] - value) * (at - left));
            }
            var alternate = new MoonshinePlan(shifted.Length, Language, reading.Path(candidate.Length));
            float[] second = await EvaluateAsync(alternate, shifted, cancel).ConfigureAwait(false);
            if (!reading.Corroborates(result.Text.Length, scores, second)) return draft;
            if (!provisional) return result;
            var confirmed = reading.Match(candidate, second, draft);
            return confirmed.Text == result.Text ? confirmed : draft;
        }
        finally { Array.Clear(shifted); }
    }

    private async Task<float[]> EvaluateAsync(MoonshinePlan plan, ReadOnlyMemory<short> samples, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        float[] pairs;
        if (OperatingSystem.IsBrowser()) pairs = await RunWorker(_worker, plan, samples, cancel);
        else pairs = await Task.Run(() => _native!.Run(plan, samples.Span, cancel), cancel).ConfigureAwait(false);
        cancel.ThrowIfCancellationRequested();
        return pairs;
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _lifetime.Cancel();
        if (OperatingSystem.IsBrowser() && _worker != 0) Worker.Close(_worker);
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _vocabulary = null;
            if (_native is { } gpu)
            {
                _native = null;
                await Task.Run(gpu.Dispose).ConfigureAwait(false);
            }
        }
        finally
        {
            _lifetime.Dispose();
            _gate.Release();
        }
    }
}
