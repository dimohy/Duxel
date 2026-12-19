using System.Text;

namespace Duxel.Speech;

/// <summary>One preferred spelling. Only explicit opt-in terms participate in Korean phonetic matching.</summary>
public sealed record SpeechTerm(string Spelling, string[] Aliases, bool Phonetic = false);

/// <summary>Local post-processing for recognized speech. Matches whole words once, without cascading replacements.</summary>
public sealed class SpeechLexicon
{
    private const int MaxLength = 64, MaxNeighbors = 32;
    private readonly Dictionary<string, string> _words = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _buckets = new(StringComparer.Ordinal);
    private readonly List<(string Word, int Next)> _nodes = [];
    private static readonly string[] Particles =
    [
        "에서는", "에서도", "에서만", "으로는", "으로도", "이라는", "이라고", "입니다", "이에요",
        "에서", "으로", "까지", "부터", "한테", "하고", "에게", "에는", "에도", "이랑", "이라", "이야",
        "은", "는", "이", "가", "을", "를", "에", "와", "과", "의", "도", "만", "로", "랑"
    ];

    public SpeechLexicon(IEnumerable<SpeechTerm> terms)
    {
        foreach (var term in terms)
        {
            string word = term.Spelling;
            Add(word, word);
            foreach (string alias in term.Aliases) Add(alias, word);
            if (!term.Phonetic) continue;
            if (!TryKey(word, out var key))
                throw new ArgumentException("Phonetic entries require at least three precomposed Hangul syllables.", nameof(terms));
            int next = _buckets.GetValueOrDefault(key, -1);
            _buckets[key] = _nodes.Count;
            _nodes.Add((word, next));
        }
    }

    private void Add(string word, string spelling)
    {
        if (string.IsNullOrEmpty(word) || word.Length > MaxLength || !word.All(IsWord) ||
            !_words.TryAdd(word, spelling))
            throw new ArgumentException("Speech entries must be unique words of 1–64 letters or digits.");
    }

    private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '_';

    public string Correct(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        StringBuilder? output = null;
        int copied = 0;
        for (int i = 0; i < text.Length;)
        {
            if (!IsWord(text[i])) { ++i; continue; }
            int start = i++;
            while (i < text.Length && IsWord(text[i])) ++i;
            ReadOnlySpan<char> word = text.AsSpan(start, i - start);
            var replacement = Match(word, out int length);
            if (replacement == null || word[..length].SequenceEqual(replacement)) continue;
            output ??= new StringBuilder(text.Length);
            output.Append(text, copied, start - copied).Append(replacement);
            copied = start + length;
        }
        return output == null ? text : output.Append(text, copied, text.Length - copied).ToString();
    }

    private static bool Find<T>(Dictionary<string,T> values, ReadOnlySpan<char> key,
        [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out T result)
#if NET9_0_OR_GREATER
        => values.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(key, out result);
#else
        => values.TryGetValue(key.ToString(), out result);
#endif

    private string? Match(ReadOnlySpan<char> word, out int length)
    {
        length = word.Length;
        if (Find(_words, word, out var match)) return match;
        if (word.Length < 2 || word[0] is < '가' or > '힣') return null;
        foreach (var suffix in Particles)
        {
            if (word.Length <= suffix.Length || !word.EndsWith(suffix, StringComparison.Ordinal)) continue;
            if (!Find(_words, word[..^suffix.Length], out match)) continue;
            length -= suffix.Length;
            return match;
        }
        if (_buckets.Count == 0) return null;
        match = Nearest(word);
        if (match != null) return match;
        foreach (var suffix in Particles)
        {
            if (word.Length < 3 + suffix.Length || !word.EndsWith(suffix, StringComparison.Ordinal)) continue;
            match = Nearest(word[..^suffix.Length]);
            if (match == null) continue;
            length -= suffix.Length;
            return match;
        }
        return null;
    }

    // Each syllable contributes five positional one-hot features. The three
    // high-weight features must agree. Indexing that signature avoids a scan
    // and keeps lookups bounded even if many names sound alike.
    private static bool Signature(ReadOnlySpan<char> text, Span<char> key)
    {
        if (text.Length is < 3 or > MaxLength) return false;
        for (int i = 0; i < text.Length; ++i)
        {
            int syllable = text[i] - '가';
            if ((uint)syllable >= 11172) return false;
            int onset = syllable / 588, vowel = syllable / 28 % 21;
            int group = onset switch { 1 or 15 => 0, 4 or 16 => 3, 8 or 17 => 7, 10 => 9, 13 or 14 => 12, _ => onset };
            int sound = vowel switch { 5 => 1, 7 => 3, 11 or 15 => 10, _ => vowel };
            key[i] = (char)((group * 21 + sound) * 28 + syllable % 28);
        }
        return true;
    }

    private static bool TryKey(string text, out string key)
    {
        Span<char> buffer = stackalloc char[MaxLength];
        key = Signature(text, buffer) ? new string(buffer[..text.Length]) : "";
        return key.Length > 0;
    }

    private string? Nearest(ReadOnlySpan<char> word)
    {
        Span<char> key = stackalloc char[MaxLength];
        if (!Signature(word, key) || !Find(_buckets, key[..word.Length], out int index)) return null;
        string? best = null;
        int searched = 0;
        float first = 0, second = 0;
        while (index >= 0)
        {
            if (++searched > MaxNeighbors) return null;
            var candidate = _nodes[index];
            index = candidate.Next;
            // Cosine of sparse vectors. Agreement of onset family, vowel
            // family and coda contributes 2²+2²+2². The exact onset and
            // vowel have unit weight. Both norms equal sqrt(14 * length).
            int dot = 12 * word.Length;
            for (int i = 0; i < word.Length; ++i)
            {
                int a = word[i] - '가', b = candidate.Word[i] - '가';
                if (a / 588 == b / 588) ++dot;
                if (a / 28 % 21 == b / 28 % 21) ++dot;
            }
            float similarity = dot / (14f * word.Length);
            if (similarity > first) { second = first; first = similarity; best = candidate.Word; }
            else second = Math.Max(second, similarity);
        }
        return first >= .975f && first - second >= .015f ? best : null;
    }
}
