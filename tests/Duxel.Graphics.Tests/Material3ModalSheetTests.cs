using System.Runtime.InteropServices;
using Duxel.Core;
using Duxel.Material3;
using Duxel.Platform.Windows;

internal static class Material3ModalSheetTests
{
    internal static void Run(Action<bool, string> check)
    {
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
            Frame(stop, elapsed: .25f);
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
        Click("Behind anchored modal");
        check(state.Value == Material3SheetValue.Hidden && dismissals == 2 && behindClicks == 0,
            "A scrim click dismisses without reaching the background button");
        Click("Open anchored modal");
        state.Value = Material3SheetValue.Hidden;
        Frame();
        check(dismissals == 2 && Node("Open anchored modal").Focused,
            "Programmatic hiding restores focus without issuing a user dismissal callback");

        Click("Open anchored modal");
        var dragStart = new UiVector2(peek.Bounds.X + 72, peek.Bounds.Y + 100);
        Drag(dragStart, -176);
        check(state.Value == Material3SheetValue.Expanded, "Dragging the anchored modal upward can settle at expanded");
        Frame(key: UiKey.Escape);
        Frame();
        Drag(dragStart, 208);
        check(state.Value == Material3SheetValue.Hidden && dismissals == 3 && Node("Open anchored modal").Focused,
            "Dragging down from peek dismisses the modal and restores focus");

        var shortState = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        using var shortModal = Material.ModalBottomSheet("Short modal", shortState.Binding,
            Material.Text("Small content"), new(ReducedMotion: true));
        active = shortModal;
        Frame();
        check(Node("Short modal", UiAccessibilityRole.Dialog).Bounds.Height is > 0 and < 240,
            "Short content uses its expanded measurement rather than adding a duplicate half-height anchor");
        Frame(key: UiKey.Escape);
        Frame();
        check(shortState.Value == Material3SheetValue.Hidden, "Escape dismisses a modal with no distinct partial anchor");

        var lockedState = new UiState<Material3SheetValue>(Material3SheetValue.PartiallyExpanded);
        using var locked = Material.ModalBottomSheet("Locked modal", lockedState.Binding,
            Dux.SizedBox(Material.Text("Tall locked content"), height: 365),
            new(SkipPartiallyExpanded: true, SwipeEnabled: false, ShowDragHandle: false,
                DismissOnEscape: false, DismissOnOutside: false, ReducedMotion: true), closeLabel: "Close locked sheet");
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
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }
}
