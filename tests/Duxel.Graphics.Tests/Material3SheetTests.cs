using Duxel.Core;
using Duxel.Material3;

internal static class Material3SheetTests
{
    internal static void Run(Action<bool, string> check)
    {
        var anchors = new Material3SheetAnchors(300, 100, HasHidden: false);
        var thresholds = new Material3SheetGestureThresholds(Position: 90, Velocity: 200);
        const Material3SheetValue hiddenAnchor = Material3SheetValue.Hidden;
        const Material3SheetValue partialAnchor = Material3SheetValue.PartiallyExpanded;
        const Material3SheetValue expandedAnchor = Material3SheetValue.Expanded;
        check(anchors.Settle(170, 60, thresholds) == partialAnchor &&
            anchors.Settle(192, 60, thresholds) == expandedAnchor,
            "A slow moving release must cross the configured distance in its direction of travel");
        check(anchors.Settle(170, 200, thresholds) == expandedAnchor &&
            anchors.Settle(170, 199, thresholds) == partialAnchor &&
            anchors.Settle(230, -200, thresholds) == partialAnchor,
            "A fling at the configured speed selects the next anchor and uses the release direction");
        check(anchors.Settle(170, 0, thresholds) == partialAnchor &&
            anchors.Settle(225, 0, thresholds) == expandedAnchor &&
            anchors.Settle(100, -250, thresholds) == partialAnchor,
            "A stationary release selects the nearest legal anchor and never settles in disabled Hidden");
        var all = anchors with { HasHidden = true };
        var scaffoldAnchors = all with { PartialFirst = true };
        check(all.Settle(50, 0, thresholds) == partialAnchor && scaffoldAnchors.Settle(50, 0, thresholds) == hiddenAnchor &&
            scaffoldAnchors.Settle(200, 0, thresholds) == expandedAnchor &&
            (scaffoldAnchors with { PartialHeight = null }).Settle(150, 0, thresholds) == expandedAnchor,
            "A stationary midpoint uses registration order, including the scaffold's Hidden after PartiallyExpanded");
        check((all with { PartialHeight = 300 }).Settle(300, 0, thresholds) == expandedAnchor &&
            (scaffoldAnchors with { PartialHeight = 0 }).Settle(0, 0, thresholds) == hiddenAnchor &&
            all.Settle(300, -400, thresholds) == expandedAnchor,
            "An exact anchor stays in place, with coincident positions resolved in registration order");
        check(all.DampenRelease(62.5f, -1000, thresholds) == -250 &&
            all.DampenRelease(62.5f, -500, thresholds) == -200 &&
            all.DampenRelease(62.5f, -100, thresholds) == -25,
            "Boundary damping squares the remaining distance fraction and preserves the configured fling threshold");
        check(all.DampenRelease(125, -1000, thresholds) == -1000 && all.DampenRelease(50, 9000, thresholds) == 8000 &&
            all.DampenRelease(150, -9000, thresholds) == -8000 && anchors.DampenRelease(50, -1000, thresholds) == -1000,
            "Boundary damping only affects nearby downward releases with a hidden anchor and starts from a capped speed");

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

        UiAccessibilityNode Node(string name, UiAccessibilityRole? role = null)
            => tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name &&
                (role is null || item.Node.Role == role)).Node;

        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

        void Click(string name)
        {
            var point = Center(Node(name).Bounds);
            Frame(point, press: true);
            Frame(point, release: true);
            Frame();
        }

        void SlideGrip(string label, float distance)
            => Slide(Center(Node(label).Bounds), distance);

