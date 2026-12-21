using System.Numerics;

namespace Duxel.Speech;

// Look for a changing, pitched part of the utterance. A loud transient can
// open a microphone gate, and even an impulse can get a very confident EOS.
// This check runs on the original PCM, before allocating an inference plan.
internal static class SpeechActivity
{
    private const int Hop = MoonshineTiny.SampleRate / 50; // 20 ms, 50% overlap
    private const int Window = 2 * Hop;
    private const int Decimation = 4;
    private const int Length = Window / Decimation - 2;

    internal static bool HasSpeech(ReadOnlySpan<short> samples) => HasSpeech(samples, out _);

    internal readonly record struct Evidence(int ActiveSamples, bool WeakPitch, bool Uneven);

    internal static bool HasSpeech(ReadOnlySpan<short> samples, out Evidence evidence)
    {
        // Short utterances get two alignments per hop. A single vowel may
        // otherwise fall right across the boundary between two windows.
        evidence = default;
        bool brief = samples.Length <= MoonshineTiny.SampleRate;
        int hop = brief ? Hop / 2 : Hop;
        int windows = (samples.Length - Window) / hop + 1;
        Span<(float Rms, float Mean)> levels = stackalloc (float, float)[MoonshineTiny.MaxSamples / Hop - 1];
        float peak = 0;
        int sum = 0;
        long power = 0;
        foreach (short x in samples[..(Window - hop)]) { sum += x; power += x * x; }
        for (int i = 0; i < windows; i++)
        {
            foreach (short x in samples.Slice(i * hop + Window - hop, hop)) { sum += x; power += x * x; }
            // An offset in a ringing impact can look periodic at every lag.
            // Centre both the level and the pitch estimate on the same window.
            // Subtract in integer precision to retain quiet speech over a bias.
            float rms = MathF.Sqrt(power * Window - (long)sum * sum) / Window;
            levels[i] = (rms, (float)sum / Window);
            peak = MathF.Max(peak, rms);
            foreach (short x in samples.Slice(i * hop, hop)) { sum -= x; power -= x * x; }
        }
        float floor = MathF.Max(4, peak * .03f);
        if (peak <= floor) return false;

        Moments volume = default, colour = default, band = default;
        int previous = 0, run = 0, longest = 0, strong = 0;
        int firstPitch = -1, lastPitch = -1;
        float brightness = 0, periodicity = 0, best = 0, activePower = 0, voicedPower = 0;
        for (int i = 0; i < windows; ++i)
        {
            int lag = 0;
            float similarity = 0;
            var (rms, bias) = levels[i];
            if (rms > floor)
            {
                volume.Add(rms);
                activePower += rms * rms;
                lag = Period(samples.Slice(i * hop, Window), rms, bias, brief, out similarity,
                    out float tilt, out float energy, out float high);
                if (lag != 0)
                {
                    colour.Add(tilt);
                    band.Add(energy);
                    brightness += high;
                    best = MathF.Max(best, similarity);
                    voicedPower += rms * rms;
                }
            }

            // Require adjacent windows with similar fundamental periods.
            // Do not require the unvoiced consonants between vowels to pass.
            if (previous != 0 && lag != 0 && Math.Abs(previous - lag) <= 2 + .07f * Math.Min(previous, lag))
            {
                longest = Math.Max(longest, ++run);
                if (rms >= .15f * peak)
                {
                    if (firstPitch < 0) firstPitch = i;
                    lastPitch = i;
                }
                if (similarity >= .66f)
                {
                    strong++;
                    periodicity += similarity;
                }
            }
            else run = 0;
            previous = lag;
        }

        // Allow short replies, but not a few accidental matches in a long
        // burst of claps. Continuous motors and tones lack syllable contrast.
        if (colour.Count < 5 || longest < 2 || strong == 0 || voicedPower < .20f * activePower) return false;
        float variation = volume.Deviation / volume.Mean;
        if (variation <= .28f) return false;
        float contrast = variation + 1.5f * colour.Deviation;
        int active = volume.Count * hop;
        bool consistent = strong >= 2 && best > .80f && brightness < .43f * colour.Count &&
            (active < 2 * MoonshineTiny.SampleRate
                ? periodicity > .72f * strong && band.Deviation > .012f &&
                    (active < 4 * MoonshineTiny.SampleRate / 5 || contrast > .45f)
                : periodicity > .75f * strong && brightness < (.34f + .5f * colour.Deviation) * colour.Count &&
                    band.Deviation > .025f && contrast > .55f);
        if (!consistent)
        {
            // Reflections weaken the pitch of each vowel. Require stable pitch in
            // well separated, audible windows and changes in both level and timbre.
            if ((lastPitch - firstPitch) * hop < MoonshineTiny.SampleRate / 3 ||
                colour.Count < 8 || best <= .70f || periodicity <= .70f * strong ||
                brightness >= .48f * colour.Count || variation <= .55f ||
                band.Deviation <= .04f || colour.Deviation <= .06f) return false;
        }

        // An isolated clap can be louder than the entire reply. A steady
        // vowel after it matters more than the fraction of voiced power.
        bool vowel = longest >= 4 && best >= .90f && periodicity >= .82f * strong &&
            brightness < .35f * colour.Count;
        bool weakPitch = !consistent || (!vowel && voicedPower < .5f * activePower);
        bool uneven = voicedPower < .4f * activePower ||
            (active >= 4 * MoonshineTiny.SampleRate / 5 &&
                (colour.Count < .28f * volume.Count || colour.Count > .90f * volume.Count));
        evidence = new(active, weakPitch, uneven);
        return true;
    }

