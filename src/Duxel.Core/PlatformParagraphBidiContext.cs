using System.Buffers;

namespace Duxel.Core;

/// <summary>Carries active explicit bidi scopes between independently shaped lines.</summary>
internal sealed class PlatformParagraphBidiContext(bool rightToLeft)
{
    private static readonly SearchValues<char> Controls = SearchValues.Create("\u202a\u202b\u202c\u202d\u202e\u2066\u2067\u2068\u2069");
    private const int MaxExplicitLevel = 125;
    private readonly List<(char Opener, int Level, bool Isolate)> _scopes = new();
    private int _overflowEmbedding;
    private int _overflowIsolate;
    private int _validIsolates;

    internal static bool HasExplicitControls(string text) => text.AsSpan().ContainsAny(Controls);

    internal string Prefix() => string.Create(_scopes.Count, _scopes, static (characters, scopes) =>
    {
        for (var index = 0; index < characters.Length; index++)
            characters[index] = scopes[index].Opener;
    });

    internal string Consume(ReadOnlySpan<char> source)
    {
        // Remove the formatting effect of controls rejected by the explicit
        // depth rules while retaining the same UTF-16 offsets as the source.
        char[]? adjusted = null;
        var cursor = 0;
        while (cursor < source.Length)
        {
            var next = source[cursor..].IndexOfAny(Controls);
            if (next < 0)
                break;
            cursor += next;
            if (!Apply(source[cursor]))
            {
                adjusted ??= source.ToArray();
                adjusted[cursor] = '\u2060';
            }
            cursor++;
        }
        return adjusted is null ? source.ToString() : new string(adjusted);
    }

    private bool Apply(char control)
    {
        switch (control)
        {
            case '\u202a': // LRE
            case '\u202b': // RLE
            case '\u202d': // LRO
            case '\u202e': // RLO
            case '\u2066': // LRI
            case '\u2067': // RLI
            case '\u2068': // FSI, normally resolved to LRI or RLI by the text provider
                return Open(control);
            case '\u202c': // PDF
                if (_overflowIsolate > 0)
                    return false;
                if (_overflowEmbedding > 0)
                {
                    _overflowEmbedding--;
                    return false;
                }
                if (_scopes.Count > 0 && !_scopes[^1].Isolate)
                    _scopes.RemoveAt(_scopes.Count - 1);
                return true;
            case '\u2069': // PDI
                if (_overflowIsolate > 0)
                {
                    _overflowIsolate--;
                    return false;
                }
                if (_validIsolates > 0)
                {
                    _overflowEmbedding = 0;
                    while (!_scopes[^1].Isolate)
                        _scopes.RemoveAt(_scopes.Count - 1);
                    _scopes.RemoveAt(_scopes.Count - 1);
                    _validIsolates--;
                }
                return true;
            default:
                return true;
        }
    }

    private bool Open(char control)
    {
        var isolate = control is '\u2066' or '\u2067' or '\u2068';
        var right = control is '\u202b' or '\u202e' or '\u2067';
        var level = _scopes.Count == 0 ? rightToLeft ? 1 : 0 : _scopes[^1].Level;
        var next = right ? (level + 1) | 1 : (level + 2) & ~1;
        if (next <= MaxExplicitLevel && _overflowIsolate == 0 && _overflowEmbedding == 0)
        {
            _scopes.Add((control, next, isolate));
            if (isolate)
                _validIsolates++;
            return true;
        }
        if (isolate)
            _overflowIsolate++;
        else if (_overflowIsolate == 0)
            _overflowEmbedding++;
        return false;
    }
}
