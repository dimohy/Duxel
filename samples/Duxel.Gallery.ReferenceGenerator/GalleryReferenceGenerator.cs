using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Duxel.Gallery.ReferenceGenerator;

/// <summary>Read the public surface the Gallery is compiled against, including generated factories.
/// The resulting strings work in a trimmed, offline Gallery without loading Roslyn or using reflection.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class GalleryReferenceGenerator : IIncrementalGenerator
{
    private static readonly SymbolDisplayFormat Signature = new(
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeTypeConstraints,
        memberOptions: SymbolDisplayMemberOptions.IncludeType | SymbolDisplayMemberOptions.IncludeContainingType |
            SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeRef,
        parameterOptions: SymbolDisplayParameterOptions.IncludeName | SymbolDisplayParameterOptions.IncludeType |
            SymbolDisplayParameterOptions.IncludeDefaultValue | SymbolDisplayParameterOptions.IncludeParamsRefOut,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes |
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier |
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    private static readonly SymbolDisplayFormat MemberSignature = Signature.WithMemberOptions(
        Signature.MemberOptions & ~SymbolDisplayMemberOptions.IncludeContainingType);

    public void Initialize(IncrementalGeneratorInitializationContext context) =>
        context.RegisterSourceOutput(context.CompilationProvider, Generate);

    private static void Generate(SourceProductionContext context, Compilation compilation)
    {
        var factories = new SortedDictionary<string, IMethodSymbol[]>(StringComparer.Ordinal);
        var types = new SortedDictionary<string, INamedTypeSymbol>(StringComparer.Ordinal);
        void Add(string fullName, params string[] methods)
        {
            var type = compilation.GetTypeByMetadataName(fullName);
            if (type is null) return;
            foreach (var group in type.GetMembers().OfType<IMethodSymbol>()
                .Where(m => m.DeclaredAccessibility == Accessibility.Public && m.MethodKind == MethodKind.Ordinary &&
                    (methods.Length == 0 ? m.IsStatic : methods.Contains(m.Name)) && !Obsolete(m))
                .GroupBy(m => m.Name))
                factories.Add(type.Name + "." + group.Key, group.ToArray());
        }
        void Constructors(string name)
        {
            if (compilation.GetTypeByMetadataName("Duxel.Core." + name) is not { } type) return;
            factories.Add(type.Name, type.InstanceConstructors.Where(m =>
                m.DeclaredAccessibility == Accessibility.Public && !Obsolete(m)).ToArray());
        }

        Add("Duxel.Core.Fluent");
        Add("Duxel.Core.Dux");
        Add("Duxel.Core.Widget");
        Add("Duxel.Core.UiInlineTextRun", "Code", "Markdown");
        Add("Duxel.Material3.Material");
        Add("Duxel.LiquidGlass.Glass");
        Add("Duxel.LiquidGlass.GlassTheme", "Compile");
        Add("Duxel.LiquidGlass.GlassSweepController", "SweepPage", "WarmSweep", "PullPage", "Stop");
        Add("Duxel.LiquidGlass.GlassToaster", "Show", "Success", "Error", "Info", "Warning", "Loading", "Promise", "Update", "Dismiss");
        Add("Duxel.Material3.Material3Theme", "Scope");
        Add("Duxel.Core.UiDrawListBuilder", "AddSprites", "AddSpriteInstances", "AddImage", "AddGpuParticles", "AddMesh", "AddRectFilled", "AddLine", "AddBezierCubic", "AddPolyline");
        Add("Duxel.Core.UiAnimationCurve", "Evaluate");
        Add("Duxel.Core.UiImmediateContext", "BeginLayer", "EndLayer", "TryReplayLayer", "SubmitMeshBuffer", "SubmitMesh", "SubmitMaterialMesh", "GetFont", "GetRendererFrameMetrics", "AnimateFloat", "PushClipRect", "PopClipRect", "CaptureLeftPointer", "SetTargetFrameRate");
        Add("Duxel.Core.UiFontAtlasBuilder", "MeasureCachePixels");
        Add("Duxel.Core.UiTsncTextureSet", "Read", "Prepare", "TranscodeAtLoad", "TranscodePairsAtLoad", "DecodeAtLoad");
        Add("Duxel.Core.UiBlockTexture", "ReadDds", "ReadKtx2", "CreateTextureUpdate");
        Add("Duxel.Core.UiDynamicResolution", "Update");
        Add("Duxel.Core.UiLightGrid", "Follow", "Write", "Fill", "Read");
        Add("Duxel.Core.UiTextureFeatures", "PreferredColorFormat");
        Add("Duxel.Core.UiMeshMaterial", "UploadBlocks", "UploadDecoded", "Release");
        Add("Duxel.Core.UiCamera2D", "WithZoomAt", "PanByScreenDelta", "ScreenToWorld");
        foreach (var name in new[] { "UiSvg", "UiLocalization", "UiCodeView", "UiCodeCompletionRequest", "UiCodeCompletionList", "UiCodeCompletion", "UiCodeSignatureHelp", "UiCodeSignature", "UiCodeParameter", "UiCSharpCall", "UiCamera2D", "UiInlineText", "UiParallaxCamera" })
            Constructors(name);

        var source = new StringBuilder("""
            // <auto-generated/>
            #nullable enable
            namespace Duxel.Gallery;
            internal static class GalleryApiIndex
            {
                internal static GalleryApiEntry? Find(string key) => key switch
                {

            """);
        var search = new StringBuilder();
        foreach (var pair in factories)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var methods = pair.Value.OrderBy(m => m.Parameters.Length).ThenBy(Display, StringComparer.Ordinal).ToArray();
            if (methods.Length == 0) continue;
            var parameters = methods.SelectMany(m => m.Parameters).ToArray();
            var overloads = methods.Select(m => ArrayOf(m.Parameters.Select(p => Member(p.Name, p.Type, Display(p)))));
            var related = new SortedSet<string>(StringComparer.Ordinal);
            void Describe(ITypeSymbol symbol)
            {
                if (symbol is not INamedTypeSymbol type) return;
                if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T ||
                    type.Name is "ReadOnlyMemory" or "ReadOnlySpan" or "IReadOnlyList")
                    type = type.TypeArguments[0] as INamedTypeSymbol ?? type;
                if (type.ContainingNamespace.ToDisplayString() is not ("Duxel.Core" or "Duxel.Material3" or "Duxel.LiquidGlass") ||
                    type.TypeKind is not (TypeKind.Struct or TypeKind.Class) || type.Name is "UiBinding" or "UiWidget")
                    return;
                var key = Display(type.WithNullableAnnotation(NullableAnnotation.NotAnnotated));
                types[key] = type;
                related.Add(key);
            }
            foreach (var method in methods)
                Describe(method.MethodKind == MethodKind.Constructor ? method.ContainingType : method.ReturnType);
            foreach (var parameter in parameters) Describe(parameter.Type);
            // Include the first level of nested configuration (e.g. TeachingPopover → Popover).
            foreach (var key in related.ToArray())
                foreach (var property in Properties(types[key]).OfType<IPropertySymbol>())
                {
                    var name = property.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } optional
                        ? optional.TypeArguments[0].Name : property.Type.Name;
                    if (name.EndsWith("Options", StringComparison.Ordinal)) Describe(property.Type);
                }
            source.Append("        ").Append(Literal(pair.Key)).Append(" => new(")
                .Append(ArrayOf(methods.Select(Display).Select(Literal))).Append(", ")
                .Append(ArrayOf(overloads)).Append(", ").Append(ArrayOf(related.Select(Literal))).AppendLine("),");
            var names = parameters.Select(p => p.Name).Concat(related)
                .Concat(related.SelectMany(t => Properties(types[t]).Select(p => p.Name)))
                .Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal);
            search.Append("        ").Append(Literal(pair.Key)).Append(" => ")
                .Append(Literal(string.Join(" ", names))).AppendLine(",");
        }
        var editorMembers = factories.Keys.Where(key => key.StartsWith("Fluent.", StringComparison.Ordinal)
            || key.StartsWith("Dux.", StringComparison.Ordinal) || key.StartsWith("Material.", StringComparison.Ordinal)
            || key.StartsWith("Glass.", StringComparison.Ordinal) || key.StartsWith("Widget.", StringComparison.Ordinal));
        source.AppendLine("        _ => null\n    };")
            .Append("    internal static readonly string[] EditorMembers = ").Append(ArrayOf(editorMembers.Select(Literal))).AppendLine(";")
            .AppendLine("    internal static string Keywords(string key) => key switch\n    {")
            .Append(search).AppendLine("        _ => string.Empty\n    };")
            .AppendLine("    internal static GalleryApiMember[] Members(string type) => type switch\n    {");
        foreach (var pair in types)
        {
            var members = Properties(pair.Value).Select(p => p switch
            {
                IPropertySymbol property => Member(p.Name, property.Type, property.ToDisplayString(MemberSignature) +
                    (property.SetMethod?.DeclaredAccessibility == Accessibility.Public ?
                        property.SetMethod.IsInitOnly ? " { get; init; }" : " { get; set; }" : " { get; }")),
                IEventSymbol ev => Member(p.Name, ev.Type, "event " + p.ToDisplayString(MemberSignature)),
                _ => "new(" + Literal(p.Name) + ", " + Literal(p.ToDisplayString(MemberSignature)) + ", ApiRole.Command, null)"
            }).Distinct().ToArray();
            if (members.Length != 0)
                source.Append("        ").Append(Literal(pair.Key)).Append(" => ").Append(ArrayOf(members)).AppendLine(",");
        }
        source.AppendLine("        _ => []\n    };\n}");
        context.AddSource("GalleryApiIndex.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static IEnumerable<ISymbol> Properties(INamedTypeSymbol type)
    {
        for (var current = type; current is not null && current.ContainingNamespace.ToDisplayString() is "Duxel.Core" or "Duxel.Material3" or "Duxel.LiquidGlass";
             current = current.BaseType)
        {
            if (current.Name is "UiControlWidget" or "UiWidget") break;
            foreach (var member in current.GetMembers().OrderBy(m => m.Name, StringComparer.Ordinal))
            {
                if (member.DeclaredAccessibility != Accessibility.Public || !member.CanBeReferencedByName || member.IsStatic || member.IsImplicitlyDeclared ||
                    Obsolete(member)) continue;
                if (member is IPropertySymbol { IsIndexer: false } or IEventSymbol ||
                    member is IMethodSymbol { MethodKind: MethodKind.Ordinary, IsOverride: false } &&
                    member.Name is not ("Equals" or "Deconstruct" or "GetHashCode" or "ToString" or "Render" or "Dispose"))
                    yield return member;
            }
        }
    }

    private static bool Obsolete(ISymbol symbol) => symbol.GetAttributes().Any(a => a.AttributeClass?.Name == "ObsoleteAttribute");
    private static string Member(string name, ITypeSymbol type, string declaration)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
            type = nullable.TypeArguments[0];
        var role = type.Name switch
        {
            "UiBinding" => "Binding",
            "Func" => "Function",
            _ when type.TypeKind == TypeKind.Delegate => "Callback",
            _ when type.Name.EndsWith("Options", StringComparison.Ordinal) => "Options",
            _ => "Value"
        };
        var values = type.TypeKind == TypeKind.Enum
            ? Literal(string.Join(" · ", type.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).Select(f => f.Name))) : "null";
        return $"new({Literal(name)}, {Literal(declaration)}, ApiRole.{role}, {values})";
    }
    private static string ArrayOf(IEnumerable<string> items) => "[" + string.Join(", ", items) + "]";
    private static string Display(ISymbol symbol) => symbol.ToDisplayString(Signature);
    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, true);
}
