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
    /// Do not modify the input before completion. Returns only after the model finishes decoding.</summary>
    public async Task<SpeechResult> RecognizeAsync(ReadOnlyMemory<short> samples, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        var plan = new MoonshinePlan(samples.Length, Language);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        CancellationToken cancel = linked.Token;
        await _gate.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            cancel.ThrowIfCancellationRequested();
            float[] pairs;
            if (OperatingSystem.IsBrowser()) pairs = await RunWorker(_worker, plan, samples, cancel);
            else pairs = await Task.Run(() => _native!.Run(plan, samples.Span, cancel), cancel).ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            return _vocabulary!.Decode(pairs);
        }
        finally { _gate.Release(); }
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
