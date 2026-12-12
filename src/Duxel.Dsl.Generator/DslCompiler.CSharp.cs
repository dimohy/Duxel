using Microsoft.CodeAnalysis.CSharp;

namespace Duxel.Dsl.Generator;

internal sealed partial class DslCompiler
{
    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, quote : true);

    internal static string Identifier(DslValue value)
    {
        if (!SyntaxFacts.IsValidIdentifier(value.Text) || SyntaxFacts.GetKeywordKind(value.Text) != SyntaxKind.None
            || value.Text.StartsWith("@", StringComparison.Ordinal))
            throw new DslError(value.Start, $"'{value.Text}' is not a usable C# identifier.");
        return value.Text;
    }
}
