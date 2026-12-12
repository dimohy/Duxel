using System.Globalization;
using Duxel.Core;
using Duxel.Platform.Windows;

internal static partial class ParagraphGeometryTests
{
    private static void ExplicitSpaceGeometry(Action<bool, string> check)
    {
        var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var primary = Path.Combine(fonts, "segoeui.ttf");
        var secondary = Path.Combine(fonts, "malgun.ttf");
        var backend = WindowsPlatformTextBackend.Instance;
        const string source = "한글\u2003Abg";
        foreach (var size in new[] { 16f, 18f, 32f, 64f })
        {
            var standalone = backend.CreateLineGeometry(new(primary, null, "\u2003", size), vectorMetrics : true);
            var geometry = backend.CreateLineGeometry(new(primary, secondary, source, size), vectorMetrics : true);
            var mesh = backend.CreateTextMesh(new(primary, secondary, source, size));
            var paragraph = backend.CreateParagraph(new(source, [new(0, source.Length, primary, secondary, size)]), vectorMetrics : true);
            var advance = geometry.CaretX(3) - geometry.CaretX(2);
            var paragraphAdvance = paragraph.Carets.Span[3].X - paragraph.Carets.Span[2].X;
            check(MathF.Abs(advance - standalone.Advance) < .002f && MathF.Abs(paragraphAdvance - standalone.Advance) < .002f
                  && MathF.Abs(mesh.Width - geometry.Advance) < .002f,
                $"DirectWrite uses the explicitly configured face for an em space missing from the preceding face : {size}px");
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        var nestedRuns = new PlatformTextLineGeometry(38, [38, 5, 13, 20],
            [new(0, 1, 30, 8, 1), new(1, 1, 5, 8, 2), new(2, 1, 20, 8, 1)]);
        var primary = nestedRuns.WithParagraphPrimaryCarets(false);
        check(primary.CaretX(1) == 30 && primary.CaretX(2) == 28,
            "Primary carets follow the lower embedding level at both ends of numbers within right-to-left text");
        const string isolated = "\u2067אבג 12 אבג\u2069 XYZ";
        var isolateFont = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf");
        var isolateLine = WindowsPlatformTextBackend.Instance.CreateParagraph(
            new(isolated, [new(0, isolated.Length, isolateFont, null, 16)]), vectorMetrics: true).Lines.Span[0];
        var isolateEnd = isolated.IndexOf('\u2069');
        var outerEdge = isolateLine.Geometry.CaretX(isolateEnd + 1);
        check(outerEdge > 0 && isolateLine.Geometry.WithParagraphPrimaryCarets(false).CaretX(isolateEnd) == outerEdge,
            "DirectWrite places the closing isolate caret at the surrounding run's edge");
        CheckBracketsBetweenOpposingRuns(isolateFont, check);
        CheckNumbersAfterPairedBrackets(isolateFont, check);
        Navigation(check);
        ExplicitSpaceGeometry(check);
        CheckEditorLigatureCaret(check);
        CheckEmergencyWrapKerning(check);
        foreach (var source in new[] { "AV", "office", "abc אב 123" })
        {
            var expected = DirectWriteLayoutOracle.CaretPositions("Segoe UI", source, 14);
            var probes = DirectWriteLayoutOracle.GeometryProbes(source);
            foreach (var styled in new[] { false, true })
            {
                using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
                ControlFontFixture.Configure(context);
                using var inline = new UiInlineText([new(source)]);
                var plain = new UiVisualTextLines();
                var boundaries = StringInfo.ParseCombiningCharacters(source).Append(source.Length).ToArray();
                var actual = new float[boundaries.Length];
                var builds = -1;
                var retained = true;
                var hitMatches = true;
                var rangeMatches = true;
                for (var frame = 0; frame < 2; frame++)
                {
                    context.NewFrame(new(1f / 60, new(400, 300), new(1, 1)),
                        new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default),
                        new(0, 0, 400, 300), UiTextSettings.Default);
                    context.Render(new Screen(ui =>
                    {
                        ui.EnableRootViewportContentLayout(contentPadding: 0);
                        using var typography = ui.BeginControlTypography<UiRegularTypeface, UiFluentType300>(true);
                        var lines = plain;
                        if (styled)
                        {
                            inline.Measure(ui, new(400, 300));
                            lines = inline.VisualLines;
                        }
                        else
                            lines.Prepare(ui, source, 400, 300, 20, 0, wrap: false);
                        for (var index = 0; index < boundaries.Length; index++)
                            actual[index] = lines.X(boundaries[index], 0);
                        retained &= frame == 0 || builds == lines.Builds;
                        builds = lines.Builds;
                        foreach (var probe in probes.Hits)
                        {
                            var hit = lines.Hit(probe.X, 1, 20);
                            hitMatches &= hit == probe.Position && MathF.Abs(lines.X(hit, 0) - probe.CaretX) < .002f;
                        }
                        foreach (var probe in probes.Ranges)
                        {
                            var actualFragments = lines.SelectionFragments(probe.Start, probe.End, 0);
                            var edges = actualFragments.SelectMany(fragment => new[] { fragment.Left, fragment.Left + fragment.Width })
                                .Concat(probe.Fragments.SelectMany(fragment => new[] { fragment.Left, fragment.Left + fragment.Width }))
                                .Distinct().Order().ToArray();
                            for (var edge = 1; edge < edges.Length; edge++)
                            {
                                if (edges[edge] - edges[edge - 1] < .002f)
                                    continue;
                                var x = (edges[edge] + edges[edge - 1]) / 2;
                                rangeMatches &= actualFragments.Any(fragment => x > fragment.Left && x < fragment.Left + fragment.Width)
                                    == probe.Fragments.Any(fragment => x > fragment.Left && x < fragment.Left + fragment.Width);
                            }
                        }
                    }));
                    using var draw = context.GetDrawData();
                }
                var equal = boundaries.Select((position, index) => MathF.Abs(expected[position] - actual[index]) < .002f).All(value => value);
                Console.WriteLine($"Source : {source} / Styled : {styled} / Expected : {string.Join(", ", expected)} / Actual : {string.Join(", ", actual)}");
                check(equal, $"Complete-row native caret geometry matches actual {(styled ? "inline" : "plain")} flow : {source}");
                check(retained, $"Unchanged paragraph geometry retains layout : styled {styled} / {source}");
                check(hitMatches, $"Native click positions and bidi caret affinity match actual flow : styled {styled} / {source}");
                check(rangeMatches, $"Every nonempty native selection range matches actual visual fragments : styled {styled} / {source}");
            }
        }
        foreach (var spans in new[] { new[] { "A", "V" }, new[] { "abc ", "אב", " 123" } })
        {
            var source = string.Concat(spans);
            var nativeRanges = DirectWriteLayoutOracle.GeometryProbes(source).Ranges;
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            ControlFontFixture.Configure(context);
            using var flow = new UiInlineFlowWidget(spans.Select(span => (UiWidget)new UiInlineTextSpan(span)).ToArray());
            var correct = true;
            context.NewFrame(new(1f / 60, new(400, 300), new(1, 1)),
                new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default),
                new(0, 0, 400, 300), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                flow.Measure(ui, new(400, 300));
                var start = 0;
                for (var index = 0; index < spans.Length; index++)
                {
                    var end = start + spans[index].Length;
                    var native = nativeRanges.Single(range => range.Start == start && range.End == end).Fragments;
                    var left = native.Min(fragment => fragment.Left);
                    var right = native.Max(fragment => fragment.Left + fragment.Width);
                    var actual = flow.ChildBounds(index);
                    correct &= MathF.Abs(actual.X - left) < .002f && MathF.Abs(actual.Width - (right - left)) < .002f;
                    start = end;
                }
            }));
            using var draw = context.GetDrawData();
            check(correct, $"Actual owned inline child bounds match native source-range geometry : {source}");
        }
        var font = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf");
        var tab = Duxel.Platform.Windows.WindowsPlatformTextBackend.Instance.CreateLineGeometry(new(font, null, "\tAV", 14), false);
        var spaces = DirectWriteLayoutOracle.CaretPositions("Segoe UI", "    AV", 14);
        check(new[] { 0, 4, 5, 6 }.Select((position, index) => MathF.Abs(tab.CaretX(index) - spaces[position]) < .002f).All(value => value),
            "Expanded tab geometry preserves original UTF16 caret boundaries");
        var tabFragments = tab.SelectionFragments(0, 1);
        check(tabFragments is [{ Left: 0 }] && MathF.Abs(tabFragments[0].Width - spaces[4]) < .002f
            && tab.HitTest(spaces[4] * .25f) == 0 && tab.HitTest(spaces[4] * .75f) == 1,
            "Expanded tab remains one selectable source grapheme");
        var rejectsHole = false;
        try
        {
            _ = new PlatformTextLineGeometry(1, new float[] { 0, 1 }, []);
        }
        catch (ArgumentException) { rejectsHole = true; }
        check(rejectsHole, "Incomplete backend line geometry fails before entering retained layout");

        foreach (var count in new[] { 64, 65, 4097 })
        {
            var characters = new PlatformTextCharacterGeometry[count];
            var carets = new float[count + 1];
            for (var index = 0; index < count; index++)
            {
                carets[index] = count - index;
                characters[index] = new(index, 1, count - index - 1, 1, 1);
            }
            var line = new PlatformTextLineGeometry(count, carets, characters);
            check(line.SelectionFragments(0, count) is [{ Left: 0 } fragment] && fragment.Width == count
                && line.SelectionFragments(0, count - 1) is [{ Left: 1 } partial] && partial.Width == count - 1,
                $"Selection merges reversed visual runs at a buffer boundary : {count} characters");
        }
    }

    private static void CheckBracketsBetweenOpposingRuns(string font, Action<bool, string> check)
    {
        const string source = "[\u200f12] A \u200e(אבג) + (34) هل";
        int[] expectedOrder = [9, 12, 11, 10, 13, 15, 17, 18, 19, 20];
        foreach (var hinted in new[] { false, true })
        {
            var request = new PlatformTextParagraphRequest(source, [new(0, source.Length, font, null, 16)], 244)
                { UseHintedAdvances = hinted };
            var line = WindowsPlatformTextBackend.Instance.CreateParagraph(request, vectorMetrics: true).Lines.Span[0];
            var fragments = line.Geometry.Characters.ToArray();
            var actualOrder = fragments.Where(character => character.Width > 0 && expectedOrder.Contains(character.Start))
                .OrderBy(character => character.Left).Select(character => character.Start).ToArray();
            var primary = line.Geometry.WithParagraphPrimaryCarets(false);
            var open = fragments.Single(character => character.Start == 9 && character.Width > 0);
            var close = fragments.Single(character => character.Start == 13 && character.Width > 0);
            check(actualOrder.SequenceEqual(expectedOrder) && (open.BidiLevel & 1) == 0 && (close.BidiLevel & 1) == 0 &&
                MathF.Abs(primary.CaretX(10) - (open.Left + open.Width)) < .002f &&
                MathF.Abs(primary.CaretX(13) - close.Left) < .002f,
                $"DirectWrite keeps LTR bracket edges, RTL letters and adjacent EN digits in visual order (hinted: {hinted})");
        }
    }

    private static void CheckNumbersAfterPairedBrackets(string font, Action<bool, string> check)
    {
        const string source = "AB 12 - 34 :\u2028(אבג) + 56 هل";
        int[] expected = [0, 3, 2, 1, 4, 6, 12, 11, 8, 9];
        foreach (var hinted in new[] { false, true })
        {
            var request = new PlatformTextParagraphRequest(source, [new(0, source.Length, font, null, 16)])
                { UseHintedAdvances = hinted };
            var row = WindowsPlatformTextBackend.Instance.CreateParagraph(request, vectorMetrics: true).Lines.Span[1];
            var order = row.Geometry.Characters.ToArray().Where(c => c.Width > 0 && expected.Contains(c.Start))
                .OrderBy(c => c.Left).Select(c => c.Start);
            var geometry = row.Geometry.WithParagraphPrimaryCarets(rightToLeft: false);
            var opening = row.Geometry.Characters.ToArray().Single(c => c.Start == 0 && c.Width > 0);
            var closing = row.Geometry.Characters.ToArray().Single(c => c.Start == 4 && c.Width > 0);
            check(order.SequenceEqual(expected) &&
                MathF.Abs(geometry.CaretX(1) - (opening.Left + opening.Width)) < .002f &&
                MathF.Abs(geometry.CaretX(4) - closing.Left) < .002f,
                $"DirectWrite keeps bracket carets and the European digit run in paragraph order after a separator (hinted: {hinted})");
        }
    }

    private static void CheckEmergencyWrapKerning(Action<bool, string> check)
    {
        var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var font = Path.Combine(fonts, "segoeui.ttf");
        var backend = WindowsPlatformTextBackend.Instance;
        PlatformTextParagraphLayout Shape(string text, float width = float.PositiveInfinity, string? secondary = null)
            => backend.CreateParagraph(new(text, [new(0, text.Length, font, secondary, 16)], width), vectorMetrics: true);
        var advances = new[] { Shape("A").Lines.Span[0].Advance, Shape("V").Lines.Span[0].Advance };
        foreach (var source in new[] { "AVAVAVAVAV", "AVAV\r\nVAVA" })
        {
            var layout = Shape(source, 18);
            var lines = layout.Lines.Span;
            var correct = layout.Carets.Length == source.Length + 1;
            foreach (var row in lines)
            {
                var advance = advances[source[row.Start] == 'A' ? 0 : 1];
                correct &= row.Length == 1 && MathF.Abs(row.WidthWithoutTrailingWhitespace - advance) < .002f &&
                    MathF.Abs(row.Geometry.CaretX(1) - advance) < .002f;
            }
            check(correct && lines.Length == source.Count(char.IsAsciiLetter) &&
                layout.Lines.ToArray().Sum(row => row.NewlineLength) == (source.Contains('\r') ? 2 : 0),
                $"An emergency wrap keeps glyph advances and carets on the same line ({lines.Length} rows; first width {lines[0].WidthWithoutTrailingWhitespace})");
        }

        const string kerned = "AVAVAVAVAV";
        var fitted = Shape(kerned, 28);
        var pairAdvance = Shape("AV").Lines.Span[0].Advance;
        check(fitted.Lines.Length == 5 && fitted.Lines.ToArray().All(row => row.Length == 2 &&
            MathF.Abs(row.WidthWithoutTrailingWhitespace - pairAdvance) < .002f &&
            MathF.Abs(row.Geometry.CaretX(2) - pairAdvance) < .002f),
            "An emergency wrap moves a letter to the next row when removing cross-line kerning makes the row too wide");
        var withSpace = Shape("Hi " + kerned, 28);
        check(withSpace.Lines.Span[0].Length == 3 && withSpace.Lines.Span[1].Length == 2,
            "Refitting a long word keeps the legal break after the preceding space");
        var moreNarrow = Shape("A\u0308V", 8);
        check(moreNarrow.Lines.Length == 2 && moreNarrow.Lines.Span[0].Length == 2 &&
            moreNarrow.Lines.Span[0].WidthWithoutTrailingWhitespace > 8,
            "A grapheme wider than the viewport occupies one line without splitting its combining mark");

        foreach (var (source, fallback) in new[]
        {
            ("A\u0308VAVAVAV", "segoeui.ttf"),
            ("\u1100\u1161AVAVAV", "malgun.ttf"),
            ("\U0001F469\u200D\U0001F4BBAVAVAV", "seguiemj.ttf")
        })
        {
            var boundaries = StringInfo.ParseCombiningCharacters(source).Append(source.Length).ToHashSet();
            var shaped = Shape(source, 28, Path.Combine(fonts, fallback));
            check(shaped.Lines.ToArray().All(row => boundaries.Contains(row.Start) &&
                boundaries.Contains(row.Start + row.Length) && row.WidthWithoutTrailingWhitespace <= 28.01f) &&
                shaped.Carets.Length == source.Length + 1,
                $"Emergency wrapping keeps complete graphemes and original caret offsets with {fallback}");
        }
    }

    private static void CheckEditorLigatureCaret(Action<bool, string> check)
    {
        const string source = "X\nfi";
        var font = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "calibri.ttf");
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        context.SetTypographyFonts(new(font, font, font));
        context.SetDirectTextPrimaryFontPath(font);
        var display = UiDisplayStyledTextSource.Plain(source, source, paragraph: new UiTextParagraphStyle());
        var layout = new UiVisualTextLines();
        context.NewFrame(new(1f / 60, new(400, 300), new(1, 1)),
            new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default),
            new(0, 0, 400, 300), UiTextSettings.Default);
        context.Render(new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            using var typography = ui.BeginControlTypography<UiRegularTypeface, UiFluentType300>(true);
            layout.Prepare(ui, source, 400, 300, 20, 0, styled: display, shapeEditor: true);
            var native = layout.NativeParagraph!;
            check(native.Runs.Span[^1].Glyphs.Length == 1,
                "The native font produces one ligature glyph for two letters on the second editor row");
            var first = layout.X(2, 1);
            var middle = layout.X(3, 1);
            var last = layout.X(4, 1);
            check(last > first && MathF.Abs(middle - (first + last) / 2) < .002f,
                "A later editor row places a caret between the letters that form a ligature");
        }));
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}
