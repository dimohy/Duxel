namespace Duxel.Core;

/// <summary>One C# parameter. Declaration includes its type, name and any default value.</summary>
public sealed record UiCodeParameter(string Name, string Declaration, string? Documentation = null);

/// <summary>Lexical C# invocation context. Names contains one entry per argument up to and including
/// the caret, with null for positional arguments. This does not perform type or overload inference.</summary>
public sealed record UiCSharpCall(string Name, int Start, int ArgumentStart, IReadOnlyList<string?> Names)
{
    public int ArgumentIndex => Names.Count - 1;
    public string? ArgumentName => Names[^1];

    /// <summary>Build hints for overloads compatible with the current argument positions and names.</summary>
    public UiCodeSignatureHelp? Describe(IReadOnlyList<UiCodeParameter[]> overloads)
    {
        List<UiCodeSignature>? matches = null;
        foreach (var parameters in overloads)
        {
            var index = Resolve(parameters);
            if (index < 0) continue;
            var label = new System.Text.StringBuilder(Name).Append('(');
            int start = 0, length = 0;
            for (var p = 0; p < parameters.Length; p++)
            {
                if (p > 0) label.Append(", ");
                if (p == index)
                {
                    start = label.Length;
                    length = parameters[p].Declaration.Length;
                }
                label.Append(parameters[p].Declaration);
            }
            var description = parameters.Length == 0 ? null : parameters[index].Documentation;
            (matches ??= []).Add(new(label.Append(')').ToString(), start, length, description));
        }
        return matches is null ? null : new(Start, matches);
    }

