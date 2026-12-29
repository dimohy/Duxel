using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Duxel.Core.Dsl.Generator;

/// <summary>Emit direct, trimmer-visible references in the application, never in its libraries.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class WidgetThemeCatalogGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor InvalidExport = new("DUXWGT009", "Invalid widget theme export",
        "The widget theme export on '{0}' must name a public static UiWidgetThemeInfo property", "UI.WidgetTheme",
        DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Android applications can be compiled as managed libraries with a native entry point.
        var application = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.AndroidApplication", out var value) &&
                string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));
        var catalog = context.CompilationProvider.Combine(application)
            .Select(static (input, token) => Collect(input.Left, input.Right, token));
        context.RegisterSourceOutput(catalog, static (spc, result) =>
        {
            if (result.Error is not null)
            {
                spc.ReportDiagnostic(Diagnostic.Create(InvalidExport, Location.None, result.Error));
                return;
            }
            if (result.Properties is not { } properties) return;
            var source = $$"""
                namespace Duxel.Core;

                internal static class GeneratedWidgetThemes
                {
                    [global::System.Runtime.CompilerServices.ModuleInitializer]
                    internal static void Register() =>
                        global::Duxel.Core.Widget.RegisterThemes(
                            {{properties}});
                }
                """;
            spc.AddSource("GeneratedWidgetThemes.g.cs", SourceText.From(source, Encoding.UTF8));
        });
    }

    private static (string? Properties, string? Error) Collect(Compilation compilation, bool android,
        CancellationToken token)
    {
        if (!android && compilation.Options.OutputKind is not
            (OutputKind.ConsoleApplication or OutputKind.WindowsApplication or OutputKind.WindowsRuntimeApplication))
            return default;
        var export = compilation.GetTypeByMetadataName("Duxel.Core.UiWidgetThemeExportAttribute");
        if (export is null) return default;
        var properties = new List<(int Order, string Name)>();
        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols.Append(compilation.Assembly))
        {
            token.ThrowIfCancellationRequested();
            foreach (var attribute in assembly.GetAttributes())
            {
                if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, export) ||
                    attribute.ConstructorArguments.Length != 3 ||
                    attribute.ConstructorArguments[0].Value is not INamedTypeSymbol type ||
                    attribute.ConstructorArguments[1].Value is not string property ||
                    attribute.ConstructorArguments[2].Value is not int order)
                    continue;
                if (!Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsValidIdentifier(property) ||
                    !type.GetMembers(property).OfType<IPropertySymbol>().Any(static p =>
                        p is { IsStatic: true, GetMethod.DeclaredAccessibility: Accessibility.Public } &&
                        p.Type.ToDisplayString() == "Duxel.Core.UiWidgetThemeInfo"))
                    return (null, type.ToDisplayString());
                properties.Add((order, type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ".@" + property));
            }
        }
        return properties.Count == 0 ? default : (string.Join(",\n            ", properties
            .OrderBy(item => item.Order).ThenBy(item => item.Name, StringComparer.Ordinal).Select(item => item.Name)), null);
    }
}
