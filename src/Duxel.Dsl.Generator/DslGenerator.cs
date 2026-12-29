using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using YamlDotNet.Core;

namespace Duxel.Dsl.Generator;

[Generator(LanguageNames.CSharp)]
public sealed class DslGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor InvalidView = new(
        "DUXFD001", "Invalid Duxel DSL view", "{0}", "Duxel.Dsl", DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var parsed = context.AdditionalTextsProvider
            .Where(file => file.Path.EndsWith(".duxel", StringComparison.OrdinalIgnoreCase))
            .Select(static (file, cancellationToken) => Parse(file, cancellationToken));
        var widgetSets = context.CompilationProvider.Select(static (compilation, _) => new DslWidgetSets(compilation));
        var components = parsed.Collect().Select(static (files, _) => ReadComponents(files))
            .WithComparer(ComponentSignatures.Instance);
        var inputs = widgetSets.Combine(components);
        var screens = parsed.Combine(inputs).Select(static (input, _) =>
            Compile(input.Left, input.Right.Left, input.Right.Right));
        context.RegisterSourceOutput(screens.Collect(), static (output, files) => Emit(output, files));

        var host = context.CompilationProvider.Select(static (compilation, _) =>
        {
            var windows = compilation.GetTypeByMetadataName("Duxel.Windows.App.DuxelWindowsApp") is not null;
            var linux = compilation.GetTypeByMetadataName("Duxel.Linux.App.DuxelLinuxApp") is not null;
            var mac = compilation.GetTypeByMetadataName("Duxel.MacOS.App.DuxelMacApp") is not null;
            return (windows, linux, mac) switch
            {
                (true, false, false) => DslEmitter.WindowsHost,
                (false, true, false) => DslEmitter.LinuxHost,
                (false, false, true) => DslEmitter.MacOSHost,
                _ => null
            };
        });
        context.RegisterSourceOutput(host, static (output, source) =>
        {
            if (source is not null)
                output.AddSource("Duxel.Dsl.DslHost.g.cs", SourceText.From(source + "\n" + DslEmitter.LegacyHost, Encoding.UTF8));
        });
    }

    private static ParsedFile Parse(AdditionalText file, CancellationToken cancellationToken)
    {
        var text = file.GetText(cancellationToken);
        if (text is null)
            return new(file.Path, SourceText.From(""), null, new(Mark.Empty, "Could not read the view file."));
        try
        {
            return new(file.Path, text, DslYaml.Parse(text.ToString()), null);
        }
        catch (YamlException error)
        {
            return new(file.Path, text, null, new(error.Start, error.Message));
        }
        catch (DslError error)
        {
            return new(file.Path, text, null, error);
        }
    }

    private static IReadOnlyDictionary<string, DslComponent> ReadComponents(ImmutableArray<ParsedFile> files)
    {
        var result = new Dictionary<string, DslComponent>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            if (file.Document is not { } document || document.Optional("component") is null)
                continue;
            try
            {
                var component = DslComponent.Read(document);
                if (!result.ContainsKey(component.Name))
                    result.Add(component.Name, component);
            }
            catch (DslError)
            {
                // Compile reports the invalid declaration at its source location.
            }
        }
        return result;
    }

    private static CompiledFile Compile(ParsedFile file, DslWidgetSets widgetSets,
        IReadOnlyDictionary<string, DslComponent> components)
    {
        if (file.Error is { } parseError)
            return new(file.Path, file.Text, null, parseError);
        try
        {
            return new(file.Path, file.Text, new DslCompiler(widgetSets, components).Compile(file.Document!), null);
        }
        catch (DslError error)
        {
            return new(file.Path, file.Text, null, error);
        }
    }

    private static void Emit(SourceProductionContext context, ImmutableArray<CompiledFile> files)
    {
        var hasErrors = false;
        foreach (var file in files)
        {
            if (file.Error is { } error)
            {
                Report(context, file, error.Mark, error.Message);
                hasErrors = true;
            }
        }

        var unique = new List<CompiledFile>();
        foreach (var group in files.Where(file => file.Screen is not null)
                     .GroupBy(file => file.Screen!.Name, StringComparer.OrdinalIgnoreCase))
        {
            var entries = group.ToArray();
            if (entries.Length != 1)
            {
                foreach (var file in entries)
                    Report(context, file, file.Screen!.Location, $"View or component '{group.Key}' is defined more than once.");
                hasErrors = true;
                continue;
            }
            unique.Add(entries[0]);
        }
        var recursive = FindRecursiveComponents(unique);
        foreach (var file in unique)
        {
            var screen = file.Screen!;
            if (recursive.Contains(screen.Name))
            {
                Report(context, file, screen.Location, $"Component '{screen.Name}' participates in or refers to a component reference cycle.");
                hasErrors = true;
            }
            context.AddSource(screen.Name + ".View.g.cs", SourceText.From(DslEmitter.Screen(screen), Encoding.UTF8));
        }
        if (unique.Count != 0)
            context.AddSource("Duxel.Dsl.CompiledView.g.cs", SourceText.From(DslEmitter.Host, Encoding.UTF8));
        // Edit and Continue also needs a compiler error when invalid YAML removes generated types.
        if (hasErrors)
            context.AddSource("Duxel.Dsl.BuildError.g.cs", SourceText.From(
                "#error A Duxel DSL view is invalid. See the DUXFD001 diagnostic in the YAML file.\n", Encoding.UTF8));
    }

    private static HashSet<string> FindRecursiveComponents(List<CompiledFile> files)
    {
        var screens = files.Select(file => file.Screen!).Where(screen => screen.IsComponent)
            .ToDictionary(screen => screen.Name, StringComparer.Ordinal);
        var incoming = new Dictionary<string, int>(StringComparer.Ordinal);
        var dependents = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var ready = new Queue<string>();
        foreach (var screen in screens.Values)
        {
            var count = 0;
            foreach (var dependency in screen.Dependencies)
            {
                if (!screens.ContainsKey(dependency))
                    continue; // A separate diagnostic already reports the missing or invalid declaration.
                if (!dependents.TryGetValue(dependency, out var entries))
                    dependents.Add(dependency, entries = []);
                entries.Add(screen.Name);
                count++;
            }
            if (count == 0)
                ready.Enqueue(screen.Name);
            else
                incoming.Add(screen.Name, count);
        }
        while (ready.Count != 0)
        {
            var name = ready.Dequeue();
            if (!dependents.TryGetValue(name, out var entries))
                continue;
            foreach (var dependent in entries)
                if (--incoming[dependent] == 0)
                {
                    incoming.Remove(dependent);
                    ready.Enqueue(dependent);
                }
        }
        return new(incoming.Keys, StringComparer.Ordinal);
    }

    private static void Report(SourceProductionContext context, CompiledFile file, Mark mark, string message)
    {
        var position = (int)Math.Min(file.Text.Length, Math.Max(0L, mark.Index));
        var span = new TextSpan(position, position < file.Text.Length ? 1 : 0);
        var location = Location.Create(file.Path, span, file.Text.Lines.GetLinePositionSpan(span));
        context.ReportDiagnostic(Diagnostic.Create(InvalidView, location, message));
    }

    private sealed record ParsedFile(string Path, SourceText Text, DslMap? Document, DslError? Error);
    private sealed record CompiledFile(string Path, SourceText Text, DslScreen? Screen, DslError? Error);

    private sealed class ComponentSignatures : IEqualityComparer<IReadOnlyDictionary<string, DslComponent>>
    {
        internal static readonly ComponentSignatures Instance = new();

        public bool Equals(IReadOnlyDictionary<string, DslComponent>? left,
            IReadOnlyDictionary<string, DslComponent>? right)
            => ReferenceEquals(left, right) || left is not null && right is not null && left.Count == right.Count &&
                left.Values.All(component => right.TryGetValue(component.Name, out var candidate) &&
                    component.Inputs.SequenceEqual(candidate.Inputs) && component.Actions.SequenceEqual(candidate.Actions));

        public int GetHashCode(IReadOnlyDictionary<string, DslComponent> catalog)
        {
            var hash = catalog.Count;
            foreach (var component in catalog.Values)
            {
                var signature = StringComparer.Ordinal.GetHashCode(component.Name);
                foreach (var input in component.Inputs)
                    signature = unchecked(signature * 31 + input.GetHashCode());
                foreach (var action in component.Actions)
                    signature = unchecked(signature * 31 + StringComparer.Ordinal.GetHashCode(action));
                hash ^= signature;
            }
            return hash;
        }
    }
}
