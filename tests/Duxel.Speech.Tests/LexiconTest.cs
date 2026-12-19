using System.Diagnostics;
using Duxel.Speech;

internal static class LexiconTest
{
    internal static void Run()
    {
        SpeechTerm target = new("가나다", ["가나따"], true);
        string[] inputs =
        [
            "가나따에서 만나요. 가나타가 맞아요!", "가나타에 왔어요.", "가나다에서 친구랑 같이 놀자.",
            "가나타였다 가나따였다 나가나따 가나다라", "가나타! 가나타로 가요. 가나다도 가나따도!", "Can you hear me?"
        ];
        string[] expected =
        [
            "가나다에서 만나요. 가나다가 맞아요!", "가나다에 왔어요.", "가나다에서 친구랑 같이 놀자.",
            "가나타였다 가나따였다 나가나따 가나다라", "가나다! 가나다로 가요. 가나다도 가나다도!", "Can you hear me?"
        ];
        var tied = new SpeechLexicon([new("가나다", [], true), new("가나따", [], true)]);
        if (tied.Correct("가나타") != "가나타") throw new Exception("ambiguous sound");
        foreach (int size in new[] { 1, 10000, 100000 })
        {
            var lexicon = new SpeechLexicon(Enumerable.Range(1, size - 1).Select(n =>
                new SpeechTerm($"연{(char)('가' + n / 1000)}{(char)('가' + n % 1000)}어", [], true)).Prepend(target));
            for (int i = 0; i < inputs.Length; ++i)
                if (lexicon.Correct(inputs[i]) != expected[i]) throw new Exception($"correction {i}");
            string test = string.Concat(inputs);
            for (int i = 0; i < 100; i++) _ = lexicon.Correct(test);
            var times = new double[3000];
            for (int i = 0; i < times.Length; ++i)
            {
                long start = Stopwatch.GetTimestamp();
                string result = lexicon.Correct(test);
                times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                GC.KeepAlive(result);
            }
            Array.Sort(times);
            Console.WriteLine($"{size} terms, {test.Length} characters, 3000 trials. p50 {times[1500]:F5} ms, p95 {times[2850]:F5} ms, p99 {times[2970]:F5} ms");
        }
    }
}
