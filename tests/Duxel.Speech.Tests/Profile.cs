using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Duxel.Speech;

internal static class Profile
{
    internal static async Task Run(SpeechLanguage lang, string pack, string path)
    {
        var uri = new Uri(Path.GetFullPath(pack));
        float[] input = MemoryMarshal.Cast<byte,float>(File.ReadAllBytes(path)).ToArray();
        short[] pcm = Array.ConvertAll(input, x => (short)Math.Clamp(MathF.Round(x * 32768), short.MinValue, short.MaxValue));
        using var process = Process.GetCurrentProcess();
        double cores = Environment.ProcessorCount;
        var watch = Stopwatch.StartNew();
        TimeSpan start = process.TotalProcessorTime;
        void Sample(string operation, double? audioSeconds = null)
        {
            process.Refresh();
            var cpu = (process.TotalProcessorTime - start).TotalMilliseconds;
            var wall = watch.Elapsed.TotalMilliseconds;
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                operation, cores, cpu, wall, cpuPercent = 100 * cpu / (wall * cores),
                audioSeconds, realTimeCpuPercent = .1 * cpu / (audioSeconds * cores),
                privateMiB = process.PrivateMemorySize64 / 1048576.0, managedMiB = GC.GetTotalMemory(false) / 1048576.0
            }));
            start = process.TotalProcessorTime;
            watch.Restart();
        }
        Sample("before");
        var speech = await MoonshineTiny.OpenAsync(lang, uri);
        Sample("load");
        var first = await speech.RecognizeAsync(pcm);
        if (first.Text.Length == 0 || !first.Complete || speech.Backend != SpeechBackend.Vulkan)
            throw new InvalidDataException("Expected non-empty Vulkan transcription.");
        Sample("warmup");
        await Task.Delay(10000);
        Sample("idle");
        const int count = 160;
        for (int i = 0; i < count; i++)
        {
            SpeechResult next = await speech.RecognizeAsync(pcm);
            if (next.Text != first.Text) throw new InvalidDataException("Unstable transcription.");
        }
        Sample("recognize", count * pcm.Length / (double)MoonshineTiny.SampleRate);
        await speech.DisposeAsync();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Sample("unload");
        try { await speech.RecognizeAsync(pcm); throw new Exception("Disposed model accepted input."); }
        catch (ObjectDisposedException) { }
        await using var reloaded = await MoonshineTiny.OpenAsync(lang, uri);
        if ((await reloaded.RecognizeAsync(pcm)).Text != first.Text) throw new Exception("Reload mismatch.");
        Sample("reload");
    }
}
