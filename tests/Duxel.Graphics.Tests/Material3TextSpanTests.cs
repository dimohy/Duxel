using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3TextSpanTests
{
    private const int Width = 216;
    private const int Height = 160;

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(Width, Height));
        fixture.Context.SetDesign(Material3Theme.Light);
        var red = new UiColor(171, 39, 71);
        var blue = new UiColor(28, 77, 177);
        var parent = new UiTextDefaults(24, 36, Color: red);
        using var plain = Material.ProvideTextStyle(Material.Text([new("AA "), new("HH", new(Color: blue)), new(" ZZ")]), parent);
        using var raised = Material.ProvideTextStyle(Material.Text([new("AA "),
            new("HH", new(Color: blue) { BaselineShift = .3f, Decoration = UiTextDecoration.Underline }), new(" ZZ")]), parent);
        var plainPixels = Capture(plain);
        var raisedPixels = Capture(raised);
        check(FirstInk(plainPixels, blue) < Height && FirstInk(raisedPixels, blue) < FirstInk(plainPixels, blue) &&
            FirstInk(raisedPixels, red) == FirstInk(plainPixels, red),
            "Inline color follows the span, baseline displacement moves only its glyphs and adjacent spans inherit ink");
        check(LongestRow(raisedPixels, blue) > LongestRow(plainPixels, blue),
            "Inline underline spans the native selection geometry between separate glyphs");

        const string text = "AA HH ZZ";
        var underlying = new UiTextDefaults(Color: blue) { Decoration = UiTextDecoration.Underline };
        var overrideStyle = new UiTextDefaults(Weight: UiTextWeight.Bold)
        {
            Decoration = UiTextDecoration.None,
            BaselineShift = .3f
        };
        using var overlapping = Material.ProvideTextStyle(Material.Text(text,
            [new(3, 8, underlying), new(3, 6, overrideStyle), new(8, 8, underlying)]), parent);
        using var ordered = Material.ProvideTextStyle(Material.Text([
            new("AA "), new("HH ", overrideStyle with { Color = blue }), new("ZZ", underlying)]), parent);
        var overlapPixels = Capture(overlapping);
        check(overlapPixels.AsSpan().SequenceEqual(Capture(ordered)),
            "Overlapping ranges preserve unspecified earlier ink, clear decoration explicitly and restore it at the later end");
        fixture.WriteCapturePng(Path.Combine(output, "material-text-ranges.png"), overlapPixels);

        var marker = new UiColor(238, 196, 24);
        var inherited = new UiTextDefaults(24, 36, Color: red) { Background = marker };
        var transparent = new UiTextDefaults { Background = new(0, 0, 0, 0) };
        using var highlighted = Material.ProvideTextStyle(Material.Text(text, [new(3, 6, transparent)]), inherited);
        using var equivalent = Material.ProvideTextStyle(Material.Text([
            new("AA "), new("HH ", transparent), new("ZZ")]), inherited);
        var highlightedPixels = Capture(highlighted);
        check(highlightedPixels.AsSpan().SequenceEqual(Capture(equivalent)) && FirstInk(highlightedPixels, marker) < Height &&
            FirstInk(highlightedPixels, red) < Height,
            "Background spans inherit paint, clear it explicitly, and draw behind foreground text");
        using var unbroken = (UiInlineText)Material.TextWithLayout("AAA אבג דהו BBB", new(SoftWrap: false));
        using var bidiHighlight = (UiInlineText)Material.TextWithLayout("AAA אבג דהו BBB",
            [new(0, 6, new() { Background = marker })], new(SoftWrap: false));
        using var unbrokenScope = Material.ProvideTextStyle(unbroken, parent);
        using var bidiHighlightScope = Material.ProvideTextStyle(bidiHighlight, parent);
        Capture(unbrokenScope);
        var bidiHighlightPixels = Capture(bidiHighlightScope);
        var highlightedLine = bidiHighlight.VisualLines.NativeParagraph!.Lines.Span[0];
        var originalLine = unbroken.VisualLines.NativeParagraph!.Lines.Span[0];
        var projected = highlightedLine.Geometry.SelectionFragments(0, 6);
        var backgroundTop = FirstInk(bidiHighlightPixels, marker);
        var caretsMatch = highlightedLine.Geometry.Length == originalLine.Geometry.Length;
        for (var offset = 0; caretsMatch && offset <= highlightedLine.Geometry.Length; offset++)
            caretsMatch &= MathF.Abs(highlightedLine.Geometry.CaretX(offset) - originalLine.Geometry.CaretX(offset)) < .01f;
        check(projected.Length >= 2 && backgroundTop < Height &&
            MathF.Abs(highlightedLine.Advance - originalLine.Advance) < .01f && caretsMatch,
            "A disjoint bidirectional background paints without changing glyph advance or source carets");
        fixture.WriteCapturePng(Path.Combine(output, "material-text-background.png"), bidiHighlightPixels);

        var nestedClusters = new PlatformTextLineGeometry(60, [0, 10, 20, 30, 40, 50, 60],
            [new(0, 6, 0, 60, 0), new(1, 1, 10, 10, 0), new(5, 1, 50, 10, 0)]);
        check(nestedClusters.SelectionFragments(4, 5) is [{ Left: 0, Width: 60 }],
            "Range lookup retains an earlier native cluster that covers the entire requested range");

        check(RejectsRanges("AA", [new(-1, 1, underlying)]) && RejectsRanges("AA", [new(1, 0, underlying)]) &&
            RejectsRanges("AA", [new(0, 3, underlying)]) && RejectsRanges("A\u0301B", [new(1, 3, underlying)]),
            "Style ranges reject invalid offsets and an effective style change inside a Unicode text element");
        VerifyRangeComposition(check);

        using var untracked = (UiInlineText)Material.Text([new("AAAA"), new("BBBB", new(Color: blue))]);
        using var tracked = (UiInlineText)Material.Text([new("AAAA"), new("BBBB", new(Color: blue) { LetterSpacing = 4 })]);
        using var trackedScope = Material.ProvideTextStyle(tracked, parent);
        using var untrackedScope = Material.ProvideTextStyle(untracked, parent);
        Capture(untrackedScope);
        Capture(trackedScope);
        check(tracked.VisualLines.Width > untracked.VisualLines.Width + 8 && tracked.VisualLines.NativeParagraph is not null,
            "Native layout includes span tracking in paragraph measurement");

        var collapsedLayout = new UiParagraphLayoutState();
        using var collapsed = (UiInlineText)Material.TextWithLayout("HH", new() { LayoutState = collapsedLayout },
            parent with { TextGeometricTransform = new(0, -.25f) });
        var collapsedPixels = Capture(collapsed);
        check(collapsedLayout.Result is { Size: { X: 0, Y: 1 }, FirstBaseline: 1 } &&
            collapsed.VisualLines.NativeParagraph!.Lines.Span[0].Geometry.HitTest(0) == 2 &&
            FirstInk(collapsedPixels, red) == Height,
            "Zero horizontal scale collapses text paint and geometry and places pointer hits at the final caret");

        const string reflectedText = "HH HH HH HH HH HH HH HH HH HH";
        using var reflected = (UiInlineText)Material.TextWithLayout(reflectedText, new(),
            parent with { TextGeometricTransform = new(-1) });
        Capture(reflected);
        var reflectedParagraph = reflected.VisualLines.NativeParagraph!;
        check(reflectedParagraph.Lines.Length == 1 && reflectedParagraph.Width > Width &&
            reflectedParagraph.Carets.Span[^1].X < 0 && reflectedParagraph.Lines.Span[0].Geometry.HitTest(8) == 0,
            "Negative horizontal scale reflects carets and preserves a single unbroken visual row");

        using var rightToLeft = (UiInlineText)Material.Text([
            new("שלום ", new(Color: blue)), new("ABC שלום "), new("ABC שלום ABC שלום")], rightToLeft: true);
        using var rtlScope = Material.ProvideTextStyle(rightToLeft, parent);
        var pixels = Capture(rtlScope);
        var paragraph = rightToLeft.VisualLines.NativeParagraph;
        check(paragraph is not null && paragraph.Lines.Length > 1 && rightToLeft.RightToLeft &&
            rightToLeft.Text == "שלום ABC שלום ABC שלום ABC שלום" && FirstInk(pixels, blue) < Height,
            "Ordered spans wrap and paint within a single bidirectional paragraph with the original logical text");
        fixture.WriteCapturePng(Path.Combine(output, "material-text-spans.png"), raisedPixels);

        byte[] Capture(UiWidget widget) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, Width, Height), new(255, 255, 255), ui.WhiteTextureId);
            widget.Render(ui);
        });
    }

    private static bool RejectsRanges(string text, Material3TextStyleRange[] ranges)
    {
        try
        {
            using var widget = Material.Text(text, ranges);
            return false;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    private static void VerifyRangeComposition(Action<bool, string> check)
    {
        const string text = "0123456789abcdefghijklmnopqrstuvwxyz";
        var random = new Random(544);
        var choices = new UiTextDefaults[]
        {
            default, new(Color: new(36, 41, 219)), new(FontSize: 18), new(LineHeight: 27),
            new(Weight: UiTextWeight.Bold), new() { LetterSpacing = -.5f },
            new() { Decoration = UiTextDecoration.None, BaselineShift = 0 },
            new() { Decoration = UiTextDecoration.Underline, BaselineShift = .5f },
            new() { Background = new(238, 196, 24) }, new() { Background = new(0, 0, 0, 0) }
        };
        var identical = true;
        for (var trial = 0; trial < 160; trial++)
        {
            var ranges = new Material3TextStyleRange[trial % 37];
            for (var index = 0; index < ranges.Length; index++)
            {
                var start = random.Next(text.Length + 1);
                var end = random.Next(start, text.Length + 1);
                ranges[index] = new(start, end, choices[random.Next(choices.Length)]);
            }
            var offset = 0;
            foreach (var run in Material3TextStyleRange.Resolve(text, ranges))
                foreach (var character in run.Text)
                {
                    var expected = default(UiTextDefaults);
                    foreach (var range in ranges)
                        if (range.Start <= offset && offset < range.End)
                            expected = range.Style.Merge(expected);
                    identical &= character == text[offset++] && expected == (run.Defaults ?? default);
                }
            identical &= offset == text.Length;
        }
        check(identical, "Range sweep agrees with the ordered per-character reference for 160 deterministic inputs");
    }

    private static int FirstInk(byte[] pixels, UiColor color)
    {
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
                if (Pixel(pixels, x, y) == color.Rgba)
                    return y;
        return Height;
    }

    private static int LongestRow(byte[] pixels, UiColor color)
    {
        var longest = 0;
        for (var y = 0; y < Height; y++)
        {
            var count = 0;
            for (var x = 0; x < Width; x++)
                if (Pixel(pixels, x, y) == color.Rgba)
                    count++;
            longest = Math.Max(longest, count);
        }
        return longest;
    }

    private static uint Pixel(byte[] pixels, int x, int y)
        => BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * Width + x) * 4, 4));
}
