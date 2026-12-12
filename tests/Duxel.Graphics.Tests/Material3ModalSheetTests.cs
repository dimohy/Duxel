using System.Runtime.InteropServices;
using Duxel.Core;
using Duxel.Material3;
using Duxel.Platform.Windows;

internal static class Material3ModalSheetTests
{
    internal static void Run(Action<bool, string> check)
    {
        CheckCapturePolicy(check);
        CheckIndependentCapturePolicy(check);
        CheckSoftwareKeyboardBack(check);
        CheckExitInput(check);
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var native = new WindowsAccessibility(0);
        var tree = native.Tree;
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);

        var state = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
        var dismissals = 0;
        var behindClicks = 0;
        using var behind = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.Button("Open anchored modal", () => state.Value = Material3SheetValue.PartiallyExpanded),
            Material.Button("Behind anchored modal", () => behindClicks++));
        using var modal = Material.ModalBottomSheet("Anchored modal", state.Binding,
            Dux.SizedBox(Material.Button("Modal action", () => { }), height: 350),
            new(MaxWidth: 360, ReducedMotion: true), () => dismissals++, closeLabel: "Close anchored sheet");
        UiWidget active = modal;
        var screen = new Screen(ui =>
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            behind.Render(ui);
            active.Render(ui);
        });
        var time = 0d;

        void Frame(UiVector2? point = null, bool press = false, bool release = false,
            float elapsed = 1f / 60, UiKey? key = null, bool repeatKey = false)
        {
            time += elapsed;
            UiKeyEvent[] keys = key is not { } pressed ? [] : repeatKey
                ? [new(pressed, true, KeyModifiers.None), new(pressed, true, KeyModifiers.None) { IsRepeat = true }]
                : [new(pressed, true, KeyModifiers.None)];
            var input = new UiInputState(point ?? new(-100, -100), point.HasValue && !release, false,
                press, release, false, false, 0, 0, keys,
                [], default, default) { EventTimeSeconds = time };
            context.NewFrame(new(elapsed, new(640, 480), new(1, 1)), input,
                new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
        }

        UiAccessibilityNode Node(string name, UiAccessibilityRole? role = null) =>
            tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name && (role is null || item.Node.Role == role)).Node;

        UiAccessibilityNode Sheet() => Node("Anchored modal", UiAccessibilityRole.Dialog);
        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

        void Click(string name)
        {
            var point = Center(Node(name, UiAccessibilityRole.Button).Bounds);
            Frame(point, press: true);
            Frame(point, release: true);
            Frame();
        }

        void Drag(UiVector2 start, float dy)
        {
            var stop = start with { Y = start.Y + dy };
            Frame(start, press: true);
            Frame(start with { Y = start.Y + dy / 2 }, elapsed: .125f);
            Frame(stop, elapsed: .125f);
            Frame(stop, elapsed: .2f);
            Frame(stop, release: true);
            Frame();
        }

        Frame();
        Click("Open anchored modal");
        var peek = Sheet();
        check(peek.Modal && peek.Bounds == new UiRect(140, 240, 360, 240),
            $"A tall anchored modal is centered and shows half the viewport at peek ({peek.Bounds})");
        Frame(key: UiKey.Tab);
        check(!Node("Behind anchored modal").Focused && !Node("Open anchored modal").Focused,
            "Tab keeps keyboard focus inside the anchored modal");

        Click("Expand sheet");
        check(state.Value == Material3SheetValue.Expanded && Sheet().Bounds.Y < peek.Bounds.Y,
            "The handle expands a partially shown modal");
        Frame(key: UiKey.Escape, repeatKey: true);
        Frame();
        check(state.Value == Material3SheetValue.PartiallyExpanded && Sheet().Bounds == peek.Bounds && dismissals == 0,
            "Escape from an expanded modal returns to peek even if the input packet includes a repeated key");
        Frame(key: UiKey.Escape);
        Frame();
        check(state.Value == Material3SheetValue.Hidden && dismissals == 1 && Node("Open anchored modal").Focused,
            "Escape from peek dismisses once and restores focus to the opener");

        Click("Open anchored modal");
        Frame(new(40, 40), press: true);
        Frame(new(-40, 40), release: true);
        Frame();
        check(state.Value == Material3SheetValue.PartiallyExpanded && dismissals == 1 && behindClicks == 0,
            "Releasing a scrim press outside the host does not dismiss the sheet or activate the background");
        Click("Behind anchored modal");
        check(state.Value == Material3SheetValue.Hidden && dismissals == 2 && behindClicks == 0,
            "A scrim click dismisses without reaching the background button");
        Click("Open anchored modal");
        state.Value = Material3SheetValue.Hidden;
        Frame();
        check(dismissals == 2 && Node("Open anchored modal").Focused,
            "Programmatic hiding restores focus without issuing a user dismissal callback");

        Click("Open anchored modal");
        var dragStart = new UiVector2(peek.Bounds.X + 72, peek.Bounds.Y + 72);
        Drag(dragStart, -176);
        check(state.Value == Material3SheetValue.Expanded, "Dragging the anchored modal upward can settle at expanded");
        Frame(key: UiKey.Escape);
        Frame();
        check(state.Value == Material3SheetValue.PartiallyExpanded && Sheet().Bounds == peek.Bounds,
            "Escape leaves the modal at its original peek before the next gesture");
        Drag(dragStart, 160);
        check(state.Value == Material3SheetValue.Hidden && dismissals == 3 && Node("Open anchored modal").Focused,
            $"Dragging down from peek dismisses the modal and restores focus ({state.Value}; callbacks: {dismissals})");

        var shortState = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        using var shortModal = Material.ModalBottomSheet("Short modal", shortState.Binding,
            Material.Text("Small content"), new(ReducedMotion: true));
        active = shortModal;
        Frame();
        var compact = Node("Short modal", UiAccessibilityRole.Dialog);
        check(compact.Bounds.Height is > 0 and < 240 && compact.SupportsExpand,
            "Short content shares the expanded height and exposes the logical partial state's Expand action");
        Click("Expand sheet");
        var compactExpanded = Node("Short modal", UiAccessibilityRole.Dialog);
        check(shortState.Value == Material3SheetValue.Expanded && compactExpanded.Bounds == compact.Bounds &&
            compactExpanded.SupportsCollapse && !compactExpanded.SupportsExpand,
            "Selecting the short modal's Expand handle changes state without moving its surface");
        Frame(key: UiKey.BrowserBack);
        Frame();
        check(shortState.Value == Material3SheetValue.PartiallyExpanded &&
            Node("Short modal", UiAccessibilityRole.Dialog).Bounds == compact.Bounds,
            "Back returns an expanded short modal to its partial state at the same height");
        Frame(key: UiKey.Escape);
        Frame();
        check(shortState.Value == Material3SheetValue.Hidden, "Escape dismisses a short modal after it returns to partial");

        var growing = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        var changingBody = Dux.SizedBox(Material.Text("Changing sheet height"), height: 32);
        using var growingModal = Material.ModalBottomSheet("Growing modal", growing.Binding, changingBody,
            new(ReducedMotion: true));
        active = growingModal;
        Frame();
        var shortBounds = Node("Growing modal", UiAccessibilityRole.Dialog).Bounds;
        check(growing.Value == Material3SheetValue.PartiallyExpanded && shortBounds.Height < 240,
            "The deterministic modal keeps its partial state while that anchor coincides with expanded");
        changingBody.Options = changingBody.Options with { Height = 360 };
        Frame();
        check(growing.Value == Material3SheetValue.Expanded
            && Node("Growing modal", UiAccessibilityRole.Dialog).Bounds.Y < 240,
            "The deterministic modal promotes to expanded as coincident anchors diverge");

        var legacy = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        var legacyBody = Dux.SizedBox(Material.Text("Legacy height rule"), height: 32);
        using var legacyModal = Material.ModalBottomSheet("Legacy modal anchor", legacy.Binding, legacyBody,
            new Material3ModalBottomSheetOptions(ReducedMotion: true) { LegacyPartialAnchor = true });
        active = legacyModal;
        Frame();
        legacyBody.Options = legacyBody.Options with { Height = 360 };
        Frame();
        check(legacy.Value == Material3SheetValue.PartiallyExpanded &&
            Node("Legacy modal anchor", UiAccessibilityRole.Dialog).SupportsExpand,
            "The legacy modal waits at peek when growing content first creates a partial anchor");

        var lockedState = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        using var locked = Material.ModalBottomSheet("Locked modal", lockedState.Binding,
            Dux.SizedBox(Material.Text("Tall locked content"), height: 365),
            new Material3ModalBottomSheetOptions(SkipPartiallyExpanded: true, SwipeEnabled: false, ShowDragHandle: false,
                DismissOnEscape: false, DismissOnOutside: false, ReducedMotion: true)
            { ShowBuiltInHeader = true }, closeLabel: "Close locked sheet");
        active = locked;
        Frame();
        var lockedBounds = Node("Locked modal", UiAccessibilityRole.Dialog).Bounds;
        check(lockedBounds.Height > 240, "Skipping partial expansion opens a tall modal at full content height");
        var lockedNode = Node("Locked modal", UiAccessibilityRole.Dialog);
        check(!lockedNode.SupportsInvoke && !lockedNode.SupportsExpand && !lockedNode.SupportsCollapse,
            "Disabling swipe keeps the bare modal surface free of gesture equivalents");
        Frame(key: UiKey.Escape);
        Frame();
        Click("Behind anchored modal");
        Drag(Center(lockedBounds), 145);
        check(lockedState.Value == Material3SheetValue.PartiallyExpanded &&
            Node("Locked modal", UiAccessibilityRole.Dialog).Bounds == lockedBounds && behindClicks == 0,
            "Disabling dismissal gestures keeps the modal open and blocks background clicks");
        Click("Close locked sheet");
        check(lockedState.Value == Material3SheetValue.Hidden,
            "A modal without a drag handle keeps an explicit close button");

        var pinnedState = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
        using var pinned = Material.ModalBottomSheet("Pinned sheet", pinnedState.Binding,
            Dux.SizedBox(Material.Button("Own sheet content", () => { }), height: 350),
            new Material3ModalBottomSheetOptions(ShowDragHandle: false, ReducedMotion: true) { AllowHidden = false });
        active = pinned;
        Frame();
        var pin = Node("Pinned sheet", UiAccessibilityRole.Dialog);
        var own = Node("Own sheet content", UiAccessibilityRole.Button);
        check(pin.Bounds.Height == 350 && own.Bounds.X == pin.Bounds.X && own.Bounds.Y == pin.Bounds.Y &&
            !tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == "Pinned sheet" && item.Node.Role == UiAccessibilityRole.Label),
            "The default anchored modal measures and places caller content without a title, close button or inset");
        check(!pin.SupportsInvoke && pin.SupportsCollapse, "A modal that cannot hide keeps collapse without a dismissal action");
        Frame(key: UiKey.BrowserBack);
        Frame();
        check(pinnedState.Value == Material3SheetValue.PartiallyExpanded, "Back can collapse a modal whose hidden anchor is disabled");
        Frame(key: UiKey.BrowserBack);
        Frame();
        Click("Behind anchored modal");
        check(pinnedState.Value == Material3SheetValue.PartiallyExpanded && !Node("Pinned sheet", UiAccessibilityRole.Dialog).SupportsInvoke,
            "Back and outside presses keep a pinned modal at its lowest allowed anchor");
        pinnedState.Value = Material3SheetValue.Hidden;
        Frame();
        check(!tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == "Pinned sheet"),
            "The owner can explicitly close an anchored modal whose user gestures cannot hide it");

        UiAccessibilityElement Surface() => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Name == "Anchored modal" && item.Node.Role == UiAccessibilityRole.Dialog);
        UiAccessibilityResult Request(UiAccessibilityElement element, UiAccessibilityAction action) =>
            tree.RequestAction(element.Node.Id, element.RuntimeId, action, wait: false);
        active = modal;
        Frame();
        Click("Open anchored modal");
        var partial = Surface();
        var provider = native.Find(partial.Node.Id)!;
        provider.GetPatternProvider(10000, out var invokePattern);
        provider.GetPatternProvider(10005, out var expandPattern);
        try
        {
            check(invokePattern != 0 && expandPattern != 0 && partial.Node.DismissLabel == "Close anchored sheet" &&
                provider.GetExpandCollapseState(out var reported) == 0 &&
                reported == (int)UiAccessibilityExpansionState.PartiallyExpanded,
                "The native modal provider exposes separate Invoke and ExpandCollapse patterns and reports partial expansion");
        }
        finally
        {
            if (invokePattern != 0) Marshal.Release(invokePattern);
            if (expandPattern != 0) Marshal.Release(expandPattern);
        }
        check(Request(partial, UiAccessibilityAction.Collapse) == UiAccessibilityResult.InvalidOperation &&
            Request(partial, UiAccessibilityAction.Expand) == UiAccessibilityResult.Success,
            "The modal dialog offers only the valid expansion direction from peek");
        Frame();
        Frame();
        var expanded = Surface();
        check(state.Value == Material3SheetValue.Expanded && expanded.RuntimeId == partial.RuntimeId &&
            expanded.Node.SupportsCollapse && !expanded.Node.SupportsExpand && expanded.Node.SupportsInvoke,
            "Expanding through the modal surface keeps its identity and enables collapse and dismissal");
        Request(expanded, UiAccessibilityAction.Collapse);
        Frame();
        Frame();
        check(state.Value == Material3SheetValue.PartiallyExpanded && Sheet().Bounds == peek.Bounds,
            "A native accessibility collapse request returns the modal to its measured peek");
        Request(Surface(), UiAccessibilityAction.Invoke);
        Frame();
        Frame();
        check(state.Value == Material3SheetValue.Hidden && dismissals == 4 && Node("Open anchored modal").Focused &&
            Request(partial, UiAccessibilityAction.Expand) == UiAccessibilityResult.Unavailable,
            "The modal dismissal action closes once, restores opener focus, and retires the old accessibility element");

        Click("Open anchored modal");
        Click("Expand sheet");
        Frame(key: UiKey.BrowserBack, repeatKey: true);
        Frame();
        check(state.Value == Material3SheetValue.PartiallyExpanded && Sheet().Bounds == peek.Bounds && dismissals == 4,
            "A Back packet collapses one anchor even when it also carries a repeat");
        Frame(key: UiKey.BrowserBack);
        Frame();
        check(state.Value == Material3SheetValue.Hidden && dismissals == 5 && Node("Open anchored modal").Focused,
            "Back from peek dismisses once and restores the opener's focus");

        using var fixedHeight = Material.ModalBottomSheet("Fixed modal", new UiState<bool>(true).Binding,
            Material.Text("Fixed content"), height: 320);
        active = fixedHeight;
        Frame();
        Frame(elapsed: .6f);
        check(Node("Fixed modal", UiAccessibilityRole.Dialog).Bounds.Height == 320,
            "The Boolean modal retains its fixed-height presentation");
        Frame(key: UiKey.BrowserBack);
        check(!tree.CaptureSnapshot().Elements.Any(element => element.Node.Name == "Fixed modal"),
            "Back dismisses a fixed-height Boolean modal without passing through a partial state");

        var allowHide = false;
        var rejectedHides = 0;
        var trackedDismissals = 0;
        var tracked = new Material3SheetState(confirmValueChange: value =>
        {
            if (value != Material3SheetValue.Hidden || allowHide)
                return true;
            rejectedHides++;
            return false;
        });
        using var trackedModal = Material.ModalBottomSheet("Tracked modal", tracked,
            Dux.SizedBox(Material.Text("Tracked body"), height: 350), onDismiss: () => trackedDismissals++);
        active = trackedModal;
        Frame();
        var showing = tracked.ShowAsync();
        check(!showing.IsCompleted && tracked.TargetValue == Material3SheetValue.PartiallyExpanded &&
            tracked.CurrentValue == Material3SheetValue.Hidden,
            "Show requests the enabled partial position and preserves the last settled state");
        Frame();
        Frame(elapsed: .05f);
        check(tracked.HasExpandedState && tracked.HasPartiallyExpandedState && tracked.IsVisible &&
            tracked.IsAnimationRunning && tracked.RequireOffset() is > 240 and < 480 &&
            tracked.CurrentValue == Material3SheetValue.Hidden,
            $"A tracked modal exposes the measured anchors and its entering position ({tracked.RequireOffset():F2})");
        Frame(elapsed: .8f);
        var trackedPane = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == "Tracked modal");
        check(showing.IsCompletedSuccessfully && showing.Result &&
            tracked.CurrentValue == Material3SheetValue.PartiallyExpanded && !tracked.IsAnimationRunning && tracked.RequireOffset() == 240,
            "The Show task completes at the settled partial position");

        var vetoed = tracked.HideAsync();
        check(vetoed.IsCompletedSuccessfully && !vetoed.Result, "The sheet guard rejects an awaitable Hide request");
        Frame(key: UiKey.Escape);
        check(Request(trackedPane, UiAccessibilityAction.Invoke) == UiAccessibilityResult.Success,
            "The accessibility backend queues the tracked modal dismissal request");
        Frame();
        var origin = new UiVector2(trackedPane.Node.Bounds.X + 72, trackedPane.Node.Bounds.Y + 72);
        Drag(origin, 160);
        Frame(elapsed: .8f);
        check(rejectedHides == 4 && tracked.CurrentValue == Material3SheetValue.PartiallyExpanded &&
            tracked.TargetValue == Material3SheetValue.PartiallyExpanded && tracked.RequireOffset() == 240 &&
            trackedDismissals == 0,
            $"The same guard rejects Escape, accessibility dismissal, and drag without losing the modal ({rejectedHides} requests)");

        allowHide = true;
        Frame(key: UiKey.Escape);
        Frame(elapsed: .04f);
        check(tracked.TargetValue == Material3SheetValue.Hidden && tracked.IsAnimationRunning &&
            tracked.CurrentValue == Material3SheetValue.PartiallyExpanded && tracked.RequireOffset() > 240 && trackedDismissals == 0,
            "An accepted dismissal exposes its visible exit without publishing the settled Hidden state early");
        Frame(elapsed: .8f);
        check(!tracked.IsVisible && !tracked.IsAnimationRunning && tracked.CurrentValue == Material3SheetValue.Hidden &&
            tracked.RequireOffset() == 480 && trackedDismissals == 1,
            "The tracked modal completes its exit and publishes Hidden before notifying its owner");

        var expanding = tracked.ExpandAsync();
        Frame();
        Frame(elapsed: .8f);
        check(expanding.IsCompletedSuccessfully && expanding.Result, "Expand settles at full height");
        var hiding = tracked.HideAsync();
        Frame();
        Frame(elapsed: .04f);
        check(!hiding.IsCompleted && tracked.IsVisible, "Hide waits through the visible exit");
        Frame(elapsed: .8f);
        check(hiding.IsCompletedSuccessfully && hiding.Result && !tracked.IsVisible && trackedDismissals == 1,
            "Programmatic Hide completes when the overlay disappears");
    }

    private static void CheckExitInput(Action<bool, string> check)
    {
        foreach (var fixedHeight in new[] { false, true })
        {
            var position = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
            var opened = new UiState<bool>(false);
            var activations = 0;
            var dismissals = 0;
            bool Visible() => fixedHeight ? opened.Value : position.Value != Material3SheetValue.Hidden;
            void Open()
            {
                opened.Value = true;
                position.Value = Material3SheetValue.Expanded;
            }
            var modal = fixedHeight
                ? Material.ModalBottomSheet("Exit sheet", opened.Binding, Material.Text("Fixed body"), height: 210)
                : Material.ModalBottomSheet("Exit sheet", position.Binding,
                    Dux.SizedBox(Material.Text("Measured body"), height: 210),
                    new(SkipPartiallyExpanded: true), onDismiss: () => dismissals++);
            using var body = Dux.Column(new UiFlexOptions(Spacing: 4),
                Material.Button("Open exit sheet", Open), Material.Button("Behind exit sheet", () => activations++), modal);
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            context.SetDesign(Material3Theme.Light);
            ControlFontFixture.Configure(context);
            var screen = new Screen(ui => { ui.EnableRootViewportContentLayout(contentPadding: 8); body.Render(ui); });
            var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
            var reduceMotion = false;
            void Frame(UiInputState? input = null, float elapsed = .02f)
            {
                context.NewFrame(new UiFrameInfo(elapsed, new(640, 480), new(1, 1)) { PrefersReducedMotion = reduceMotion }, input ?? idle,
                    new(0, 0, 640, 480), UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
            UiAccessibilityNode Button(string name) => tree.CaptureSnapshot().Elements.Single(element =>
                element.Node.Name == name && element.Node.Role == UiAccessibilityRole.Button).Node;
            static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            void Click(UiVector2 point)
            {
                Frame(idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
                Frame(idle with { MousePosition = point, LeftMouseReleased = true });
                Frame();
            }
            void Settle()
            {
                Frame(elapsed: 1);
                Frame();
            }

            Frame();
            var opener = Center(Button("Open exit sheet").Bounds);
            var behind = Center(Button("Behind exit sheet").Bounds);
            Click(opener);
            Settle();
            Click(new(24, 160));
            Click(behind);
            Frame(idle with { KeyEvents = [new(UiKey.Enter, true, default)] });
            check(!Visible() && activations == 0 && dismissals == 0 && !Button("Open exit sheet").Focused,
                $"The closing Material sheet still blocks background pointer and keyboard input (fixedHeight={fixedHeight})");
            Open();
            Frame();
            Settle();
            check(Visible() && dismissals == 0,
                $"Reopening a closing Material sheet cancels that dismissal (fixedHeight={fixedHeight})");
            Click(new(24, 160));
            Settle();
            check(!Visible() && dismissals == (fixedHeight ? 0 : 1) && Button("Open exit sheet").Focused,
                $"The Material sheet restores its opener after the final exit (fixedHeight={fixedHeight})");
            Click(behind);
            check(activations == 1, $"The host accepts its first click after the Material sheet exits (fixedHeight={fixedHeight})");

            reduceMotion = true;
            Click(opener);
            Click(new(24, 160));
            Click(behind);
            check(!Visible() && activations == 2,
                $"Reducing motion completes the Material sheet exit before the next host click (fixedHeight={fixedHeight})");
        }
    }

    private static void CheckSoftwareKeyboardBack(Action<bool, string> check)
    {
        const string editorLabel = "Sheet note";
        foreach (var (fixedHeight, dismissOnBack, canHideKeyboard, gesture) in new[]
        {
            (false, true, true, false), (false, false, true, false), (false, true, false, false),
            (true, true, true, false), (false, true, true, true), (true, true, true, true)
        })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            context.SetDesign(Material3Theme.Light);
            ControlFontFixture.Configure(context);
            var keyboard = new SheetKeyboard(canHideKeyboard);
            context.SetImeHandler(keyboard);
            var position = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
            var open = new UiState<bool>(true);
            var value = new UiState<string>("Keep text");
            var content = Dux.Column(new UiFlexOptions(), Material.OutlinedTextField(editorLabel, value.Binding),
                Dux.SizedBox(Material.Text("More content"), height: 320));
            using var sheet = fixedHeight
                ? Material.ModalBottomSheet("Fixed keyboard sheet", open.Binding, content)
                : Material.ModalBottomSheet("Anchored keyboard sheet", position.Binding, content, new(ReducedMotion: !gesture)
                    { DismissOnBack = dismissOnBack });
            var screen = new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 8);
                sheet.Render(ui);
            });
            Frame();
            Frame();
            var editor = Editor();
            tree.RequestAction(editor.Node.Id, editor.RuntimeId, UiAccessibilityAction.Focus, wait: false);
            Frame();
            var hadEditorFocus = Editor().Node.Focused && keyboard.Owner == editor.Node.Id;
            if (gesture)
            {
                var resting = SheetBounds();
                Frame(edge: 1);
                Frame(edge: 2);
                var previewing = SheetBounds().Width < resting.Width && Editor().Node.Focused;
                Frame();
                Frame();
                check(previewing && Editor().Node.Focused && SheetBounds() == resting &&
                    position.Value == Material3SheetValue.Expanded && open.Value && keyboard.Requests == 0,
                    "Touch cancellation restores the sheet and keeps the focused editor");

                Frame(keyboardVisible: true);
                Frame(keyboardVisible: true);
                var before = SheetBounds();
                Frame(keyboardVisible: true, edge: 1);
                Frame(keyboardVisible: true, edge: 2);
                check(SheetBounds() == before && Editor().Node.Focused && keyboard.Owner == editor.Node.Id,
                    "A back gesture aimed at the software keyboard leaves the sheet and editor in place");
                Frame(keyboardVisible: true, edge: 3);
            }
            else
                Frame(keyboardVisible: true, back: true);
            var path = $"fixed={fixedHeight}, closes={dismissOnBack}, host can hide={canHideKeyboard}, touch={gesture}";
            if (canHideKeyboard)
            {
                check(hadEditorFocus && open.Value && position.Value == Material3SheetValue.Expanded && keyboard.Requests == 1 &&
                    Editor().Node.Focused && keyboard.Owner == editor.Node.Id && value.Value == "Keep text",
                    $"First Back hides only the sheet editor's software keyboard ({path}; editor focused={hadEditorFocus}, requests={keyboard.Requests})");
                Frame(keyboardVisible: false);
                Frame(back: true);
                check((fixedHeight ? !open.Value : position.Value == (dismissOnBack
                        ? Material3SheetValue.PartiallyExpanded : Material3SheetValue.Expanded)) &&
                    keyboard.Requests == 1 && value.Value == "Keep text", $"Later Back follows the sheet's dismissal policy ({path})");
            }
            else
            {
                check(position.Value == Material3SheetValue.PartiallyExpanded && keyboard.Requests == 0 && value.Value == "Keep text",
                    "A host that declines keyboard dismissal still permits the normal sheet Back action");
            }

            UiAccessibilityElement Editor() => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == editorLabel);
            UiRect SheetBounds() => tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Dialog).Node.Bounds;
            void Frame(bool keyboardVisible = false, bool back = false, int edge = 0)
            {
                var frame = new UiFrameInfo(gesture && edge == 0 ? .5f : 1f / 60, new(640, 480), new(1, 1))
                {
                    PrefersReducedMotion = !gesture,
                    WindowInsets = new(default, keyboardVisible ? new(Bottom: 110) : default)
                };
                var pointer = edge == 0 ? new UiVector2(-100, -100) : new(edge == 1 ? 4 : 180, 200);
                var input = new UiInputState(pointer, edge is 1 or 2, false, edge == 1, edge == 3, false, false, 0, 0,
                    back ? [new(UiKey.BrowserBack, true, default)] : [], [], default, default) { IsTouchContact = edge != 0 };
                context.NewFrame(frame, input, new(0, 0, 640, 480), UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
        }
    }

    private sealed class SheetKeyboard(bool canHide) : IUiImeHandler
    {
        internal string? Owner { get; private set; }
        internal int Requests { get; private set; }
        public void SetCaretRect(UiRect caretRect, UiRect inputRect, float fontPixelHeight, float fontPixelWidth) { }
        public string? GetCompositionText() => null;
        public void SetCompositionOwner(string? inputId) => Owner = inputId;
        public void ReleaseInput(string inputId)
        {
            if (Owner == inputId)
                Owner = null;
        }
        public bool TryDismissSoftwareKeyboard(string inputId)
        {
            if (!canHide || Owner != inputId)
                return false;
            Requests++;
            return true;
        }
        public string? ConsumeCommittedText(string inputId) => null;
        public string? ConsumeRecentCommittedText() => null;
    }

    private static void CheckCapturePolicy(Action<bool, string> check)
    {
        foreach (var excluded in new[] { false, true })
        foreach (var policy in Enum.GetValues<Material3SheetSecurePolicy>())
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            context.SetDesign(Material3Theme.Light);
            ControlFontFixture.Configure(context);
            var state = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
            using var sheet = Material.ModalBottomSheet("Capture policy", state.Binding,
                Material.Button("Sheet action", static () => { }),
                new(ReducedMotion: true) { SecurePolicy = policy });
            var screen = new Screen(sheet.Render);
            var frame = new UiFrameInfo(1f / 60, new(640, 480), new(1, 1)) { IsWindowCaptureExcluded = excluded };
            var input = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
            void RenderFrame()
            {
                context.NewFrame(frame, input, new(0, 0, 640, 480), UiTextSettings.Default);
                context.Render(screen);
                using var data = context.GetDrawData();
            }

            RenderFrame();
            state.Value = Material3SheetValue.Expanded;
            var blocked = false;
            try { RenderFrame(); }
            catch (NotSupportedException ex) when (ex.Message.Contains("capture", StringComparison.Ordinal)) { blocked = true; }
            var canRender = policy == Material3SheetSecurePolicy.Inherit || excluded == (policy == Material3SheetSecurePolicy.SecureOn);
            var exposed = tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == "Sheet action");
            check(blocked == !canRender && exposed == canRender,
                $"Modal sheet enforces {policy} before exposing its content (capture excluded={excluded})");
        }
    }

    private static void CheckIndependentCapturePolicy(Action<bool, string> check)
    {
        var sheetColor = new UiColor(231, 38, 51);
        var menuColor = new UiColor(170, 49, 201);
        foreach (var (width, height, scale) in new[] { (640, 480, 1f), (4096, 2160, 1.25f) })
        foreach (var excludeSheet in new[] { true, false })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            context.SetDesign(Material3Theme.Light);
            context.SetContentScale(scale);
            ControlFontFixture.Configure(context);
            var state = new UiState<Material3SheetValue>(Material3SheetValue.Expanded);
            var menuOpen = new UiState<bool>(true);
            var probe = new CapturePaintProbe();
            using var sheet = Material.ModalBottomSheet("Independent policy", state.Binding,
                Dux.SizedBox(Dux.Column(new UiFlexOptions(), probe,
                    Material.DropdownMenu("Independent menu", Material.Text("Menu anchor"), menuOpen.Binding,
                        [new("item", "Menu item")], static _ => { }, surface: new(ContainerColor: menuColor))), height: 170),
                new(Surface: new(ContainerColor: sheetColor))
                {
                    SecurePolicy = excludeSheet ? Material3SheetSecurePolicy.SecureOn : Material3SheetSecurePolicy.SecureOff,
                    ShowScrim = false
                });
            var screen = new Screen(sheet.Render);
            var frame = new UiFrameInfo(.05f, new(width, height), new(scale, scale))
            {
                IsWindowCaptureExcluded = !excludeSheet,
                SupportsOwnedMenuPopups = true,
                SupportsOwnedPopupCapturePolicy = true,
                SupportsBitmapPopups = true
            };
            var input = new UiInputState(new(360, 330), false, false, false, false, false, false, 0, 0, [], [], default, default);
            var expected = excludeSheet ? UiOwnedPopupCapturePolicy.Exclude : UiOwnedPopupCapturePolicy.Allow;
            var paintColors = new Dictionary<UiTextureId, HashSet<UiColor>>();
            var clock = 0d;
            (HashSet<UiColor> Owner, HashSet<UiColor> Popup, UiOwnedMenuPopup[] Requests) Render()
            {
                context.NewFrame(frame, input with { EventTimeSeconds = clock += .05 }, new(0, 0, width, height), UiTextSettings.Default);
                context.Render(screen);
                using var data = context.GetDrawData();
                foreach (var texture in data.TextureUpdates)
                {
                    if (texture.Kind == UiTextureUpdateKind.Destroy)
                        paintColors.Remove(texture.TextureId);
                    if (texture.PaintGroup is { } lease)
                        paintColors[texture.TextureId] = Colors(lease.Content.DrawLists);
                }
                var native = new HashSet<UiColor>();
                foreach (var popup in data.OwnedMenuPopups)
                    if (paintColors.TryGetValue(popup.Output, out var colors))
                        native.UnionWith(colors);
                return (Colors(data.DrawLists), native, data.OwnedMenuPopups.ToArray());
            }

            HashSet<UiColor> Colors(IEnumerable<UiDrawList> lists)
            {
                var colors = new HashSet<UiColor>();
                foreach (var list in lists)
                {
                    colors.UnionWith(list.Vertices.Select(vertex => vertex.Color));
                    if (list.RectFilledPrimitives is { } rectangles)
                        colors.UnionWith(rectangles.Select(rectangle => rectangle.Color));
                    foreach (var command in list.Commands)
                    {
                        if (paintColors.TryGetValue(command.TextureId, out var captured))
                            colors.UnionWith(captured);
                        if (command.WhiteBackdropTextureId is { } white && paintColors.TryGetValue(white, out var whiteCapture))
                            colors.UnionWith(whiteCapture);
                    }
                }
                return colors;
            }

            var live = Render();
            for (var index = 0; index < 15; index++)
                live = Render();
            UiColor[] markers = [sheetColor, menuColor, CapturePaintProbe.Background, CapturePaintProbe.Foreground, probe.TooltipColor];
            var label = $"{expected} at {width}×{height}, scale {scale}";
            check(markers.All(live.Popup.Contains) && !markers.Any(live.Owner.Contains) && live.Requests.Length > 0 &&
                live.Requests.All(popup => popup.CapturePolicy == expected),
                $"Independent {label} keeps body, nested menu, tooltip and direct draw list paint out of the owner");
            check(live.Requests.Sum(popup => (long)popup.Bounds.Width * popup.Bounds.Height) < width * height * scale * scale,
                $"Independent {label} allocates a bitmap cropped to the painted region");
            state.Value = Material3SheetValue.Hidden;
            var exit = Render();
            check(exit.Requests.Length > 0 && exit.Requests.All(popup => !popup.InputEnabled && popup.CapturePolicy == expected) &&
                !markers.Any(exit.Owner.Contains) && exit.Popup.Contains(sheetColor),
                $"Independent {label} replays its closing snapshot in a matching owned surface without input");
            for (var index = 0; index < 15; index++)
                exit = Render();
            check(exit.Requests.Length == 0 && !markers.Any(exit.Owner.Contains),
                $"Independent {label} retires its native surfaces after the exit finishes");
        }
    }

    private sealed class CapturePaintProbe : UiControlWidget
    {
        internal static readonly UiColor Background = new(209, 56, 104);
        internal static readonly UiColor Foreground = new(29, 219, 106);
        internal UiColor TooltipColor { get; private set; }

        protected override UiVector2 MeasureContent(UiControlContext context) => new(40, 28);

        protected override void RenderControl(UiImmediateContext ui)
        {
            var bounds = ui.AllocateLayoutBox(new(40, 28));
            ui.GetBackgroundDrawList().AddRectFilled(new(34, 64, 27, 23), Background, ui.WhiteTextureId);
            ui.GetForegroundDrawList().AddRectFilled(new(bounds.X, bounds.Y, 12, 9), Foreground, ui.WhiteTextureId);
            TooltipColor = ui.GetStyle().TooltipBg;
            ui.SetTooltip("Tooltip in independent window");
            ui.FinishLayoutBox(bounds, new(40, 28));
        }
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}