        void Slide(UiVector2 start, float distance)
        {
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

        var filling = new Material3SheetState(Material3SheetValue.PartiallyExpanded);
        var allocation = Dux.SizedBox(Material.BottomSheetScaffold(
            Material.Button("Page below the app bar", () => { }), Dux.SizedBox(Material.Text("Measured sheet"), height: 120),
            filling, topBar: Dux.SizedBox(Material.Button("Scaffold app bar", () => { }), height: 64),
            snackbarHost: Dux.SizedBox(Material.Button("Scaffold snackbar", () => { }), height: 28),
            options: new(ReducedMotion: true)), height: 580);
        using (allocation)
        {
            active = allocation;
            height = 640;
            Frame();
            var appBar = Node("Scaffold app bar").Bounds;
            var page = Node("Page below the app bar").Bounds;
            var snackbar = Node("Scaffold snackbar").Bounds;
            check(filling.RequireOffset() == 524 && page.Y - appBar.Y == 64 && snackbar.Y == appBar.Y + 496,
                $"Default scaffold fills 580 units and places the body and snackbar relative to the app bar and peek (offset={filling.RequireOffset()}, app bar={appBar}, body={page}, snackbar={snackbar})");
            allocation.Options = allocation.Options with { Height = 260 };
            Frame();
            check(filling.RequireOffset() == 204 && Node("Scaffold snackbar").Bounds.Y == snackbar.Y - 320,
                "Resizing a default scaffold moves the sheet and the snackbar with the new bottom edge");
            check(filling.TryExpand(), "The default-height scaffold retains its content-based expanded anchor");
            Frame();
            check(filling.RequireOffset() == 92 && Node("Scaffold snackbar").Bounds.Y == appBar.Y + 232,
                "Expanded sheet height follows its content and the snackbar returns to the measured bottom");
            allocation.Options = allocation.Options with { Height = 32 };
            Frame();
            check(filling.RequireOffset() == 0 && Node("Scaffold app bar").Bounds.Height == 32,
                "A scaffold shorter than its top bar constrains both the app bar and the expanded sheet");
        }
        height = 480;

        var fitting = new Material3SheetState(Material3SheetValue.PartiallyExpanded);
        using (var unbounded = Dux.Column(new UiFlexOptions(MainAxisSize: UiMainAxisSize.Min),
            Material.BottomSheetScaffold(Dux.SizedBox(Material.Text("Short page"), height: 40),
                Dux.SizedBox(Material.Text("Short details"), height: 100), fitting,
                topBar: Dux.SizedBox(Material.Text("Short page app bar"), height: 64), options: new(ReducedMotion: true))))
        {
            active = unbounded;
            Frame();
            check(fitting.RequireOffset() == 104,
                $"Without a vertical bound the scaffold fits the 64-unit bar, 40-unit page and 56-unit peek (offset={fitting.RequireOffset()})");
        }

        var scaffoldState = new Material3BottomSheetScaffoldState();
        UiScrollView? pageScroll = null;
        Material3ScaffoldPadding? pageInsets = null;
        using (var withState = Material.BottomSheetScaffold(padding =>
        {
            pageInsets = padding;
            return pageScroll = Dux.ScrollView(padding.Apply(Dux.Column(new UiFlexOptions(),
                Dux.SizedBox(Material.Text("Scrollable page"), height: 420),
                Material.Button("Last scrollable action", static () => { }))));
        }, Dux.SizedBox(Material.Text("Standard sheet content"), height: 150), scaffoldState,
            options: new(Height: 320, PeekHeight: 64, ReducedMotion: true)))
        {
            active = withState;
            Frame();
            check(pageInsets?.Insets == new UiEdgeInsets(Bottom: 64)
                && scaffoldState.BottomSheetState.CurrentValue == partialAnchor && !scaffoldState.BottomSheetState.TryHide(),
                "The standard scaffold state starts at the peek and supplies only its bottom body padding");
            var scroll = pageScroll!;
            var sheetTop = Node("Bottom sheet").Bounds.Y;
            scroll.Offset = new(0, scroll.VerticalScrollRange);
            Frame();
            var lastAction = Node("Last scrollable action");
            check(!lastAction.Offscreen && MathF.Abs(lastAction.Bounds.Y + lastAction.Bounds.Height - sheetTop) <= 1,
                $"Applying peek padding inside scrolling content exposes the last action above the sheet ({lastAction.Bounds}, sheet top {sheetTop})");
            scaffoldState.SnackbarHostState.ShowSnackbar("Scaffold queue notice", duration: Material3SnackbarDuration.Indefinite);
            Frame();
            var notice = Node("Scaffold queue notice", UiAccessibilityRole.Label);
            check(!notice.Offscreen && notice.Bounds.Y < sheetTop, "The default host renders the scaffold state's snackbar queue");
            scaffoldState.SnackbarHostState.Dismiss();
            Frame();
            check(!tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == "Scaffold queue notice" && !item.Node.Offscreen),
                "Dismissing the notice clears the default scaffold host");
        }

