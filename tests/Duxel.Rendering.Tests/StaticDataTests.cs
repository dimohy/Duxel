using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using Duxel.Core;
using Duxel.Vulkan;

internal static class StaticDataTests
{
    public static void Run([CallerFilePath] string source = "")
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "../../src"));
        CheckLocales(Path.Combine(root, "Duxel.Core/ThirdParty/LocaleScripts/locale-scripts.bin.gz"));
        CheckShaders(Path.Combine(root, "Duxel.Vulkan/Shaders"));
    }

    private delegate ReadOnlySpan<byte> Shader();

    private static void CheckShaders(string directory)
    {
        var assembly = typeof(VulkanRendererBackend).Assembly;
        var shaders = assembly.GetType("Duxel.Vulkan.Spirv", throwOnError: true)!;
        var files = Directory.GetFiles(directory, "*.spv");
        var getters = new List<Shader>();
        int bytes = 0;
        foreach (string file in files)
        {
            string name = string.Concat(Path.GetFileNameWithoutExtension(file).Split('_', '.')
                .Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
            var get = shaders.GetProperty(name, BindingFlags.Static | BindingFlags.NonPublic)?.GetMethod?
                .CreateDelegate<Shader>() ?? throw new MissingMemberException(name);
            if (!get().SequenceEqual(File.ReadAllBytes(file)))
                throw new InvalidDataException($"Shader does not match {file}.");
            getters.Add(get);
            bytes += get().Length;
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        int total = 0;
        foreach (var get in getters) total += get().Length;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        if (bytes == 0 || total != bytes || allocated != 0)
            throw new InvalidOperationException($"Read {total}/{bytes} bytes, allocated {allocated} bytes.");
        Console.WriteLine($"PASS {files.Length} shaders, {bytes} bytes, no allocations on repeated access.");
    }

    private static void CheckLocales(string path)
    {
        using var file = File.OpenRead(path);
        using var reader = new BinaryReader(new GZipStream(file, CompressionMode.Decompress));
        if (!reader.ReadBytes(4).AsSpan().SequenceEqual("DLS1"u8)) throw new InvalidDataException(path);
        int ranges = reader.ReadInt32(), tags = reader.ReadInt32();
        int current = 0;
        void Through(int end, uint expected)
        {
            for (; current <= end; current++)
                if (UiTextLocaleList.ScriptAt(current) != expected)
                    throw new InvalidDataException($"Script mismatch at U+{current:X}.");
        }
        for (int i = 0; i < ranges; ++i)
        {
            Through(reader.ReadInt32() - 1, 0);
            Through(reader.ReadInt32(), reader.ReadUInt32());
        }
        Through(0x10ffff, 0);
        for (int i = 0; i < tags; ++i)
        {
            string tag = reader.ReadString();
            uint script = reader.ReadUInt32();
            if (UiTextLocaleList.ResolveTagScript(tag) != script ||
                UiTextLocaleList.ResolveTagScript(tag.ToUpperInvariant()) != script)
                throw new InvalidDataException($"Locale mismatch for {tag}.");
        }
        foreach (var (tag, expected) in new[] { ("en-XX", "en"), ("unknown-KR", "und-KR"),
            ("ZH-hAnT-CN", "zh-Hant"), ("ko-x-Jpan", "ko"), ("sr-Latn-RS", "en") })
            if (UiTextLocaleList.ResolveTagScript(tag) != UiTextLocaleList.ResolveTagScript(expected))
                throw new InvalidDataException($"Fallback mismatch for {tag}.");
        if (UiTextLocaleList.ResolveTagScript("unknown") != 0)
            throw new InvalidDataException("Unexpected script for unknown language.");
        if (!UiTextLocaleList.Parse(" en-GB, ko-KR, es-419, a-12345678 ").SequenceEqual(["en-GB", "ko-KR", "es-419", "a-12345678"]))
            throw new InvalidDataException("Locale validation changed valid tags.");
        foreach (var invalid in new[] { ",", "en,", "1a", "영어", "-en", "en--us", "en-", "en-!", "abcdefghi", "en-123456789",
            "en" + string.Concat(Enumerable.Repeat("-12345678", 10)) })
        {
            try { UiTextLocaleList.Parse(invalid); }
            catch (ArgumentException) { continue; }
            throw new InvalidDataException($"Accepted invalid locale {invalid}.");
        }
        if (typeof(UiColor).Assembly.GetManifestResourceNames().Contains("Duxel.Core.TextLocaleScripts"))
            throw new InvalidDataException("A second copy of the locale data is still embedded.");
        Console.WriteLine($"PASS {current} code points, {ranges} intervals and {tags} language tags.");
    }
}
