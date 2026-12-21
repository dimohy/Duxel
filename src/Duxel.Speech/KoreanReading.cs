using System.Text;

namespace Duxel.Speech;

// A second, constrained hypothesis for reciting the basic consonants with
// the same vowel. Compare each prefix with the audio again. Never infer the
// reading from a particular misheard phrase, a dictionary or a prompt.
internal sealed class KoreanReading
{
    private const string Order = "가나다라마바사아자차카타파하";
    private readonly int[] _path;
    private readonly int[] _ends = new int[Order.Length];

    internal KoreanReading(SpeechVocabulary vocabulary)
    {
        List<int> path = [vocabulary.Single(' ')];
        Span<byte> utf8 = stackalloc byte[3];
        for (int i = 0; i < Order.Length; i++)
        {
            int id = vocabulary.Single(Order[i]);
            if (id >= 0) path.Add(id);
            else
            {
                // Some syllables are three byte pieces in the pinned pack.
                new Rune(Order[i]).EncodeToUtf8(utf8);
                foreach (byte piece in utf8) path.Add(3 + piece);
            }
            _ends[i] = path.Count;
        }
        path.Add(2);
        if (path[0] < 0 || path.Count > 20) throw new InvalidDataException("Unexpected Korean vocabulary.");
        _path = path.ToArray();
    }

    internal static string? Candidate(SpeechResult draft)
    {
        if (!draft.IsUsable() || draft.Text.Length > 40) return null;
        Span<char> text = stackalloc char[Order.Length + 1];
        int length = 0, aligned = 0, vowels = 0;
        foreach (char c in draft.Text)
        {
            if (char.IsWhiteSpace(c) || char.IsPunctuation(c)) continue;
            if (c is < '가' or > '힣' || length == text.Length) return null;
            if (length < Order.Length && c == Order[length]) aligned++;
            if (length < 5 && (c - '가') / 28 % 21 == 0) vowels++;
            text[length++] = c;
        }
        if (length < 4 || vowels < 2 || (aligned < 3 && text[0] != Order[0] && text[1] != Order[1])) return null;
        if (aligned == length) return null;
        return new string(text[..length]);
    }

    // Include the next step so the model can reject a truncated reading.
    internal ReadOnlySpan<int> Path(int length) => _path.AsSpan(0, _ends[Math.Min(length, Order.Length - 1)] + 1);

    internal SpeechResult Match(string draft, ReadOnlySpan<float> scores, SpeechResult original)
    {
        if (scores.Length != 2 * Path(draft.Length).Length || scores[1] < -1 || !ValidScores(scores))
            return original;
        float total = 0, conditioned = 0;
        int supported = 0, token = 1;
        for (int index = 0; index < Order.Length && _ends[index] * 2 < scores.Length; index++)
        {
            float weakest = 0;
            for (; token < _ends[index]; ++token)
            {
                float end = scores[2 * token], next = scores[2 * token + 1];
                if (end > -2) return original;
                weakest = MathF.Min(weakest, next);
                // Under the ordered grammar a step can advance or stop. Keep
                // the absolute evidence checks below independent of this ratio.
                conditioned -= MathF.Log(1 + MathF.Exp(end - next));
            }
            if (weakest < (index == 0 ? -5.6f : -4f)) return original;
            if (index > 1 && index < draft.Length && weakest < -1 &&
                Order.AsSpan(0, index - 1).Contains(draft[index])) return original;
            total += weakest;
            if (weakest > -.9f) supported++;

            int count = index + 1;
            float stop = scores[2 * token], more = scores[2 * token + 1];
            if (stop < -1) continue;
            if (count < 4 ||
                Math.Abs(count - draft.Length) > 2 || supported * 2 + 1 < count ||
                total < -1.9f * count || weakest < -1.45f ||
                (count < Order.Length && more > stop - 1.5f)) return original;
            // A repeated vowel can merge with the preceding syllable. Protect
            // explicit endings and demand a matching end on short fragments.
            if ((count + 1 < draft.Length && NeedsCheck(count, scores)) ||
                (count < draft.Length && draft[^1] == Order[index]) ||
                (count > draft.Length && Order.Contains(draft[^1]) && draft[^1] != Order[index]) ||
                (count < Order.Length / 2 && (count != draft.Length || draft[^1] != Order[index]))) return original;
            var result = new SpeechResult(Order[..count], (conditioned + stop) / token, true);
            return result.IsUsable() ? result : original;
        }
        return original;
    }

    private static bool ValidScores(ReadOnlySpan<float> scores)
    {
        foreach (float score in scores)
            if (!float.IsFinite(score) || score > 0) return false;
        return true;
    }

    // A fricative followed by a long vowel may include another syllable.
    // A single EOS score must not shorten that sound into an earlier stop.
    internal static bool HasLongTail(ReadOnlySpan<short> samples, string reading)
    {
        if (reading[^1] != '사') return false;
        const int width = MoonshineTiny.SampleRate / 100;
        int frames = samples.Length / width;
        Span<float> powers = stackalloc float[MoonshineTiny.MaxSamples / width];
        float peak = 0;
        for (int i = 0; i < frames; i++)
        {
            long sum = 0;
            foreach (short value in samples.Slice(i * width, width)) sum += value * value;
            powers[i] = sum;
            peak = Math.Max(peak, sum);
        }
        int start = 0, end = frames - 1;
        while (start < end && powers[start] < peak * .007f) start++;
        while (start < end && powers[end] < peak * .007f) end--;
        for (int i = end - 6; i >= start; i--)
        {
            if (powers[i] < peak * .0016f) continue;
            var frame = samples.Slice(i * width, width);
            long change = 0;
            for (int j = 1; j < width; ++j)
            {
                int diff = frame[j] - frame[j - 1];
                change += (long)diff * diff;
            }
            if (change > .82f * powers[i])
                return (end - i) * reading.Length > 1.5f * (end - start);
        }
        return false;
    }

    internal bool NeedsCheck(int length, ReadOnlySpan<float> scores)
    {
        for (int i = _ends[0]; i < _ends[length - 1]; i++)
            if (scores[2 * i + 1] < -3) return true;
        return false;
    }

    internal bool Corroborates(int length, ReadOnlySpan<float> first, ReadOnlySpan<float> second)
    {
        int end = _ends[length - 1];
        if (second.Length != first.Length || !ValidScores(second) || second[2 * end] < -1.5f) return false;
        for (int i = _ends[0]; i < end; i++)
        {
            int j = i * 2;
            if (second[j] > -1.5f || MathF.Max(first[j + 1], second[j + 1]) < -3) return false;
        }
        return true;
    }
}