        var zeroPeek = new Material3BottomSheetScaffoldState();
        using (var zeroSheet = Material.BottomSheetScaffold(Material.Text("Zero peek page"),
            Dux.SizedBox(Material.Text("Zero peek sheet"), height: 120), zeroPeek,
            options: new(Height: 320, PeekHeight: 0, ReducedMotion: true)))
        {
            active = zeroSheet;
            Frame();
            var position = zeroPeek.BottomSheetState;
            check(position.HasPartiallyExpandedState && position.CurrentValue == partialAnchor && position.RequireOffset() == 320,
                "A zero peek initializes at the coincident partial position");
            position.TryExpand();
            Frame();
            Frame();
            check(!position.HasPartiallyExpandedState && position.CurrentValue == expandedAnchor && !Node("Bottom sheet").SupportsInvoke,
                "A zero peek is dropped after leaving it, and default state does not advertise dismissal");
            position.TryPartiallyExpand();
            Frame();
            check(!position.HasPartiallyExpandedState && position.CurrentValue == expandedAnchor,
                "Requesting a missing zero peek does not recreate the retired anchor");
            check(!position.TryHide(), "Programmatic Hide stays disabled for the default standard sheet");
            var grip = OnlyGripCenter();
            Frame(grip, press: true);
            Frame(grip, release: true);
            Frame();
            check(position.CurrentValue == expandedAnchor, "A click on the zero-peek drag handle leaves the expanded sheet in place");
            Slide(grip, 125);
            check(position.CurrentValue == hiddenAnchor && position.RequireOffset() == 320 && !position.IsVisible,
                "Releasing the zero-peek handle near the bottom settles at the measured Hidden anchor");
            check(position.TryShow(), "Show can reopen the sheet from the gesture-only Hidden anchor");
            Frame();
            check(position.CurrentValue == expandedAnchor && position.IsVisible && !position.HasPartiallyExpandedState,
                "Reopening after a zero-peek drag goes directly to Expanded");
        }

        var vetoCalls = 0;
        var vetoZeroPeek = new Material3SheetState(expandedAnchor, Material3SheetValues.Expanded, value =>
        {
            if (value != hiddenAnchor)
                return true;
            vetoCalls++;
            return false;
        });
        using (var vetoSheet = Material.BottomSheetScaffold(Material.Text("Veto page"),
            Dux.SizedBox(Material.Text("Veto sheet"), height: 120), vetoZeroPeek,
            options: new(Height: 320, PeekHeight: 0, ReducedMotion: true)))
        {
            active = vetoSheet;
            Frame();
            Slide(OnlyGripCenter(), 125);
            check(vetoCalls == 1 && vetoZeroPeek.CurrentValue == expandedAnchor && vetoZeroPeek.RequireOffset() == 152,
                "The transition guard can veto a gesture-only Hidden anchor without losing the expanded position");
        }

        UiVector2 OnlyGripCenter() => Center(tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Role == UiAccessibilityRole.Button && !item.Node.Offscreen).Node.Bounds);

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

        var rejected = 0;
        var tracked = new Material3SheetState(Material3SheetValue.PartiallyExpanded,
            Material3SheetValues.PartiallyExpanded | Material3SheetValues.Expanded, anchor =>
            {
                if (anchor != Material3SheetValue.Expanded)
                    return true;
                rejected++;
                return false;
            });
        using (var trackedScaffold = Material.BottomSheetScaffold(Material.Text("Tracked background"),
            Dux.SizedBox(Material.Text("Tracked scaffold"), height: 150), tracked,
            options: new(Height: 320, PeekHeight: 80, ReducedMotion: true)))
        {
            active = trackedScaffold;
            Frame();
            check(tracked.IsVisible && tracked.HasPartiallyExpandedState && tracked.RequireOffset() == 240 &&
                !Surface().Node.SupportsInvoke && !tracked.TryHide(),
                "The tracked scaffold derives its enabled positions from the state and exposes its measured offset");
            Click("Expand sheet");
            check(rejected == 1 && tracked.TargetValue == Material3SheetValue.PartiallyExpanded &&
                tracked.CurrentValue == Material3SheetValue.PartiallyExpanded,
                "The tracked scaffold keeps its position when the guard rejects handle activation");
        }
        var expandedOnly = new Material3SheetState(Material3SheetValue.Hidden,
            Material3SheetValues.Hidden | Material3SheetValues.Expanded);
        using var trackedInline = Dux.SizedBox(Material.BottomSheet(Dux.SizedBox(Material.Text("Tracked inline"), height: 150),
            expandedOnly, new(ShowDragHandle: false, ReducedMotion: true)), height: 300);
        active = trackedInline;
        Frame();
        check(!expandedOnly.HasPartiallyExpandedState && !expandedOnly.TryPartiallyExpand() && expandedOnly.TryShow() &&
            expandedOnly.TargetValue == expandedAnchor, "Show expands a tracked in-page sheet whose partial position is disabled");
        Frame();
        check(expandedOnly.CurrentValue == expandedAnchor && expandedOnly.IsVisible && expandedOnly.RequireOffset() == 150,
            "The tracked in-page sheet reports its settled expanded height relative to its own allocation");
        check(expandedOnly.TryHide(), "An enabled Hidden position can be requested through the tracked in-page state");
        Frame();
        check(expandedOnly.CurrentValue == Material3SheetValue.Hidden && !expandedOnly.IsVisible && expandedOnly.RequireOffset() == 300,
            "The tracked in-page sheet publishes Hidden after the host applies reduced motion");
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}
