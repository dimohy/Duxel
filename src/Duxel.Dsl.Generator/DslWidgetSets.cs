using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Duxel.Dsl.Generator;

internal sealed partial record DslFactory
{
    internal IMethodSymbol? Declaration { get; init; }
}

internal sealed class DslWidgetSets
{
    private const string Prefix = "Duxel.Dsl.WidgetSet.";
    private const string ReferencePrefix = "Duxel.Dsl.Reference.";
    private const string InputPrefix = "Duxel.Dsl.Input.";
    private readonly Dictionary<string, List<DslFactory>> _factories = new(StringComparer.Ordinal);
    private readonly HashSet<string> _groups = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (INamedTypeSymbol Type, bool Input)?> _references = new(StringComparer.Ordinal);
    private readonly HashSet<ITypeSymbol> _referenceTypes = new(SymbolEqualityComparer.Default);

    internal IEnumerable<string> Names => _factories.Keys;
    internal IEnumerable<string> ReferenceNames => _references.Keys;
    internal ImmutableArray<string> Typography { get; }
    internal ImmutableArray<string> AnimationEasings { get; }
    internal DslParameter? FluentTextOptions { get; }
    internal DslParameter? FluentTextareaLineBreaks { get; }
    internal bool HasGroup(string name) => _groups.Contains(name);
    internal bool HasWidget(string name) => _factories.ContainsKey(name);
    internal IReadOnlyList<DslFactory> Factories(string name) => _factories[name];
    internal (string Type, bool Input)? ReferenceType(string name)
        => _references.TryGetValue(name, out var reference) && reference is { } entry
            ? (entry.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), entry.Input) : null;

    internal DslWidgetSets(Compilation compilation)
    {
        Typography = compilation.GetTypeByMetadataName("Duxel.Core.Text")?.GetMembers().OfType<IFieldSymbol>()
            .Where(field => field.HasConstantValue).Select(field => field.Name).ToImmutableArray() ?? [];
        AnimationEasings = compilation.GetTypeByMetadataName("Duxel.Core.UiAnimationEasing")?.GetMembers().OfType<IFieldSymbol>()
            .Where(field => field.HasConstantValue).Select(field => field.Name).ToImmutableArray() ?? [];
        var fluent = compilation.GetTypeByMetadataName("Duxel.Core.Fluent");
        if (fluent is not null)
            _groups.Add("Fluent");
        _groups.Add("Dux");

        var coreWidget = compilation.GetTypeByMetadataName("Duxel.Core.UiWidget");
        if (coreWidget is null)
            return;

        // Keep the older built-in YAML signatures while describing new factories from their C# API.
        if (compilation.GetTypeByMetadataName("Duxel.Core.Dux") is { } dux)
        {
            AddFactories("Dux", dux, coreWidget, "Menu");
            AddFactories("Dux", dux, coreWidget, "MarkdownLabel");
        }
        if (fluent is not null)
        {
            AddFactories("Fluent", fluent, coreWidget, "Menu");
            AddFactories("Fluent", fluent, coreWidget, "TabList");
            AddFactories("Fluent", fluent, coreWidget, "Dropdown");
            AddFactories("Fluent", fluent, coreWidget, "Combobox");
            AddFactories("Fluent", fluent, coreWidget, "Select");
            AddFactories("Fluent", fluent, coreWidget, "SearchBox");
            AddFactories("Fluent", fluent, coreWidget, "TextField");
        }

        var factories = new List<(string Group, INamedTypeSymbol Type)>();
        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols.Append(compilation.Assembly))
        foreach (var attribute in assembly.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() != "System.Reflection.AssemblyMetadataAttribute"
                || attribute.ConstructorArguments.Length != 2
                || attribute.ConstructorArguments[0].Value is not string key
                || attribute.ConstructorArguments[1].Value is not string factoryName)
                continue;

            var input = key.StartsWith(InputPrefix, StringComparison.Ordinal);
            if (input || key.StartsWith(ReferencePrefix, StringComparison.Ordinal))
            {
                var name = key.Substring(input ? InputPrefix.Length : ReferencePrefix.Length);
                var segments = name.Split('.');
                var type = input ? compilation.GetTypeByMetadataName(factoryName) : assembly.GetTypeByMetadataName(factoryName);
                if (segments.Length == 2 && SyntaxFacts.IsValidIdentifier(segments[0]) &&
                    SyntaxFacts.IsValidIdentifier(segments[1]) && type is { Arity: 0,
                        DeclaredAccessibility: Accessibility.Public, ContainingType: null } &&
                    (input ? type.TypeKind is TypeKind.Class or TypeKind.Interface or TypeKind.Delegate
                        : type is { TypeKind: TypeKind.Class, IsAbstract: false } &&
                            type.InstanceConstructors.Any(ctor => ctor is { DeclaredAccessibility: Accessibility.Public, Parameters.Length: 0 })))
                {
                    _references[name] = _references.ContainsKey(name) ? null : (type, input);
                    _referenceTypes.Add(type);
                }
                continue;
            }
            if (!key.StartsWith(Prefix, StringComparison.Ordinal))
                continue;
            var group = key.Substring(Prefix.Length);
            var factory = assembly.GetTypeByMetadataName(factoryName);
            if (!SyntaxFacts.IsValidIdentifier(group) || group is "Dux" or "Fluent"
                || factory is not { IsStatic: true, DeclaredAccessibility: Accessibility.Public })
                continue;

            factories.Add((group, factory));
        }
        foreach (var (group, factory) in factories)
            AddFactories(group, factory, coreWidget);
        if (fluent is not null && compilation.GetTypeByMetadataName("Duxel.Core.UiTextDefaults") is { } textDefaults &&
            TryDescribe("options", textDefaults, true, NullableAnnotation.NotAnnotated, coreWidget, out var textOptions, default))
            FluentTextOptions = textOptions;
        if (fluent is not null &&
            compilation.GetTypeByMetadataName("Duxel.Core.UiMultilineInputOptions")?.GetMembers("PreserveLineBreaks")
                .OfType<IPropertySymbol>().FirstOrDefault(ExposesOptions) is { } lineBreaks &&
            TryDescribe(lineBreaks.Name, lineBreaks.Type, true, lineBreaks.NullableAnnotation, coreWidget, out var lineBreakOption, default))
            FluentTextareaLineBreaks = lineBreakOption;
    }

    private void AddFactories(string group, INamedTypeSymbol factory, INamedTypeSymbol coreWidget, string? memberName = null)
    {
        var members = memberName is null ? factory.GetMembers() : factory.GetMembers(memberName);
        foreach (var method in members.OfType<IMethodSymbol>())
        {
            if (method is not { IsStatic: true, DeclaredAccessibility: Accessibility.Public, MethodKind: MethodKind.Ordinary, Arity: 0 }
                || !IsWidget(method.ReturnType, coreWidget))
                continue;

            var parameters = new List<DslParameter>();
            bool supported = true;
            foreach (var parameter in method.Parameters)
            {
                if (OmitOptional(parameter)) continue;
                if (parameter.RefKind != RefKind.None || !TryDescribe(parameter, coreWidget, out var shape))
                {
                    supported = false;
                    break;
                }
                parameters.Add(shape!);
            }
            if (!supported)
                continue;

            _groups.Add(group);
            var name = $"{group}.{method.Name}";
            if (!_factories.TryGetValue(name, out var overloads))
                _factories.Add(name, overloads = []);
            overloads.Add(new($"{factory.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}.@{method.Name}", parameters)
                { Declaration = method });
        }
    }

    private bool TryDescribe(IParameterSymbol parameter, INamedTypeSymbol widget, out DslParameter? shape,
        ImmutableArray<INamedTypeSymbol> optionPath = default)
        => TryDescribe(parameter.Name, parameter.Type, parameter.IsOptional, parameter.NullableAnnotation,
            widget, out shape, optionPath);

    private bool TryDescribe(string name, ITypeSymbol type, bool optional, NullableAnnotation annotation,
        INamedTypeSymbol widget, out DslParameter? shape, ImmutableArray<INamedTypeSymbol> optionPath)
    {
        var kind = DslParameterKind.Literal;
        var nullable = type is INamedTypeSymbol namedType &&
            namedType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        if (nullable)
            type = ((INamedTypeSymbol)type).TypeArguments[0];
        if (type is INamedTypeSymbol { Name: "UiInteractionSource" } source &&
            SymbolEqualityComparer.Default.Equals(source.ContainingAssembly, widget.ContainingAssembly) &&
            source.ContainingNamespace.ToDisplayString() == "Duxel.Core")
        {
            shape = new(name, optional, DslParameterKind.Reference, DslType.InteractionSource,
                annotation == NullableAnnotation.Annotated);
            return true;
        }
        if (_referenceTypes.Contains(type))
        {
            shape = new(name, optional, DslParameterKind.Reference, DslType.ObjectReference,
                annotation == NullableAnnotation.Annotated, type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
            return true;
        }
        if (SymbolEqualityComparer.Default.Equals(type, widget))
        {
            shape = new(name, optional, DslParameterKind.Child, default, annotation == NullableAnnotation.Annotated);
            return true;
        }
        else if (type is IArrayTypeSymbol { Rank: 1 } array)
        {
            if (SymbolEqualityComparer.Default.Equals(array.ElementType, widget))
            {
                shape = new(name, optional, DslParameterKind.Children, default, annotation == NullableAnnotation.Annotated);
                return true;
            }
            else if (array.ElementType.SpecialType == SpecialType.System_String)
                kind = DslParameterKind.TextList;
            else if (array.ElementType.SpecialType == SpecialType.System_Single)
            {
                shape = new(name, optional, DslParameterKind.FloatList, DslType.Float,
                    annotation == NullableAnnotation.Annotated);
                return true;
            }
            else if (TryDescribeOptions(array.ElementType, widget, optionPath) is { } element)
            {
                shape = new(name, optional, DslParameterKind.OptionsList, default,
                    annotation == NullableAnnotation.Annotated,
                    array.ElementType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), Options: element);
                return true;
            }
            else
            {
                shape = null;
                return false;
            }
        }
        else if (type is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumeration)
        {
            shape = new(name, optional, DslParameterKind.Enum, default, nullable,
                enumeration.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                enumeration.GetMembers().OfType<IFieldSymbol>().Where(member => member.HasConstantValue
                    && member.DeclaredAccessibility == Accessibility.Public).Select(member => member.Name).ToImmutableArray());
            return true;
        }
        else if (TryDescribeOptions(type, widget, optionPath) is { } options)
        {
            shape = new(name, optional, DslParameterKind.Options, default,
                nullable || annotation == NullableAnnotation.Annotated, Options: options);
            return true;
        }
        else if (type is INamedTypeSymbol { Name: "Action", Arity: 0, TypeKind: TypeKind.Delegate } action &&
            action.ContainingNamespace.ToDisplayString() == "System")
            kind = DslParameterKind.Action;
        else if (type is INamedTypeSymbol { TypeArguments.Length: 1 } named)
        {
            switch (named.OriginalDefinition.ToDisplayString())
            {
                case "Duxel.Core.UiBinding<T>":
                    if (named.TypeArguments[0].SpecialType == SpecialType.System_String &&
                        named.TypeArgumentNullableAnnotations[0] == NullableAnnotation.Annotated)
                    {
                        shape = new(name, optional, DslParameterKind.Binding, DslType.NullableString, false);
                        return true;
                    }
                    kind = DslParameterKind.Binding;
                    break;
                case "System.Func<TResult>": kind = DslParameterKind.Read; break;
                default:
                    shape = null;
                    return false;
            }
            type = named.TypeArguments[0];
        }

        var scalar = type.SpecialType switch
        {
            SpecialType.System_String => DslType.String,
            SpecialType.System_Boolean => DslType.Bool,
            SpecialType.System_Int32 => DslType.Int,
            SpecialType.System_Single => DslType.Float,
            SpecialType.System_Double when kind == DslParameterKind.Literal => DslType.Double,
            _ => (DslType?)null,
        };
        if (kind == DslParameterKind.Binding &&
            type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullableBinding &&
            nullableBinding.TypeArguments[0].SpecialType == SpecialType.System_Single)
            scalar = DslType.NullableFloat;
        if (scalar is null && kind is DslParameterKind.Literal or DslParameterKind.Read
            && type is INamedTypeSymbol { Name: "UiColor", TypeKind: TypeKind.Struct }
            && type.ContainingNamespace.ToDisplayString() == "Duxel.Core")
            scalar = DslType.Color;
        if (scalar is null && kind is not (DslParameterKind.Child or DslParameterKind.Action or DslParameterKind.Children or DslParameterKind.TextList))
        {
            shape = null;
            return false;
        }
        shape = new(name, optional, kind, scalar.GetValueOrDefault(), nullable);
        return true;
    }

    private DslFactory? TryDescribeOptions(ITypeSymbol type, INamedTypeSymbol widget, ImmutableArray<INamedTypeSymbol> optionPath)
    {
        if (type is not INamedTypeSymbol { IsAbstract: false, Arity: 0, DeclaredAccessibility: Accessibility.Public } options ||
            !optionPath.IsDefault && optionPath.Any(ancestor => SymbolEqualityComparer.Default.Equals(ancestor, options)))
            return null;

        var geometryParameterCount = options is { TypeKind: TypeKind.Struct } &&
            options.ContainingNamespace.ToDisplayString() == "Duxel.Core" &&
            SymbolEqualityComparer.Default.Equals(options.ContainingAssembly, widget.ContainingAssembly)
            ? options.Name switch { "UiEdgeInsets" => 4, "UiAlignment" => 2, _ => 0 }
            : 0;
        if (geometryParameterCount == 0 && (options.TypeKind is not (TypeKind.Class or TypeKind.Struct) || !ExposesOptions(options)))
            return null;

        var hasStructFields = options.TypeKind == TypeKind.Struct &&
            options.InstanceConstructors.Any(ctor => ctor.DeclaredAccessibility == Accessibility.Public && ctor.Parameters.Length > 0);
        var constructors = options.InstanceConstructors.Where(ctor => ctor.DeclaredAccessibility == Accessibility.Public &&
            !(options.TypeKind == TypeKind.Struct && (ctor.IsImplicitlyDeclared || hasStructFields) && ctor.Parameters.Length == 0) &&
            (geometryParameterCount == 0 || ctor.Parameters.Length == geometryParameterCount)).ToArray();
        if (constructors.Length != 1)
            return null;
        var path = optionPath.IsDefault ? ImmutableArray.Create(options) : optionPath.Add(options);
        var fields = new List<DslParameter>();
        foreach (var field in constructors[0].Parameters)
        {
            if (OmitOptional(field)) continue;
            if (field.RefKind != RefKind.None || !TryDescribe(field, widget, out var nested, path) ||
                !IsOptionKind(nested!.Kind))
                return null;
            fields.Add(nested!);
        }
        foreach (var property in options.GetMembers().OfType<IPropertySymbol>().Where(ExposesOptions))
        {
            if (property.IsStatic || property.IsIndexer || property.SetMethod?.DeclaredAccessibility != Accessibility.Public ||
                !TryDescribe(property.Name, property.Type, !property.IsRequired, property.NullableAnnotation, widget, out var nested, path)
                || !IsOptionKind(nested!.Kind))
                return null;
            fields.Add(nested! with { IsInitializer = true, Nullable = nested.Nullable || property.NullableAnnotation == NullableAnnotation.Annotated });
        }
        return fields.Select(field => field.OptionKey).Distinct(StringComparer.Ordinal).Count() == fields.Count
            ? new($"new {options.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}", fields) { Declaration = constructors[0] }
            : null;
    }

    private static bool OmitOptional(IParameterSymbol parameter) =>
        parameter.IsOptional && parameter.GetAttributes().Any(attribute =>
            attribute.AttributeClass?.ToDisplayString() == "Duxel.Core.UiDslIgnoreAttribute");

    private static bool ExposesOptions(ISymbol symbol) => symbol.GetAttributes().Any(attribute =>
        attribute.AttributeClass?.ToDisplayString() == "Duxel.Core.UiDslOptionsAttribute");

    private static bool IsOptionKind(DslParameterKind kind) => kind is DslParameterKind.Literal or DslParameterKind.Enum
        or DslParameterKind.Options or DslParameterKind.OptionsList or DslParameterKind.Binding or DslParameterKind.Child
        or DslParameterKind.Children or DslParameterKind.Reference or DslParameterKind.Action or DslParameterKind.FloatList
        or DslParameterKind.Read;

    private static bool IsWidget(ITypeSymbol type, INamedTypeSymbol widget)
    {
        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, widget))
                return true;
        }
        return false;
    }
}
