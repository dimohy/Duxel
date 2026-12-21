namespace Duxel.Speech;

// All backends consume the same bounded, fixed-shape command stream. Offsets
// are 32-bit words. Only the duration of the clip varies, never the topology.
// The decoder reuses cross-attention projections and appends one K/V per step.
internal sealed class MoonshinePlan
{
    internal const int Audio = 16, Width = 288, Feed = 1152, Vocabulary = 32000;
    internal const int WeightBytes = 27_500_800, CommandWords = 16, MaxScoreTokens = 20;
    internal enum Op { Multiply, Vector, GroupStats, Normalize, Rotate, Attend, Gate, Embed, Score, Choose }
    internal const int Tanh = 1, Gelu = 2, Add = 4, Append = 8;
    internal readonly int MemoryWords, Limit;
    internal readonly int[] Encoder, Decoder;
    private int _weight, _cursor, _peak;

    internal static void ValidateLength(int samples)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(samples, MoonshineTiny.MinSamples);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(samples, MoonshineTiny.MaxSamples);
    }

    internal static int LengthLimit(int samples, SpeechLanguage language) =>
        Math.Clamp((int)Math.Ceiling(samples * (language == SpeechLanguage.Korean ? 13 : 6.5) /
            MoonshineTiny.SampleRate) + 4, 8, 192);

    internal MoonshinePlan(int samples, SpeechLanguage language, ReadOnlySpan<int> scorePath = default)
    {
        ValidateLength(samples);
        int t1 = (samples - 127) / 64 + 1;
        int t2 = (t1 - 7) / 3 + 1;
        int time = (t2 - 3) / 2 + 1;
        Limit = LengthLimit(samples, language);
        if (!scorePath.IsEmpty)
        {
            // Ten unused command words hold up to twenty 16-bit vocabulary IDs.
            // The normal decoder and the scorer have the same two-float readback.
            if (scorePath.Length > MaxScoreTokens || scorePath.Length > Limit)
                throw new ArgumentOutOfRangeException(nameof(scorePath));
            Limit = scorePath.Length;
        }
        List<int> enc = new(2400), dec = new(2400);

        // Convolution windows are contiguous because the weights were packed
        // time first. The zero 128th tap keeps the first window SIMD aligned.
        int first = Audio + Math.Max((samples + 4) & ~3, t2 * Width * 2);
        _cursor = first;
        Reserve(t1 * Width);
        Matrix(enc, Audio, first, Weight(128, Width), t1, 128, Width, Tanh, 64);
        Emit(enc, Op.GroupStats, 1, 1, first, 0, 0, t1 * Width);
        Normalize(enc, first, first, ReserveWeights(Width * 2), t1, group: true);
        Matrix(enc, first, Audio, Weight(Width * 7, Width * 2), t2, Width * 7, Width * 2, Gelu, Width * 3);
        Matrix(enc, Audio, first, Weight(Width * 6, Width), time, Width * 6, Width, Gelu, Width * 4);

        int state = first;
        _cursor = first + time * Width;
        int norm = Reserve(time * Width);
        int query = Reserve(time * Width), key = Reserve(time * Width), value = Reserve(time * Width);
        int mixed = Reserve(time * Width), ff = Reserve(Math.Max(time, 3) * Feed);
        for (int layer = 0; layer < 6; layer++)
        {
            Normalize(enc, state, norm, ReserveWeights(Width), time);
            Project(enc, norm, query, time);
            Project(enc, norm, key, time);
            Project(enc, norm, value, time);
            Emit(enc, Op.Rotate, time, 1, query, key);
            Attention(enc, query, key, value, mixed, time, time);
            Project(enc, mixed, state, time, Add);
            Normalize(enc, state, norm, ReserveWeights(Width), time);
            Matrix(enc, norm, ff, Weight(Width, Feed), time, Width, Feed, Gelu);
            Matrix(enc, ff, state, Weight(Feed, Width), time, Feed, Width, Add);
        }
        Normalize(enc, state, norm, ReserveWeights(Width), time);

        int embedding = Weight(Width, Vocabulary);
        int scratch = Reserve(Width);
        Emit(dec, Op.Embed, 3, 1, embedding, state, scorePath.IsEmpty ? 0 : 1);
        for (int layer = 0; layer < 6; layer++)
        {
            int historyK = Reserve(Limit * Width), historyV = Reserve(Limit * Width);
            Normalize(dec, state, scratch, ReserveWeights(Width), 1);
            Project(dec, scratch, query, 1);
            Project(dec, scratch, historyK, 1, Append);
            Project(dec, scratch, historyV, 1, Append);
            Emit(dec, Op.Rotate, 1, 1, query, historyK, 1);
            Attention(dec, query, historyK, historyV, mixed, 1, 0);
            Project(dec, mixed, state, 1, Add);

            int crossK = Reserve(time * Width), crossV = Reserve(time * Width);
            Normalize(dec, state, scratch, ReserveWeights(Width), 1);
            Project(dec, scratch, query, 1);
            Project(enc, norm, crossK, time);
            Project(enc, norm, crossV, time);
            Attention(dec, query, crossK, crossV, mixed, 1, time);
            Project(dec, mixed, state, 1, Add);

            Normalize(dec, state, scratch, ReserveWeights(Width), 1);
            Matrix(dec, scratch, ff, Weight(Width, Feed * 2), 1, Width, Feed * 2);
            Emit(dec, Op.Gate, Feed / 128, 1, ff, ff);
            Matrix(dec, ff, state, Weight(Feed, Width), 1, Feed, Width, Add);
        }
        Normalize(dec, state, scratch, ReserveWeights(Width), 1);
        int logits = Reserve(Vocabulary), partial = Reserve(125 * 3);
        Matrix(dec, scratch, logits, embedding, 1, Width, Vocabulary);
        Emit(dec, Op.Score, 125, 1, logits, partial);
        Emit(dec, Op.Choose, 1, 1, partial, scorePath.IsEmpty ? 0 : logits);
        for (int i = 0; i < scorePath.Length; ++i)
        {
            int token = scorePath[i];
            if (token < 2 || token >= Vocabulary) throw new ArgumentOutOfRangeException(nameof(scorePath));
            dec[dec.Count - CommandWords + 6 + i / 2] |= token << (16 * (i & 1));
        }
        if (_weight * 4 != WeightBytes) throw new InvalidOperationException("Unexpected Moonshine weight layout.");
        MemoryWords = _peak;
        Encoder = enc.ToArray();
        Decoder = dec.ToArray();
    }

    private int Reserve(int size)
    {
        int offset = _cursor;
        _cursor += size;
        _peak = Math.Max(_peak, _cursor);
        return offset;
    }

    private int ReserveWeights(int count) { int offset = _weight; _weight += count; return offset; }
    private int Weight(int input, int output) => ReserveWeights(output * (input / 4 + 2));

    private void Project(List<int> list, int from, int to, int rows, int flags = 0) =>
        Matrix(list, from, to, Weight(Width, Width), rows, Width, Width, flags);

    private static void Matrix(List<int> list, int from, int to, int weights, int rows,
        int input, int output, int flags = 0, int stride = 0) =>
        Emit(list, rows == 1 ? Op.Vector : Op.Multiply, output / 16, (rows + 7) / 8,
            from, to, weights, rows, input, output, stride == 0 ? input : stride, flags);

    private static void Normalize(List<int> list, int from, int to, int weights, int rows, bool group = false) =>
        Emit(list, Op.Normalize, rows, 1, from, to, weights, rows, group ? 1 : 0);

    private static void Attention(List<int> list, int q, int k, int v, int output, int rows, int keys) =>
        Emit(list, Op.Attend, 8, rows, q, k, v, output, keys, rows);

    private static void Emit(List<int> list, Op op, int x, int y, int a, int b = 0, int c = 0, int d = 0,
        int e = 0, int f = 0, int g = 0, int h = 0)
    {
        list.AddRange([(int)op, x, y, 0, a, b, c, d, e, f, g, h, 0, 0, 0, 0]);
    }
}