    // Estimate pitch at 4 kHz. Use differences for spectral tilt but retain
    // the low harmonics of deeper voices when estimating their period.
    // Normalize each lag over its actual overlap.
    private static int Period(ReadOnlySpan<short> x, float rms, float bias, bool brief, out float similarity,
        out float tilt, out float energy, out float high)
    {
        Span<float> y = stackalloc float[Length];
        Span<float> power = stackalloc float[Length + 1];
        power[0] = 0;
        float prev = 0, older = 0, diff = 0, adjacent = 0, lastDelta = 0, change = 0;
        int last = x[0];
        for (int i = 0; i < Window / Decimation; i++)
        {
            int sum = 0;
            for (int j = 0; j < Decimation; j++)
            {
                int value = x[i * Decimation + j];
                float d = value - last;
                diff += d * d;
                last = value;
                sum += value;
            }
            float mean = (float)sum / Decimation - bias;
            if (i > 0)
            {
                float delta = mean - prev;
                change += delta * delta;
                adjacent += lastDelta * delta;
                lastDelta = delta;
                if (i > 1)
                {
                    float sample = mean - .5f * older;
                    y[i - 2] = sample;
                    power[i - 1] = power[i - 2] + sample * sample;
                }
            }
            older = prev;
            prev = mean;
        }

        similarity = 0;
        float total = power[Length];
        high = MathF.Sqrt(diff / (Window - 1)) / rms;
        energy = MathF.Sqrt(change / (Length + 1)) / rms;
        tilt = change == 0 ? 0 : adjacent / change;
        if (total <= 0 || energy <= (brief ? .19f : .30f) || high >= .94f || tilt >= .945f) return 0;

        // 67–400 Hz. Prefer the first near-maximum over a multiple of
        // the fundamental, so a vowel does not jump octaves between frames.
        const int min = 10, max = 60;
        Span<float> scores = stackalloc float[max + 1];
        for (int lag = min; lag <= max; lag++)
        {
            float denom = power[Length - lag] + (total - power[lag]);
            float score = 2 * Dot(y[..(Length - lag)], y[lag..]) / denom;
            scores[lag] = score;
            similarity = MathF.Max(score, similarity);
        }
        if (similarity < (brief ? .49f : .54f)) return 0;
        for (int lag = min; lag <= max; lag++)
            if (scores[lag] >= similarity - .06f) return lag;
        return 0;
    }

    private static float Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        int i = 0;
        float sum = 0;
        if (Vector.IsHardwareAccelerated)
        {
            var v = Vector<float>.Zero;
            for (; i <= a.Length - Vector<float>.Count; i += Vector<float>.Count)
                v += new Vector<float>(a[i..]) * new Vector<float>(b[i..]);
            sum = Vector.Sum(v);
        }
        for (; i < a.Length; ++i) sum += a[i] * b[i];
        return sum;
    }

    private struct Moments
    {
        public int Count;
        public float Mean;
        private float _varianceSum;
        public readonly float Deviation => MathF.Sqrt(_varianceSum / Count);
        public void Add(float value)
        {
            float delta = value - Mean;
            Mean += delta / ++Count;
            _varianceSum += delta * (value - Mean);
        }
    }
}
