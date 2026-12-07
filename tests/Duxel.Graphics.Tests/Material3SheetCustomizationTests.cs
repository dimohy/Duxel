using Duxel.Core;
using Duxel.Material3;

internal static class Material3SheetCustomizationTests
{
    internal static void Run(Action<bool, string> check)
    {
        foreach (var type in new[] { "standalone", "scaffold", "modal" })
            CheckSheet(check, type);
    }

    private static void CheckSheet(Action<bool, string> check, string type)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);

        var state = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
        var decorations = 0;
        var appearance = Dux.SizedBox(Material.Button("Decorative label", () => decorations++), 112, 60);
        var content = Dux.SizedBox(Material.Text("Inset body"), height: 260);
        var insets = new Material3SheetContentInsets(18, 9, 22, 11);
        const string label = "Fixture sheet";
        const string close = "Close fixture";
        using var sheet = type switch
        {
            "standalone" => Dux.SizedBox(Material.BottomSheet(content, state.Binding,
                new(MaxWidth: 330, ReducedMotion: true, AccessibilityLabel: label, ContentInsets: insets),
                closeLabel: close, dragHandle: appearance), width: 500, height: 420),
            "scaffold" => Material.BottomSheetScaffold(Material.Text("Background"), content, state.Binding,
                options: new(Height: 420, PeekHeight: 80, MaxWidth: 330, AllowHidden: true, ReducedMotion: true,
                    AccessibilityLabel: label, ContentInsets: insets), hideLabel: close, dragHandle: appearance),
            _ => Material.ModalBottomSheet(label, state.Binding, content,
                new(MaxWidth: 330, ReducedMotion: true, ContentInsets: insets), closeLabel: close, dragHandle: appearance),
        };
        var screen = new Screen(sheet);
        var time = 0d;
        void Frame(UiVector2? point = null, bool press = false, bool release = false, float elapsed = 1f / 60,
            UiKey? key = null)
        {
            time += elapsed;
            var input = new UiInputState(point ?? new(-100, -100), point.HasValue && !release, false,
                press, release, false, false, 0, 0, key is { } pressed ? [new(pressed, true, KeyModifiers.None)] : [],
                [], default, default) { EventTimeSeconds = time };
            context.NewFrame(new(elapsed, new(640, 480), new(1, 1)), input, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
        }
        UiAccessibilityNode Node(string name, UiAccessibilityRole role) =>
            tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name && item.Node.Role == role).Node;
        UiVector2 GripCenter()
        {
            var bounds = Node(close, UiAccessibilityRole.Button).Bounds;
            return new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        }

        Frame();
        var pane = Node(label, type == "modal" ? UiAccessibilityRole.Dialog : UiAccessibilityRole.Group);
        var grip = Node(close, UiAccessibilityRole.Button);
        var body = Node("Inset body", UiAccessibilityRole.Label);
        check(grip.Bounds.Width == 112 && grip.Bounds.Height == 60 && grip.Bounds.Y >= pane.Bounds.Y + 9 &&
            body.Bounds.X >= pane.Bounds.X + 18 && body.Bounds.Y >= grip.Bounds.Y + 60 &&
            (type == "modal" || pane.Bounds.Height == 340),
            $"A {type} sheet measures its custom grip and pads the grip and body ({pane.Bounds}, {grip.Bounds}, {body.Bounds})");
        check(!tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == "Decorative label") && pane.SupportsInvoke,
            $"The {type} custom visual preserves the sheet's accessible actions without a second control");

        var start = GripCenter();
        var end = start with { Y = start.Y + 120 };
        Frame(start, press: true);
        Frame(end, elapsed: .25f);
        Frame(end, release: true, elapsed: .2f);
        Frame();
        check(state.Value != Material3SheetValue.Expanded && decorations == 0,
            $"Dragging a {type} custom grip settles at a lower anchor and does not invoke the decoration");

        state.Value = Material3SheetValue.Expanded;
        Frame();
        start = GripCenter();
        Frame(start, press: true);
        Frame(start, release: true);
        Frame();
        check(state.Value == Material3SheetValue.Hidden && decorations == 0,
            $"Clicking a {type} custom grip invokes the sheet's close action");

        state.Value = Material3SheetValue.Expanded;
        Frame();
        Frame(key: UiKey.Tab);
        var focused = Node(close, UiAccessibilityRole.Button).Focused;
        Frame(key: UiKey.Enter);
        Frame();
        check(focused && state.Value == Material3SheetValue.Hidden && decorations == 0,
            $"Tab focuses the {type} handle and Enter closes the sheet without activating the decoration");
    }

    private sealed class Screen(UiWidget widget) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            widget.Render(ui);
        }
    }
}
