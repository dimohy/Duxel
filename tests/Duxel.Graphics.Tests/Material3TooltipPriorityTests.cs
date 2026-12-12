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
        check(tree.TryGet(Find("Second anchor")!.Value.Id, out var secondAnchor) &&
            tree.RequestAction(secondAnchor.Node.Id, secondAnchor.RuntimeId, UiAccessibilityAction.LongPress, wait: false) == UiAccessibilityResult.Success,
            "The second anchor accepts an accessible show request while another tooltip is open");
        _ = Frame(onFirst);
        check(first.IsVisible && !second.IsVisible, "An accessible show request keeps the Android programmatic priority beneath hover");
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
        VerifyAccessibleOpen(check);
    }

    private static void VerifyAccessibleOpen(Action<bool, string> check)
    {
        const int width = 570;
        const int height = 330;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var passive = new Material3TooltipState();
        var detailed = new Material3TooltipState();
        var clicks = 0;
        var holds = 0;
        using var view = Dux.Column(new UiFlexOptions(Spacing: 20),
            Material.Label(Material.Button("Passive label anchor", () => { }), "Passive label", isPersistent: true),
            Material.PlainTooltip(Material.Button("Openable anchor", () => clicks++), Material.Text("Plain details"),
                "Accessible plain tooltip", passive, new(Position: UiPopupPosition.After) { ShowActionLabel = "Show plain details" }),
            Material.RichTooltip(Material.ListItem(() => clicks++, "Row with own hold",
                    options: new() { LongClickLabel = "Open row actions" }, onLongClick: () => holds++),
                Material.Text("Rich details"), "Accessible rich tooltip", detailed,
                options: new(Position: UiPopupPosition.After, Persistent: true) { ShowActionLabel = "Show rich details" }),
            Material.PlainTooltip(Material.Button("Manual anchor", () => { }), Material.Text("Manual details"),
                "Manual tooltip", options: new(EnableUserInput: false)));
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        void Frame(float delta = 1f / 60) => _ = fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 16);
            view.Render(ui);
        }, idle, prefersReducedMotion: true, deltaTime: delta);
        UiAccessibilityElement? Find(string name, UiAccessibilityRole? role = null) => tree.CaptureSnapshot().Elements
            .Where(e => e.Node.Name == name && (!role.HasValue || e.Node.Role == role))
            .Select(e => (UiAccessibilityElement?)e).FirstOrDefault();
        bool Request(string name, UiAccessibilityAction action, UiAccessibilityRole role = UiAccessibilityRole.Button)
        {
            var element = Find(name, role) ?? throw new InvalidOperationException($"Missing accessibility node {name} ({role}).");
            return tree.RequestAction(element.Node.Id, element.RuntimeId, action, wait: false) == UiAccessibilityResult.Success;
        }

        Frame();
        var anchor = Find("Openable anchor")!.Value.Node;
        check(anchor.LongPressLabel == "Show plain details" && anchor.SupportsInvoke &&
            Find("Manual anchor")?.Node.LongPressLabel is null && Find("Passive label")?.Node.Focusable == false,
            "The tooltip adds a localized show action without replacing Invoke or adding one to disabled-input and passive anchors");
        var plainRequest = Request("Openable anchor", UiAccessibilityAction.LongPress);
        Frame();
        var plain = Find("Accessible plain tooltip");
        var passiveLabel = Find("Passive label");
        check(plainRequest && passive.IsVisible && plain?.Node.ParentId == anchor.Id && clicks == 0 && passiveLabel is not null,
            $"Accessible long press opens the actual tooltip under its anchor without clicking it or replacing a passive label " +
            $"(queued={plainRequest}, open={passive.IsVisible}, associated={plain?.Node.ParentId == anchor.Id}, clicks={clicks}, label={passiveLabel is not null})");
        Frame(1.6f);
        check(!passive.IsVisible && Find("Accessible plain tooltip") is null,
            "A tooltip opened through the accessible action closes after its display interval");

        var row = Find("Row with own hold", UiAccessibilityRole.Button)!.Value.Node;
        check(row.LongPressLabel == "Open row actions" && Find("Show rich details") is { } show && show.Node.ParentId == row.Id,
            "A target with an existing long-press exposes tooltip help as a separate child action");
        var rowRequest = Request("Row with own hold", UiAccessibilityAction.LongPress);
        Frame();
        check(rowRequest && holds == 1 && !detailed.IsVisible, "The original anchor long press keeps its behavior");
        var fallbackRequest = Request("Show rich details", UiAccessibilityAction.Invoke);
        Frame();
        Frame(1.6f);
        check(fallbackRequest && detailed.IsVisible && holds == 1 && clicks == 0,
            "The separate show action opens persistent rich help without invoking either anchor action");
    }
}
