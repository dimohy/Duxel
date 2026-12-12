using System.Collections.Immutable;

namespace Duxel.Dsl.Generator;

internal enum DslType { String, NullableString, Bool, Int, Float, NullableFloat, Double, Color, InteractionSource, ObjectReference }

internal enum DslParameterKind { Literal, Read, Binding, Action, Child, Children, TextList, Enum, Options, Reference, OptionsList, FloatList }

internal sealed record DslParameter(string Name, bool Optional, DslParameterKind Kind, DslType Type, bool Nullable,
    string? CSharpType = null, ImmutableArray<string> EnumValues = default, DslFactory? Options = null, bool IsInitializer = false)
{
    internal string OptionKey => char.ToLowerInvariant(Name[0]) + Name.Substring(1);
}
internal sealed partial record DslFactory(string Target, IReadOnlyList<DslParameter> Parameters);
