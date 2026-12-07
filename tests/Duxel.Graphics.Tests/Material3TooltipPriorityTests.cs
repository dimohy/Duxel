using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3TooltipPriorityTests
{
    internal static void Run(Action<bool, string> check)
    {
        const int width = 680;
        const int height = 215;
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var first = new Material3TooltipState();
        var second = new Material3TooltipState();
        var otherGroup = new Material3TooltipState(new Material3TooltipGroup());
        var leftColor = new UiColor(33, 78, 110);
        var rightColor = new UiColor(145, 58, 34);
        using var example = Dux.Row(new UiFlexOptions(Spacing: 105, MainAxisSize: UiMainAxisSize.Min),
            Material.PlainTooltip(Material.Button("First anchor", () => { }), Material.Text("First body"), "First help", first,
                new(Position: UiPopupPosition.Below, Persistent: true, ContainerColor: leftColor)),
            Material.RichTooltip(Material.Button("Second anchor", () => { }), Material.Text("Second body"), "Second help", second,
                options: new(Position: UiPopupPosition.Below, Persistent: true, ContainerColor: rightColor)),
            Material.PlainTooltip(Material.Button("Other anchor", () => { }), Material.Text("Other body"), "Other help", otherGroup,
                new(Position: UiPopupPosition.Below)));
        byte[] Frame(UiInputState? input = null, float dt = 1f / 60) => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 19);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            example.Render(ui);
        }, input ?? idle, prefersReducedMotion: true, deltaTime: dt);
        UiAccessibilityNode? Find(string name) => tree.CaptureSnapshot().Elements.Where(item => item.Node.Name == name)
            .Select(item => (UiAccessibilityNode?)item.Node).FirstOrDefault();
        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        static UiColor Pixel(byte[] data, UiRect bounds)
            => new(BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan((((int)bounds.Y + 8) * width + (int)bounds.X + 6) * 4, 4)));

        _ = Frame();
        var left = Center(Find("First anchor")!.Value.Bounds);
        var right = Center(Find("Second anchor")!.Value.Bounds);
        var onFirst = idle with { MousePosition = left };
        var onSecond = idle with { MousePosition = right };

        var firstFrame = Frame(onFirst);
        var firstBounds = Find("First help")!.Value.Bounds;
        var switched = Frame(onSecond);
        var secondBounds = Find("Second help")?.Bounds ?? default;
        check(!first.IsVisible && second.IsVisible && Find("First help") is null && Find("First body") is null
            && Pixel(firstFrame, firstBounds) == leftColor && Pixel(switched, firstBounds) != leftColor
            && Pixel(switched, secondBounds) == rightColor,
            "Hover hands off between PlainTooltip and RichTooltip without a stale surface or accessibility child");
        _ = Frame(onFirst);
        check(first.IsVisible && !second.IsVisible && Find("Second help") is null,
            "A newer hover also wins when its anchor is drawn before the former tooltip");

        second.Show();
        _ = Frame(onFirst);
        check(first.IsVisible && !second.IsVisible, "Programmatic Show cannot replace a hover tooltip with higher priority");
        first.Dismiss();
        _ = Frame();
        second.Show();
        first.Show();
        _ = Frame();
        check(first.IsVisible && !second.IsVisible && Find("First help") is not null,
            "When two programmatic requests share a frame the later Show wins regardless of render order");
        second.Show();
        first.Show();
        _ = Frame();
        check(first.IsVisible && !second.IsVisible,
            "A newer Show for an already visible tooltip outranks an older pending request");
        otherGroup.Show();
        _ = Frame();
        check(first.IsVisible && otherGroup.IsVisible && Find("First help") is not null && Find("Other help") is not null,
            "Independent Material tooltip groups can display their own help in the same window");
        _ = Frame(dt: 1.25f);
        otherGroup.Show();
        _ = Frame(dt: .35f);
        check(otherGroup.IsVisible, "Calling Show again renews the timeout of a programmatic tooltip");
        otherGroup.Dismiss();
        _ = Frame();

        _ = Frame(onSecond with { IsTouchContact = true, LeftMousePressed = true, LeftMouseDown = true });
        _ = Frame(onSecond with { IsTouchContact = true, LeftMouseDown = true }, .55f);
        _ = Frame(onSecond with { IsTouchContact = true, LeftMouseReleased = true });
        check(!first.IsVisible && second.IsVisible && Find("Second help") is not null,
            "A long press replaces a programmatically shown tooltip in the shared group");
        _ = Frame(onFirst);
        check(!first.IsVisible && second.IsVisible && Find("First help") is null,
            "Hover cannot take ownership away from the higher priority long-press tooltip");
        second.Dismiss();
        _ = Frame();
        _ = Frame(onFirst);
        check(first.IsVisible && !second.IsVisible, "After dismissal a new pointer entry can acquire the tooltip group");
    }
}
