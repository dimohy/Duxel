using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3ButtonGroupOverflowTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 640;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, 400));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var expanded = new UiState<bool>(false);
        var value = new UiState<bool>(false);
        var invocations = 0;
        var menuContent = Dux.Column(new UiFlexOptions(Spacing: 6, MainAxisSize: UiMainAxisSize.Min),
            Material.Switch("Popup switch", value.Binding),
            Material.TextButton("Close custom menu", () => expanded.Value = false));
        var anchor = Material.OutlinedButton("Show custom menu", () => expanded.Value = !expanded.Value);
        var fill = new UiColor(219, 231, 245);
        using var group = Dux.SizedBox(Material.ButtonGroup("Group filter popup",
        [
            new("Apply filters", () => invocations++),
            new("Reset preset", () => invocations++),
            new Material3ButtonGroupItem("Filtering",
                Content: Dux.SizedBox(Material.Switch("Inline switch", value.Binding), width: 270))
            {
                MenuContent = menuContent
            }
        ], new Material3ButtonGroupOptions(ExpandedRatio: 0)
        {
            Overflow = new(Trigger: anchor, Expanded: expanded.Binding,
                Popup: new(OffsetY: 4), Surface: new(ContainerColor: fill, CornerRadius: 10, ShadowElevation: 0))
        }), width: 575);

        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, 400), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            group.Render(ui);
        }
        byte[] Capture(UiInputState? input = null) => fixture.Capture(Draw, input, prefersReducedMotion: true, deltaTime: .2f);
        UiAccessibilityElement Find(string name, UiAccessibilityRole role = UiAccessibilityRole.Button)
            => tree.CaptureSnapshot().Elements.SingleOrDefault(item => item.Node.Name == name && item.Node.Role == role && !item.Node.Offscreen);
        void Act(string name, UiAccessibilityRole role = UiAccessibilityRole.Button, UiAccessibilityAction action = UiAccessibilityAction.Invoke)
        {
            var node = Find(name, role);
            if (node.Node.Name is null)
                throw new InvalidOperationException($"Expected {role} named {name} in the button group.");
            if (tree.RequestAction(node.Node.Id, node.RuntimeId, action, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"The group control '{name}' rejected {action}.");
            Capture();
            Capture();
        }

        Capture();
        var leading = Find("Apply filters").Node.Bounds.Width;
        var middle = Find("Reset preset").Node.Bounds.Width;
        check(leading > 0 && middle > 0 && Find("Show custom menu").Node.Name is null &&
            Find("Inline switch", UiAccessibilityRole.Switch).Node.Name is not null,
            "A custom overflow trigger is hidden when all row widgets fit");
        group.Options = new(215);
        Capture();
        var anchorWidth = Find("Show custom menu").Node.Bounds.Width;
        var narrowWidth = leading + anchorWidth + 12.1f;
        group.Options = new(narrowWidth);
        Capture();
        Act("Show custom menu");
        var popup = Find("Group filter popup", UiAccessibilityRole.Menu).Node.Bounds;
        var trigger = Find("Show custom menu").Node.Bounds;
        var pixels = Capture();
        static uint Pixel(byte[] image, int x, int y) => BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan((y * width + x) * 4, 4));
        check(expanded.Value && popup.Y >= trigger.Y + trigger.Height + 4 &&
            Pixel(pixels, (int)popup.X + 20, (int)popup.Y + 5) == fill.Rgba,
            "The custom trigger opens the configured popup at its offset and paints its themed surface");
        fixture.WriteCapturePng(Path.Combine(output, "custom-button-group-popup.png"), pixels);

        Act("Popup switch", UiAccessibilityRole.Switch, UiAccessibilityAction.Toggle);
        check(value.Value && expanded.Value && Find("Popup switch", UiAccessibilityRole.Switch).Node.Checked == true &&
            Find("Inline switch", UiAccessibilityRole.Switch).Node.Name is null,
            "An embedded menu switch writes the shared state and keeps its parent popup open");

        group.Options = new(leading + middle + anchorWidth + 24.2f);
        Capture();
        check(expanded.Value && Find("Reset preset").Node.Name is not null &&
            Find("Reset preset", UiAccessibilityRole.MenuItem).Node.Name is null &&
            Find("Popup switch", UiAccessibilityRole.Switch).Node.Checked == true && !menuContent.IsDisposed,
            "Resizing an open popup changes its items without retiring the surviving embedded controls");

        group.Options = new(575);
        Capture();
        check(!expanded.Value && Find("Group filter popup", UiAccessibilityRole.Menu).Node.Name is null &&
            Find("Inline switch", UiAccessibilityRole.Switch).Node.Checked == true && !menuContent.IsDisposed,
            "A fully visible row closes the popup and preserves the retained menu widget and switch binding");

        expanded.Value = true;
        Capture();
        check(!expanded.Value && Find("Show custom menu").Node.Name is null, "Programmatic opening is rejected while the row has no overflow");
        group.Options = new(narrowWidth);
        Capture();
        check(!expanded.Value && Find("Group filter popup", UiAccessibilityRole.Menu).Node.Name is null,
            "The overflow does not reopen by itself when the anchor returns");

        expanded.Value = true;
        Capture();
        check(Find("Popup switch", UiAccessibilityRole.Switch).Node.Checked == true, "Programmatic opening restores the same rich popup content");
        Act("Close custom menu");
        check(!expanded.Value && Find("Group filter popup", UiAccessibilityRole.Menu).Node.Name is null,
            "Custom content can dismiss the popup through the shared expanded binding");

        expanded.Value = true;
        Capture();
        Capture(new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0,
            [new(UiKey.Escape, true, KeyModifiers.None)], [], default, default));
        Capture();
        check(!expanded.Value && invocations == 0, "Escape closes a custom popup without invoking any of its commands");
        group.Dispose();
        check(menuContent.IsDisposed && anchor.IsDisposed, "Disposing the button group releases its retained menu content and anchor");
    }
}
