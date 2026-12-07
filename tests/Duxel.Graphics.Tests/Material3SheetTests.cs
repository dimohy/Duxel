using Duxel.Core;
using Duxel.Material3;

internal static class Material3SheetTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);

        var state = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        var content = Dux.SizedBox(Material.Button("Sheet row", () => { }), height: 120);
        var bodyClicks = 0;
        using var sheet = Material.BottomSheetScaffold(Material.Button("Body behind the sheet", () => bodyClicks++),
            content, state.Binding, options: new(Height: 320, PeekHeight: 64, MaxWidth: 280, AllowHidden: true, ReducedMotion: true));
        UiWidget active = sheet;
        var width = 640f;
        var height = 480f;
        var time = 0d;
        var screen = new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            active.Render(ui);
        });

        void Frame(UiVector2? point = null, bool press = false, bool release = false, float elapsed = 1f / 60)
        {
            time += elapsed;
            var input = new UiInputState(point ?? new(-100, -100), point.HasValue && !release, false,
                press, release, false, false, 0, 0, [], [], default, default) { EventTimeSeconds = time };
            context.NewFrame(new(elapsed, new(width, height), new(1, 1)), input,
                new(0, 0, width, height), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
        }

        UiAccessibilityNode Node(string name)
            => tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name).Node;

        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

        void Click(string name)
        {
            var point = Center(Node(name).Bounds);
            Frame(point, press: true);
            Frame(point, release: true);
            Frame();
        }

        void SlideGrip(string label, float distance)
        {
            var start = Center(Node(label).Bounds);
            var end = start with { Y = start.Y + distance };
            Frame(start, press: true);
            Frame(end, elapsed: .25f);
            Frame(end, elapsed: .2f);
            Frame(end, release: true);
            Frame();
        }

        Frame();
        var peekGripY = Node("Expand sheet").Bounds.Y;
        Click("Expand sheet");
        var expandedGripY = Node("Hide sheet").Bounds.Y;
        check(state.Value == Material3SheetValue.Expanded && peekGripY - expandedGripY == 104,
            $"Content and grip determine the expanded anchor ({peekGripY} to {expandedGripY})");

        SlideGrip("Hide sheet", 100);
        check(state.Value == Material3SheetValue.PartiallyExpanded && Node("Expand sheet").Bounds.Y == peekGripY,
            "A downward drag can settle at the intermediate sheet anchor");
        SlideGrip("Expand sheet", 43);
        check(state.Value == Material3SheetValue.Hidden && Node("Sheet row").Offscreen,
            "A downward drag from the peek can settle at the hidden sheet anchor");
        Click("Body behind the sheet");
        check(bodyClicks == 1 && state.Value == Material3SheetValue.Hidden,
            "A hidden sheet leaves the underlying page interactive");

        state.Value = Material3SheetValue.Expanded;
        Frame();
        Click("Hide sheet");
        check(state.Value == Material3SheetValue.Hidden, "The expanded handle hides the sheet when the hidden anchor is enabled");
        state.Value = Material3SheetValue.Expanded;
        Frame();
        content.Options = content.Options with { Height = 200 };
        Frame();
        var grownGripY = Node("Hide sheet").Bounds.Y;
        check(grownGripY == expandedGripY - 80, "Changing a retained child's desired height moves the expanded anchor");
        height = 150;
        Frame();
        check(Node("Hide sheet").Bounds.Y == 8 && state.Value == Material3SheetValue.Expanded,
            $"A shorter viewport caps the expanded sheet at its top ({Node("Hide sheet").Bounds.Y})");
        height = 45;
        Frame();
        check(Node("Hide sheet").Bounds.Y == 8 && Node("Hide sheet").Bounds.Height <= 29,
            "A viewport shorter than the handle clips the handle without overflowing layout");
        height = 480;
        Frame();
        check(Node("Hide sheet").Bounds.Y == grownGripY, "Restoring the viewport restores the measured expanded height");

        var expandedOrHidden = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        using var withoutPeek = Material.BottomSheetScaffold(Material.Text("Background without peek"),
            Dux.SizedBox(Material.Text("No peek content"), height: 128), expandedOrHidden.Binding,
            options: new(Height: 320, AllowHidden: true, SkipPartiallyExpanded: true, ReducedMotion: true));
        active = withoutPeek;
        Frame();
        check(!Node("No peek content").Offscreen && expandedOrHidden.Value == Material3SheetValue.PartiallyExpanded,
            "An unavailable partial request displays the expanded anchor while retaining the requested state");
        SlideGrip("Hide sheet", 150);
        check(expandedOrHidden.Value == Material3SheetValue.Hidden,
            "With no intermediate anchor a downward drag can settle directly at hidden");

        var coincident = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        var shortContent = Dux.SizedBox(Material.Text("Short body"), height: 12);
        using var shortSheet = Material.BottomSheetScaffold(Material.Text("Short sheet background"),
            shortContent, coincident.Binding,
            options: new(Height: 320, PeekHeight: 72, ReducedMotion: true));
        active = shortSheet;
        Frame();
        check(!Node("Expand sheet").Enabled && !Node("Short body").Offscreen,
            "A peek coinciding with the measured sheet height exposes no redundant handle action");
        var shortGripY = Node("Expand sheet").Bounds.Y;
        shortContent.Options = shortContent.Options with { Height = 110 };
        Frame();
        check(Node("Expand sheet").Enabled && Node("Expand sheet").Bounds.Y == shortGripY &&
            coincident.Value == Material3SheetValue.PartiallyExpanded,
            "Growing content restores an intermediate anchor without replacing the requested binding");

        var empty = Dux.SizedBox(Material.Button("Initially empty sheet row", () => { }), height: 0);
        coincident.Value = Material3SheetValue.Expanded;
        using var emptySheet = Material.BottomSheetScaffold(Material.Text("Empty sheet background"), empty, coincident.Binding,
            options: new(Height: 320, PeekHeight: 0, ShowDragHandle: false, ReducedMotion: true));
        active = emptySheet;
        Frame();
        check(Node("Initially empty sheet row").Offscreen, "A sheet with no content or handle has only the hidden position");
        empty.Options = empty.Options with { Height = 50 };
        Frame();
        check(!Node("Initially empty sheet row").Offscreen && coincident.Value == Material3SheetValue.Expanded,
            "Adding content restores the requested expanded position from zero height");

        using var nested = Dux.Column(new UiFlexOptions(Spacing: 6),
            Dux.SizedBox(Material.Text("Before the scaffold"), height: 30),
            Dux.Flexible(Material.BottomSheetScaffold(Material.Text("Nested background"),
                Dux.Column(new UiFlexOptions(Spacing: 0),
                    Dux.SizedBox(Material.Text("Tall first row"), height: 220),
                    Dux.SizedBox(Material.Text("Tall second row"), height: 220)),
                coincident.Binding, options: new(Height: 320, AllowHidden: true, ReducedMotion: true))));
        active = nested;
        Frame();
        var initialPanelHeight = Node("Sheet content").Bounds.Height;
        var head = Node("Hide sheet").Bounds;
        var firstRow = Node("Tall first row");
        check(initialPanelHeight == 272 && !firstRow.Offscreen,
            $"A parent can measure the scaffold before its first render and tall content fits a scrolling sheet (panel={initialPanelHeight}, handle={head}, first row={firstRow.Bounds})");
        height = 220;
        Frame();
        var shortPanelHeight = Node("Sheet content").Bounds.Height;
        height = 480;
        Frame();
        var restoredPanelHeight = Node("Sheet content").Bounds.Height;
        check(initialPanelHeight > shortPanelHeight && restoredPanelHeight == initialPanelHeight,
            $"A scaffold inside a flexible parent restores its size after the parent grows ({initialPanelHeight} to {shortPanelHeight} to {restoredPanelHeight})");

        UiAccessibilityElement Surface() => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Name == "Bottom sheet" && item.Node.Role == UiAccessibilityRole.Group);
        UiAccessibilityResult Request(UiAccessibilityElement surface, UiAccessibilityAction action) =>
            tree.RequestAction(surface.Node.Id, surface.RuntimeId, action, wait: false);
        active = sheet;
        state.Value = Material3SheetValue.PartiallyExpanded;
        Frame();
        var partial = Surface();
        check(partial.Node.Expansion == UiAccessibilityExpansionState.PartiallyExpanded && partial.Node.SupportsExpand
            && !partial.Node.SupportsCollapse && partial.Node.DismissLabel == "Hide sheet",
            "The standard sheet exposes expansion and independent dismissal on its partly visible surface");
        check(Request(partial, UiAccessibilityAction.Collapse) == UiAccessibilityResult.InvalidOperation,
            "A partly expanded sheet rejects a collapse request");
        check(Request(partial, UiAccessibilityAction.Expand) == UiAccessibilityResult.Success,
            "The standard sheet surface accepts accessibility expansion");
        Frame();
        Frame();
        var expanded = Surface();
        check(state.Value == Material3SheetValue.Expanded && expanded.RuntimeId == partial.RuntimeId
            && expanded.Node.Expansion == UiAccessibilityExpansionState.Expanded && !expanded.Node.SupportsExpand && expanded.Node.SupportsCollapse,
            "Expanding the standard sheet updates the binding and the action on the same accessible element");
        Request(expanded, UiAccessibilityAction.Collapse);
        Frame();
        Frame();
        check(state.Value == Material3SheetValue.PartiallyExpanded && Surface().Node.SupportsExpand,
            "Collapsing the standard sheet restores the peek and makes expansion available");
        Request(Surface(), UiAccessibilityAction.Invoke);
        Frame();
        Frame();
        check(state.Value == Material3SheetValue.Hidden && Surface().Node.Offscreen &&
            Request(Surface(), UiAccessibilityAction.Expand) == UiAccessibilityResult.Unavailable,
            "Dismissal hides the standard sheet and removes its actionable surface");
        active = shortSheet;
        Frame();
        check(!Surface().Node.SupportsInvoke, "A standard sheet without a hidden anchor has no dismissal action");
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}
