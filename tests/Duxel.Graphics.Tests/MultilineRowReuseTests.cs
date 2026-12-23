using Duxel.Core;

/// <summary>Compares wrapped rows that an edit kept with rows measured from the edited text alone.</summary>
internal static class MultilineRowReuseTests
{
    private static readonly string[] Fragments =
    [
        "a", " ", "  ", "\n", "\r\n", "\r", "가", "한글 ", "e\u0301", "\u0301", "office", "AV", "-", "word ", "\n\n",
        "longwordlongwordlongwordlongwordlongword", "To be "
    ];
    private const string Seed = "The quick brown fox jumps over the lazy dog. 한글 문장은 자연스럽게 다음 줄로 넘어갑니다.\n"
        + "AVATAR office fi To. e\u0301 end\r\n\nLast paragraph without a break that wraps more than once in a narrow field ";

    internal static void Run(Action<bool, string> check)
    {
        foreach (var directText in new[] { true, false })
            foreach (var wrap in new[] { true, false })
                Verify(check, directText, wrap);
        VerifyFontChanges(check);
    }

    // PushFont and a missing-glyph observer leave the layout measurement key unchanged.
    private static void VerifyFontChanges(Action<bool, string> check)
    {
        static UiFontAtlas Atlas(float advance) => new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255],
            "abcdehnortwx ".ToDictionary(character => (int)character, _ => new UiGlyphInfo(advance, 0, 0, 1, 1, new(0, 0, 1, 1))),
            new Dictionary<uint, float>(), 14, 0, 0, -1);
        using var context = new UiContext(Atlas(6), new(1), new(2));
        context.SetDirectTextEnabled(false);
        var wide = Atlas(12);
        var lines = new UiVisualTextLines();
        var missing = 0;
        string? difference = null;
        void Frame(string text, UiFontAtlas? font, UiTextSettings settings)
        {
            context.NewFrame(new(1f / 60, new(320, 240), new(1, 1)),
                new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default), new(0, 0, 320, 240), settings);
            context.Render(new Screen(ui =>
            {
                if (font is not null)
                    ui.PushFont(font);
                lines.Prepare(ui, text, 100, 200, 18, 0);
                var measured = missing;
                var expected = new UiVisualTextLines();
                expected.Prepare(ui, text, 100, 200, 18, 0);
                difference ??= Difference(ui, lines, expected, text);
                if (measured != missing - measured)
                    difference ??= $"{measured} missing glyphs reported, expected {missing - measured}";
                missing = 0;
                if (font is not null)
                    ui.PopFont();
            }));
            using var drawing = context.GetDrawData();
        }
        Frame("one two three\nabc", null, UiTextSettings.Default);
        Frame("one two three\nabcd", wide, UiTextSettings.Default);
        check(difference is null, $"an edit after a font change measures every row{difference}");
        difference = null;
        Frame("가나\nabc", null, UiTextSettings.Default);
        Frame("가나\nabcx", null, UiTextSettings.Default with { MissingGlyphObserver = _ => missing++ });
        check(difference is null, $"an edit after a missing-glyph observer is set reports every row{difference}");
    }

    private static string Edit(Random random, string text, UiVisualTextLines rows)
    {
        // Half of the edits fall just after a row, where they can change which words fit on it.
        var start = random.Next(2) == 0 ? random.Next(text.Length + 1)
            : Math.Min(text.Length, rows[random.Next(rows.Count)].End + random.Next(8));
        var length = random.Next(3) == 0 ? Math.Min(random.Next(40), text.Length - start) : 0;
        var inserted = length > 0 && random.Next(3) == 0 ? "" : Fragments[random.Next(Fragments.Length)];
        return string.Concat(text.AsSpan(0, start), inserted, text.AsSpan(start + length));
    }

    private static void Verify(Action<bool, string> check, bool directText, bool wrap)
    {
        // Glyph widths differ so that atlas text also breaks inside and between words.
        var glyphs = string.Concat(Fragments.Append(Seed)).Distinct().Where(character => character >= ' ')
            .ToDictionary(character => (int)character, character => new UiGlyphInfo(4 + character % 7, 0, 0, 1, 1, new(0, 0, 1, 1)));
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255], glyphs,
            new Dictionary<uint, float>(), 14, 0, 0, -1), new(1), new(2));
        ControlFontFixture.Configure(context);
        context.SetDirectTextBaseFontSize(14);
        context.SetDirectTextEnabled(directText);
        var random = new Random(20261224);
        var reused = new UiVisualTextLines();
        var text = string.Concat(Enumerable.Repeat(Seed, 3));
        var failure = "";
        var wrapped = 0;
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        for (var step = 0; step < 500 && failure.Length == 0; step++)
        {
            // The viewport changes now and then, and its height moves between fitting and overflowing text.
            var width = step % 90 < 60 ? 170f : 120f;
            var height = step % 40 < 30 ? 90f : 900f;
            var preedit = step % 5 < 3 ? null : step % 5 == 3 ? "ㅎ" : "하";
            context.NewFrame(new(1f / 60, new(320, 240), new(1, 1)), idle, new(0, 0, 320, 240), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                if (preedit is null)
                    reused.ClearComposition();
                else
                {
                    var composed = text.Insert(text.Length / 2, preedit);
                    Compare(ui, reused.Composition, composed, width, height, 12);
                    Compare(ui, reused, text, reused.Composition.EffectiveWidth, reused.Composition.EffectiveHeight, 0);
                    return;
                }
                Compare(ui, reused, text, width, height, 12);
            }));
            using var drawing = context.GetDrawData();
            if (preedit is null)
                text = step % 70 == 69 ? string.Concat(Enumerable.Repeat(Seed, 1 + random.Next(4))) : step % 35 == 34 ? "" : Edit(random, text, reused);
            if (text.Length == 0 && random.Next(2) == 0)
                text = Seed;

            void Compare(UiImmediateContext ui, UiVisualTextLines actual, string value, float available, float viewport, float gutter)
            {
                var expected = new UiVisualTextLines();
                actual.Prepare(ui, value, available, viewport, 18, gutter, wrap, gutter);
                expected.Prepare(ui, value, available, viewport, 18, gutter, wrap, gutter);
                wrapped += Enumerable.Range(1, Math.Max(0, expected.Count - 1)).Count(line => expected[line].Start == expected[line - 1].End);
                if (failure.Length == 0 && Difference(ui, actual, expected, value) is { } difference)
                    failure = $" at step {step}: {difference}";
            }
        }
        check(wrap ? wrapped > 1000 : wrapped == 0, $"the {(directText ? "native" : "atlas")} text {(wrap ? "wraps" : "does not wrap")} in the edited field");
        check(failure.Length == 0, $"edited {(wrap ? "wrapped" : "unwrapped")} {(directText ? "native" : "atlas")} text has the rows and carets of newly measured text{failure}");
    }

    private static string? Difference(UiImmediateContext ui, UiVisualTextLines actual, UiVisualTextLines expected, string text)
    {
        if (actual.Count != expected.Count || actual.Width != expected.Width || actual.Height != expected.Height
            || actual.EffectiveWidth != expected.EffectiveWidth || actual.EffectiveHeight != expected.EffectiveHeight)
            return $"size {actual.Count} rows {actual.Width}x{actual.Height}, expected {expected.Count} rows {expected.Width}x{expected.Height}";
        for (var line = 0; line < actual.Count; line++)
        {
            if (actual[line] != expected[line] || actual[line].Text != text[actual[line].Start..actual[line].End])
                return $"row {line} is {actual[line]}, expected {expected[line]}";
            var (a, b) = (actual.EditorLineGeometry(line), expected.EditorLineGeometry(line));
            if ((a.Geometry is null) != (b.Geometry is null) || a.Scale != b.Scale)
                return $"geometry of row {line}";
        }
        for (var index = 0; index <= text.Length; index++)
        {
            var line = expected.FindLine(index);
            if (actual.FindLine(index) != line || actual.Snap(index) != expected.Snap(index) || actual.X(index, line) != expected.X(index, line))
                return $"caret {index}";
        }
        for (var y = 9f; y < actual.Height; y += 18)
            for (var x = -5f; x < 180; x += 23)
            {
                if (actual.Hit(x, y, 18) != expected.Hit(x, y, 18))
                    return $"hit {x}, {y}";
                actual.ClearAffinity();
                expected.ClearAffinity();
            }
        var content = new UiAccessibilityTextContent(text, null);
        var geometry = actual.CaptureGeometry(ui)!.Build(content, default, new(3, 4));
        for (var index = 0; index < content.CharacterCount; index++)
        {
            var source = content.GetUtf16Offset(index);
            var start = expected.Snap(source);
            var line = expected.FindLine(start);
            if (geometry.Carets[index] != new UiRect(3 + expected.X(start, line), 4 + expected.Y(line), 0, 18))
                return $"accessible caret {index}";
        }
        return null;
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}
