using System.Text;

namespace Duxel.Speech;

// Token IDs 3..258 encode individual UTF-8 bytes. Accumulate those together
// with ordinary pieces before decoding so split Hangul syllables survive.
internal sealed class SpeechVocabulary
{
    private readonly byte[] _text;
    private readonly int[] _offsets = new int[MoonshinePlan.Vocabulary + 1];
    private KoreanReading? _reading;
    internal KoreanReading Reading => _reading ??= new(this);

    internal int Single(char symbol)
    {
        Span<byte> utf8 = stackalloc byte[3];
        int size = new Rune(symbol).EncodeToUtf8(utf8);
        for (int id = 259; id < MoonshinePlan.Vocabulary; ++id)
            if (_offsets[id + 1] - _offsets[id] == size + 1 &&
                _text.AsSpan(_offsets[id], size).SequenceEqual(utf8[..size])) return id;
        return -1;
    }

    internal SpeechVocabulary(ReadOnlySpan<byte> data)
    {
        if (data.Length != MoonshineTiny.VocabularyBytes) throw new InvalidDataException("Invalid vocabulary size.");
        _text = data.ToArray();
        int index = 1;
        for (int i = 0; i < data.Length; ++i)
            if (data[i] == 0 && index < _offsets.Length) _offsets[index++] = i + 1;
        if (index != MoonshinePlan.Vocabulary) throw new InvalidDataException("Invalid vocabulary.");
        _offsets[index] = _text.Length + 1;
    }

    internal SpeechResult Decode(ReadOnlySpan<float> pairs, bool filter = false)
    {
        if (pairs.Length is 0 or > 384 || (pairs.Length & 1) != 0) throw new InvalidDataException("Invalid speech result.");
        using var stream = new MemoryStream(256);
        float probability = 0;
        bool done = false;
        int count = 0, weak = 0;
        for (int i = 0; i < pairs.Length; i += 2)
        {
            int id = (int)pairs[i];
            if (id != pairs[i] || id < 0 || id >= MoonshinePlan.Vocabulary || !float.IsFinite(pairs[i+1]))
                throw new InvalidDataException("Invalid speech token.");
            if (id == 2) { done = true; break; }
            if (id < 3) continue;
            if (id < 259) stream.WriteByte((byte)(id - 3));
            else stream.Write(_text.AsSpan(_offsets[id], _offsets[id+1] - _offsets[id] - 1));
            probability += pairs[i+1];
            if (pairs[i+1] < -1.6f) weak++;
            count++;
        }
        // A mean alone can hide a string of guesses among near-certain
        // continuations. Allow an isolated uncertain piece (including UTF-8
        // bytes), but not repeated low scores on more than a fifth of tokens.
        float mean = count == 0 ? float.NegativeInfinity : probability / count;
        if (filter && (mean < SpeechResult.MinimumMean || mean > 0 || (weak > 1 && weak * 5 > count)))
            return new(string.Empty, mean, done);
        string text = Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length).Trim();
        // Some packs transcribe nonverbal sounds with a braced annotation.
        // Do not pass these through as words or let a lexicon rename them.
        if (filter && text.Contains('{') && text.Contains('}')) text = string.Empty;
        return new(text, mean, done);
    }
}
