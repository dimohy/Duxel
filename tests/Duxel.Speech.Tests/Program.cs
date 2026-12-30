using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Duxel.Speech;

if (args is ["kernels"])
{
    CheckKernels();
    return;
}
static void CheckKernels([System.Runtime.CompilerServices.CallerFilePath] string source = "")
{
    string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "../../src/Duxel.Speech/Kernels"));
    string[] files = ["multiply", "vectorProduct", "groupStats", "layerNorm", "rotatePair",
        "attend", "gateValue", "embedToken", "scoreBlock", "chooseToken"];
    if (files.Length != Enum.GetValues<MoonshinePlan.Op>().Length) throw new InvalidDataException("Missing kernel.");
    for (int i = 0; i < files.Length; ++i)
        if (!VulkanSpeech.Kernel((MoonshinePlan.Op)i).SequenceEqual(File.ReadAllBytes(Path.Combine(root, files[i] + ".spv"))))
            throw new InvalidDataException(files[i]);
    Console.WriteLine($"PASS {files.Length} speech kernels in command order.");
}

if (args is ["lexicon"]) { LexiconTest.Run(); return; }
if (args is ["activity"]) { ActivityTest.Run(); return; }
if (args is ["profile", var code, var pack, var input])
{
    Profile.Run(code == "ko" ? SpeechLanguage.Korean : SpeechLanguage.English, pack, input).GetAwaiter().GetResult();
    return;
}

if (args.Length < 4)
    throw new ArgumentException("Provide language (ko/en), tiny.dat path, command output directory and mono 16 kHz F32 clips.");
var language = args[0] switch { "ko" => SpeechLanguage.Korean, "en" => SpeechLanguage.English, _ => throw new ArgumentException() };
byte[] data = File.ReadAllBytes(args[1]);
if (Convert.ToHexStringLower(SHA256.HashData(data)) != MoonshineTiny.Source(language).Digest)
    throw new InvalidDataException("Unexpected pack hash.");
Directory.CreateDirectory(args[2]);
var vocabulary = new SpeechVocabulary(data.AsSpan(16, MoonshineTiny.VocabularyBytes));
Stopwatch load = Stopwatch.StartNew();
using var gpu = VulkanSpeech.Create(data.AsSpan(BitConverter.ToInt32(data, 4)));
Console.WriteLine(JsonSerializer.Serialize(new { gpu.DeviceName, initMs = load.Elapsed.TotalMilliseconds }));
var process = Process.GetCurrentProcess();
foreach (string path in args.Skip(3))
{
    var buffer = MemoryMarshal.Cast<byte, float>(File.ReadAllBytes(path));
    short[] pcm = new short[buffer.Length];
    for (int i = 0; i < pcm.Length; i++) pcm[i] = (short)Math.Clamp(MathF.Round(buffer[i] * 32768), short.MinValue, short.MaxValue);
    var plan = new MoonshinePlan(pcm.Length, language);
    var cpu = process.TotalProcessorTime;
    var timer = Stopwatch.StartNew();
    var pairs = gpu.Run(plan, pcm, default);
    timer.Stop();
    var cost = process.TotalProcessorTime - cpu;
    var result = vocabulary.Decode(pairs);
    string clip = Path.GetFileNameWithoutExtension(path);
    Console.WriteLine(JsonSerializer.Serialize(new { clip, result, seconds = pcm.Length / 16000.0, tokens = pairs.Length / 2,
        elapsedMs = timer.Elapsed.TotalMilliseconds, cpuMs = cost.TotalMilliseconds }));
    object? scoring = null;
    if (language == SpeechLanguage.Korean)
    {
        // Exercise forced-token feedback and byte pieces on all three
        // backends, independently of the transcript chosen for this clip.
        int length = 14;
        while (vocabulary.Reading.Path(length).Length > plan.Limit) --length;
        var probe = new MoonshinePlan(pcm.Length, language, vocabulary.Reading.Path(length));
        var scores = gpu.Run(probe, pcm, default);
        scoring = new { probe.MemoryWords, probe.Limit, probe.Encoder, probe.Decoder, scores };
    }
    File.WriteAllText(Path.Combine(args[2], clip + ".json"), JsonSerializer.Serialize(new {
        plan.MemoryWords, plan.Limit, plan.Encoder, plan.Decoder, pairs, scoring }));
}
