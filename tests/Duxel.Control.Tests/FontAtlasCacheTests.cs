using System.Collections.Concurrent;
using System.Globalization;
using Duxel.App;
using Duxel.Core;

internal static class FontAtlasCacheTests
{
    private const string Cache = "DUXEL_CACHE_DIRECTORY";
    private const string Enabled = "DUXEL_FONT_DISK_CACHE";

    // Make work observable without relying on elapsed time or driver-specific rasterizations.
    private sealed class Probe : IPlatformGlyphBitmapRasterizer
    {
        public string CacheKeyTag { get; set; } = "font-cache-test-v1";
        public readonly ConcurrentQueue<int> Calls = new();

        public bool TryRasterize(string path, int code, int index, int size, int oversample,
            float sourceScale, float renderScale, out GlyphRasterizationResult result)
        {
            Calls.Enqueue(code);
            if (code == 'Z')
            {
                // Cross bit 31 and the last partial mask word. Change only the atlas
                // width to exercise packed and dense storage with the same pixels.
                var rgb = Enumerable.Range(0, 63 * 23 * 3).Select(i => (byte)(1 + i % 255)).ToArray();
                result = new(63, 23, Enumerable.Repeat((byte)255, 63 * 23).ToArray(), true, 0, -23, 63, rgb);
                return true;
            }
            result = new(2, 1, [(byte)code, 125], true, 1, -4, 6,
                code == 'B' ? [45, 65, 100, 30, 50, 70] : null);
            return true;
        }
    }

    internal static void Run(Action<bool, string> check, string output)
    {
        var culture = CultureInfo.CurrentCulture;
        var directory = Environment.GetEnvironmentVariable(Cache);
        var disk = Environment.GetEnvironmentVariable(Enabled);
        var logger = UiFontAtlasBuilder.DiagnosticsLog;
        var temp = Directory.CreateDirectory(Path.Combine(output, "fonts-" + Guid.NewGuid().ToString("N")));
        try
        {
            Exercise(check, temp.FullName);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            UiFontAtlasBuilder.DiagnosticsLog = logger;
            UiFontAtlasBuilder.ConfigurePlatformGlyphRasterizerFactory(null);
            UiFontAtlasBuilder.ClearCache();
            Environment.SetEnvironmentVariable(Cache, directory);
            Environment.SetEnvironmentVariable(Enabled, disk);
            temp.Delete(recursive: true);
        }
    }

