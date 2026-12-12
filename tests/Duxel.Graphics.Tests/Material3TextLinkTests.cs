using Duxel.Core;
using Duxel.Material3;

internal static class Material3TextLinkTests
{
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false,
        false, false, 0, 0, [], [], default, default);

    internal static void Run(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(300, 124));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        const string first = "Read the documentation\nnow";
        const string second = "More help";
        const string text = first + "\n" + second + "\nWebsite";
        var activation = new List<string>();
        using var paragraph = Material.TextWithLinks(text,
        [
            new(text.Length - 7, text.Length, "https://example.com/"),
            new(first.Length + 1, first.Length + 1 + second.Length, "help", () => activation.Add("help")),
            new(0, first.Length, "docs", () => activation.Add("docs"))
        ]);

        var pixels = fixture.Capture(Draw);
        fixture.WriteCapturePng(Path.Combine(output, "material-text-links.png"), pixels);
        check(pixels[0] == 255 && pixels[1] == 255 && pixels[2] == 255 &&
            CountNonwhitePixels(pixels) > 100, "The linked paragraph paints visible glyphs and decoration on the canvas");
        var docs = Find(first);
        var help = Find(second);
        var website = Find("Website");
        var root = tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Group && e.Node.Name == text);
        check(docs.Node.ParentId == root.Node.Id && help.Node.ParentId == root.Node.Id &&
            website.Node.ParentId == root.Node.Id && website.Node.Value == "https://example.com/" &&
            docs.Node.ClickablePoint.HasValue && docs.Node.Bounds.Height > 30,
            "Each inline link has one accessible child, and the URL link exposes its destination");

        Key(UiKey.Tab);
        var focused = Find(first).Node.Focused;
        Key(UiKey.Space);
        check(focused && activation.Count == 0, "Tab focuses the first source link and Space keeps link semantics");
        Key(UiKey.Enter);
        Key(UiKey.Tab);
        var next = Find(second).Node.Focused;
        Key(UiKey.Enter);
        check(next && activation.SequenceEqual(new[] { "docs", "help" }),
            "Enter activates once and reverse declaration order retains source-order keyboard navigation");

        var line = docs.Node.Bounds;
        var lower = new UiVector2(line.X + 4, line.Y + line.Height - 7);
        var gap = new UiVector2(line.X + line.Width - 3, lower.Y);
        Click(gap, gap);
        Click(lower, gap);
        check(activation.Count == 2, "The multiline bounds gap cannot activate the link, including on pointer release");
        Click(lower, lower);
        Click(docs.Node.ClickablePoint!.Value, lower);
        check(activation.SequenceEqual(new[] { "docs", "help", "docs", "docs" }),
            "Clicking the second fragment or releasing over it from the first activates the same link");

        var result = tree.RequestAction(help.Node.Id, help.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame();
        check(result == UiAccessibilityResult.Success && activation.Count == 5 && activation[^1] == "help",
            "Accessibility Invoke calls the same link callback once");

        check(Rejects("ABC", [new(0, 2, "one", () => { }), new(1, 3, "two", () => { })]) &&
            Rejects("A\u0301B", [new(1, 3, "one", () => { })]) && Rejects("ABC", [new(0, 3, "file:///example")]),
            "Links reject overlapping interaction ranges, split text elements, and unsupported external schemes");
        CheckInteractionStyles(output, check);

        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, 300, 124), new(255, 255, 255), ui.WhiteTextureId);
            paragraph.Render(ui);
        }

        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(e =>
            e.Node.Role == UiAccessibilityRole.Link && e.Node.Name == name);

        void Frame(UiInputState? input = null)
        {
            using var draw = fixture.Build(Draw, input ?? Idle);
        }

        void Key(UiKey key) => Frame(Idle with { KeyEvents = [new(key, true, default), new(key, false, default)] });

        void Click(UiVector2 start, UiVector2 end)
        {
            Frame(Idle with { MousePosition = start, LeftMousePressed = true, LeftMouseDown = true });
            Frame(Idle with { MousePosition = end, LeftMouseReleased = true });
        }
    }

    private static void CheckInteractionStyles(string output, Action<bool, string> check)
    {
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(252, 130));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetDesign(Material3Theme.Light);
        fixture.Context.SetAccessibilityTree(tree);
        var blue = new UiColor(27, 68, 177);
        var red = new UiColor(170, 34, 63);
        var green = new UiColor(24, 124, 59);
        var purple = new UiColor(111, 39, 158);
        const string label = "HHHH\nHH";
        using var text = (UiInlineText)Material.TextWithLinks(label, [new(0, label.Length, "test", () => { }, new(22, 36, Color: blue))
        {
            FocusedStyle = new(FontSize: 28, Weight: UiTextWeight.Bold, Color: red),
            HoveredStyle = new(Color: green) { Decoration = UiTextDecoration.None },
            PressedStyle = new(Color: purple) { LetterSpacing = 4 }
        }]);
        UiInlineText active = text;

        var ordinary = Capture(Idle);
        var originalWidth = text.VisualLines.Width;
        Capture(Idle with { KeyEvents = [new(UiKey.Tab, true, default), new(UiKey.Tab, false, default)] });
        var focused = Capture(Idle);
        var focusVersion = text.VisualLines.Version;
        var focusedWidth = text.VisualLines.Width;
        var link = tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Link).Node;
        var over = Idle with { MousePosition = link.ClickablePoint!.Value };
        Capture(over);
        var hovered = Capture(over);
        check(HasInk(ordinary, blue) && HasInk(focused, red) && HasInk(hovered, green) &&
            focusedWidth > originalWidth + 8 && text.VisualLines.Width == focusedWidth && text.VisualLines.Version == focusVersion,
            "Focus reflows font metrics, and hover merges its color without rebuilding the focused paragraph");
        check(LongestRow(focused, red) > LongestRow(hovered, green) + 4,
            "A hover override clears the inherited underline in the shaped link");

        Capture(over with { LeftMouseDown = true, LeftMousePressed = true });
        var held = Capture(over with { LeftMouseDown = true });
        check(HasInk(held, purple) && !HasInk(held, green) && LongestRow(held, purple) < LongestRow(focused, red) &&
            text.VisualLines.Width > focusedWidth + 8,
            "Pressed color wins over hover and focus while hover decoration and pressed letter spacing remain in effect");
        var pressedVersion = text.VisualLines.Version;
        Capture(over with { LeftMouseDown = true });
        check(text.VisualLines.Version == pressedVersion, "An unchanged pressed state reuses the shaped paragraph");
        Capture(over with { LeftMouseReleased = true });
        var released = Capture(over);
        Capture(Idle);
        var exited = Capture(Idle);
        check(HasInk(released, green) && HasInk(exited, red) && text.VisualLines.Width == focusedWidth,
            "Release restores hover style, and leaving restores keyboard focus style and removes pressed tracking");
        fixture.WriteCapturePng(Path.Combine(output, "material-text-link-pressed.png"), held);

        using var shrinking = (UiInlineText)Material.TextWithLinks(label, [new(0, label.Length, "shrink", () => { }, new(22, 36, Color: blue))
        {
            HoveredStyle = new(FontSize: 12, Color: green)
        }]);
        active = shrinking;
        Capture(Idle);
        var normal = shrinking.VisualLines.Width;
        var shrinkTarget = tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Link).Node.Bounds;
        var edge = Idle with { MousePosition = new(shrinkTarget.X + shrinkTarget.Width - 3, shrinkTarget.Y + 9) };
        Capture(edge);
        Capture(edge);
        var restored = Capture(edge);
        var restoredVersion = shrinking.VisualLines.Version;
        Capture(edge);
        Capture(edge);
        var interior = edge with { MousePosition = new(shrinkTarget.X + 4, shrinkTarget.Y + 9) };
        var settled = shrinking.VisualLines.Width == normal && shrinking.VisualLines.Version == restoredVersion;
        Capture(interior);
        var entered = Capture(interior);
        check(HasInk(restored, blue) && settled && HasInk(entered, green) && shrinking.VisualLines.Width < normal,
            "A shrinking hover style settles without a layout loop and can re-enter after pointer movement");

        byte[] Capture(UiInputState input) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, 252, 130), new(255, 255, 255), ui.WhiteTextureId);
            active.Render(ui);
        }, input);

        static bool HasInk(byte[] pixels, UiColor color) => LongestRow(pixels, color) > 0;

        static int LongestRow(byte[] pixels, UiColor color)
        {
            var values = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(pixels);
            var longest = 0;
            for (var start = 0; start < values.Length; start += 252)
            {
                var count = 0;
                foreach (var pixel in values.Slice(start, 252))
                    if (pixel == color.Rgba)
                        count++;
                longest = Math.Max(count, longest);
            }
            return longest;
        }
    }

    private static int CountNonwhitePixels(byte[] pixels)
    {
        var count = 0;
        for (var index = 0; index < pixels.Length; index += 4)
            if (pixels[index] < 240 || pixels[index + 1] < 240 || pixels[index + 2] < 240)
                count++;
        return count;
    }

    private static bool Rejects(string text, Material3TextLink[] links)
    {
        try { using var widget = Material.TextWithLinks(text, links); return false; }
        catch (ArgumentException) { return true; }
    }
}
