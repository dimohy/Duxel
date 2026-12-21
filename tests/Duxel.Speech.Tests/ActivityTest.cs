using System.Diagnostics;
using System.Text;
using Duxel.Speech;

internal static class ActivityTest
{
    internal static void Run()
    {
        static void Expect(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
        }
        foreach (int length in new[] { MoonshineTiny.MinSamples, 16000, MoonshineTiny.MaxSamples })
        {
            short[] pcm = new short[length];
            Expect(!SpeechActivity.HasSpeech(pcm), "Silence passed");
            Array.Fill(pcm, short.MinValue);
            Expect(!SpeechActivity.HasSpeech(pcm), "DC passed");
            var random = new Random(775);
            for (int i = 0; i < length; i++)
                pcm[i] = (short)random.Next(short.MinValue, short.MaxValue + 1);
            Expect(!SpeechActivity.HasSpeech(pcm), "White noise passed");
            for (int i = 0; i < length; i++)
                pcm[i] = (short)(pcm[i] * Math.Exp(-(i % 2720) / 260.0));
            Expect(!SpeechActivity.HasSpeech(pcm), "Decaying noise bursts passed");
            for (int i = 0; i < length; i++)
                pcm[i] = (short)(31000 * Math.Sin(i * .088));
            Expect(!SpeechActivity.HasSpeech(pcm), "Steady tone passed");
            Array.Clear(pcm);
            for (int i = 0; i < length; i += 3000) pcm[i] = short.MaxValue;
            Expect(!SpeechActivity.HasSpeech(pcm), "Impulses passed");
        }

        // A decaying offset can dominate the autocorrelation of an impact.
        // The fluctuations around that offset are noise, not a pitched vowel.
        var impact = new short[10240];
        var noise = new Random(381);
        for (int i = 0; i < 4000; ++i)
            impact[i + 2400] = (short)((10000 + noise.Next(-5000, 5001)) * Math.Exp(-i / 1600d));
        Expect(!SpeechActivity.HasSpeech(impact), "Biased impact passed");

        // A short reply is legitimate. Only demand stronger evidence when
        // there is little periodicity or the transcript looks like a loop.
        {
            const int second = MoonshineTiny.SampleRate;
            var brief = new SpeechActivity.Evidence(10240, false, true);
            var faint = brief with { WeakPitch = true };
            var sustained = new SpeechActivity.Evidence(2 * second, false, false);
            var reply = new SpeechResult("네.", -.301f, true);
            Expect(SpeechConfidence.Assess(reply, second, brief) == DraftDecision.Accept &&
                SpeechConfidence.Assess(reply, second, faint) == DraftDecision.Reject,
                "Weakly pitched impact and voiced reply scored alike");
            Expect(SpeechConfidence.Assess(reply with { MeanLogProbability = -.1f }, second, faint) == DraftDecision.Accept &&
                SpeechConfidence.Assess(new("Yes!", -.16f, true), second, brief) == DraftDecision.Accept,
                "Confident short reply rejected");
            Expect(SpeechConfidence.Assess(reply, 2 * second, brief) == DraftDecision.Confirm &&
                SpeechConfidence.Assess(new("Okay.", -.12f, true), 3 * second, sustained) == DraftDecision.Confirm,
                "Sparse draft accepted without confirmation");
            Expect(SpeechConfidence.Assess(new("Yes, yes!", -.1f, true), 3 * second, sustained) == DraftDecision.Confirm &&
                SpeechConfidence.Assess(new("안녕, 안녕.", -.1f, true), 2 * second, sustained) == DraftDecision.Confirm &&
                SpeechConfidence.Assess(new("Yes, please.", -.1f, true), 2 * second, sustained) == DraftDecision.Accept &&
                SpeechConfidence.Assess(new("가가가", -.15f, true), second, brief) == DraftDecision.Accept,
                "Repeated word check ignored boundaries");
            Expect(SpeechConfidence.SameLetters("네, 네!", "네네") && SpeechConfidence.SameLetters("Yes. 2", "y es2") &&
                !SpeechConfidence.SameLetters("네, 네!", "네") && !SpeechConfidence.SameLetters("No.", "Now") &&
                !SpeechConfidence.SameLetters("네.", "예.") && !SpeechConfidence.SameLetters("42", "43"),
                "Confirmation changed letters or digits");
            Expect(SpeechConfidence.Assess(new("", -.75f, true), second, brief) == DraftDecision.RetryEnd &&
                SpeechConfidence.Assess(new("", -.75f, true), 3 * second, brief) == DraftDecision.Reject &&
                SpeechConfidence.Assess(new("네", -.75f, false), second, brief) == DraftDecision.Reject &&
                SpeechConfidence.Assess(new("...", -.1f, true), second, brief) == DraftDecision.Reject &&
                SpeechConfidence.Assess(default, second, brief) == DraftDecision.Reject,
                "Unusable draft accepted or retried outside the boundary");
        }

        // A harmonic source with changing pitch, vowel colour and level.
        short[] voice = new short[16000];
        double phase = 0;
        for (int i = 0; i < voice.Length; i++)
        {
            double t = (double)i / MoonshineTiny.SampleRate;
            double envelope = Math.Pow(Math.Sin(3 * Math.PI * t), 2);
            phase += 2 * Math.PI * (157 + 33 * Math.Sin(10 * t)) / MoonshineTiny.SampleRate;
            double sound = Math.Sin(phase) + .6 * Math.Sin(3 * phase) + envelope * Math.Sin(5 * phase);
            voice[i] = (short)(sound * envelope * 7500);
        }
        Expect(SpeechActivity.HasSpeech(voice), "Voiced syllables rejected");
        Expect(SpeechActivity.HasSpeech(voice.AsSpan(0, 4000)), "Short reply rejected");
        for (int i = 0; i < voice.Length; ++i) voice[i] /= 20;
        Expect(SpeechActivity.HasSpeech(voice), "Quiet speech rejected");
        foreach (int bias in new[] { -22000, 22000 })
        {
            var shifted = Array.ConvertAll(voice, x => (short)(x + bias));
            Expect(SpeechActivity.HasSpeech(shifted), "DC offset masked quiet speech");
            Expect(SpeechActivity.HasSpeech(shifted.AsSpan(0, 4000)), "DC offset masked a short reply");
        }
        voice[0] = short.MaxValue;
        Expect(SpeechActivity.HasSpeech(voice), "A tap masked the following speech");

        Expect(!default(SpeechResult).IsUsable(), "Default result accepted");
        Expect(!new SpeechResult("네", float.NaN, true).IsUsable(), "NaN passed");
        Expect(!new SpeechResult("네", -.01f, false).IsUsable(), "Incomplete text passed");
        Expect(!new SpeechResult("!", -.01f, true).IsUsable(), "Punctuation passed");
        Expect(!new SpeechResult("x\uFFFD", -.01f, true).IsUsable(), "Invalid UTF-8 passed");
        Expect(new SpeechResult("네", -.19f, true).IsUsable(), "Valid short text rejected");
        Expect(KoreanReading.Candidate(new("오늘은 날씨가 좋아요", -.1f, true)) == null, "Ordinary words treated as an alphabet");
        Expect(KoreanReading.Candidate(new("가 나 ABC", -.08f, true)) == null, "Mixed text accepted");
        Expect(KoreanReading.Candidate(new("가 나 다 라 마 바 사", -.08f, true)) == null, "Correct text reconsidered");
        CheckReading();

        // Simulate a vocabulary with byte fallback. Validate the decoder
        // independently of a model download or GPU.
        var bytes = new byte[MoonshineTiny.VocabularyBytes];
        Array.Fill(bytes, (byte)'x', MoonshinePlan.Vocabulary - 1, bytes.Length - MoonshinePlan.Vocabulary + 1);
        var vocabulary = new SpeechVocabulary(bytes);
        var items = Encoding.UTF8.GetBytes("가").SelectMany(x => new[] { x + 3f, -.12f }).Append(2f).Append(0f).ToArray();
        Expect(vocabulary.Decode(items, filter: true) is { Complete: true, Text: "가" }, "Split Korean bytes lost");
        items[1] = -3;
        Expect(vocabulary.Decode(items, filter: true).Text.Length == 0, "Low mean passed");
        var tag = "{laughing}".SelectMany(c => new[] { c + 3f, -.01f }).Append(2f).Append(0f).ToArray();
        Expect(vocabulary.Decode(tag, filter: true).Text.Length == 0, "Nonverbal tag passed");
        float[] guesses = [68,-1.7f, 69,-1.7f, 70,0, 71,0, 72,0, 73,0, 74,0, 75,0, 2,0];
        Expect(vocabulary.Decode(guesses).MeanLogProbability > SpeechResult.MinimumMean &&
            vocabulary.Decode(guesses, filter: true).Text.Length == 0, "Weak tokens hidden by average");
        var path = new MoonshinePlan(32000, SpeechLanguage.Korean, [111, 222, 2]);
        Expect(path.Limit == 3 && path.Decoder[^10] == (111 | 222 << 16) && path.Decoder[^9] == 2,
            "Incorrect score path packing");
        try
        {
            _ = new MoonshinePlan(32000, SpeechLanguage.Korean, [MoonshinePlan.Vocabulary]);
            throw new Exception("Invalid score token");
        }
        catch (ArgumentOutOfRangeException) { }

        for (int i = 0; i < 32; ++i) SpeechActivity.HasSpeech(voice);
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < 256; ++i) Expect(SpeechActivity.HasSpeech(voice), "Unstable decision");
        long bytesUsed = GC.GetAllocatedBytesForCurrentThread() - allocated;
        double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Expect(bytesUsed == 0, $"Signal check allocated {bytesUsed} bytes");
        Console.WriteLine($"PASS activity, token confidence and scoring. 1s PCM {elapsed / 256:F3} ms, {bytesUsed} B.");

