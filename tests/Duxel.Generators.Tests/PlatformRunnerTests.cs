using Duxel.Core.Dsl.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

internal static class PlatformRunnerTests
{
    public static void Run(MetadataReference[] references, CSharpParseOptions parseOptions, Action<bool, string> check)
    {
        const string api = """
            namespace Duxel.App
            {
                public static class DuxelApp { public static void RegisterRunner(System.Action runner) { } }
            }
            """;
        const string windows = "namespace Duxel.Windows.App { public static class DuxelWindowsApp { public static void Run() { } } }";
        const string linux = "namespace Duxel.Linux.App { public static class DuxelLinuxApp { public static void Run() { } } }";
        const string mac = "namespace Duxel.MacOS.App { public static class DuxelMacApp { public static void Run() { } } }";
        var basic = references.Where(r => !Path.GetFileName(r.Display)?.StartsWith("Duxel.", StringComparison.Ordinal) ?? true);
        CSharpCompilation Compile(string name, string code, IEnumerable<MetadataReference> refs) =>
            CSharpCompilation.Create(name, [CSharpSyntaxTree.ParseText(code, parseOptions)], refs,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        string Generate(Compilation compilation)
        {
            GeneratorDriver driver = CSharpGeneratorDriver.Create([new PlatformRunnerSourceGenerator().AsSourceGenerator()],
                parseOptions: parseOptions);
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var result, out var diagnostics);
            var errors = diagnostics.Concat(result.GetDiagnostics()).Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.Select(x => x.ToString())));
            return driver.GetRunResult().GeneratedTrees.SingleOrDefault()?.GetText().ToString() ?? "";
        }
        foreach (bool hasMac in new[] { false, true })
        foreach (var (source, hasWindows, hasLinux) in new[]
        {
            (api, false, false), (api + windows, true, false), (api + linux, false, true), (api + windows + linux, true, true)
        })
        {
            var host = Compile("PlatformStubs", source + (hasMac ? mac : ""), basic);
            check(Generate(host).Length == 0, "platform assemblies do not register a second runner");
            var consumer = Compile("RuntimeConsumer", "", basic.Append(host.ToMetadataReference()));
            string code = Generate(consumer).Replace("\r", "");
            check(code.Contains("if (global::System.OperatingSystem.IsWindows())\n            DuxelApp.RegisterRunner(global::Duxel.Windows.App.DuxelWindowsApp.Run);") == hasWindows
                && code.Contains("if (global::System.OperatingSystem.IsLinux())\n            DuxelApp.RegisterRunner(global::Duxel.Linux.App.DuxelLinuxApp.Run);") == hasLinux
                && code.Contains("if (global::System.OperatingSystem.IsMacOS())\n            DuxelApp.RegisterRunner(global::Duxel.MacOS.App.DuxelMacApp.Run);") == hasMac
                && code.Split("RegisterRunner(").Length - 1 == (hasWindows ? 1 : 0) + (hasLinux ? 1 : 0) + (hasMac ? 1 : 0),
                $"generated app registers only the running OS (Windows={hasWindows}, Linux={hasLinux}, macOS={hasMac})");
        }
    }
}