    private static void Exercise(Action<bool, string> check, string root)
    {
        var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var first = Path.Combine(fonts, "segoeui.ttf");
        var second = Path.Combine(root, "글꼴 B.ttf");
        File.Copy(first, second);
        File.SetLastWriteTimeUtc(second, DateTime.UnixEpoch.AddDays(18000));
        var cache = Path.Combine(root, "cache");
        var log = new ConcurrentQueue<string>();
        var probe = new Probe();
        UiFontAtlasBuilder.ConfigurePlatformGlyphRasterizerFactory(() => probe);
        UiFontAtlasBuilder.DiagnosticsLog = log.Enqueue;
        Environment.SetEnvironmentVariable(Cache, cache);
        Environment.SetEnvironmentVariable(Enabled, "1");

        void Reset()
        {
            UiFontAtlasBuilder.ClearCache();
            probe.Calls.Clear();
            log.Clear();
        }
        UiFontAtlas Build(string file, string text, int width = 256, int size = 16, int over = 2,
            float scale = 1.25f, bool kerning = true) => UiFontAtlasBuilder.CreateFromTtfMerged(
            [new(file, text.Select(c => (int)c).ToArray(), 0, scale)], size, width, 128, 1, over, kerning);

        Reset();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ko-KR");
        var original = Build(first, " AB");
        var atlasFile = Directory.GetFiles(cache, "*.bin", SearchOption.AllDirectories)
            .Single(file => Path.GetFileName(Path.GetDirectoryName(file)) != "glyphs");
        var glyphFile = Directory.GetFiles(Path.Combine(Path.GetDirectoryName(atlasFile)!, "glyphs"), "*.bin").Single();
        check(probe.Calls.Count == 2 && log.Count(v => v == "FontAtlasCache[Saved]") == 1
            && new FileInfo(atlasFile).Length < original.Pixels.AsSpan().LastIndexOfAnyExcept((byte)0),
            "Mixed grayscale and subpixel glyphs use less space than the populated RGBA prefix");
        void CheckPayload(UiFontAtlas atlas, string file)
        {
            var (pixels, cached) = UiFontAtlasBuilder.MeasureCachePixels(atlas);
            long metadata = 40 + 7 * sizeof(int) + 40L * atlas.Glyphs.Count + 8L * atlas.Kerning.Count + sizeof(ulong);
            check(pixels == atlas.Pixels.Length && cached == new FileInfo(file).Length - metadata,
                $"Reported cache payload equals the serialized pixels including the mask at width {atlas.Width}");
        }
        CheckPayload(original, atlasFile);
        check(ReferenceEquals(original, Build(second, "B AA")), "Identical font files share the in-process atlas");

        Reset();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        var copied = Build(second, "B AA");
        check(log.Count(v => v == "FontAtlasCache[DiskHit]") == 1 && probe.Calls.IsEmpty && Same(original, copied),
            "Font cache survives different paths, timestamps, locale, order and duplicate input");
        check(UiFontAtlasBuilder.InvalidateCacheForSources([new(second, [32, 65, 66], 0, 1.25f)], 16, 256, 128, 1, 2)
            && UiFontAtlasBuilder.TryCreateFromTtfMergedCached([new(first, [32, 65, 66], 0, 1.25f)], 16, 256, 128, 1, 2, out var reloaded)
            && Same(original, reloaded), "An invalidated memory entry can be looked up on disk");

        Reset();
        var extended = Build(second, "ABC ", width: 512, kerning: false);
        var extendedFile = Directory.GetFiles(Path.GetDirectoryName(atlasFile)!, "*.bin").Single(file => file != atlasFile);
        check(probe.Calls.SequenceEqual([(int)'C']) && log.Contains("FontGlyphCache[Reuse] Memory=0 Disk=3 New=1")
            && !log.Contains("FontAtlasCache[DiskHit]"), "A changed atlas packs shared glyphs and rasterizes just the new glyph");
        Reset();
        File.Copy(extendedFile, atlasFile, overwrite: true);
        check(Same(original, Build(first, " AB")) && log.Any(s => s.StartsWith("FontAtlasCache[ReadUnavailable]"))
            && probe.Calls.IsEmpty, "A valid atlas copied to another key is rejected before decoding");
        Reset();
        var withPairs = Build(second, "AV To");
        Reset();
        check(withPairs.Kerning.Count > 0 && Same(withPairs, Build(first, "oT VA"))
            && log.Contains("FontAtlasCache[DiskHit]"), "Exact cache round-trips native metrics, kerning and empty space");
        Reset();
        var withoutPairs = Build(second, "AV To", kerning: false);
        check(withoutPairs.Kerning.Count == 0 && !log.Contains("FontAtlasCache[DiskHit]") && probe.Calls.IsEmpty,
            "Kerning mode changes atlas identity without invalidating glyphs");
        Reset();
        var combined = Build(first, "AC");
        check(probe.Calls.IsEmpty && combined.Glyphs.Count == 2, "Merged pages keep glyphs from both applications");

        Reset();
        Environment.SetEnvironmentVariable(Enabled, "0");
        var direct = Build(first, " ABC", width: 512, kerning: false);
        check(Same(extended, direct) && probe.Calls.Count == 3
            && !log.Any(s => s.Contains("[DiskHit]") || s.Contains("[Saved]")), "Cache-off rendering preserves RGB, alpha, placement and empty glyphs");
        Environment.SetEnvironmentVariable(Enabled, "1");

        foreach (var (size, over, scale) in new[] { (17, 2, 1.25f), (16, 1, 1.25f), (16, 2, 1f) })
        {
            Reset();
            Build(second, "AB", size: size, over: over, scale: scale);
            check(probe.Calls.Count == 2, $"Font cache separates raster settings {size}/{over}/{scale}");
        }
        Reset();
        probe.CacheKeyTag = "font-cache-test-v2";
        Build(first, " AB");
        check(probe.Calls.Count == 2, "Rasterizer version invalidates atlas and glyph results");
        probe.CacheKeyTag = "font-cache-test-v1";

        Reset();
        var bytes = File.ReadAllBytes(atlasFile);
        bytes[bytes.Length / 2] ^= 1;
        File.WriteAllBytes(atlasFile, bytes);
        check(Same(original, Build(first, " AB")) && log.Any(v => v.StartsWith("FontAtlasCache[ReadUnavailable]"))
            && probe.Calls.IsEmpty, "A damaged exact atlas is rebuilt from valid glyphs");
        Reset();
        File.WriteAllBytes(glyphFile, [1, 2, 3]);
        Build(second, "ABD");
        check(probe.Calls.Count == 3 && log.Any(v => v.StartsWith("FontGlyphCache[ReadUnavailable]")),
            "A truncated glyph page is rejected before decoding");
        Reset();
        check(Same(original, Build(first, " AB")) && log.Contains("FontAtlasCache[DiskHit]"), "Damaged atlas was replaced atomically");

        Reset();
        File.Copy(Path.Combine(fonts, "segoeuib.ttf"), second, overwrite: true);
        Build(second, " AB");
        check(probe.Calls.Count == 2 && !log.Contains("FontAtlasCache[DiskHit]"), "Changed font bytes under a reused path invalidate both caches");
        File.Copy(first, second, overwrite: true);
        check(Same(original, Build(second, " AB")) && log.Contains("FontAtlasCache[DiskHit]"),
            "Restoring the font reuses only matching bytes in the same process");

        Reset();
        var options = new DuxelFontOptions { PrimaryFontPath = Path.Combine(fonts, "malgun.ttf"), SecondaryFontPath = null };
        var app = DuxelApp.BuildFontAtlas(options, ['a', '한'], useStartupSettings: false);
        check(app.Glyphs.ContainsKey('한') && app.Glyphs.ContainsKey('a'), "A single primary font includes both Korean and ASCII in the app atlas");
        check(app.Height < options.AtlasHeight, "The app packs unused atlas rows");
        Reset();
        var compact = DuxelApp.BuildFontAtlas(options, ['한', 'a'], useStartupSettings: false);
        check(log.Contains("FontAtlasCache[DiskHit]") && Same(app, compact) && compact.Height == app.Height,
            "A compact app atlas retains its height and coordinates on disk");
        Reset();
        var partial = DuxelApp.BuildFontAtlas(options, ['a', 0xFFFF], useStartupSettings: false);
        check(!partial.Glyphs.ContainsKey(0xFFFF) && partial.Glyphs.ContainsKey('a') && probe.Calls.IsEmpty
            && log.Contains("FontAtlas[UnavailableGlyphs] Count=1") && !log.Contains("FontAtlasCache[Saved]"),
            "A missing single-font character does not overwrite a complete atlas or submit index zero");

        Reset();
        var before = CacheContents(cache);
        var typing = DuxelApp.BuildFontAtlas(options, ['a', '한', '글'], useStartupSettings: false, persist: false);
        check(typing.Glyphs.ContainsKey('글') && probe.Calls.SequenceEqual([(int)'글'])
            && CacheContents(cache).SequenceEqual(before), "Incremental keyboard and IME glyphs reuse the cache without modifying shared files");
        Reset();
        DuxelApp.BuildFontAtlas(options, ['a', '한', '글'], useStartupSettings: false);
        check(probe.Calls.SequenceEqual([(int)'글']) && log.Contains("FontAtlasCache[Saved]"),
            "An independent app cannot recover unconfigured input from the shared cache");

        Reset();
        UiFontSource[] mixed = [new(first, ['A', ' ']), new(options.PrimaryFontPath, ['한', '글'], 1, 1.25f)];
        var mixedCold = UiFontAtlasBuilder.CreateFromTtfMerged(mixed, 16, 256, 128, includeKerning: false);
        Reset();
        mixed[0] = new(Path.Combine(fonts, "segoeuib.ttf"), ['A', ' ']);
        var swapped = UiFontAtlasBuilder.CreateFromTtfMerged(mixed, 16, 256, 128, includeKerning: false);
        check(probe.Calls.SequenceEqual([(int)'A']) && mixedCold.Glyphs.Count == swapped.Glyphs.Count,
            "Changing primary font preserves eligible secondary glyphs");
        Reset();
        Environment.SetEnvironmentVariable(Enabled, "false");
        check(Same(swapped, UiFontAtlasBuilder.CreateFromTtfMerged(mixed, 16, 256, 128, includeKerning: false)),
            "A secondary glyph uses the new primary baseline when repacked");
        Environment.SetEnvironmentVariable(Enabled, "1");

        foreach (int width in new[] { 65, 97, 192, 257 })
        {
            Reset();
            var files = Directory.GetFiles(Path.GetDirectoryName(atlasFile)!, "*.bin");
            var rgb = Build(first, "Z", width, kerning: false);
            CheckPayload(rgb, Directory.GetFiles(Path.GetDirectoryName(atlasFile)!, "*.bin").Except(files).Single());
            Reset();
            check(Same(rgb, Build(first, "Z", width, kerning: false)) && probe.Calls.IsEmpty
                && log.Contains("FontAtlasCache[DiskHit]"), $"Lossless RGB atlas reload at width {width}");
        }

        Reset();
        Environment.SetEnvironmentVariable(Cache, "relative-cache");
        check(DuxelRuntimeCache.GetDirectory() is null && Same(original, Build(first, " AB"))
            && log.Contains("FontAtlasCache[UnavailablePath]"), "No relative cache files in the app working directory");
        Reset();
        Environment.SetEnvironmentVariable(Cache, second);
        check(Same(original, Build(first, " AB")) && log.Any(s => s.StartsWith("FontAtlasCache[PersistenceUnavailable]"))
            && !log.Contains("FontAtlasCache[Saved]"), "A path blocked by a file cannot prevent rendering or report a false save");

        Reset();
        Environment.SetEnvironmentVariable(Cache, Path.Combine(root, "concurrent"));
        var group = new UiFontAtlas[8];
        Parallel.For(0, group.Length, i => group[i] = Build(i % 2 == 0 ? first : second, " ABCD"));
        Reset();
        var last = Build(second, " ABCD");
        check(group.All(a => Same(last, a)) && log.Contains("FontAtlasCache[DiskHit]")
            && Directory.GetFiles(root, "*.tmp", SearchOption.AllDirectories).Length == 0,
            "Concurrent builders leave an intact cache with no partial files");
    }

    private static string[] CacheContents(string root) =>
        Directory.GetFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(path => path + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))))
            .ToArray();

    private static bool Same(UiFontAtlas a, UiFontAtlas b) =>
        a.Width == b.Width && a.Height == b.Height && a.Format == b.Format
        && a.Ascent == b.Ascent && a.Descent == b.Descent && a.LineGap == b.LineGap
        && a.FallbackCodepoint == b.FallbackCodepoint && a.Pixels.AsSpan().SequenceEqual(b.Pixels)
        && a.Glyphs.SequenceEqual(b.Glyphs) && a.Kerning.SequenceEqual(b.Kerning);
}