    /// <summary>Offer unassigned named arguments only at the beginning of the current argument.</summary>
    public UiCodeCompletionList? CompleteNames(UiCodeCompletionRequest request, IReadOnlyList<UiCodeParameter[]> overloads)
    {
        if (ArgumentName is not null) return null;
        var start = request.Caret;
        var end = start;
        while (start > ArgumentStart && Identifier(request.Text[start - 1])) start--;
        if (start == request.Caret && !request.Explicit ||
            !request.Text.AsSpan(ArgumentStart, start - ArgumentStart).IsWhiteSpace()) return null;
        while (end < request.Text.Length && Identifier(request.Text[end])) end++;
        var prefix = request.Text.AsSpan(start, request.Caret - start);
        var hasColon = request.Text.AsSpan(end).TrimStart().StartsWith(":");
        var items = new List<UiCodeCompletion>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var parameters in overloads)
        {
            if (Resolve(parameters) < 0) continue;
            for (var p = 0; p < parameters.Length; p++)
            {
                var parameter = parameters[p];
                if (Taken(p, parameter.Name) || !parameter.Name.AsSpan().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    || !seen.Add(parameter.Name)) continue;
                var name = parameter.Name;
                items.Add(new(name + ":", hasColon ? name : name + ": ", parameter.Declaration));
            }
        }
        return items.Count == 0 ? null : new(start, end - start, items);
    }

    private int Resolve(UiCodeParameter[] parameters)
    {
        var variadic = parameters.Length > 0 && parameters[^1].Declaration.StartsWith("params ", StringComparison.Ordinal);
        for (var i = 0; i < Names.Count; i++)
        {
            if (Names[i] is { } name)
            {
                var p = Array.FindIndex(parameters, item => item.Name == name);
                if (p < 0 || Taken(p, name, i)) return -1;
                if (i == ArgumentIndex) return p;
            }
            else if (i >= parameters.Length && !variadic)
                return parameters.Length == 0 && i == 0 ? 0 : -1;
        }
        var current = Math.Min(ArgumentIndex, parameters.Length - 1);
        if (!Taken(current, parameters[current].Name) || variadic && current == parameters.Length - 1)
            return current;
        // After an out-of-order named argument, prefer the next unassigned parameter.
        for (var i = 0; i < parameters.Length; i++)
            if (!Taken(i, parameters[i].Name)) return i;
        return -1;
    }

    private bool Taken(int index, string name, int? before = null)
    {
        for (var i = 0; i < (before ?? ArgumentIndex); i++)
            if (Names[i] == name || Names[i] is null && i == index) return true;
        return false;
    }

    internal static UiCSharpCall? Find(string text, int caret, UiCodeDocument? document)
    {
        if ((uint)caret > (uint)text.Length) throw new ArgumentOutOfRangeException(nameof(caret));
        if (caret == 0) return null;
        if (document is null || document.Source != text)
        {
            document = new();
            document.Prepare(text, -1);
        }
        // Most edits touch only the tail of a long document. Walk existing colored spans
        // backwards from the caret so delimiters inside literals and comments never count.
        var runs = document.Runs;
        int lo = 0, hi = runs.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (runs[mid].Source.Start < caret) lo = mid + 1;
            else hi = mid;
        }
        List<int>? commas = null;
        var depth = 0;
        var end = caret;
        for (var i = lo - 1; i >= 0; --i)
        {
            var run = runs[i];
            if (run.Style.CodeToken is not (UiCodeToken.Punctuation or UiCodeToken.Operator or UiCodeToken.Interpolation))
                continue;
            for (var p = Math.Min(end, run.Source.End) - 1; p >= run.Source.Start; --p)
            {
                switch (text[p])
                {
                    case ')' or ']' or '}':
                        depth++;
                        break;
                    case '(' or '[' or '{':
                        if (depth > 0) { depth--; break; }
                        if (text[p] != '(') return null;
                        return Describe(text, p, caret, commas);
                    case ',' when depth == 0:
                        (commas ??= []).Add(p);
                        break;
                    case '>' when depth == 0 && SkipTypeArguments(text, p) is int opening:
                        p = end = opening;
                        break;
                    case ';' when depth == 0:
                        return null;
                }
            }
        }
        return null;
    }

    private static UiCSharpCall? Describe(string text, int open, int caret, List<int>? commas)
    {
        var head = text.AsSpan(0, open).TrimEnd();
        if (head.EndsWith(">") && SkipTypeArguments(text, head.Length - 1) is int opening)
            head = head[..opening].TrimEnd();
        var start = head.Length;
        while (start > 0 && (Identifier(head[start - 1]) || head[start - 1] == '.')) start--;
        if (start == head.Length || !Identifier(head[^1])) return null;

        var names = new string?[(commas?.Count ?? 0) + 1];
        var argumentStart = open + 1;
        for (var i = 0; i < names.Length; i++)
        {
            var stop = i == names.Length - 1 ? caret : commas![names.Length - i - 2];
            var argument = text.AsSpan(argumentStart, stop - argumentStart).TrimStart();
            var n = 0;
            while (n < argument.Length && Identifier(argument[n])) n++;
            var tail = argument[n..].TrimStart();
            if (n > 0 && tail.StartsWith(":") && !tail.StartsWith("::"))
                names[i] = argument[..n].TrimStart('@').ToString();
            if (stop < caret) argumentStart = stop + 1;
        }
        return new(head[start..].ToString(), open, argumentStart, names);
    }

    private static bool Identifier(char c) => char.IsLetterOrDigit(c) || c is '_' or '@';

    // Skip a completed generic type or method, including nested type arguments.
    // A comparison or lambda arrow must not consume a separator from an earlier argument.
    private static int? SkipTypeArguments(string text, int close)
    {
        var depth = 1;
        for (var p = close - 1; p >= 0; --p)
        {
            var c = text[p];
            if (c == '>') depth++;
            else if (c == '<')
            {
                if (--depth == 0)
                    return p > 0 && Identifier(text[p - 1]) ? p : null;
            }
            else if (!Identifier(c) && !char.IsWhiteSpace(c) && c is not ('.' or ',' or '?' or '[' or ']' or '(' or ')' or ':'))
                break;
        }
        return null;
    }
}
