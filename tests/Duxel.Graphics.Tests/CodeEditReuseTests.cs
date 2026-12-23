using Duxel.Core;

/// <summary>Compares every incrementally updated code structure with one built from the edited text alone.</summary>
internal static class CodeEditReuseTests
{
    private static readonly string[] Fragments =
    [
        "a", " ", "\n", "\r\n", "\"", "\"\"\"", "$\"", "$$\"\"\"", "{", "}", "{{", "@", "$", "/*", "*/", "//", "#if", "\\", "\\u00", "'", "(", "  (",
        "가", "한글 ", "e\u0301", "\U0001F600", "\\\U0001F600", "var x = 10;\n", "?", ":", "|\n  ", "key: value\n", "- ", "\t"
    ];
    private const string Seed = "public int Compute(string source, int index) // note\n{\n"
        + "    var value = $\"line {index:0.0} 한글 \\n\" + source[index + 1];\n"
        + "    /* block\n       comment */ if (value == null) return 0;\n"
        + "    var raw = $$\"\"\"\n        {{value}} { literal }\n        \"\"\";\n"
        + "    return Math.Max(value.Length, 0x1F) * 2;\n}\n\n";

    internal static void Run(Action<bool, string> check)
    {
        foreach (var language in Enum.GetValues<UiCodeLanguage>())
            VerifyDocument(check, language);
        VerifyBoundaries(check);
        VerifyLayouts(check);
    }

    private static string Edit(Random random, string text)
    {
        var start = random.Next(text.Length + 1);
        var length = random.Next(4) == 0 ? Math.Min(random.Next(30), text.Length - start) : 0;
        var inserted = random.Next(5) == 0 && length > 0 ? "" : Fragments[random.Next(Fragments.Length)];
        var edited = string.Concat(text.AsSpan(0, start), inserted, text.AsSpan(start + length));
        // Editors keep valid UTF-16, so an edit never leaves half of a surrogate pair.
        return new string(edited.Where((c, i) => !char.IsSurrogate(c)
            || char.IsHighSurrogate(c) && i + 1 < edited.Length && char.IsLowSurrogate(edited[i + 1])
            || char.IsLowSurrogate(c) && i > 0 && char.IsHighSurrogate(edited[i - 1])).ToArray());
    }

    private static void VerifyDocument(Action<bool, string> check, UiCodeLanguage language)
    {
        var random = new Random(20261223);
        var document = new UiCodeDocument(language);
        var text = string.Concat(Enumerable.Repeat(Seed, 4));
        var failure = "";
        for (var step = 0; step < 4000 && failure.Length == 0; step++)
        {
            document.Prepare(text, -1);
            var fresh = new UiCodeDocument(language);
            fresh.Prepare(text, -1);
            var (actual, expected) = (document.Projection, fresh.Projection);
            if (!document.Runs.SequenceEqual(fresh.Runs) || actual.Text != text || !actual.Runs.AsSpan().SequenceEqual(expected.Runs)
                || !actual.SourceToDisplay.AsSpan().SequenceEqual(expected.SourceToDisplay))
                failure = $" at step {step}";
            // Reload now and then so that syntax damage from many edits does not hide the ordinary paths.
            text = step % 60 == 59 ? string.Concat(Enumerable.Repeat(Seed, 1 + random.Next(5))) : Edit(random, text);
        }
        check(failure.Length == 0, $"edited {language} code has the same tokens and projection as newly parsed code{failure}");
    }

    private static void VerifyBoundaries(Action<bool, string> check)
    {
        var random = new Random(7);
        foreach (var separate in new[] { false, true })
        {
            var text = Seed;
            string? previous = null;
            int[] boundaries = [];
            var same = true;
            for (var step = 0; step < 4000 && same; step++)
            {
                boundaries = UiTextDisplayProjection.SourceBoundaries(text, separate, previous, boundaries);
                int[] expected = [.. UiTextDisplayProjection.SourceElementStarts(text, separate), text.Length];
                same = boundaries.AsSpan().SequenceEqual(expected);
                previous = text;
                text = step % 80 == 79 ? Seed : Edit(random, text);
            }
            check(same, $"edited text keeps the grapheme boundaries of a full scan with separate CR LF set to {separate}");
        }
    }

    private static void VerifyLayouts(Action<bool, string> check)
    {
        var backend = Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance;
        var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var random = new Random(11);
        var document = new UiCodeDocument();
        var layouts = new UiCodeParagraphLayouts();
        var text = string.Concat(Enumerable.Repeat(Seed, 2));
        var same = true;
        PlatformTextParagraphLayout? previous = null;
        PlatformTextParagraphCaret[] previousCarets = [];
        PlatformTextParagraphGlyph[][] previousGlyphs = [];
        for (var step = 0; step < 160 && same; step++)
        {
            // The edited line keeps its text elements whole, and tabs are outside this test font.
            text = text.Replace("\r", "").Replace("\t", " ").Replace("\U0001F600", "").Replace("\u0301", "");
            document.Prepare(text, -1);
            var styles = document.Projection.Runs.Select(run => new PlatformTextParagraphStyle(run.Start, run.Length,
                Path.Combine(fonts, run.Style.CodeScript ? "malgun.ttf" : "consola.ttf"), Path.Combine(fonts, "malgun.ttf"), 14)
            { PaintGroup = UiStyledTextPalette.ForegroundGroup(run.Style) }).ToArray();
            if (styles.Length == 0)
                styles = [new(0, 0, Path.Combine(fonts, "consola.ttf"), null, 14)];
            var width = step % 3 == 0 ? float.PositiveInfinity : 180;
            var actual = layouts.Prepare(backend, text, styles, width, false, default);
            var expected = new UiCodeParagraphLayouts().Prepare(backend, text, styles, width, false, default);
            same = Equal(actual, expected)
                // An earlier snapshot must not change when its lines move in a later one.
                && (previous is null || previous.Carets.Span.SequenceEqual(previousCarets)
                    && previous.Runs.ToArray().Zip(previousGlyphs).All(pair => pair.First.Glyphs.Span.SequenceEqual(pair.Second)));
            previous = actual;
            previousCarets = actual.Carets.ToArray();
            previousGlyphs = actual.Runs.ToArray().Select(run => run.Glyphs.ToArray()).ToArray();
            text = Edit(random, text);
        }
        check(same, "edited code layouts match new layouts and leave earlier snapshots unchanged");
    }

    private static bool Equal(PlatformTextParagraphLayout actual, PlatformTextParagraphLayout expected)
    {
        if (actual.Width != expected.Width || actual.Height != expected.Height || actual.Runs.Length != expected.Runs.Length
            || actual.Lines.Length != expected.Lines.Length || !actual.Carets.Span.SequenceEqual(expected.Carets.Span))
            return false;
        for (var line = 0; line < actual.Lines.Length; line++)
        {
            var (a, b) = (actual.Lines.Span[line], expected.Lines.Span[line]);
            if (a with { Geometry = b.Geometry } != b)
                return false;
        }
        for (var run = 0; run < actual.Runs.Length; run++)
        {
            var (a, b) = (actual.Runs.Span[run], expected.Runs.Span[run]);
            // Read the cheap values first, before the glyph array exists.
            if (a.GlyphCount != b.Glyphs.Length || a.FirstSourcePosition != b.Glyphs.Span[0].SourcePosition || a.StyleIndex != b.StyleIndex
                || a.Origin != b.Origin || !a.Glyphs.Span.SequenceEqual(b.Glyphs.Span) || !a.RasterEquals(b))
                return false;
        }
        return true;
    }
}
