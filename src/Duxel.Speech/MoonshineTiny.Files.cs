using System.IO.MemoryMappedFiles;
using System.Security.Cryptography;

namespace Duxel.Speech;

public sealed partial class MoonshineTiny
{
    private static async Task<MoonshineTiny> OpenDesktop(SpeechLanguage language, Uri uri, string? directory,
        int size, string sha, CancellationToken cancel)
    {
        if (uri.IsFile)
            return Map(language, uri.LocalPath, size, sha, cancel)
                ?? throw new InvalidDataException("Unrecognized Moonshine Tiny model.");
        string? path = directory == null ? null : Path.Combine(directory, sha + ".dat");
        if (path != null && File.Exists(path) && Map(language, path, size, sha, cancel) is { } cached)
            return cached;

        using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
        using var http = new HttpClient(handler);
        using var request = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        request.CancelAfter(TimeSpan.FromSeconds(90));
        using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, request.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long length && length != size)
            throw new InvalidDataException("Wrong Moonshine Tiny response length.");
        using var body = await response.Content.ReadAsStreamAsync(request.Token).ConfigureAwait(false);
        if (path == null)
        {
            var data = GC.AllocateUninitializedArray<byte>(size);
            await body.ReadExactlyAsync(data, request.Token).ConfigureAwait(false);
            if (await body.ReadAsync(new byte[1], request.Token).ConfigureAwait(false) != 0 ||
                !MatchesDigest(data, sha))
                throw new InvalidDataException("Unknown Moonshine Tiny model.");
            return Upload(language, data, cancel);
        }

        Directory.CreateDirectory(directory!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                65536, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                byte[] chunk = new byte[65536];
                int count;
                while ((count = await body.ReadAsync(chunk, request.Token).ConfigureAwait(false)) > 0)
                {
                    if (file.Position + count > size) throw new InvalidDataException("Oversized speech model.");
                    await file.WriteAsync(chunk.AsMemory(0, count), request.Token).ConfigureAwait(false);
                }
            }
            var loaded = Map(language, temp, size, sha, cancel)
                ?? throw new InvalidDataException("Unrecognized Moonshine Tiny model.");
            try { File.Move(temp, path, true); }
            catch { await loaded.DisposeAsync().ConfigureAwait(false); throw; }
            return loaded;
        }
        finally { File.Delete(temp); }
    }

    private static bool MatchesDigest(ReadOnlySpan<byte> data, string sha)
        => Convert.ToHexString(SHA256.HashData(data)).Equals(sha, StringComparison.OrdinalIgnoreCase);

    // Hash and upload the same read-only mapping, then unmap immediately.
    // The GPU owns the matrices. No 27 MB managed copy survives initialization.
    private static unsafe MoonshineTiny? Map(SpeechLanguage language, string path, int size, string sha, CancellationToken cancel)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (file.Length != size) return null;
        using var mapped = MemoryMappedFile.CreateFromFile(file, null, 0, MemoryMappedFileAccess.Read, HandleInheritability.None, true);
        using var view = mapped.CreateViewAccessor(0, size, MemoryMappedFileAccess.Read);
        byte* pointer = null;
        view.SafeMemoryMappedViewHandle.AcquirePointer(ref pointer);
        try
        {
            ReadOnlySpan<byte> data = new(pointer + view.PointerOffset, size);
            return MatchesDigest(data, sha) ? Upload(language, data, cancel) : null;
        }
        finally { view.SafeMemoryMappedViewHandle.ReleasePointer(); }
    }

    private static MoonshineTiny Upload(SpeechLanguage language, ReadOnlySpan<byte> data, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var vocabulary = new SpeechVocabulary(data.Slice(16, VocabularyBytes));
        var gpu = VulkanSpeech.Create(data[^MoonshinePlan.WeightBytes..]);
        if (cancel.IsCancellationRequested)
        {
            gpu.Dispose();
            cancel.ThrowIfCancellationRequested();
        }
        return new MoonshineTiny(language, vocabulary, gpu);
    }
}
