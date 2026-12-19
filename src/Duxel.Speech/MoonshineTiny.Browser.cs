using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;

namespace Duxel.Speech;

public sealed partial class MoonshineTiny
{
    [SupportedOSPlatform("browser")]
    private static async Task<MoonshineTiny> OpenWorker(SpeechLanguage language, Uri uri, int size, string hash, CancellationToken cancel)
    {
        using var document = JSHost.GlobalThis.GetPropertyAsJSObject("document")!;
        Uri root = new(document.GetPropertyAsString("baseURI")!);
        using var script = await JSHost.ImportAsync(Worker.Module, new Uri(root, "duxel/speech/speech.js").AbsoluteUri, cancel);
        cancel.ThrowIfCancellationRequested();
        int id = Worker.Create();
        try
        {
            using var interrupt = cancel.Register(() => Worker.Close(id));
            string response = await Worker.Open(id, uri.ToString(), size, hash);
            cancel.ThrowIfCancellationRequested();
            int split = response.IndexOf('\n');
            var backend = split < 1 ? throw new InvalidDataException("Invalid speech worker response.") : response[..split] switch
            {
                "webgpu" => SpeechBackend.WebGpu,
                "wasm" => SpeechBackend.Wasm,
                _ => throw new InvalidDataException("Unknown speech backend.")
            };
            var vocabulary = new SpeechVocabulary(Encoding.UTF8.GetBytes(response[(split + 1)..]));
            return new MoonshineTiny(language, vocabulary, backend, id);
        }
        catch
        {
            Worker.Close(id);
            cancel.ThrowIfCancellationRequested();
            throw;
        }
    }

    [SupportedOSPlatform("browser")]
    private static async Task<float[]> RunWorker(int id, MoonshinePlan plan, ReadOnlyMemory<short> samples, CancellationToken cancel)
    {
        byte[] pcm = MemoryMarshal.AsBytes(samples.Span).ToArray();
        Task<string> pending;
        try { pending = Worker.Run(id, plan.MemoryWords, plan.Limit, plan.Encoder, plan.Decoder, pcm); }
        finally { Array.Clear(pcm); }
        string result;
        try { result = await pending; }
        catch when (cancel.IsCancellationRequested) { throw new OperationCanceledException(cancel); }
        cancel.ThrowIfCancellationRequested();
        using var doc = JsonDocument.Parse(result);
        int count = doc.RootElement.GetArrayLength();
        if (count > plan.Limit * 2) throw new InvalidDataException("Unexpected token count.");
        float[] values = new float[count];
        int at = 0;
        foreach (var entry in doc.RootElement.EnumerateArray()) values[at++] = entry.GetSingle();
        return values;
    }

    [SupportedOSPlatform("browser")]
    private static partial class Worker
    {
        internal const string Module = "Duxel.Speech";
        [JSImport("create", Module)]
        internal static partial int Create();
        [JSImport("open", Module)]
        [return: JSMarshalAs<JSType.Promise<JSType.String>>]
        internal static partial Task<string> Open(int id, string uri, int size, string hash);
        [JSImport("transcribe", Module)]
        [return: JSMarshalAs<JSType.Promise<JSType.String>>]
        internal static partial Task<string> Run(int id, int memoryWords, int limit, int[] encoder, int[] decoder, byte[] pcm);
        [JSImport("close", Module)]
        internal static partial void Close(int id);
    }
}
