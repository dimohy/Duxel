using System.Runtime.InteropServices.JavaScript;
using Duxel.Core;

namespace Duxel.Browser;

internal sealed partial class BrowserUnicode : IBrowserUnicode
{
    private readonly Dictionary<(int, int), int> _properties = [];

    public int Property(int rune, int property)
    {
        if (_properties.TryGetValue((rune, property), out var value)) return value;
        if (_properties.Count >= 8192) _properties.Clear();
        return _properties[(rune, property)] = GetProperty(rune, property);
    }

    public string? LikelyScript(string name) => Script(name);
    public int[] Boundaries(string text, string locale) => Breaks(text, locale);

    public string NormalizeCompatibility(string text, bool decompose) => Normalize(text, decompose);

    [JSImport("normalize", "duxel")]
    private static partial string Normalize(string text, bool decompose);
    [JSImport("unicode.property", "duxel")]
    private static partial int GetProperty(int rune, int property);
    [JSImport("unicode.script", "duxel")]
    private static partial string Script(string name);
    [JSImport("unicode.breaks", "duxel")]
    private static partial int[] Breaks(string text, string locale);
}
