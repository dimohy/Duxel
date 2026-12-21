namespace Duxel.Speech;

internal enum DraftDecision { Accept, Reject, Confirm, RetryEnd }

// Combine acoustic evidence from the original PCM with the decoder's score.
// Never consult a lexicon or substitute another word at this stage.
internal static class SpeechConfidence
{
    internal static DraftDecision Assess(SpeechResult draft, int samples, SpeechActivity.Evidence evidence)
    {
        const int second = MoonshineTiny.SampleRate;
        // A short final syllable right at the input boundary may lower
        // the mean enough to leave the first draft empty.
        if (!draft.IsUsable())
            return draft.Complete && samples <= 2 * second &&
                draft.MeanLogProbability is >= -.9f and < SpeechResult.MinimumMean
                    ? DraftDecision.RetryEnd : DraftDecision.Reject;

        int letters = 0;
        foreach (char c in draft.Text)
            if (char.IsLetterOrDigit(c)) letters++;

        if (letters <= 3)
        {
            // A brief guess among unvoiced sounds needs stronger evidence
            // than the same reply over a clear vowel.
            float mean = draft.MeanLogProbability;
            if ((evidence.WeakPitch && mean < -.20f) ||
                ((evidence.Uneven || samples > 2 * second) && mean < -.45f))
                return DraftDecision.Reject;
            if (samples > second && mean < (letters == 1 ? -.28f : -.40f))
                return DraftDecision.Confirm;
        }

        // A long sound may yield a single word or a loop of the same word.
        // Check another alignment, allowing actual repetitions to survive.
        int active = evidence.ActiveSamples;
        if (active >= 2 * second && letters * second <= 2 * active)
            return DraftDecision.Confirm;
        return active >= 3 * second / 2 && RepeatedWord(draft.Text)
            ? DraftDecision.Confirm : DraftDecision.Accept;
    }

    private static bool RepeatedWord(ReadOnlySpan<char> text)
    {
        ReadOnlySpan<char> first = default;
        int count = 0;
        while (!text.IsEmpty)
        {
            int i = 0;
            while (i < text.Length && !char.IsLetterOrDigit(text[i])) i++;
            text = text[i..];
            if (text.IsEmpty) break;
            i = 1;
            while (i < text.Length && char.IsLetterOrDigit(text[i])) i++;
            if (count == 0) first = text[..i];
            else if (!first.Equals(text[..i], StringComparison.OrdinalIgnoreCase)) return false;
            count++;
            text = text[i..];
        }
        return count > 1;
    }

    internal static bool SameLetters(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        int i = 0, j = 0;
        while (true)
        {
            while (i < a.Length && !char.IsLetterOrDigit(a[i])) i++;
            while (j < b.Length && !char.IsLetterOrDigit(b[j])) j++;
            if (i == a.Length || j == b.Length) return i == a.Length && j == b.Length;
            if (char.ToLowerInvariant(a[i++]) != char.ToLowerInvariant(b[j++])) return false;
        }
    }
}
