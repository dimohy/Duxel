using System.Globalization;

namespace Duxel.Core;

internal sealed partial class UiCodeDocument
{
    // Lex the incomplete buffer, including the line currently being typed. Validation is a
    // separate operation: an unfinished map or quote must never erase the rest of the colors.
    private sealed partial class Tokenizer
    {
        internal List<TokenSpan> ScanYaml()
        {
            var blockIndent = -1;
            while (_at < source.Length)
            {
                var line = _at;
                var end = source.IndexOf('\n', line);
                if (end < 0) end = source.Length;
                while (_at < end && source[_at] is ' ' or '\t') _at++;
                var indent = _at - line;
                if (blockIndent >= 0 && (indent > blockIndent || _at == end))
                {
                    _at = end;
                    Add(line, UiCodeToken.String);
                }
                else
                {
                    blockIndent = -1;
                    Add(line, UiCodeToken.Plain);
                    while (_at < end)
                    {
                        var start = _at;
                        var ch = source[_at++];
                        if (ch == '#')
                        {
                            _at = end;
                            Add(start, UiCodeToken.Comment);
                        }
                        else if (ch is '"' or '\'')
                            QuotedYaml(start, ch, end);
                        else if (ch is ' ' or '\t' or '\r')
                            Add(start, UiCodeToken.Plain);
                        else if (ch is '{' or '}' or '[' or ']' or ',' or ':' or '?' ||
                            ch == '-' && (_at == end || char.IsWhiteSpace(source[_at])))
                            Add(start, UiCodeToken.Operator);
                        else if (ch is '|' or '>')
                        {
                            blockIndent = indent;
                            Add(start, UiCodeToken.Directive);
                        }
                        else
                        {
                            while (_at < end && source[_at] is not (' ' or '\t' or '\r' or '[' or ']' or '{' or '}' or ':' or ',' or '"' or '\''))
                                _at++;
                            var after = _at;
                            while (after < end && source[after] is ' ' or '\t') after++;
                            var key = after < end && source[after] == ':';
                            Add(start, YamlKind(source.AsSpan(start, _at - start), key));
                        }
                    }
                }
                if (_at < source.Length)
                {
                    _at++;
                    Add(end, UiCodeToken.Plain);
                }
            }
            return _spans;
        }

        private static UiCodeToken YamlKind(ReadOnlySpan<char> word, bool key)
        {
            if (word[0] is '!' or '&' or '*' or '%' || word is "---" or "...") return UiCodeToken.Directive;
            if (key)
            {
                if (word is "schema" or "using" or "state" or "screen" or "component" or "props" or "view")
                    return UiCodeToken.Keyword;
                if (word is "bind" or "read" or "prop" || word[0] == '$') return UiCodeToken.Directive;
                if (word.StartsWith("on", StringComparison.Ordinal) && word.Length > 2 && char.IsUpper(word[2]))
                    return UiCodeToken.Method;
                return char.IsUpper(word[0]) ? UiCodeToken.Type : UiCodeToken.Property;
            }
            if (word is "true" or "false" or "null" or "~") return UiCodeToken.Keyword;
            if (double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) return UiCodeToken.Number;
            return char.IsUpper(word[0]) ? UiCodeToken.Type : UiCodeToken.Plain;
        }

        private void QuotedYaml(int start, char quote, int end)
        {
            while (_at < end)
            {
                var ch = source[_at++];
                if (_at < end && (quote == '"' && ch == '\\' || quote == '\'' && ch == '\'' && source[_at] == '\''))
                {
                    var escape = --_at;
                    Add(start, UiCodeToken.String);
                    _at += 2;
                    if (_at < end && char.IsSurrogatePair(source[_at - 1], source[_at]))
                        _at++;
                    Add(escape, UiCodeToken.Escape);
                    start = _at;
                }
                else if (ch == quote)
                    break;
            }
            Add(start, UiCodeToken.String);
        }
    }
}
