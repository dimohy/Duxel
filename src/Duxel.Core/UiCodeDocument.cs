namespace Duxel.Core;

public enum UiCodeLanguage { CSharp, Yaml, PlainText }

internal enum UiCodeToken { None, Plain, Property, Keyword, String, Comment, Number, Type, Directive, Punctuation, Interpolation, Escape, Method, Operator }

/// <summary>A cached lexical projection. Every displayed boundary maps to the unchanged source buffer.</summary>
internal sealed partial class UiCodeDocument(UiCodeLanguage language = UiCodeLanguage.CSharp) : UiStyledTextSource
{
    private UiCodeDocument? _composition;
    private static readonly HashSet<string> Keywords = new(("abstract as async await base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params partial private protected public readonly record ref required return sbyte scoped sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unmanaged unsafe ushort using var virtual void volatile when where while with yield get set init value global file not and or nint nuint").Split(' '), StringComparer.Ordinal);
    internal readonly UiCodeParagraphLayouts ParagraphLayouts = new();
    internal (UiLayoutMeasurementKey Key, long Revision, PlatformTextParagraphStyle[] Styles, float[] Heights)? ParagraphStyles;
    private string _source = string.Empty;
    private readonly List<UiStyledSourceRun> _runs = [];
    private List<TokenSpan> _spans = [];
    // Offsets where a source line starts outside every token.
    private readonly List<int> _lineTokens = [];
    private int[] _identity = [];
    private long _revision;
    internal int ParseCount { get; private set; }
    internal override long Revision => _revision;
    internal override string Source => _source;
    internal override IReadOnlyList<UiStyledSourceRun> Runs => _runs;
    internal override UiSourceTextRange? ActiveBlock => null;
    internal override UiStyledTextSource Composition => _composition ??= new(language);
    internal override void Prepare(string source, int activeIndex, bool preserveActiveBlock = false)
    {
        if (_source == source && ParseCount != 0) return;
        var edit = ParseCount == 0 ? default : UiTextEditRange.Between(_source, source);
        List<TokenSpan> spans = language switch
        {
            UiCodeLanguage.CSharp => new Tokenizer(source).Scan(_spans, _lineTokens, edit),
            UiCodeLanguage.Yaml => new Tokenizer(source).ScanYaml(),
            UiCodeLanguage.PlainText => source.Length == 0 ? [] : [new(0, source.Length, UiCodeToken.Plain)],
            _ => throw new ArgumentOutOfRangeException(nameof(language))
        };
        ReplaceRuns(source, spans, edit);
        _source = source;
        _spans = spans;
        ParseCount++;
        _revision++;
        ReleaseProjection();
    }

    // Tokens outside the edited text keep their runs and display strings. Only their source offsets move.
    private void ReplaceRuns(string source, List<TokenSpan> spans, UiTextEditRange edit)
    {
        var first = 0;
        var limit = Math.Min(_spans.Count, spans.Count);
        while (first < limit && spans[first] == _spans[first] && spans[first].End < edit.Prefix)
            first++;
        var last = spans.Count;
        var previousLast = _spans.Count;
        while (last > first && previousLast > first && spans[last - 1].Start >= source.Length - edit.Suffix
            && spans[last - 1] == _spans[previousLast - 1] with { Start = _spans[previousLast - 1].Start + edit.Delta })
        {
            last--;
            previousLast--;
        }
        var changed = new List<UiStyledSourceRun>();
        for (var index = first; index < last; index++)
            AddRuns(source, spans[index], changed);
        var from = first < _spans.Count ? RunAt(_spans[first].Start) : _runs.Count;
        var to = previousLast < _spans.Count ? RunAt(_spans[previousLast].Start) : _runs.Count;
        _runs.RemoveRange(from, to - from);
        _runs.InsertRange(from, changed);
        if (edit.Delta == 0)
            return;
        foreach (ref var run in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_runs)[(from + changed.Count)..])
            run = run with { Source = new(run.Source.Start + edit.Delta, run.Source.Length) };
    }

    private int RunAt(int start)
    {
        var low = 0;
        var high = _runs.Count;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (_runs[middle].Source.Start < start)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }

    private static void AddRuns(string source, TokenSpan span, List<UiStyledSourceRun> runs)
    {
        var begin = span.Start;
        var script = source[begin] > 0x024f;
        var cursor = begin;
        while (cursor < span.End)
        {
            if (!System.Text.Rune.TryGetRuneAt(source, cursor, out var rune))
                rune = System.Text.Rune.ReplacementChar;
            var category = System.Text.Rune.GetUnicodeCategory(rune);
            var nextScript = category is System.Globalization.UnicodeCategory.NonSpacingMark
                or System.Globalization.UnicodeCategory.SpacingCombiningMark ? script : rune.Value > 0x024f;
            if (nextScript != script && cursor > begin)
            {
                Add(cursor);
                begin = cursor;
            }
            script = nextScript;
            cursor += rune.Utf16SequenceLength;
        }
        Add(cursor);

        void Add(int end) => runs.Add(new(new(begin, end - begin), source.Substring(begin, end - begin),
            new(CodeToken : span.Kind, CodeScript : script), false));
    }

    // Code displays its source unchanged, so the display text and the offset map need no assembly.
    private protected override UiStyledTextProjection CreateProjection()
    {
        var runs = new List<UiStyledDisplayRun>(_runs.Count);
        var end = 0;
        foreach (ref readonly var run in System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_runs))
        {
            if (run.Source.Start != end)
                return base.CreateProjection();
            end = run.Source.End;
            if (runs.Count > 0 && runs[^1].Style == run.Style)
                runs[^1] = runs[^1] with { Length = end - runs[^1].Start };
            else
                runs.Add(new(run.Source.Start, run.Source.Length, run.Style));
        }
        if (end != _source.Length)
            return base.CreateProjection();
        if (_identity.Length != end + 1)
        {
            _identity = new int[end + 1];
            for (var index = 0; index < _identity.Length; index++)
                _identity[index] = index;
        }
        return new(_source, _identity, runs.ToArray());
    }
}

/// <summary>The unchanged text before and after one replacement. The two parts never overlap.</summary>
internal readonly record struct UiTextEditRange(int Prefix, int Suffix, int Delta)
{
    internal static UiTextEditRange Between(ReadOnlySpan<char> before, ReadOnlySpan<char> after)
    {
        var limit = Math.Min(before.Length, after.Length);
        var prefix = before.CommonPrefixLength(after);
        var suffix = 0;
        const int Block = 256;
        while (suffix + Block <= limit - prefix && before[^(suffix + Block)..^suffix].SequenceEqual(after[^(suffix + Block)..^suffix]))
            suffix += Block;
        while (suffix < limit - prefix && before[^(suffix + 1)] == after[^(suffix + 1)])
            suffix++;
        return new(prefix, suffix, after.Length - before.Length);
    }
}