        static void CheckReading()
        {
            // A minimal vocabulary with the same byte fallback for 카 and 파.
            var data = new byte[MoonshineTiny.VocabularyBytes];
            int size = Encoding.UTF8.GetBytes(" \0가\0나\0다\0라\0마\0바\0사\0아\0자\0차\0타\0하\0", data.AsSpan(259));
            data.AsSpan(size + MoonshinePlan.Vocabulary - 1 - 13).Fill((byte)'x');
            var reading = new SpeechVocabulary(data).Reading;
            Expect(reading.Path(14).Length == 20, "Byte fallback path length");
            var draft = new SpeechResult("가나더라마봐서", -.28f, true);
            var text = KoreanReading.Candidate(draft)!;
            float[] scores = Enumerable.Repeat(new[] { -8f, -.2f }, reading.Path(text.Length).Length)
                .SelectMany(pair => pair).ToArray();
            scores[16] = -.1f;
            scores[17] = -6;
            Expect(reading.Match(text, scores, draft).Text == "가나다라마바사", "Supported reading missed");
            var paused = new SpeechResult("가나 다 라마 파사", -.21f, true);
            string letters = KoreanReading.Candidate(paused)!;
            var spaced = reading.WithSpaces(paused.Text, letters, 13)!;
            Expect(spaced.Path(letters.Length).Length == 13 && reading.WithSpaces(paused.Text, letters, 12) == null,
                "Spaced path ignored the token budget");
            Expect(reading.WithSpaces("가나다라마가자", "가나다라마가자", 20) == null &&
                reading.WithSpaces("가 나 다 라 마 바 자", "가나다라마바자", 20) == null,
                "Invented a pause or ignored a different ending");
            var evidence = scores[..6].Concat(new float[] { -8, -.1f }).Concat(scores[6..8])
                .Concat(new float[] { -8, -.2f }).Concat(scores[8..12])
                .Concat(new float[] { -8, -.3f }).Concat(scores[12..]).ToArray();
            Expect(spaced.Match(letters, evidence, paused).Text == "가나다라마바사", "Supported pauses missed");
            evidence[7] = -2;
            Expect(spaced.Match(letters, evidence, paused) == paused, "Unsupported pause accepted");
            var weak = (float[])scores.Clone();
            for (int i = 3; i <= 13; i += 2) weak[i] = -1.5f;
            Expect(reading.Match(text, weak, draft, out bool provisional) != draft && provisional &&
                reading.Match(text, weak, draft) == draft, "Borderline path used without confirmation");
            var repeated = new SpeechResult("가나다라마가사", -.17f, true);
            weak[13] = -2;
            Expect(reading.Match(repeated.Text, weak, repeated, out _) == repeated, "Explicit repeated syllable replaced");
            short[] tail = new short[16000];
            Array.Fill(tail, (short)800);
            for (int i = 9600; i < 9760; i += 2) tail[i] = -800;
            Expect(!KoreanReading.FitsAudio(tail, "가나다라마바사", false), "Additional vowel was shortened");
            for (int i = 13600; i < 13760; i += 2) tail[i] = -800;
            Expect(KoreanReading.FitsAudio(tail, "가나다라마바사", false), "Normal final syllable rejected");
            Expect(!KoreanReading.FitsAudio(tail, "가나다라마바사", true), "Weak first consonant without a release accepted");
            for (int i = 0; i < 160; i++) tail[i] = (short)((i & 1) == 0 ? 80 : -80);
            Expect(KoreanReading.FitsAudio(tail, "가나다라마바사", true), "Early release energy missed");
            scores[11] = -3.4f;
            Expect(reading.NeedsCheck(7, scores) && !reading.Corroborates(7, scores, scores),
                "Repeated guesses accepted");
            var longer = new SpeechResult("가나다라아마와봐서", -.2f, true);
            var extra = scores.Concat(new float[] { -.1f, -7, -.1f, -7 }).ToArray();
            Expect(reading.Match(longer.Text, extra, longer) == longer, "Ambiguous ending shortened");
            scores[11] = -5;
            Expect(reading.Match(text, scores, draft) == draft, "Contradictory syllable accepted");
            scores[11] = -.2f;
            scores[16] = float.NaN;
            Expect(reading.Match(text, scores, draft) == draft && !reading.Corroborates(7, scores, scores),
                "Invalid termination accepted");
        }
    }
}
