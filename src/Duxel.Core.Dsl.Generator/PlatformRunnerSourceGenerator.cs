using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using System.Text;

namespace Duxel.Core.Dsl.Generator;

[Generator(LanguageNames.CSharp)]
public sealed class PlatformRunnerSourceGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var platforms = context.CompilationProvider.Select(static (compilation, _) =>
        {
            // Platform assemblies register themselves. Consumers may reference several hosts.
            bool HasHost(string name) => compilation.GetTypeByMetadataName(name) is { } type &&
                !SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly);
            if (compilation.GetTypeByMetadataName("Duxel.App.DuxelApp") is null)
                return (Windows: false, Linux: false, MacOS: false);
            return (Windows: HasHost("Duxel.Windows.App.DuxelWindowsApp"),
                Linux: HasHost("Duxel.Linux.App.DuxelLinuxApp"), MacOS: HasHost("Duxel.MacOS.App.DuxelMacApp"));
        });

        context.RegisterSourceOutput(platforms, static (sourceProductionContext, hosts) =>
        {
            if (!hosts.Windows && !hosts.Linux && !hosts.MacOS) return;
            var calls = new StringBuilder();
            if (hosts.Windows)
                calls.AppendLine("        if (global::System.OperatingSystem.IsWindows())")
                    .AppendLine("            DuxelApp.RegisterRunner(global::Duxel.Windows.App.DuxelWindowsApp.Run);");
            if (hosts.Linux)
                calls.AppendLine("        if (global::System.OperatingSystem.IsLinux())")
                    .AppendLine("            DuxelApp.RegisterRunner(global::Duxel.Linux.App.DuxelLinuxApp.Run);");
            if (hosts.MacOS)
                calls.AppendLine("        if (global::System.OperatingSystem.IsMacOS())")
                    .AppendLine("            DuxelApp.RegisterRunner(global::Duxel.MacOS.App.DuxelMacApp.Run);");

            var source = $$"""
using System.Runtime.CompilerServices;

namespace Duxel.App;

internal static class GeneratedPlatformRunnerRegistration
{
    [ModuleInitializer]
    internal static void Register()
    {
{{calls.ToString().TrimEnd()}}
    }
}
""";

            sourceProductionContext.AddSource(
                "GeneratedPlatformRunnerBootstrap.g.cs",
                SourceText.From(source, Encoding.UTF8)
            );
        });
    }
}
