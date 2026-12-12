using Duxel.Core;
using Duxel.Material3;

internal static class InlineAlignmentTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void Frame(Action<UiImmediateContext> draw, UiInputState? input = null, Action<UiDrawData>? inspect = null)
        {
            context.NewFrame(new(.1f, new(640, 480), new(1, 1)), input ?? idle, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(new Screen(ui => { ui.EnableRootViewportContentLayout(contentPadding: 0); draw(ui); }));
            using var data = context.GetDrawData();
            inspect?.Invoke(data);
        }
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(x => x.Node.Name == name);
        static bool Near(float x, float y) => MathF.Abs(x - y) < .001f;
        using var span = new UiInlineTextSpan("wide line\nx");
        using var flow = new UiInlineFlowWidget([span]);
        using var sized = Dux.SizedBox(flow, 200, 80);
        Frame(sized.Render);
        var left = Find(span.Text);
        var builds = flow.VisualLines.Builds;
        check(left.Node.Bounds.X == 0 && flow.VisualLines.Count == 2,
            "Default inline alignment preserves left origin and both prepared hard lines");
        flow.HorizontalAlignment = UiItemHorizontalAlign.Center;
        Frame(sized.Render);
        var center = Find(span.Text);
        check(Near(center.Node.Bounds.X, (200 - center.Node.Bounds.Width) / 2)
            && center.RuntimeId == left.RuntimeId && center.Node.Bounds.Height == left.Node.Bounds.Height,
            "Centered multiline inline geometry preserves source identity and balanced horizontal margins");
        flow.HorizontalAlignment = UiItemHorizontalAlign.Right;
        Frame(sized.Render);
        var right = Find(span.Text);
        check(Near(right.Node.Bounds.X + right.Node.Bounds.Width, 200) && right.RuntimeId == left.RuntimeId,
            "Right-aligned multiline inline geometry reaches the assigned right edge without reflecting glyphs");
        Frame(sized.Render);
        check(flow.VisualLines.Builds == builds, "Alignment changes and stable replay reuse unchanged prepared text lines");
        Frame(ui => check(float.IsFinite(flow.MeasureConstrained(ui, new(0, float.PositiveInfinity, 0, 200)).X),
            "Unbounded right-aligned measurement retains finite natural width"));
        var rejected = false;
        try
        {
            flow.HorizontalAlignment = (UiItemHorizontalAlign)(-1);
        }
        catch (ArgumentOutOfRangeException) { rejected = true; }
        check(rejected && flow.HorizontalAlignment == UiItemHorizontalAlign.Right,
            "Invalid physical alignment rejects atomically without replacing the active option");

        var calls = 0;
        using var prefix = new UiInlineTextSpan("prefix ");
        using var button = Fluent.Button("Inline action", () => calls++);
        using var objects = new UiInlineFlowWidget([prefix, button]);
        using var objectBox = Dux.SizedBox(objects, 300, 80);
        Frame(objectBox.Render);
        var oldButton = Find("Inline action");
        var oldPrefix = Find("prefix ");
        objects.HorizontalAlignment = UiItemHorizontalAlign.Right;
        Frame(objectBox.Render);
        var movedButton = Find("Inline action");
        var movedPrefix = Find("prefix ");
        check(Near(movedButton.Node.Bounds.X + movedButton.Node.Bounds.Width, 300)
            && Near(movedButton.Node.Bounds.X - oldButton.Node.Bounds.X, movedPrefix.Node.Bounds.X - oldPrefix.Node.Bounds.X)
            && movedButton.RuntimeId == oldButton.RuntimeId,
            "Actual atomic widget and literal span receive the same line translation and retain their identities");
        var mouse = new UiVector2(movedButton.Node.Bounds.X + movedButton.Node.Bounds.Width / 2,
            movedButton.Node.Bounds.Y + movedButton.Node.Bounds.Height / 2);
        Frame(objectBox.Render, idle with
        {
            MousePosition = mouse,
            LeftMouseDown = true,
            LeftMousePressed = true
        });
        Frame(objectBox.Render, idle with
        {
            MousePosition = mouse,
            LeftMouseReleased = true
        });
        check(calls == 1, "Actual pointer hit testing follows the aligned atomic widget instead of its previous position");
        tree.RequestAction(movedButton.Node.Id, movedButton.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame(objectBox.Render);
        check(calls == 2, "The aligned atomic widget retains its actual accessibility Invoke behavior");

        using var body = Fluent.MessageBarBody("body", Fluent.MessageBarTitle("Heading"));
        using var message = Fluent.MessageBar("Aligned message", body, options: new(Width: 500));
        var announced = 0;
        tree.Announcement += _ => announced++;
        Frame(message.Render);
        var initialTitle = Find("Heading");
        message.Options = message.Options with
        {
            RightToLeft = true
        };
        Frame(message.Render);
        var root = Find("Aligned message");
        var caption = Find("body");
        check(body.HorizontalAlignment == UiItemHorizontalAlign.Right
            && Near(caption.Node.Bounds.X + caption.Node.Bounds.Width, root.Node.Bounds.X + root.Node.Bounds.Width - 41)
            && Find("Heading").RuntimeId == initialTitle.RuntimeId && announced == 1,
            "RTL MessageBar aligns its actual owned body at the mirrored content edge without changing title identity or reannouncing");
        message.Options = message.Options with
        {
            RightToLeft = false
        };
        Frame(message.Render);
        check(body.HorizontalAlignment == UiItemHorizontalAlign.Left && Near(Find("Heading").Node.Bounds.X, 41),
            "Returning MessageBar direction restores physical left alignment of the same owned body");

        var paragraphLayout = new UiParagraphLayoutState();
        var phrase = "First\nSecond";
        var layouts = 0;
        var publishedBeforeCallback = false;
        using var paragraph = Material.TextWithLayout(() => phrase, new(MaxLines: 1, Overflow: Material3TextOverflow.Ellipsis)
        {
            LayoutState = paragraphLayout,
            OnTextLayout = () =>
            {
                layouts++;
                publishedBeforeCallback = paragraphLayout.Result is not null;
            },
        });
        Frame(ui => paragraph.MeasureConstrained(ui, new(0, 240, 0, 80)));
        check(layouts == 0 && paragraphLayout.Result is null, "Paragraph layout probes do not publish a result");
        using var paragraphBox = Dux.SizedBox(paragraph, 240, 80);
        Frame(paragraphBox.Render);
        Frame(paragraphBox.Render);
        var firstLayout = paragraphLayout.Result;
        check(layouts == 1 && publishedBeforeCallback && firstLayout is { Lines.Count: 1, DidOverflowHeight: true }
            && firstLayout.FirstBaseline > 0 && firstLayout.Lines[0] is
                { IsEllipsized: true, Start: 0, End: 12, VisiblePrefixEnd: 5, VisibleSuffixStart: null },
            "The final paragraph reports a single ellipsized row, preserving the original source offsets");
        phrase = "Shorter";
        Frame(paragraphBox.Render);
        check(layouts == 2 && paragraphLayout.Result is { Lines.Count: 1, HasVisualOverflow: false } latest
            && latest.Lines[0].End == 7 && firstLayout?.Lines[0].End == 12,
            "Editing a paragraph publishes a new result and keeps its earlier snapshot immutable");

        var firstInk = new UiColor(182, 24, 88);
        var secondInk = new UiColor(25, 99, 161);
        var spanInk = new UiColor(27, 106, 44);
        var currentInk = firstInk;
        var inkReads = 0;
        var liveLayout = new UiParagraphLayoutState();
        var liveOptions = new Material3TextLayoutOptions
        {
            LayoutState = liveLayout,
            ForegroundProvider = () =>
            {
                inkReads++;
                return currentInk;
            },
        };
        using var live = Material.TextWithLayout("Live foreground", liveOptions, new(Color: spanInk));
        using var liveBox = Dux.SizedBox(live, 240, 80);
        Frame(ui => liveBox.MeasureConstrained(ui, new(0, 240, 0, 80)));
        check(inkReads == 0, "Measuring Material text does not read the paint foreground");
        var colors = new HashSet<UiColor>();
        void CaptureColors(UiDrawData data)
        {
            colors.Clear();
            foreach (var list in data.DrawLists)
                foreach (var vertex in list.Vertices)
                    colors.Add(vertex.Color);
        }
        Frame(liveBox.Render, inspect: CaptureColors);
        check(inkReads == 1 && colors.Contains(firstInk) && !colors.Contains(spanInk),
            "A visible Material paragraph uses the provider instead of its static base color");
        var liveSnapshot = liveLayout.Result;
        var liveBounds = Find("Live foreground");
        currentInk = secondInk;
        Frame(liveBox.Render, inspect: CaptureColors);
        check(inkReads == 2 && colors.Contains(secondInk) && !colors.Contains(firstInk),
            "The same mounted paragraph paints the new foreground");
        var updatedBounds = Find("Live foreground");
        check(liveSnapshot is not null && ReferenceEquals(liveSnapshot, liveLayout.Result)
            && liveBounds.RuntimeId == updatedBounds.RuntimeId && liveBounds.Node.Bounds == updatedBounds.Node.Bounds,
            "A paint-only foreground change reuses layout and preserves accessibility geometry and identity");
        using var coloredLink = Material.TextWithLayout("Body link", [
            new Material3TextLink(5, 9, "docs", () => { }) { Style = new(Color: spanInk) }
        ], liveOptions with { LayoutState = null });
        Frame(coloredLink.Render, inspect: CaptureColors);
        check(colors.Contains(secondInk) && colors.Contains(spanInk),
            "An authored link color overrides the paragraph foreground provider for its range");

        foreach (var (text, expected) in new (string, int[])[]
        {
            ("1 - \u2067שלום (123 + DEF) : 2", [0, 2, 24, 22, 20, 17, 18, 19, 15, 11, 12, 13, 10, 8, 7, 6, 5]),
            ("ABC \u2067\u202cשלום (123 + DEF) \u2069 end", [0, 1, 2, 21, 18, 19, 20, 16, 12, 13, 14, 11, 9, 8, 7, 6, 25, 26, 27]),
        })
        {
            using var bidi = (UiInlineText)Material.TextWithLayout(text, new(RightToLeft: false));
            Frame(bidi.Render);
            var native = bidi.VisualLines.NativeParagraph!;
            var order = native.Lines.Span[0].Geometry.Characters.ToArray()
                .Where(c => c.Width > .001f && !char.IsWhiteSpace(text[c.Start]))
                .OrderBy(c => c.Left).Select(c => c.Start);
            check(order.SequenceEqual(expected) && native.Carets.Length == text.Length + 1
                && Find(text).Node.Name == text, "Explicit isolate recovery keeps UAX #9 visual order and original UTF-16 positions");
        }

        var linkedLayout = new UiParagraphLayoutState();
        using var linked = Material.TextWithLayout("Link", [new Material3TextLink(0, 4, "docs", () => { })],
            new() { LayoutState = linkedLayout });
        Frame(linked.Render);
        check(linkedLayout.Result is { Lines.Count: 1 } linkedResult && linkedResult.Lines[0].End == 4,
            "The text layout observer also includes linked paragraphs");
    }
    private sealed class Screen(Action<UiImmediateContext> draw) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => draw(ui);
    }
}
