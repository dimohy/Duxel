using System.Globalization;
using Duxel.Core;
using Duxel.Gallery;

namespace Duxel.Dsl.Generator;

// Only the Gallery consumes these hooks. In the DSL analyzer the C# compiler removes
// the partial calls, and identifier and literal formatting are supplied by Roslyn.
internal sealed partial class DslWidgetSets
{
    internal static IReadOnlyList<string> AvailableNames => Names;
}

internal sealed partial record DslFactory
{
    internal Func<GalleryYamlRuntime, DslMap, UiWidget>? Create { get; init; }
}

internal sealed partial class DslCompiler
{
    internal readonly record struct Call(string Name, DslMap Properties, DslFactory? Factory);
    private readonly Dictionary<DslMap, Call> _calls = new(ReferenceEqualityComparer.Instance);
    partial void Resolved(DslMap widget, string name, DslMap properties, DslFactory? factory)
        => _calls[widget] = new(name, properties, factory);
    internal Call CallFor(DslMap widget) => _calls[widget];

    // Completion parses the declarations independently of the unfinished view. A malformed
    // declaration still gets its normal diagnostic when the preview compiles the whole document.
    internal static IEnumerable<DslState> DeclaredSymbols(DslMap document, DslWidgetSets sets, HashSet<string>? imports)
    {
        if (document.Optional("state") is DslMap map)
        {
            var compiler = new DslCompiler(sets, new Dictionary<string, DslComponent>()) { _imports = imports };
            foreach (var entry in map.Items.Values)
            {
                try { compiler.DeclareState(entry); }
                catch (DslError) { continue; }
                var use = compiler._states[entry.Key.Text];
                yield return new(entry.Key.Text, use.Type, use.Initial!, use.ReferenceType, use.Input, null);
            }
        }
        if (document.Optional("component") is not null && document.Optional("inputs") is DslMap)
        {
            DslComponent component;
            try { component = DslComponent.Read(document); }
            catch (DslError) { yield break; }
            foreach (var input in component.Inputs)
                yield return new(input.Name, input.Type, "", null, true, input.Kind);
        }
    }

    private static string Literal(string value) => GallerySample.String(value);

    internal static string Identifier(DslValue value)
    {
        var name = value.Text;
        if (name.Length == 0 || DslWidgetSets.IsKeyword(name) || !Start(name[0]) ||
            name.Any(c => !Start(c) && char.GetUnicodeCategory(c) is not (UnicodeCategory.DecimalDigitNumber or
                UnicodeCategory.ConnectorPunctuation or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.Format)))
            throw new DslError(value.Start, $"'{name}' is not a usable C# identifier.");
        return name;

        static bool Start(char c) => c == '_' || char.IsLetter(c) || char.GetUnicodeCategory(c) == UnicodeCategory.LetterNumber;
    }
}

internal sealed record GalleryYamlDocument(DslCompiler Compiler, DslScreen Screen, DslMap Source)
{
    internal static GalleryYamlDocument Compile(DslMap source, IReadOnlyDictionary<string, DslComponent> components)
    {
        var compiler = new DslCompiler(new DslWidgetSets(), components);
        return new(compiler, compiler.Compile(source), source);
    }
}
