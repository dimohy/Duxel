using System.Buffers.Binary;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3FloatingToolbarTests
{
    internal static void Run(string output, Action<bool, string> check)
    {
        const int width = 640, height = 420;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        fixture.Context.SetDesign(Material3Theme.Light);
        var expanded = new UiState<bool>(true);
        var exploring = new UiState<bool>(false);
        var tool = new UiColor(186, 229, 222);
        var invocations = 0;
        var rtl = false;
        var reader = false;
        UiWidget Action(string name) => Material.IconButton(name, Material3Symbol.Check, () => invocations++);
        using var surface = Dux.Column(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
            Material.HorizontalFloatingToolbar("Side tools", [Action("Primary tool")], expanded.Binding,
                new(Leading: [Action("Leading tool")], Trailing: [Action("Trailing tool")], ContainerColor: tool,
                    TouchExploration: exploring.Binding)),
            Material.HorizontalFloatingToolbar("End FAB tools", [Action("Horizontal action")], expanded.Binding,
                new(FloatingActionButton: Material.FloatingActionButton("End FAB", Material3Symbol.Add, () => invocations++), Vibrant: true)),
            Dux.Row(new UiFlexOptions(Spacing: 16, MainAxisSize: UiMainAxisSize.Min),
                Material.VerticalFloatingToolbar("Vertical side tools", [Action("Middle action")], expanded.Binding,
                    new(Leading: [Action("Top tool")], Trailing: [Action("Bottom tool")])),
                Material.VerticalFloatingToolbar("Top FAB tools", [Action("Vertical action")], expanded.Binding,
                    new(FloatingActionButton: Material.FloatingActionButton("Top FAB", Material3Symbol.More, () => invocations++),
                        FabPosition: Material3FloatingToolbarFabPosition.Start))));
        UiWidget current = surface;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null,
                direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            current.Render(ui);
        }
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        byte[] Capture(float delta = .016f, bool reduce = false, UiInputState? input = null)
            => fixture.Capture(Draw, input ?? idle, prefersReducedMotion: reduce, deltaTime: delta, screenReaderEnabled: reader);
        UiAccessibilityElement Find(string name, UiAccessibilityRole? role = null) => tree.CaptureSnapshot().Elements.SingleOrDefault(item =>
            item.Node.Name == name && !item.Node.Offscreen && (role.HasValue
                ? item.Node.Role == role : item.Node.Role is UiAccessibilityRole.Button or UiAccessibilityRole.Toolbar));
        UiRect Bounds(string name) => Find(name).Node.Bounds;
        bool Visible(string name) => Find(name).Node.Name is not null;
        bool Act(string name, UiAccessibilityAction action, UiAccessibilityRole? role = null)
        {
            var node = Find(name, role);
            return node.Node.Name is not null &&
                tree.RequestAction(node.Node.Id, node.RuntimeId, action, wait: false) == UiAccessibilityResult.Success;
        }
        bool Parent(string name, string toolbar) => Find(name).Node.ParentId == Find(toolbar).Node.Id;
        static uint Pixel(byte[] image, int x, int y)
            => BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan((y * width + x) * 4, 4));

        var open = Capture();
        var openSides = Bounds("Side tools");
        var openFab = Bounds("End FAB");
        var openEnd = Bounds("End FAB tools");
        var openTop = Bounds("Top FAB tools");
        var initialLeading = Bounds("Leading tool");
        check(openSides.Height == 64 && openFab is { Width: 56, Height: 56 } &&
            openEnd.Height == 80 && openTop.Width == 80, "Expanded floating toolbar and FAB meet Material dimensions");
        check(initialLeading.X < Bounds("Primary tool").X && Bounds("Primary tool").X < Bounds("Trailing tool").X &&
            Bounds("Top tool").Y < Bounds("Middle action").Y && Bounds("Middle action").Y < Bounds("Bottom tool").Y &&
            Bounds("Top FAB").Y < Bounds("Vertical action").Y && Bounds("Horizontal action").X < openFab.X,
            "Horizontal and vertical floating toolbar action slots and FAB positions are ordered");
        check(Parent("Primary tool", "Side tools") && Parent("End FAB", "End FAB tools") &&
            Find("Vertical side tools").Node.Orientation == UiAccessibilityOrientation.Vertical &&
            Find("Side tools").Node.Expansion == UiAccessibilityExpansionState.Expanded,
            "Floating toolbars expose grouping, orientation and expanded state");
        check(Find("Primary tool").Node.SupportsCollapse && Find("End FAB").Node.SupportsCollapse &&
            Find("Middle action").Node.SupportsCollapse && Find("Top FAB").Node.SupportsCollapse &&
            !Find("Leading tool").Node.SupportsCollapse && !Find("Horizontal action").Node.SupportsCollapse,
            "Expansion is available on primary buttons and FABs in both orientations");
        check(Pixel(open, (int)(openSides.X + openSides.Width * .5f), (int)openSides.Y + 5) == tool.Rgba &&
            Pixel(open, (int)openFab.X + 12, (int)openFab.Y + 24) == Material3Theme.LightColors.TertiaryContainer?.Rgba,
            "A custom toolbar fill and the vibrant FAB palette paint the expected colors");
        fixture.WriteCapturePng(Path.Combine(output, "floating-toolbars-expanded.png"), open);

        check(Act("Leading tool", UiAccessibilityAction.Focus), "Can focus a floating toolbar action");
        Capture();
        check(Find("Leading tool").Node.Focused, "Accessibility focus enters the leading action");
        check(Act("Side tools", UiAccessibilityAction.Collapse), "Floating toolbar exposes a collapse action");
        Capture();
        Capture(.046f);
        check(!expanded.Value && !Visible("Leading tool") && !Visible("Trailing tool") && !Visible("Horizontal action") &&
            Visible("Primary tool") && Visible("End FAB") && Find("Primary tool").Node.Focused,
            "Exiting slots stop accepting input and focus moves to the remaining primary action");
        var inFlight = Bounds("End FAB").Width;
        Capture(.7f);
        var closed = Capture();
        var closedEnd = Bounds("End FAB tools");
        var parkedFab = Bounds("End FAB");
        check(inFlight is > 56 and < 80 && parkedFab is { Width: 80, Height: 80 } &&
            closedEnd.Width == openEnd.Width && closedEnd.Height == openEnd.Height &&
            Bounds("Top FAB tools").Width == openTop.Width && Bounds("Top FAB tools").Height == openTop.Height &&
            Bounds("Side tools").Width < openSides.Width && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
            "FAB animates to 80 DIP, keeps both layout footprints and stops requesting frames");
        fixture.WriteCapturePng(Path.Combine(output, "floating-toolbars-collapsed.png"), closed);
        var middle = Bounds("Middle action");
        var middleInk = 0;
        for (var y = (int)(middle.Y + 12); y < middle.Y + middle.Height - 12; y++)
            for (var x = (int)(middle.X + 12); x < middle.X + middle.Width - 12; x++)
                if (Pixel(closed, x, y) == Material3Theme.LightColors.OnSurface.Rgba)
                    middleInk++;
        check(Visible("Middle action") && !Visible("Top tool") && !Visible("Bottom tool") && middleInk > 0,
            $"The vertical center action stays painted and accessible after both side slots close ({middleInk} ink pixels)");
        check(!Act("Horizontal action", UiAccessibilityAction.Invoke) && Act("End FAB", UiAccessibilityAction.Invoke),
            "Collapsed toolbar acts through the FAB only");
        Capture();
        check(invocations == 1, "Collapsed FAB is still operable");

        check(Act("Side tools", UiAccessibilityAction.Expand), "Floating toolbar exposes an expand action");
        Capture(reduce: true);
        rtl = true;
        Capture(reduce: true);
        check(expanded.Value && Bounds("Leading tool").X > Bounds("Primary tool").X &&
            Bounds("Trailing tool").X < Bounds("Primary tool").X && Bounds("End FAB").X < Bounds("Horizontal action").X &&
            Bounds("Top FAB").Y < Bounds("Vertical action").Y && Bounds("End FAB").Width == 56,
            "Reduced motion snaps open, RTL mirrors horizontal positions and vertical ordering is preserved");

        expanded.Value = false;
        exploring.Value = true;
        Capture(reduce: true);
        check(Visible("Leading tool"), "Touch exploration starts with the toolbar actions exposed");
        check(Act("Side tools", UiAccessibilityAction.Collapse), "Touch exploration offers an explicit collapse action");
        Capture(reduce: true);
        Capture(reduce: true);
        check(!Visible("Leading tool") && Visible("Primary tool"), "Explicit collapse is respected during touch exploration");
        exploring.Value = false;
        expanded.Value = true;
        Capture(reduce: true);
        exploring.Value = true;
        expanded.Value = false;
        Capture(reduce: true);
        check(!Visible("Leading tool"), "The instance keeps its explicit collapse across a touch exploration mode change");
        check(Act("Side tools", UiAccessibilityAction.Expand), "Touch exploration can undo its explicit collapse");
        Capture(reduce: true);
        Capture(reduce: true);
        check(Visible("Leading tool") && !expanded.Value,
            "A touch-exploration expansion changes the accessible presentation independently of the bound request");

        foreach (var (isVertical, hasFab) in new[] { (false, false), (false, true), (true, false), (true, true) })
        {
            var requested = new UiState<bool>(true);
            var saved = new UiState<bool>(false);
            var label = $"vertical={isVertical}, FAB={hasFab}";
            UiWidget Restorable(UiBinding<bool> accessibilityCollapsed)
            {
                var options = hasFab
                    ? new Material3FloatingToolbarOptions(FloatingActionButton: Material.FloatingActionButton(
                        "Persistent FAB", Material3Symbol.Add, () => invocations++))
                    : new Material3FloatingToolbarOptions(Leading: [Action("Restored extra")]);
                options = options with { AccessibilityCollapsed = accessibilityCollapsed };
                UiWidget[] actions = hasFab ? [Action("Restored extra")] :
                    [new UiCard<LayoutOnlyCard>("Primary card",
                        new UiCard<LayoutOnlyCard>("Nested card", Action("Persistent action")))];
                return isVertical
                    ? Material.VerticalFloatingToolbar("Restorable toolbar", actions, requested.Binding, options)
                    : Material.HorizontalFloatingToolbar("Restorable toolbar", actions, requested.Binding, options);
            }

            reader = true;
            var persistent = hasFab ? "Persistent FAB" : "Persistent action";
            long runtimeId;
            using (var first = Restorable(saved.Binding))
            {
                current = first;
                Capture(reduce: true);
                runtimeId = Find("Restorable toolbar").RuntimeId;
                if (!hasFab)
                {
                    var nestedCard = Find("Nested card", UiAccessibilityRole.Card).Node;
                    var primaryCard = Find("Primary card", UiAccessibilityRole.Card).Node;
                    check(Find(persistent).Node.ParentId == nestedCard.Id && nestedCard.ParentId == primaryCard.Id &&
                        primaryCard.ParentId == Find("Restorable toolbar").Node.Id,
                        $"The persistent button has two accessible containers below the toolbar ({label})");
                }
                check(Visible("Restored extra") && Act(persistent, UiAccessibilityAction.Focus),
                    $"The host reader can focus the persistent action ({label})");
                Capture(reduce: true);
                var beforeInvoke = invocations;
                check(Find(persistent).Node.Focused && Act(persistent, UiAccessibilityAction.Invoke) &&
                    Act(persistent, UiAccessibilityAction.Collapse), $"The focused action offers Invoke and Collapse ({label})");
                Capture(reduce: true);
                Capture(reduce: true);
                check(saved.Value && requested.Value && !Visible("Restored extra") && Find(persistent).Node.Focused &&
                    invocations == beforeInvoke + 1, $"Collapse keeps the focused action, its invocation and the app setting ({label})");
            }

            var restored = new UiState<bool>(saved.Value);
            using var reopened = Restorable(restored.Binding);
            current = reopened;
            Capture(reduce: true);
            check(Find("Restorable toolbar").RuntimeId != runtimeId && !Visible("Restored extra") && Visible(persistent) &&
                Find("Restorable toolbar").Node.Expansion == UiAccessibilityExpansionState.Collapsed &&
                Find(persistent).Node.SupportsExpand,
                $"The new toolbar restores the saved collapse on its first frame ({label})");
            reader = false;
            Capture(reduce: true);
            check(restored.Value && requested.Value && !Visible("Restored extra"),
                $"Clearing the host reader preserves the saved collapse ({label})");
            reader = true;
            var didExpand = Act(persistent, UiAccessibilityAction.Expand);
            Capture(reduce: true);
            Capture(reduce: true);
            check(didExpand && !restored.Value && requested.Value && Visible("Restored extra"),
                $"The reader can clear the restored choice ({label})");
            reader = false;
        }

        var outerExpanded = new UiState<bool>(true);
        using var toolbarWithIndependentScope = Material.HorizontalFloatingToolbar("Outer toolbar", [Action("Outer primary"),
            new IndependentExpansionGroup(Action("Inner action"))], outerExpanded.Binding, new(Leading: [Action("Outer extra")]));
        current = toolbarWithIndependentScope;
        Capture(reduce: true);
        var inner = Find("Inner action").Node;
        var scope = Find("Independent group", UiAccessibilityRole.Group).Node;
        check(inner.ParentId == scope.Id && inner.SupportsInvoke && !inner.SupportsCollapse && scope.SupportsCollapse,
            "A nested group owns its expansion while its child retains Invoke");
        check(Act("Outer primary", UiAccessibilityAction.Collapse), "The outer toolbar's button still supports collapse");
        Capture(reduce: true);
        Capture(reduce: true);
        check(!outerExpanded.Value && !Visible("Outer extra") && Visible("Inner action") &&
            Find("Independent group", UiAccessibilityRole.Group).Node.SupportsCollapse,
            "Collapsing the toolbar preserves the nested group's independent expansion state");

        foreach (var vertical in new[] { false, true })
        {
            var requested = new UiState<bool>(true);
            var expandedForReader = new UiState<bool>(false);
            var toggled = new UiState<bool>(false);
            var selected = new UiState<bool>(false);
            var unrelated = new UiState<bool>(false);
            UiWidget[] actions = [
                Material.Surface("Toggle surface", Material.Text("Toggle"), toggled.Binding),
                Material.Surface("Selectable surface", Material.Text("Select"), selected.Binding, () => selected.Value = true),
                Material.Checkbox("Ordinary checkbox", unrelated.Binding)];
            var options = new Material3FloatingToolbarOptions(Trailing: [Action("Surface toolbar extra")])
                { AccessibilityCollapsed = expandedForReader.Binding };
            using var toolbar = vertical
                ? Material.VerticalFloatingToolbar("Surface action toolbar", actions, requested.Binding, options)
                : Material.HorizontalFloatingToolbar("Surface action toolbar", actions, requested.Binding, options);
            current = toolbar;
            reader = true;
            Capture(reduce: true);
            const UiAccessibilityRole toggleRole = UiAccessibilityRole.Checkbox;
            const UiAccessibilityRole selectRole = UiAccessibilityRole.Option;
            check(Find("Toggle surface", toggleRole).Node is { SupportsCollapse: true, Checked: false }
                && Find("Selectable surface", selectRole).Node is { SupportsCollapse: true, Selected: false }
                && Find("Ordinary checkbox", toggleRole).Node is { SupportsCollapse: false, Checked: false },
                $"Only eligible primary surfaces share toolbar expansion, preserving toggle and selection (vertical={vertical})");
            var closedFromSurface = Act("Toggle surface", UiAccessibilityAction.Collapse, toggleRole);
            Capture(reduce: true);
            Capture(reduce: true);
            check(closedFromSurface && expandedForReader.Value && requested.Value && !Visible("Surface toolbar extra")
                && !toggled.Value && !selected.Value,
                $"Collapse from a toggle surface leaves the app's expansion and the surface state intact (vertical={vertical})");
            var toggledOn = Act("Toggle surface", UiAccessibilityAction.Toggle, toggleRole);
            var selectedOn = Act("Selectable surface", UiAccessibilityAction.Select, selectRole);
            var expandedFromSurface = Act("Selectable surface", UiAccessibilityAction.Expand, selectRole);
            Capture(reduce: true);
            Capture(reduce: true);
            check(toggledOn && selectedOn && expandedFromSurface && toggled.Value && selected.Value
                && !expandedForReader.Value && Visible("Surface toolbar extra"),
                $"Toggle, select and expand remain independent actions for surfaces (vertical={vertical})");
            reader = false;
        }

        foreach (var (vertical, rightToLeft) in new[] { (false, false), (false, true), (true, false), (true, true) })
        {
            rtl = rightToLeft;
            var requested = new UiState<bool>(true);
            var parameters = new Material3FloatingToolbarOptions(Leading: [Action("Centered leading")],
                Trailing: [Action("Centered trailing")], Padding: new UiEdgeInsets(12, 16, 20, 24));
            UiWidget[] actions = [Action("Centered primary")];
            using var allocation = new FixedToolbarAllocation(vertical
                ? Material.VerticalFloatingToolbar("Centered toolbar", actions, requested.Binding, parameters)
                : Material.HorizontalFloatingToolbar("Centered toolbar", actions, requested.Binding, parameters),
                vertical ? new(88, 280) : new(280, 88));
            current = allocation;
            Capture(reduce: true);
            var bar = Bounds("Centered toolbar");
            var main = Bounds("Centered primary");
            var expected = vertical ? bar.Y + (bar.Height + 16 - 24) / 2 : bar.X + (bar.Width + 12 - 20) / 2;
            var actual = vertical ? main.Y + main.Height / 2 : main.X + main.Width / 2;
            check(MathF.Abs(expected - actual) < .01f && Visible("Centered leading") && Visible("Centered trailing"),
                $"Expanded actions stay centered within the padded main axis of a larger allocation (vertical={vertical}, RTL={rightToLeft}, {actual:F1}/{expected:F1})");
            requested.Value = false;
            Capture(reduce: true);
            main = Bounds("Centered primary");
            actual = vertical ? main.Y + main.Height / 2 : main.X + main.Width / 2;
            check(MathF.Abs(expected - actual) < .01f && !Visible("Centered leading") && !Visible("Centered trailing"),
                $"The remaining primary action stays centered when the side actions collapse (vertical={vertical}, RTL={rightToLeft}, {actual:F1}/{expected:F1})");
        }

        rtl = false;
        foreach (var verticalOverflow in new[] { false, true })
        foreach (var enableOverflow in new[] { true, false })
        {
            var options = new Material3FloatingToolbarOptions(FloatingActionButton:
                Material.FloatingActionButton("Scrollable FAB", Material3Symbol.Add, () => invocations++));
            if (!enableOverflow)
                options = options with { ScrollableActions = false };
            var actions = Enumerable.Range(1, 6).Select(i => Action($"Tool {i}")).ToArray();
            using var narrow = verticalOverflow
                ? Dux.SizedBox(Material.VerticalFloatingToolbar("Scrollable toolbar", actions, expanded.Binding, options), height: 192)
                : Dux.SizedBox(Material.HorizontalFloatingToolbar("Scrollable toolbar", actions, expanded.Binding, options), width: 192);
            current = narrow;
            expanded.Value = true;
            Capture(reduce: true);
            var pane = tree.CaptureSnapshot().Elements.SingleOrDefault(element => element.Node.Scroll is { } scroll &&
                (verticalOverflow ? scroll.VerticallyScrollable : scroll.HorizontallyScrollable));
            var direction = verticalOverflow ? "vertical" : "horizontal";
            if (!enableOverflow)
            {
                check(pane.Node.Scroll is null && Visible("Tool 1") && !Visible("Tool 6"),
                    $"The {direction} FAB toolbar can opt out of default scrolling");
                continue;
            }
            check(pane.Node.Scroll is not null && Visible("Tool 1") && !Visible("Tool 6"),
                $"The constrained {direction} FAB toolbar exposes scrolling by default");
            check(pane.Node.Scroll is { } viewport && (verticalOverflow ? viewport.Viewport.X : viewport.Viewport.Y) == 48,
                $"The {direction} FAB toolbar uses the full action lane without a scrollbar gutter");
            var fabBeforeScroll = Bounds("Scrollable FAB");
            if (pane.Node.Scroll is not null)
                tree.RequestScroll(pane.Node.Id, pane.RuntimeId,
                    verticalOverflow ? UiAccessibilityScrollCommand.ByPercent(-1, 100) : UiAccessibilityScrollCommand.ByPercent(100, -1), wait: false);
            Capture(reduce: true);
            check(Visible("Tool 6") && !Visible("Tool 1") && Bounds("Scrollable FAB") == fabBeforeScroll && fabBeforeScroll.Width > 0,
                $"Scrolling {direction} toolbar actions reveals the last action and keeps the FAB in place");
            expanded.Value = false;
            Capture(reduce: true);
            expanded.Value = true;
            Capture(reduce: true);
            check(Visible("Tool 6") && !Visible("Tool 1"), $"The {direction} toolbar preserves scroll position when reopened");
        }

        using var balanced = Dux.Column(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Material.HorizontalFloatingToolbar("Balanced row", [Material.FilledTonalButton("Apply filter", () => invocations++)],
                expanded.Binding, new(Leading: [Action("Optional action")])),
            Dux.Row(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
                Material.VerticalFloatingToolbar("Balanced column", [Material.OutlinedButton("Apply changes", () => invocations++)]),
                Material.HorizontalFloatingToolbar("Square icon row", [Material.FilledIconButton("Square icon", Material3Symbol.Check, () => invocations++)])),
            Material.HorizontalFloatingToolbar("Mixed row", [Action("Mixed icon"), Material.TextButton("Mixed text", () => invocations++)]));
        current = balanced;
        float RightGap(string toolbar, string action)
        {
            var bar = Bounds(toolbar);
            var button = Bounds(action);
            return bar.X + bar.Width - button.X - button.Width;
        }

        var balancedPixels = Capture(reduce: true);
        var balancedColumn = Bounds("Balanced column");
        var verticalButton = Bounds("Apply changes");
        var square = Bounds("Square icon");
        check(RightGap("Balanced row", "Apply filter") == 8 &&
            balancedColumn.Width - verticalButton.Width == 24 && verticalButton.X - balancedColumn.X == 12 &&
            balancedColumn.Height == 64 && Bounds("Square icon row").Width == 64 && square.Width == 48 &&
            Pixel(balancedPixels, (int)square.X + 2, (int)(square.Y + square.Height * .5f)) != Material3Theme.LightColors.Primary.Rgba &&
            Pixel(balancedPixels, (int)square.X + 6, (int)(square.Y + square.Height * .5f)) == Material3Theme.LightColors.Primary.Rgba,
            "Floated text actions use balanced physical insets and a square icon face preserves its 48 DIP hit target");

        float MixedSlack() => Bounds("Mixed row").Width - Bounds("Mixed icon").Width - Bounds("Mixed text").Width;
        var mixedLeftToRight = MixedSlack();
        rtl = true;
        Capture(reduce: true);
        var mixedRightToLeft = MixedSlack();
        var mirrored = Bounds("Mixed text").X < Bounds("Mixed icon").X;
        check(MathF.Abs(mixedLeftToRight - 16) < .01f && MathF.Abs(mixedRightToLeft - 24) < .01f && mirrored,
            $"Balanced padding uses the physical leading face of a mirrored group ({mixedLeftToRight:F2}/{mixedRightToLeft:F2}, mirrored={mirrored})");
        rtl = false;
        Capture(reduce: true);
        expanded.Value = false;
        Capture();
        Capture(.04f);
        var animatedGap = RightGap("Balanced row", "Apply filter");
        Capture(.6f);
        var collapsedPixels = Capture();
        var row = Bounds("Balanced row");
        var rowButton = Bounds("Apply filter");
        check(animatedGap is > 8 and < 12 && RightGap("Balanced row", "Apply filter") == 12 &&
            rowButton.X - row.X == 12 && rowButton.Height == 48 && !Visible("Optional action"),
            "Closing the last side slot animates four DIP of padding onto each physical horizontal side");
        fixture.WriteCapturePng(Path.Combine(output, "floating-toolbar-balanced-padding.png"), collapsedPixels);

        void Click(UiVector2 point)
        {
            Capture(reduce: true, input: idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
            Capture(reduce: true, input: idle with { MousePosition = point, LeftMouseReleased = true });
        }
        var previous = invocations;
        Click(new(rowButton.X - 2, rowButton.Y + rowButton.Height * .5f));
        check(invocations == previous, "Balanced padding remains outside the action hit target");
        Click(new(rowButton.X + 2, rowButton.Y + rowButton.Height * .5f));
        check(invocations == previous + 1, "The center action still reacts next to its added padding");

        using var narrowBalanced = Dux.SizedBox(Material.HorizontalFloatingToolbar("Narrow balanced row",
            [Material.TextButton("Short", () => invocations++)], expanded.Binding,
            new(Leading: [Action("Narrow optional action")])), width: 68);
        current = narrowBalanced;
        Capture(reduce: true);
        check(Bounds("Narrow balanced row").Width == 68 && Bounds("Short").Width <= 52 && Visible("Short"),
            "The toolbar bounds constrain the balanced action and its clip in a narrow layout");

        CheckElevation(fixture, output, check, width, height);
        CheckMotionAnchors(fixture, check);
        CheckExpressiveMotion(fixture, check);
        CheckInterruptedSides(fixture, check);
        CheckConfiguredSpring(fixture, check);
        CheckKeyframes(fixture, check);
        CheckFabOvershoot(fixture, check);
        CheckRepeatingSpline(fixture, check);
        CheckAbsoluteKeyframes(fixture, check);
        CheckBezierKeyframes(fixture, check);
        CheckCustomOutlines(fixture, output, check, width, height);
        CheckContentColors(output, check);
    }

    private static void CheckExpressiveMotion(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var expanded = new UiState<bool>(false);
        var motion = new Material3ExpressiveMotion(new(.5, UiAnimationEasing.Linear), new(.25, UiAnimationEasing.Linear));
        using var theme = Material.MaterialExpressiveTheme(Material.MaterialExpressiveTheme(
            Dux.Column(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
                Material.HorizontalFloatingToolbar("Themed toolbar",
                    [Material.FilledTonalButton("Themed center", static () => { })], expanded.Binding,
                    new(Leading: [Material.IconButton("Themed side", Material3Symbol.Check, static () => { })],
                        ExpandedElevation: 10, CollapsedElevation: 2)),
                Material.VerticalFloatingToolbar("Toolbar with own timing",
                    [Material.IconButton("Vertical side", Material3Symbol.Check, static () => { })], expanded.Binding,
                    new(FloatingActionButton: Material.FloatingActionButton("Override FAB", Material3Symbol.Add, static () => { }),
                        Timing: new(.125f, UiAnimationEasing.Linear))),
                Material.AnimateFloatingActionButton(Material.FloatingActionButton("Inherited FAB", Material3Symbol.Add, static () => { }),
                    expanded.Binding)), dark: false), new Material3ExpressiveOptions(Motion: motion));

        using (Frame()) { }
        var closed = Bounds("Themed toolbar");
        expanded.Value = true;
        using (Frame()) { }
        float partialFab;
        using (var partial = Frame(.125f))
        {
            var bar = Bounds("Themed toolbar");
            var center = Bounds("Themed center");
            var side = Bounds("Themed side");
            var gap = bar.X + bar.Width - center.X - center.Width;
            var shadow = partial.DrawLists.SelectMany(list => list.Commands
                    .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
                    .Select(command => list.RectFilledPrimitives![(int)command.IndexOffset]))
                .Single(primitive => MathF.Abs(primitive.Rect.Y - bar.Y) < .01f);
            partialFab = Bounds("Inherited FAB").Width;
            check(side.Width is > 0 and < 20 && bar.Width > closed.Width,
                $"The nested toolbar uses a quarter of the inherited spatial animation ({side.Width:F2} DIP of the side action)");
            check(MathF.Abs(shadow.BorderThickness - 6) < .01f && MathF.Abs(gap - 10) < .01f,
                $"The shadow follows spatial timing while the padding follows effects timing ({shadow.BorderThickness:F2}, {gap:F2} DIP)");
            check(Bounds("Override FAB").Width == 56,
                "An explicit toolbar timing overrides the inherited spatial duration");
        }
        using (Frame(.125f))
        {
            var fab = Bounds("Inherited FAB");
            check(fab.Width > partialFab && fixture.Context.State.NextScheduledFrameTimeSeconds.HasValue,
                "The inherited FAB continues scaling after its shorter fade has settled");
        }
        using (Frame(.25f))
            check(MathF.Abs(partialFab / Bounds("Inherited FAB").Width - .4f) < .001f,
                $"The wrapped FAB uses the inherited spatial timing ({partialFab:F2} DIP at a quarter progress)");
        expanded.Value = false;
        using (Frame(reduce: true))
            check(Bounds("Themed toolbar") == closed && Bounds("Override FAB").Width == 80 && Bounds("Inherited FAB") == default
                && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                "Host reduced motion snaps themed and explicit channels to their targets");

        UiDrawData Frame(float delta = .016f, bool reduce = false) => fixture.Build(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 32);
            theme.Render(ui);
        }, null, prefersReducedMotion: reduce, deltaTime: delta);
        UiRect Bounds(string name) => tree.CaptureSnapshot().Elements
            .SingleOrDefault(element => element.Node.Name == name && !element.Node.Offscreen).Node.Bounds;
    }

    private static void CheckFabOvershoot(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var expanded = new UiState<bool>(false);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        using var toolbar = Material.MaterialExpressiveTheme(Dux.Column(new UiFlexOptions(Spacing: 16),
            Material.HorizontalFloatingToolbar("Bouncing row", [Action("Row action")], expanded.Binding, Options("Row FAB")),
            Material.VerticalFloatingToolbar("Bouncing column", [Action("Column action")], expanded.Binding, Options("Column FAB"))));
        using (Frame(reduced: true)) { }
        var row = Bounds("Bouncing row");
        var column = Bounds("Bouncing column");
        var period = (float)(Math.PI / Math.Sqrt(800 * (1 - .6 * .6)));
        var overshoot = (float)(24 * Math.Exp(-Math.PI * .6 / Math.Sqrt(1 - .6 * .6)));
        expanded.Value = true;
        using (Frame()) { }
        using (Frame(period))
            check(Near(Bounds("Row FAB").Width, 56 - overshoot) && Near(Bounds("Column FAB").Height, 56 - overshoot) &&
                  Bounds("Bouncing row") == row && Bounds("Bouncing column") == column,
                "Expressive FAB expansion passes its resting size while both outer layout boxes stay fixed");

        using (Frame(reduced: true)) { }
        expanded.Value = false;
        using (Frame()) { }
        using (Frame(period))
            check(Near(Bounds("Row FAB").Width, 80 + overshoot) && Near(Bounds("Column FAB").Height, 80 + overshoot) &&
                  Bounds("Bouncing row") == row && Bounds("Bouncing column") == column &&
                  Bounds("Row action") == default && Bounds("Column action") == default,
                "Expressive FAB collapse grows through its resting size without reopening or reflowing the toolbar");
        using (Frame(1f))
            check(Near(Bounds("Row FAB").Width, 80) && Near(Bounds("Column FAB").Height, 80),
                "Both expressive FABs settle at the expanded button size after the collapse overshoot");

        UiDrawData Frame(float delta = 0, bool reduced = false) => fixture.Build(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 32);
            toolbar.Render(ui);
        }, idle, prefersReducedMotion: reduced, deltaTime: delta);
        UiRect Bounds(string name) => tree.CaptureSnapshot().Elements
            .SingleOrDefault(element => element.Node.Name == name && !element.Node.Offscreen).Node.Bounds;
        static UiWidget Action(string name) => Material.IconButton(name, Material3Symbol.Check, static () => { });
        static Material3FloatingToolbarOptions Options(string name) => new(FloatingActionButton:
            Material.FloatingActionButton(name, Material3Symbol.Add, static () => { }));
        static bool Near(float value, float expected) => MathF.Abs(value - expected) < .02f;
    }

    private static void CheckRepeatingSpline(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        FloatTransitionTests.CheckRepeat(check);
        UiAnimationKeyframe[] frames = [new(.5f, .25f)];
        var spline = new UiAnimationKeyframes(frames, UiKeyframeInterpolation.MonotoneSpline);
        var periodic = new UiAnimationKeyframes(frames, UiKeyframeInterpolation.MonotoneSpline, .5f);
        var linear = UiAnimationEasing.Linear;
        check(Near(spline.Sample(.25f, linear), .09375f) && Near(spline.Sample(.5f, linear), .25f) &&
            Near(spline.Sample(.75f, linear), .59375f), "Spline interpolation reaches the knots with matching Hermite tangents");
        check(Near(periodic.Sample(.25f, linear), .125f) &&
            Near(periodic.Sample(.001f, linear), 1 - periodic.Sample(.999f, linear), .00002f),
            "A periodic bias blends and matches the endpoint derivatives for repeated splines");
        var hold = new UiAnimationKeyframes([new(.25f, .2f), new(.75f, .2f)], UiKeyframeInterpolation.MonotoneSpline);
        check(Near(hold.Sample(.5f, linear), .2f), "A spline with a flat segment preserves the hold without overshoot");

        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var expanded = new UiState<bool>(false);
        var timing = new Material3FabMotionTiming(.5f)
        {
            Keyframes = frames,
            KeyframeInterpolation = UiKeyframeInterpolation.MonotoneSpline,
            DelaySeconds = .125f,
            Repeat = new(3, UiAnimationRepeatMode.Reverse)
        };
        using var toolbar = Material.VerticalFloatingToolbar("Repeating toolbar",
            [Material.IconButton("Action", Material3Symbol.Check, static () => { })], expanded.Binding,
            new(FloatingActionButton: Material.FloatingActionButton("Repeating FAB", Material3Symbol.Add, static () => { }), Timing: timing));
        Frame();
        var root = Bounds("Repeating toolbar");
        expanded.Value = true;
        Frame();
        Frame(.0625f);
        check(Near(FabWidth(), 80), "The real toolbar holds the pre-transition size during the delay");
        Frame(.1875f);
        check(Near(FabWidth(), 77.75f), "The real toolbar samples the spline between its knots");
        Frame(.375f);
        check(Near(FabWidth(), 56), "The reversal begins at the compact endpoint");
        Frame(.25f);
        check(Near(FabWidth(), 74), "The real toolbar replays the same spline backward");
        expanded.Value = false;
        Frame();
        check(Near(FabWidth(), 74), "Retargeting during a reverse play starts from the displayed size");
        Frame(.125f, reduced: true);
        check(Near(FabWidth(), 80) && root == Bounds("Repeating toolbar") &&
            fixture.Context.State.NextScheduledFrameTimeSeconds is null,
            "Reduced motion settles a repeating toolbar without moving its layout or requesting motion frames");

        void Frame(float delta = 0, bool reduced = false)
        {
            using var data = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 32);
                toolbar.Render(ui);
            }, null, prefersReducedMotion: reduced, deltaTime: delta);
        }
        UiRect Bounds(string name) => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name).Node.Bounds;
        float FabWidth() => Bounds("Repeating FAB").Width;
        static bool Near(float left, float right, float tolerance = .01f) => MathF.Abs(left - right) < tolerance;
    }

    private static void CheckAbsoluteKeyframes(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        UiAnimationKeyframe[] frames = [new(.5f, .25f)];
        var spline = new UiAnimationKeyframes(frames, UiKeyframeInterpolation.MonotoneSpline, null, UiKeyframeValues.Absolute);
        var timing = new UiTransitionOptions(1, UiAnimationEasing.Linear) { Keyframes = spline };
        var first = new UiFloatTransition(0);
        var second = new UiFloatTransition(1);
        first.Update(1, 0, timing);
        second.Update(0, 0, timing);
        check(Near(first.Update(1, .25, timing).Value, .09375f) && Near(second.Update(0, .25, timing).Value, .59375f) &&
            Near(first.Update(1, .5, timing).Value, .25f) && Near(second.Update(0, .5, timing).Value, .25f),
            "Absolute splines bind the omitted endpoints independently for each timeline and share the same interior knot");
        var interrupted = first.Update(0, .5, timing);
        check(Near(interrupted.Value, .25f) && Near(first.Update(0, .75, timing).Value, .25f),
            "An interrupted absolute spline starts at the current value and recomputes the flat first segment");
        var endpoints = new UiAnimationKeyframes([new(0, 4), new(1, 16)],
            UiKeyframeInterpolation.Eased, null, UiKeyframeValues.Absolute);
        var explicitTiming = new UiTransitionOptions(1, UiAnimationEasing.Linear) { Keyframes = endpoints };
        first.Reset(10);
        check(first.Update(20, 0, explicitTiming).Value == 4 && first.Update(20, .5, explicitTiming).Value == 10 &&
            first.Update(20, .999, explicitTiming).Value > 15.98f && first.Update(20, 1, explicitTiming).Value == 20,
            "Explicit absolute endpoints govern playback before settlement at the requested target");
        check(first.Update(20, 2, explicitTiming) is { Value: 20, Running: false, NextFrameTimeSeconds: null } &&
            first.Update(10, 2, explicitTiming with { ReducedMotion = true }) is { Value: 10, Running: false },
            "Idle and reduced-motion timelines settle without jumping to explicitly configured start values");

        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var expanded = new UiState<bool>(false);
        using var toolbar = Material.VerticalFloatingToolbar("Fixed keyframe toolbar",
            [Material.IconButton("Action", Material3Symbol.Check, static () => { })], expanded.Binding,
            new(FloatingActionButton: Material.FloatingActionButton("Fixed keyframe FAB", Material3Symbol.Add, static () => { }),
                Timing: new(.5f)
                {
                    Keyframes = frames,
                    KeyframeInterpolation = UiKeyframeInterpolation.MonotoneSpline,
                    KeyframeValues = UiKeyframeValues.Absolute
                }));
        Frame();
        var resting = Bounds("Fixed keyframe toolbar");
        expanded.Value = true;
        Frame();
        Frame(.25f);
        check(Near(Bounds("Fixed keyframe FAB").Width, 74), "The real toolbar opens through the fixed 74 DIP keyframe");
        Frame(.25f);
        expanded.Value = false;
        Frame();
        Frame(.25f);
        check(Near(Bounds("Fixed keyframe FAB").Width, 74) && Bounds("Fixed keyframe toolbar") == resting,
            "The real toolbar closes through the same 74 DIP keyframe with a fixed footprint");
        Frame(.25f);
        check(Near(Bounds("Fixed keyframe FAB").Width, 80) && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
            "The fixed-keyframe toolbar settles after closing");

        void Frame(float delta = 0)
        {
            using var data = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 32);
                toolbar.Render(ui);
            }, null, deltaTime: delta);
        }
        UiRect Bounds(string name) => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name).Node.Bounds;
        static bool Near(float actual, float expected) => MathF.Abs(actual - expected) < .01f;
    }

    private static void CheckBezierKeyframes(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        var curve = new UiCubicBezier(0, 0, 0, 1);
        var first = new UiAnimationKeyframe(0, 0) { Curve = curve };
        UiAnimationKeyframe[] frames = [first, new(.5f, .4f)];
        var sequence = new UiAnimationKeyframes(frames);
        check(Near(sequence.Sample(.0625f, UiAnimationEasing.Linear), .2f) &&
            Near(sequence.Sample(.5f, UiAnimationEasing.Linear), .4f) && Near(sequence.Sample(.75f, UiAnimationEasing.Linear), .7f),
            "A cubic curve shapes its own keyframe segment and leaves later segments on their existing easing");
        check(Rejects(first with { Easing = UiAnimationEasing.Linear }) &&
            Rejects(first with { Curve = new(-.1, 0, 0, 1) }) && Rejects(first, UiKeyframeInterpolation.MonotoneSpline),
            "Custom keyframe curves reject conflicting, invalid and spline segment easing");

        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var expanded = new UiState<bool>(false);
        using var toolbar = Dux.Column(new UiFlexOptions(Spacing: 10),
            Create("Whole curve FAB", new Material3FabMotionTiming(1) { Curve = curve }),
            Create("Segment curve FAB", new Material3FabMotionTiming(1, UiAnimationEasing.Linear) { Keyframes = frames }));
        Frame(0);
        expanded.Value = true;
        Frame(0);
        Frame(.0625f);
        check(Near(Size("Segment curve FAB"), 75.2f), "The toolbar FAB uses the first keyframe's custom Bézier curve");
        Frame(.0625f);
        check(Near(Size("Whole curve FAB"), 68), "The toolbar FAB uses the supplied whole-transition Bézier curve");

        UiWidget Create(string label, Material3FabMotionTiming timing) => Material.HorizontalFloatingToolbar(label + " toolbar",
            [Material.IconButton(label + " action", Material3Symbol.Check, static () => { })], expanded.Binding,
            new(FloatingActionButton: Material.FloatingActionButton(label, Material3Symbol.Add, static () => { }), Timing: timing));
        float Size(string name) => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name).Node.Bounds.Width;
        void Frame(float time)
        {
            using var data = fixture.Build(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 20);
                toolbar.Render(ui);
            }, null, deltaTime: time);
        }
        static bool Near(float left, float right) => MathF.Abs(left - right) < .01f;
        static bool Rejects(UiAnimationKeyframe keyframe, UiKeyframeInterpolation interpolation = UiKeyframeInterpolation.Eased)
        {
            try
            {
                _ = new UiAnimationKeyframes([keyframe], interpolation);
                return false;
            }
            catch (ArgumentException)
            {
                return true;
            }
        }
    }

    private static void CheckKeyframes(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        UiAnimationKeyframe[] frames = [new(.25f, .2f), new(.5f, .2f, UiAnimationEasing.OutCubic)];
        var sequence = new UiAnimationKeyframes(frames);
        var options = new UiTransitionOptions(1, UiAnimationEasing.Linear) { Keyframes = sequence };
        var transition = new UiFloatTransition(0);
        transition.Update(10, 0, options);
        frames[0] = new(.25f, .9f);
        check(Near(transition.Update(10, .125, options).Value, 1) && Near(transition.Update(10, .375, options).Value, 2) &&
            Near(transition.Update(10, .75, options).Value, 9), "Core keyframes snapshot inputs, interpolate with segment easing and hold between equal points");
        var final = transition.Update(10, 1, options);
        check(final.Value == 10 && !final.Running && final.NextFrameTimeSeconds is null,
            "Core keyframes reach the implicit end and stop scheduling frames");
        check(Rejects([new(.5f, .2f), new(.5f, .8f)]) && Rejects([new(.5f, .2f), new(.25f, .4f)]) &&
            Rejects([new(float.NaN, .5f)]) && Rejects([new(.5f, 2)]) && Rejects([new(1, .5f)]) &&
            Rejects([new(.25f, .5f, (UiAnimationEasing)int.MaxValue)]),
            "Core keyframes reject duplicate and descending times, invalid endpoints, progress and easing");
        var curveConflict = false;
        try
        {
            (options with { Curve = new(.25, .1, .25, 1) }).Validate();
        }
        catch (ArgumentException)
        {
            curveConflict = true;
        }
        check(curveConflict, "Core keyframes and a cubic timing curve cannot configure the same transition");

        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var expanded = new UiState<bool>(false);
        var timing = new Material3FabMotionTiming(.5f, UiAnimationEasing.Linear)
        {
            Keyframes = [new(.25f, .2f), new(.5f, .2f, UiAnimationEasing.OutCubic)],
        };
        using var toolbar = Material.VerticalFloatingToolbar("Keyframed toolbar",
            [Material.IconButton("Action", Material3Symbol.Check, static () => { })], expanded.Binding,
            new(FloatingActionButton: Material.FloatingActionButton("Keyframed FAB", Material3Symbol.Add, static () => { }),
                Timing: timing, ExpandedElevation: 10, CollapsedElevation: 2));
        using (Frame()) { }
        expanded.Value = true;
        using (Frame()) { }
        using (Frame(.125f))
            check(Near(FabWidth(), 75.2f), "The toolbar FAB reaches its first keyframe");
        using (Frame(.125f))
            check(Near(FabWidth(), 75.2f), "The toolbar FAB holds its size between equal keyframes");
        using (var middle = Frame(.125f))
        {
            var shadow = middle.DrawLists.SelectMany(list => list.Commands
                .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
                .Select(command => list.RectFilledPrimitives![(int)command.IndexOffset]))
                .Single(primitive => primitive.Rect.Width == 64);
            check(Near(FabWidth(), 58.4f) && Near(shadow.BorderThickness, 13.8f),
                "The toolbar FAB and shadow follow the last segment easing");
        }
        expanded.Value = false;
        using (Frame())
            check(Near(FabWidth(), 58.4f), "Reversing a keyframed toolbar continues from its displayed size");
        using (Frame(.125f))
            check(Near(FabWidth(), 62.72f), "A reverse keyframe covers its configured fraction of the remaining distance");
        using (Frame(reduced: true))
            check(Near(FabWidth(), 80) && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                "Reduced motion bypasses intermediate keyframes");

        UiDrawData Frame(float delta = 0, bool reduced = false) => fixture.Build(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 32);
            toolbar.Render(ui);
        }, null, prefersReducedMotion: reduced, deltaTime: delta);
        float FabWidth() => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == "Keyframed FAB").Node.Bounds.Width;
        static bool Near(float value, float expected) => MathF.Abs(value - expected) < .01f;
        static bool Rejects(UiAnimationKeyframe[] values)
        {
            try
            {
                _ = new UiAnimationKeyframes(values);
                return false;
            }
            catch (ArgumentException)
            {
                return true;
            }
        }
    }

    private static void CheckConfiguredSpring(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var expanded = new UiState<bool>(false);
        var undamped = new UiState<bool>(false);
        var spring = new Material3FloatingToolbarSpring(Stiffness: 64, VisibilityThreshold: .001f);
        using var scene = Material.MaterialExpressiveTheme(
            Dux.Column(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
                Toolbar("Horizontal spring", false, spring),
                Dux.Row(new UiFlexOptions(Spacing: 12, MainAxisSize: UiMainAxisSize.Min),
                    Toolbar("Vertical spring", true, spring), Toolbar("Loose spring", false, spring with { VisibilityThreshold = .25f }),
                    Toolbar("Undamped spring", false, spring with { DampingRatio = 0 }, undamped.Binding))),
            .05f, .05f);
        using (Frame()) { }
        expanded.Value = true;
        using (Frame()) { }
        var expectedProgress = (float)(1 - 2 / Math.E);
        var expectedSize = float.Lerp(80, 56, expectedProgress);
        using (var middle = Frame(.125f))
        {
            check(Near(Bounds("Horizontal spring").Width, expectedSize) && Near(Bounds("Vertical spring").Width, expectedSize),
                $"Configured critical spring overrides the theme tween on both axes ({expectedSize:F3} DIP)");
            var shadows = middle.DrawLists.SelectMany(list => list.Commands
                .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
                .Select(command => list.RectFilledPrimitives![(int)command.IndexOffset]))
                .Where(primitive => primitive.Rect.Width == 64 || primitive.Rect.Height == 64).ToArray();
            var elevation = float.Lerp(2, 10, expectedProgress);
            check(shadows.Length == 3 && shadows.All(shadow => Near(shadow.BorderThickness, elevation * 1.5f)),
                "Action surfaces and FAB sizes use the same configured spring sample for their shadows");
        }

        expanded.Value = false;
        using (Frame())
            check(Near(Bounds("Horizontal spring").Width, expectedSize), "Spring reversal keeps the displayed FAB size at the retarget instant");
        using (Frame(.025f))
            check(Bounds("Horizontal spring").Width < expectedSize, "A reversing toolbar spring carries its current velocity");
        using (Frame(2))
            check(Bounds("Horizontal spring").Width == 80 && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                $"A settled configured toolbar spring stops requesting frames (FAB {Bounds("Horizontal spring").Width:F4}, next {fixture.Context.State.NextScheduledFrameTimeSeconds})");

        expanded.Value = true;
        using (Frame()) { }
        using (Frame(.4f))
            check(Bounds("Loose spring").Width == 56 && Bounds("Horizontal spring").Width > 56 &&
                  Bounds("Vertical spring").Width > 56 && fixture.Context.State.NextScheduledFrameTimeSeconds.HasValue,
                $"A wider spring visibility threshold snaps the smaller residual motion sooner (loose {Bounds("Loose spring").Width:F4}, horizontal {Bounds("Horizontal spring").Width:F4}, vertical {Bounds("Vertical spring").Width:F4}, next {fixture.Context.State.NextScheduledFrameTimeSeconds})");
        expanded.Value = false;
        using (Frame(reduced: true))
            check(Bounds("Horizontal spring").Width == 80 && Bounds("Vertical spring").Width == 80 &&
                fixture.Context.State.NextScheduledFrameTimeSeconds is null, "Reduced motion immediately applies configured spring targets");

        undamped.Value = true;
        using (Frame()) { }
        using (Frame(.125f))
            check(Near(Bounds("Undamped spring").Width, float.Lerp(80, 56, 1 - MathF.Cos(1))) &&
                fixture.Context.State.NextScheduledFrameTimeSeconds.HasValue, "A zero damping ratio keeps the spring oscillating");
        using (Frame(reduced: true))
            check(Bounds("Undamped spring").Width == 56 && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                "Reduced motion stops an undamped toolbar at its target");

        check(Rejects(spring, hasFab: false) && Rejects(spring, hasFab: true, timing: new(.2f)),
            "A toolbar spring requires a FAB and conflicts with a simultaneous tween");
        check(Rejects(spring with { Stiffness = 0 }, hasFab: true) &&
              Rejects(spring with { DampingRatio = float.NaN }, hasFab: true) &&
              Rejects(spring with { VisibilityThreshold = -1 }, hasFab: true),
            "A custom spring rejects invalid stiffness, damping and visibility threshold");

        UiWidget Toolbar(string name, bool vertical, Material3FloatingToolbarSpring settings, UiBinding<bool>? visibility = null)
        {
            var actions = new[] { Material.IconButton("Action", Material3Symbol.Check, static () => { }) };
            var options = new Material3FloatingToolbarOptions(
                FloatingActionButton: Material.FloatingActionButton(name, Material3Symbol.Add, static () => { }),
                ExpandedElevation: 10, CollapsedElevation: 2) { Spring = settings };
            return vertical ? Material.VerticalFloatingToolbar(name + " toolbar", actions, visibility ?? expanded.Binding, options)
                : Material.HorizontalFloatingToolbar(name + " toolbar", actions, visibility ?? expanded.Binding, options);
        }
        bool Rejects(Material3FloatingToolbarSpring settings, bool hasFab, Material3FabMotionTiming? timing = null)
        {
            using var fab = hasFab ? Material.FloatingActionButton("Unused FAB", Material3Symbol.Add, static () => { }) : null;
            try
            {
                using var toolbar = Material.HorizontalFloatingToolbar("Invalid spring", [], expanded.Binding,
                    new(FloatingActionButton: fab, Timing: timing) { Spring = settings });
                return false;
            }
            catch (ArgumentException)
            {
                return true;
            }
        }
        UiDrawData Frame(float delta = 0, bool reduced = false) => fixture.Build(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 32);
            scene.Render(ui);
        }, null, prefersReducedMotion: reduced, deltaTime: delta);
        UiRect Bounds(string name) => tree.CaptureSnapshot().Elements
            .SingleOrDefault(element => element.Node.Name == name && !element.Node.Offscreen).Node.Bounds;
        static bool Near(float actual, float expected) => MathF.Abs(actual - expected) < .01f;
    }

    private static void CheckInterruptedSides(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var colors = new UiColor[] { new(230, 41, 12), new(43, 169, 22), new(34, 52, 240), new(190, 47, 180) };
        var expanded = new UiState<bool>(false);
        var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        foreach (var (vertical, rtl) in new[] { (false, false), (false, true), (true, false) })
        {
            var direction = vertical ? "vertical" : rtl ? "horizontal RTL" : "horizontal LTR";
            UiWidget Block(int i) => Material.Surface(Dux.SizedBox(width: 48, height: 48),
                new Material3SurfaceOptions(ContainerColor: colors[i], CornerRadius: 0));
            var options = new Material3FloatingToolbarOptions(Leading: [Block(0), Block(1)], Trailing: [Block(2), Block(3)],
                CornerRadius: 0);
            var actions = new[] { Material.FilledTonalButton("Center", static () => { }) };
            using var toolbar = Material.MaterialExpressiveTheme(vertical
                ? Material.VerticalFloatingToolbar("Interruptible", actions, expanded.Binding, options)
                : Material.HorizontalFloatingToolbar("Interruptible", actions, expanded.Binding, options),
                .4f, .2f, UiAnimationEasing.Linear, UiAnimationEasing.Linear);
            foreach (var entering in new[] { true, false })
            {
                var movement = entering ? "opening to closing" : "closing to opening";
                expanded.Value = !entering;
                Capture(reduced: true);
                expanded.Value = entering;
                Capture();
                var before = Coverage(Capture(.15f));
                expanded.Value = !entering;
                var after = Coverage(Capture());
                check(before.Sum() > 0 && before.Zip(after).All(pair => Math.Abs(pair.First - pair.Second) <= 1),
                    $"Reversing {direction} from {movement} preserves the displayed parts of both side slots ({string.Join(", ", before)} → {string.Join(", ", after)})");
                var moving = Coverage(Capture(.1f));
                check(entering ? moving.Sum() < after.Sum() : moving.Sum() > after.Sum(),
                    $"Both {direction} side slots continue towards the new target after reversing from {movement}");
            }

            expanded.Value = true;
            Capture(reduced: true);
            expanded.Value = false;
            Capture();
            var half = Coverage(Capture(.1f));
            var halfPadding = Bounds("Interruptible").Width - Bounds("Center").Width - (vertical ? 0 : half.Sum());
            var closed = Coverage(Capture(.4f));
            var closedPadding = Bounds("Interruptible").Width - Bounds("Center").Width;
            check(MathF.Abs(halfPadding - 20) <= 1 && MathF.Abs(closedPadding - 24) <= 1 && closed.Sum() == 0,
                $"Closing both {direction} side slots balances center padding on the effects timeline ({halfPadding:F2} → {closedPadding:F2} DIP)");

            byte[] Capture(float delta = 0, bool reduced = false) => fixture.Capture(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 32);
                using var directionScope = ui.BeginFluentProvider(null,
                    direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
                toolbar.Render(ui);
            }, idle, prefersReducedMotion: reduced, deltaTime: delta);
            int[] Coverage(byte[] pixels)
            {
                var (width, height) = fixture.LastCaptureSize;
                var bar = Bounds("Interruptible");
                var cross = vertical ? (int)(bar.X + bar.Width / 2) : (int)(bar.Y + bar.Height / 2);
                var counts = new int[colors.Length];
                for (var i = 0; i < (vertical ? height : width); i++)
                {
                    var pixel = BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((vertical ? i * width + cross : cross * width + i) * 4, 4));
                    for (var c = 0; c < colors.Length; c++)
                        if (pixel == colors[c].Rgba)
                            counts[c]++;
                }
                return counts;
            }
        }

        UiRect Bounds(string name) => tree.CaptureSnapshot().Elements
            .SingleOrDefault(element => element.Node.Name == name && !element.Node.Offscreen).Node.Bounds;
    }

    private static void CheckMotionAnchors(PresentationReuseTests.Fixture fixture, Action<bool, string> check)
    {
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var expanded = new UiState<bool>(false);
        var timing = new Material3FabMotionTiming(.2f, UiAnimationEasing.Linear);
        UiWidget current = null!;
        var rightToLeft = false;
        var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        UiWidget Action(string name) => Material.IconButton(name, Material3Symbol.Check, static () => { });

        foreach (var (vertical, rtl) in new[] { (false, false), (false, true), (true, false) })
        {
            rightToLeft = rtl;
            var direction = vertical ? "vertical" : rtl ? "horizontal RTL" : "horizontal LTR";
            expanded.Value = false;
            using var standalone = Toolbar(vertical, [Action("Center action")], new(
                Leading: [Action("Leading first"), Action("Leading second")],
                Trailing: [Action("Trailing first"), Action("Trailing second")], Timing: timing));
            current = standalone;
            Frame();
            expanded.Value = true;
            Frame();
            Frame(.105f);
            var enteringLeading = vertical ? "Leading second" : "Leading first";
            var enteringTrailing = vertical ? "Trailing first" : "Trailing second";
            var lead = Visible(enteringLeading).Bounds;
            var tail = Visible(enteringTrailing).Bounds;
            var leadLength = MainLength(lead, vertical);
            var tailLength = MainLength(tail, vertical);
            var otherLead = MainLength(Visible(vertical ? "Leading first" : "Leading second").Bounds, vertical);
            var otherTail = MainLength(Visible(vertical ? "Trailing second" : "Trailing first").Bounds, vertical);
            check(leadLength >= 47.99f && tailLength >= 47.99f && otherLead < 12 && otherTail < 12 &&
                MainLength(Visible("Center action").Bounds, vertical) >= 47.99f,
                $"The {direction} standalone entrance reveals the reference edge of each side slot ({leadLength}, {otherLead}; {tailLength}, {otherTail})");

            foreach (var placement in new[] { Material3FloatingToolbarFabPosition.Start, Material3FloatingToolbarFabPosition.End })
            {
                expanded.Value = true;
                using var motion = Toolbar(vertical, [Action("First action"), Action("Second action"), Action("Third action")],
                    new(FloatingActionButton: Material.FloatingActionButton("Anchored FAB", Material3Symbol.Add, static () => { }),
                        Timing: timing, FabPosition: placement));
                current = motion;
                var snapshot = Frame();
                var fullyOpen = Visible("Scroll view").Bounds;
                var outerFab = Visible("Anchored FAB").Bounds;
                var anchorAtHighCoordinate = (placement == Material3FloatingToolbarFabPosition.End) != rtl;
                var initialAnchor = Edge(fullyOpen, vertical, anchorAtHighCoordinate);
                var toolbar = snapshot.Elements.Single(element => element.Node.Name == "Motion toolbar");
                var firstChild = snapshot.Elements.Single(element => element.Node.Id == toolbar.FirstChild);
                var lastChild = snapshot.Elements.Single(element => element.Node.Id == toolbar.LastChild);
                var fabFirst = placement == Material3FloatingToolbarFabPosition.Start;
                check(firstChild.Next == lastChild.Node.Id && firstChild.Node.Name == (fabFirst ? "Anchored FAB" : "Scroll view") &&
                    lastChild.Node.Name == (fabFirst ? "Scroll view" : "Anchored FAB"),
                    $"The {direction} {placement} FAB retains logical traversal order");

                expanded.Value = false;
                Frame(reduce: true);
                expanded.Value = true;
                Frame();
                Frame(.10f);
                var partial = Visible("Scroll view").Bounds;
                var fab = Visible("Anchored FAB").Bounds;
                check(MathF.Abs(Edge(partial, vertical, anchorAtHighCoordinate) - initialAnchor) < .01f &&
                    MainLength(partial, vertical) > 48 && MainLength(partial, vertical) < MainLength(fullyOpen, vertical) &&
                    MainLength(Visible("First action").Bounds, vertical) == 48 && Visible("Third action").Id is null,
                    $"The {direction} {placement} toolbar animates around a fixed edge and reveals the first action");
                check(Edge(fab, vertical, anchorAtHighCoordinate) == Edge(outerFab, vertical, anchorAtHighCoordinate) && fab.Width is > 56 and < 80,
                    $"The {direction} {placement} FAB grows around its outer edge independently of the viewport");
            }
        }

        UiWidget Toolbar(bool vertical, UiWidget[] actions, Material3FloatingToolbarOptions options) => vertical
            ? Material.VerticalFloatingToolbar("Motion toolbar", actions, expanded.Binding, options)
            : Material.HorizontalFloatingToolbar("Motion toolbar", actions, expanded.Binding, options);
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 32);
            using var direction = ui.BeginFluentProvider(null, direction: rightToLeft ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            current.Render(ui);
        }
        UiAccessibilitySnapshot Frame(float delta = .016f, bool reduce = false)
        {
            using var frame = fixture.Build(Draw, idle, prefersReducedMotion: reduce, deltaTime: delta);
            return tree.CaptureSnapshot();
        }
        UiAccessibilityNode Visible(string name) => tree.CaptureSnapshot().Elements
            .SingleOrDefault(element => element.Node.Name == name && !element.Node.Offscreen).Node;
        static float MainLength(UiRect bounds, bool vertical) => vertical ? bounds.Height : bounds.Width;
        static float Edge(UiRect bounds, bool vertical, bool high) => (vertical ? bounds.Y : bounds.X) + (high ? MainLength(bounds, vertical) : 0);
    }

    private static void CheckCustomOutlines(PresentationReuseTests.Fixture fixture, string output,
        Action<bool, string> check, int width, int height)
    {
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var expanded = new UiState<bool>(true);
        var background = new UiColor(255, 255, 255);
        var fill = new UiColor(127, 212, 174);
        var invocations = 0;
        var rtl = false;
        var polygon = Material3SurfacePolygon.FromVertices([new(.5f, 0), new(1, 0), new(1, 1), new(0, 1), new(0, .5f)]);
        using var shaped = Material.HorizontalFloatingToolbar("Polygon toolbar",
            [Material.IconButton("Polygon action", Material3Symbol.Check, () => invocations++)], expanded.Binding,
            new Material3FloatingToolbarOptions(ContainerColor: fill) { Polygon = polygon });
        using var floating = Material.VerticalFloatingToolbar("Cut toolbar",
            [Material.IconButton("Cut action", Material3Symbol.Check, () => invocations++)], expanded.Binding,
            new Material3FloatingToolbarOptions(FloatingActionButton:
                Material.FloatingActionButton("Cut toolbar FAB", Material3Symbol.Add, static () => { }),
                ContainerColor: fill, CornerRadius: 24, ExpandedElevation: 0) { CutCorners = true });
        using var shadowed = Material.HorizontalFloatingToolbar("Polygon shadow toolbar",
            [Material.IconButton("Shadow action", Material3Symbol.Add, static () => { })], expanded.Binding,
            new Material3FloatingToolbarOptions(ContainerColor: fill, ExpandedElevation: 8) { Polygon = polygon });
        UiWidget shown = shaped;
        UiRasterTextureStatistics shadows = default;
        var idle = new UiInputState(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        var pixels = Frame();
        var bounds = Bounds("Polygon toolbar");
        check(Pixel(pixels, bounds.X + 7, bounds.Y + 7) == background.Rgba &&
            Pixel(pixels, bounds.X + bounds.Width - 7, bounds.Y + 7) == fill.Rgba,
            "An asymmetric toolbar polygon clips its fill at the cut corner");
        Click(bounds.X + 12, bounds.Y + 12);
        check(invocations == 0, "A button rejects a pointer inside its bounds but outside its toolbar polygon");
        Click(bounds.X + bounds.Width - 12, bounds.Y + 12);
        check(invocations == 1, "The same polygon-clipped button accepts input inside the outline");
        rtl = true;
        pixels = Frame();
        bounds = Bounds("Polygon toolbar");
        check(Pixel(pixels, bounds.X + 7, bounds.Y + 7) == fill.Rgba &&
            Pixel(pixels, bounds.X + bounds.Width - 7, bounds.Y + 7) == background.Rgba,
            "An asymmetric toolbar polygon mirrors in a right-to-left layout");
        fixture.WriteCapturePng(Path.Combine(output, "floating-toolbar-polygon-rtl.png"), pixels);

        rtl = false;
        shown = floating;
        pixels = Frame();
        var action = Bounds("Cut action");
        check(Pixel(pixels, action.X + 2, action.Y + 2) == background.Rgba &&
            Pixel(pixels, action.X + action.Width * .5f, action.Y + 2) == fill.Rgba,
            "The cut-corner FAB variant clips the action surface to a straight edge");
        Click(action.X + 2, action.Y + 2);
        check(invocations == 1 && Bounds("Cut toolbar FAB").Width == 56,
            "Cut corners reject out-of-shape input and preserve the separate FAB");

        shown = shadowed;
        var prior = shadows.Uploads;
        pixels = Frame();
        bounds = Bounds("Polygon shadow toolbar");
        var uploaded = shadows.Uploads;
        check(uploaded > prior && Pixel(pixels, bounds.X + bounds.Width - 8, bounds.Y + bounds.Height + 6) != background.Rgba,
            "A polygon toolbar paints its elevated outline shadow beyond its face");
        fixture.WriteCapturePng(Path.Combine(output, "floating-toolbar-polygon-shadow.png"), pixels);
        Frame();
        check(shadows.Uploads == uploaded, "An unchanged polygon shadow does not upload another texture");

        byte[] Frame(UiInputState? input = null) => fixture.Capture(Draw, input ?? idle, prefersReducedMotion: true);
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 32);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            shown.Render(ui);
            shadows = ui.ShadowTextureStatistics;
        }
        void Click(float x, float y)
        {
            var pointer = idle with { MousePosition = new(x, y) };
            Frame(pointer with { LeftMousePressed = true, LeftMouseDown = true });
            Frame(pointer with { LeftMouseReleased = true });
        }
        UiRect Bounds(string name) => tree.CaptureSnapshot().Elements.Single(element => element.Node.Name == name).Node.Bounds;
        uint Pixel(byte[] frame, float x, float y) => BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(((int)y * width + (int)x) * 4, 4));
    }

    private static void CheckElevation(PresentationReuseTests.Fixture fixture, string output,
        Action<bool, string> check, int width, int height)
    {
        var expanded = new UiState<bool>(true);
        var background = new UiColor(255, 255, 255);
        var toolbarColor = new UiColor(165, 211, 214);
        UiWidget Icon(string label) => Material.IconButton(label, Material3Symbol.Check, () => { });
        using var shaped = Material.HorizontalFloatingToolbar("Asymmetric toolbar", [Icon("Center")], expanded.Binding,
            new(Leading: [Icon("Beginning")], ExpandedElevation: 12, CollapsedElevation: 0,
                ContainerColor: toolbarColor, Corners: new(TopStart: new(Radius: 28), BottomEnd: new(Radius: 14))));
        using var withFab = Material.VerticalFloatingToolbar("Toolbar with coordinated elevation", [Icon("Vertical tool")],
            expanded.Binding, new(FloatingActionButton: Material.FloatingActionButton("Vertical FAB", Material3Symbol.Add, () => { }),
                ExpandedElevation: 8, CollapsedElevation: 2, Timing: new(.25f, UiAnimationEasing.Linear)));
        UiWidget current = shaped;
        UiRasterTextureStatistics shadowStats = default;
        void Draw(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 32);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), background, ui.WhiteTextureId);
            current.Render(ui);
            shadowStats = ui.ShadowTextureStatistics;
        }
        UiDrawData Frame(float delta = .016f, bool reduce = false)
            => fixture.Build(Draw, null, prefersReducedMotion: reduce, deltaTime: delta);
        static IEnumerable<UiRectFilledPrimitive> Shadows(UiDrawData frame)
            => frame.DrawLists.SelectMany(list => list.Commands
                .Where(command => command.PrimitiveDrawMode == (uint)UiRectGeometryVariant.SoftShadow)
                .Select(command => list.RectFilledPrimitives![(int)command.IndexOffset]));
        uint PixelAt(byte[] frame, int x, int y)
            => BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan((y * width + x) * 4, 4));

        using var initial = Frame();
        var opened = Shadows(initial).SingleOrDefault();
        var initialUploads = shadowStats.Uploads;
        var image = fixture.Render(initial);
        check(opened is { BorderThickness: 18, CornerRadius: 28 } &&
            PixelAt(image, (int)opened.Rect.X + 4, (int)opened.Rect.Y + 4) != toolbarColor.Rgba &&
            PixelAt(image, (int)opened.Rect.X + 4, (int)opened.Rect.Y + 4) != background.Rgba &&
            PixelAt(image, (int)(opened.Rect.X + opened.Rect.Width) - 4, (int)opened.Rect.Y + 4) == toolbarColor.Rgba,
            "Vulkan paints an asymmetric outline and its shadow with a curved and a square corner");

        expanded.Value = false;
        using (var start = Frame())
            check(Shadows(start).SingleOrDefault().BorderThickness == 18, "Toolbar shadow starts from the displayed elevation on collapse");
        using (var middle = Frame(.04f))
        {
            check(Shadows(middle).SingleOrDefault().BorderThickness is > 0 and < 18 &&
                fixture.Context.State.NextScheduledFrameTimeSeconds.HasValue && shadowStats.Uploads == initialUploads,
                "Custom toolbar shadow animates without uploading a new texture");
            fixture.WriteCapturePng(Path.Combine(output, "floating-toolbar-shadow-in-flight.png"), fixture.Render(middle));
        }
        using (var settled = Frame(.8f))
            check(!Shadows(settled).Any() && fixture.Context.State.NextScheduledFrameTimeSeconds is null,
                "A toolbar with zero resting elevation stops drawing its shadow and scheduling frames");
        expanded.Value = true;
        using (var snapped = Frame(reduce: true))
            check(Shadows(snapped).SingleOrDefault().BorderThickness == 18,
                "Reduced motion immediately restores the expanded toolbar elevation");

        current = withFab;
        using (Frame()) { }
        expanded.Value = false;
        using (Frame()) { }
        using var linked = Frame(.125f);
        var toolbar = Shadows(linked).SingleOrDefault(shadow => shadow.Rect.Width == 64);
        var fabShadow = Shadows(linked).SingleOrDefault(shadow => shadow.Rect.Width > 64);
        var expectedElevation = float.Lerp(2, 8, (80 - fabShadow.Rect.Width) / 24);
        check(fabShadow.Rect.Width is > 56 and < 80 && MathF.Abs(toolbar.BorderThickness - expectedElevation * 1.5f) < .01f,
            "The vertical FAB layout and its separate toolbar shadow share the same animated progress");
    }

    private static void CheckContentColors(string output, Action<bool, string> check)
    {
        const int width = 720, height = 560;
        using var fixture = new PresentationReuseTests.Fixture(1, true, PresentationTestPlatform.CreatePixelSized(width, height));
        using var tree = new UiAccessibilityTree();
        fixture.Context.SetAccessibilityTree(tree);
        var expanded = new UiState<bool>(true);
        var selected = new UiState<bool>(false);
        var surface = new UiColor(25, 72, 64);
        var ink = new UiColor(238, 246, 189);
        var explicitText = new UiColor(240, 127, 159);
        var explicitIcon = (UiIcon)Material.Icon(Material3Symbol.Close);
        explicitIcon.Color = explicitText;
        const Material3Symbol mark = Material3Symbol.Check;
        UiWidget Icon(string label) => Material.IconButton(label, mark, () => { });
        using var toolbars = Dux.Column(new UiFlexOptions(Spacing: 8, MainAxisSize: UiMainAxisSize.Min),
            Material.HorizontalFloatingToolbar("Standard colors", [Icon("Standard action")], expanded.Binding,
                new(Leading: [Icon("Standard leading")], Trailing: [Icon("Standard trailing")])),
            Material.HorizontalFloatingToolbar("Vibrant colors",
                [Icon("Vibrant action"), Material.Text("Vibrant text")], expanded.Binding,
                new(Vibrant: true, FloatingActionButton: Material.FloatingActionButton("Vibrant add", mark, () => { }))),
            Material.HorizontalFloatingToolbar("Explicit colors",
                [Icon("Plain action"), Material.OutlinedIconButton("Outlined action", mark, () => { }),
                 Material.IconToggleButton("Plain toggle", mark, selected.Binding),
                 Material.OutlinedIconToggleButton("Outlined toggle", mark, selected.Binding),
                 Material.FilledIconToggleButton("Filled toggle", mark, selected.Binding),
                 Material.FilledTonalIconToggleButton("Tonal toggle", mark, selected.Binding),
                 Material.TextButton("Text action", () => { }), Material.Text("Inherited label"),
                 Material.ProvideTextStyle(Material.Text("Explicit label"), new UiTextDefaults(Color: explicitText))],
                expanded.Binding, new(ContainerColor: surface, ContentColor: ink)),
            Material.HorizontalFloatingToolbar("FAB custom container",
                [Icon("Separate action")], expanded.Binding,
                new(FabContainerColor: surface, FloatingActionButton: Material.FloatingActionButton("Custom add", mark, () => { }))),
            Material.HorizontalFloatingToolbar("Custom container", [explicitIcon, Icon("Tint fallback")], expanded.Binding,
                new(ContainerColor: Material3Theme.LightColors.PrimaryContainer)));

        var disabled = false;
        byte[] Frame() => fixture.Capture(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 12);
            ui.GetWindowDrawList().AddRectFilled(new(0, 0, width, height), ui.GetStyle().WindowBg, ui.WhiteTextureId);
            ui.BeginDisabled(disabled);
            try { toolbars.Render(ui); }
            finally { ui.EndDisabled(); }
        }, null, prefersReducedMotion: true);
        UiRect Bounds(string name) => tree.CaptureSnapshot().Elements
            .SingleOrDefault(item => !item.Node.Offscreen && item.Node.Name == name).Node.Bounds;
        uint PixelAt(byte[] pixels, int x, int y) =>
            BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan((y * width + x) * 4, 4));
        bool Paints(byte[] pixels, string name, UiColor color, int tolerance = 0)
        {
            var bounds = Bounds(name);
            for (var y = Math.Max(0, (int)bounds.Y); y < Math.Min(height, bounds.Y + bounds.Height); y++)
                for (var x = Math.Max(0, (int)bounds.X); x < Math.Min(width, bounds.X + bounds.Width); x++)
                {
                    var actual = PixelAt(pixels, x, y);
                    if (Math.Abs((int)(actual & 255) - (int)(color.Rgba & 255)) <= tolerance &&
                        Math.Abs((int)((actual >> 8) & 255) - (int)((color.Rgba >> 8) & 255)) <= tolerance &&
                        Math.Abs((int)((actual >> 16) & 255) - (int)((color.Rgba >> 16) & 255)) <= tolerance)
                        return true;
                }
            return false;
        }
        uint Face(byte[] pixels, string name)
        {
            var bounds = Bounds(name);
            return PixelAt(pixels, (int)bounds.X + 8, (int)(bounds.Y + bounds.Height * .5f));
        }

        foreach (var dark in new[] { false, true })
        {
            var colors = dark ? Material3Theme.DarkColors : Material3Theme.LightColors;
            fixture.Context.SetDesign(dark ? Material3Theme.Dark : Material3Theme.Light);
            selected.Value = false;
            var frame = Frame();
            check(Paints(frame, "Standard action", colors.OnSurface) && Paints(frame, "Standard leading", colors.OnSurface)
                && Paints(frame, "Standard trailing", colors.OnSurface) &&
                Paints(frame, "Vibrant action", colors.OnPrimaryContainer) && Paints(frame, "Vibrant text", colors.OnPrimaryContainer, 2),
                $"Toolbar tokens reach ordinary icons and text in every slot (dark={dark})");
            check(Paints(frame, "Vibrant add", colors.OnTertiaryContainer ?? colors.OnPrimaryContainer) &&
                Face(frame, "Vibrant add") == colors.TertiaryContainer?.Rgba &&
                Paints(frame, "Custom add", colors.OnPrimaryContainer) && Face(frame, "Custom add") == surface.Rgba,
                $"A FAB uses its own palette when the toolbar or only the FAB container changes color (dark={dark})");
            check(Paints(frame, "Plain action", ink) && Paints(frame, "Outlined action", ink) &&
                Paints(frame, "Plain toggle", ink) && Paints(frame, "Outlined toggle", ink) &&
                Paints(frame, "Inherited label", ink, 2) && Paints(frame, "Explicit label", explicitText, 2) &&
                Paints(frame, "Text action", colors.Primary, 2),
                $"Explicit toolbar ink reaches undecorated actions while text overrides and button tokens take precedence (dark={dark})");
            check(Paints(frame, "Custom container", explicitText) && Paints(frame, "Tint fallback", colors.OnSurface),
                $"An explicit icon tint wins and a custom background preserves the standard toolbar foreground (dark={dark})");
            check(Face(frame, "Filled toggle") == colors.SurfaceContainer.Rgba &&
                Face(frame, "Tonal toggle") == colors.SecondaryContainer?.Rgba &&
                Paints(frame, "Filled toggle", colors.OnSurfaceVariant ?? colors.OnSurface),
                $"Unselected filled icon toggles use their AndroidX container and ink roles (dark={dark})");

            selected.Value = true;
            frame = Frame();
            check(Face(frame, "Plain toggle") == surface.Rgba && Paints(frame, "Plain toggle", colors.Primary) &&
                Face(frame, "Outlined toggle") == colors.InverseSurface?.Rgba &&
                Paints(frame, "Outlined toggle", colors.InverseOnSurface ?? colors.Surface) &&
                Face(frame, "Filled toggle") == colors.Primary.Rgba &&
                Face(frame, "Tonal toggle") == colors.Secondary?.Rgba,
                $"Selected icon toggles use their own AndroidX tokens even inside a custom toolbar (dark={dark})");
            fixture.WriteCapturePng(Path.Combine(output, $"floating-toolbar-colors-{(dark ? "dark" : "light")}.png"), frame);
        }

        disabled = true;
        var muted = Frame();
        var expected = Material3Theme.Blend(surface, ink, .38f);
        check(Paints(muted, "Plain action", expected, 3) && Paints(muted, "Plain toggle", expected, 3),
            "Disabled icon actions use the toolbar foreground with the Material disabled opacity");
    }

    private readonly struct LayoutOnlyCard : IUiCardPresentation
    {
        public static UiCardMetrics Measure(UiCardOptions options) => new(0, 0);
        public static void Paint(UiControlContext context, UiRect bounds, UiCardOptions options, UiCardMetrics metrics,
            UiButtonInteraction interaction) { }
    }

    private sealed class FixedToolbarAllocation(UiWidget toolbar, UiVector2 size) : UiArrangedChildrenWidget([toolbar])
    {
        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var allocated = context.LayoutConstraints.Constrain(size);
            bounds[0] = new(0, 0, allocated.X, allocated.Y);
            return allocated;
        }
    }

    private sealed class IndependentExpansionGroup(UiWidget action) : UiArrangedChildrenWidget([action])
    {
        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var size = context.MeasureConstrained(action, context.LayoutConstraints);
            bounds[0] = new(0, 0, size.X, size.Y);
            return size;
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            var parent = ui.BeginAccessibilityGroup(ui.GetID("independent"), "Independent group", root, focusable: false,
                busy: false, hint: null, actions: new(UiAccessibilityExpansionState.Expanded, false, true, null));
            try { base.RenderArrangedChildren(ui, layout, root); }
            finally { ui.EndAccessibilityGroup(parent); }
        }
    }
}
