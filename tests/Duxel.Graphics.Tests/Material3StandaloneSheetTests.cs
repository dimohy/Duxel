using Duxel.Core;
using Duxel.Material3;

internal static class Material3StandaloneSheetTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);

        var state = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
        var backgroundClicks = 0;
        var coveredClicks = 0;
        var dismissals = 0;
        var inSheet = Dux.SizedBox(Material.Button("Sheet item", () => { }), height: 228);
        var sheet = Material.BottomSheet(inSheet, state.Binding,
            new(MaxWidth: 280, AccessibilityLabel: "In-page sheet"), () => dismissals++);
        using var stack = Dux.SizedBox(Dux.Stack(new UiStackOptions(Fit: UiStackFit.Expand),
            Dux.Stack(new UiStackOptions(UiAlignment.Center, UiStackFit.Expand),
                Dux.Positioned(Material.Button("Background action", () => backgroundClicks++), new(Left: 16, Top: 16)),
                Dux.Positioned(Material.Button("Side action", () => backgroundClicks++), new(Left: 12, Bottom: 16)),
                Dux.Positioned(Material.Button("Covered action", () => coveredClicks++), new(Bottom: 16))),
            sheet), width: 560, height: 300);
        UiWidget active = stack;
        var screen = new Screen(ui => active.Render(ui));
        var time = 0d;

        void Frame(UiVector2? point = null, bool press = false, bool release = false,
            UiKey? key = null, bool reduced = true, float elapsed = 1f / 60)
        {
            time += elapsed;
            var input = new UiInputState(point ?? new(-100, -100), point.HasValue && !release, false,
                press, release, false, false, 0, 0, key is { } pressed ? [new(pressed, true, KeyModifiers.None)] : [],
                [], default, default) { EventTimeSeconds = time };
            var frame = new UiFrameInfo(elapsed, new(640, 480), new(1, 1)) { PrefersReducedMotion = reduced };
            context.NewFrame(frame, input, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
        }

        UiAccessibilityNode? Find(string name, UiAccessibilityRole role) =>
            tree.CaptureSnapshot().Elements.Where(item => item.Node.Name == name && item.Node.Role == role)
                .Select(item => (UiAccessibilityNode?)item.Node).FirstOrDefault();
        UiAccessibilityNode Button(string name) => Find(name, UiAccessibilityRole.Button) ??
            throw new InvalidOperationException($"Missing button '{name}'.");
        UiAccessibilityNode Pane() => Find("In-page sheet", UiAccessibilityRole.Group) ??
            throw new InvalidOperationException("Missing the in-page sheet.");
        static UiVector2 Center(UiRect b) => new(b.X + b.Width / 2, b.Y + b.Height / 2);
        void ClickAt(UiVector2 point, bool reduced = true)
        {
            Frame(point, press: true, reduced: reduced);
            Frame(point, release: true, reduced: reduced);
            Frame(reduced: reduced);
        }
        void Click(string name, bool reduced = true) => ClickAt(Center(Button(name).Bounds), reduced);

        Frame();
        var covered = Center(Button("Covered action").Bounds);
        ClickAt(covered);
        check(Find("In-page sheet", UiAccessibilityRole.Group) is null && coveredClicks == 1,
            "A hidden in-page sheet exposes no pane and the background remains clickable");
        state.Value = Material3SheetValue.PartiallyExpanded;
        Frame();
        var peek = Pane();
        check(peek.Bounds == new UiRect(148, 158, 280, 150) && !peek.Modal &&
            peek.SupportsExpand && !peek.SupportsCollapse && peek.SupportsInvoke,
            $"An inline sheet is centered in its parent, supplies its own half-height surface and exposes non-modal actions ({peek.Bounds})");
        Click("Background action");
        Frame(key: UiKey.Escape);
        Click("Side action");
        ClickAt(covered);
        check(backgroundClicks == 2 && coveredClicks == 1 && state.Value == Material3SheetValue.PartiallyExpanded &&
            Find("In-page sheet", UiAccessibilityRole.Dialog) is null,
            "Only the sheet's painted rectangle owns pointer input and Escape outside the sheet keeps it open");

        Click("Expand sheet");
        var full = Pane();
        check(state.Value == Material3SheetValue.Expanded && full.Bounds.Height == 276 && full.SupportsCollapse,
            $"The handle expands the sheet to measured content and exposes collapse ({full.Bounds})");
        Click("Sheet item");
        Frame(key: UiKey.Escape);
        Frame();
        check(state.Value == Material3SheetValue.PartiallyExpanded && dismissals == 0,
            "Escape inside an expanded sheet returns to its distinct half anchor");
        Click("Sheet item");
        Frame(key: UiKey.Escape);
        Frame();
        check(state.Value == Material3SheetValue.Hidden && dismissals == 1 && Find("In-page sheet", UiAccessibilityRole.Group) is null,
            "Escape inside the partially shown sheet dismisses it and notifies once");

        state.Value = Material3SheetValue.PartiallyExpanded;
        Frame();
        var grip = Center(Button("Expand sheet").Bounds);
        Frame(grip, press: true);
        Frame(grip with { Y = grip.Y + 105 }, elapsed: .25f);
        Frame(grip with { Y = grip.Y + 105 }, release: true, elapsed: .2f);
        Frame();
        check(state.Value == Material3SheetValue.Hidden && dismissals == 2,
            "Dragging the inline sheet down past the anchor threshold dismisses it");

        state.Value = Material3SheetValue.Expanded;
        Frame();
        Click("Close sheet", reduced: false);
        check(state.Value == Material3SheetValue.Hidden && dismissals == 2,
            "An animated user dismissal waits for the sheet to finish moving before notifying");
        Frame(reduced: false, elapsed: 1);
        check(dismissals == 3, "The dismissal callback runs once after the exit spring settles");
        state.Value = Material3SheetValue.Expanded;
        Frame();
        state.Value = Material3SheetValue.Hidden;
        Frame();
        check(dismissals == 3, "Programmatic hiding does not issue a user dismissal callback");

        var compactState = new UiState<int>(1);
        var compactContent = Dux.SizedBox(Material.Text("Small sheet"), height: 75);
        using var shortSheet = Dux.SizedBox(Dux.Stack(new UiStackOptions(Fit: UiStackFit.Expand),
            Material.BottomSheet(compactContent, compactState.Binding,
                new(MaxWidth: null, SwipeEnabled: false, ShowDragHandle: false, AccessibilityLabel: "Compact inline sheet"))),
            width: 560, height: 300);
        active = shortSheet;
        Frame();
        var compact = Find("Compact inline sheet", UiAccessibilityRole.Group) ??
            throw new InvalidOperationException("Missing the compact sheet.");
        check(compact.Bounds == new UiRect(8, 233, 560, 75) && !compact.SupportsExpand && !compact.SupportsInvoke,
            $"A short sheet reaches the bottom at its coincident half anchor, and null width fills the allocation ({compact.Bounds})");
        compactContent.Options = compactContent.Options with { Height = 225 };
        Frame();
        check(compactState.Value == 2 && Find("Compact inline sheet", UiAccessibilityRole.Group)?.Bounds.Height == 225,
            "Growing a sheet with coincident anchors promotes the bound state to expanded without collapsing its visible content");

        var neverShown = Material.Text("Never shown");
        Material.BottomSheet(neverShown, new UiState<int>(0).Binding).Dispose();
        check(neverShown.IsDisposed, "A sheet owns and releases its content even if it never opens");
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            render(ui);
        }
    }
}
