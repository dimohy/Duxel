using Duxel.Core;
using Duxel.Dsl.Generator;
using YamlDotNet.Core;

namespace Duxel.Gallery;

// Parse a projection with a unique marker at the current token. This keeps YAML's rules
// for comments, quoted scalars, nested flow collections and block indentation in one parser.
internal sealed record GalleryYamlCursor(DslMap Document, string[] Path, DslMap? Mapping, bool IsKey,
    string Prefix, int Start, int Length, bool HasColon)
{
    internal static GalleryYamlCursor? Locate(UiCodeCompletionRequest request)
    {
        var text = request.Text;
        var start = request.Caret;
        var end = start;
        while (start > 0 && Part(text[start - 1])) start--;
        while (end < text.Length && Part(text[end])) end++;
        var prefix = text[start..request.Caret];
        var before = text.AsSpan(0, start).TrimEnd(" \t");
        if (!request.Explicit && prefix.Length == 0 && (before.IsEmpty || before[^1] is not ('{' or ',' or '[' or ':' or '-' or '\n')))
            return null;

        var marker = "__DuxelCompletion__";
        while (text.Contains(marker, StringComparison.Ordinal)) marker += "_";
        var colon = text.AsSpan(end).TrimStart(" \t").StartsWith(":");
        var key = before.IsEmpty || before[^1] is not (':' or '[');
        var head = text[..start];
        if (head.EndsWith(':')) head += " ";
        var insert = key && !colon ? marker + ": null" : marker;
        var result = Parse(head + insert + text[end..]);
        if (result is not null) return result;

        // While a map is open or another line has an error, complete just the prefix.
        // Close only collections outside quoted values and comments.
        var close = ClosingDelimiters(head);
        if (close is null) return null;
        result = Parse(head + marker + (key ? ": null" : "") + close);
        return result ?? (key ? Parse(head + marker + close) : null);

        static bool Part(char ch) => char.IsLetterOrDigit(ch) || ch is '_' or '$' or '.' or '?';

        GalleryYamlCursor? Parse(string source)
        {
            DslMap root;
            try { root = DslYaml.Parse(source); }
            catch (YamlException) { return null; }
            catch (DslError) { return null; }
            var path = new List<string>();
            return Find(root);

            GalleryYamlCursor? Find(DslNode node)
            {
                if (node is DslValue scalar && scalar.Plain && scalar.Text == marker)
                    return new(root, path.ToArray(), null, false, prefix, start, end - start, colon);
                if (node is DslMap map)
                {
                    foreach (var pair in map.Items)
                    {
                        if (pair.Key == marker && pair.Value.Key.Plain)
                            return new(root, path.ToArray(), map, true, prefix, start, end - start, colon);
                        path.Add(pair.Key.TrimStart('$'));
                        if (Find(pair.Value.Value) is { } found) return found;
                        path.RemoveAt(path.Count - 1);
                    }
                }
                if (node is DslList list)
                {
                    path.Add("-");
                    foreach (var item in list.Items)
                        if (Find(item) is { } found) return found;
                    path.RemoveAt(path.Count - 1);
                }
                return null;
            }
        }
    }

    internal static string? ClosingDelimiters(string head)
    {
        var stack = new Stack<char>();
        char quote = '\0';
        var comment = false;
        for (var i = 0; i < head.Length; i++)
        {
            var c = head[i];
            if (comment)
            {
                if (c == '\n') comment = false;
                continue;
            }
            if (quote != '\0')
            {
                if (c == '\\' && quote == '"') i++;
                else if (quote == c)
                {
                    if (c == '\'' && i + 1 < head.Length && head[i + 1] == '\'') i++;
                    else quote = '\0';
                }
                continue;
            }
            if (c == '#') comment = true;
            else if (c is '\'' or '"') quote = c;
            else if (c is '{' or '[') stack.Push(c == '{' ? '}' : ']');
            else if (c is '}' or ']')
            {
                if (!stack.TryPop(out var expected) || expected != c) return null;
            }
        }
        return comment || quote != '\0' ? null : new string(stack.ToArray());
    }
}
