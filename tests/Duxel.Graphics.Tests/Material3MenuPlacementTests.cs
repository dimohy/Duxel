using Duxel.Core;
using Duxel.Fluent2;
using Duxel.Material3;

internal static class Material3MenuPlacementTests
{
    private static readonly UiInputState Idle = new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);

    internal static void Run(Action<bool, string> check)
    {
        VerifyPointerMenu(check);
        VerifyExposedAnchors(check);
        VerifyExposedDismissal(check);
        VerifyScreenReaderPointerModality(check);
        VerifyExposedAnchorAvailability(check);
        VerifyExposedPopupWorkArea(check);
        VerifyFluentSelectionWorkArea(check);
        VerifyExposedIntrinsicWidth(check);
        VerifyExposedDescription(check);
        VerifyExposedMenuPixelLayout(check);
        VerifyMaterialMenuScrollState(check);
        VerifyAnimatedMenuScroll(check);
        VerifyTouchMenuScroll(check);
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        ControlFontFixture.Configure(context);
        context.SetDesign(Material3Theme.Light);
        context.SetAccessibilityTree(tree);
        var window = new UiRect(0, 0, 500, 400);
        var anchor = new UiVector2(200, 165);
        var normalSize = new UiMenuOptions(120, 84, 8);
        UiRect MeasurePopup(Material3MenuPopupOptions popup, UiVector2 origin, bool rtl = false, UiMenuOptions? metrics = null,
            UiRect? workArea = null)
        {
            var open = new UiState<bool>(true);
            using var menu = Material.DropdownMenuPopup("Measured popup", Dux.SizedBox(Material.Text("Anchor"), 80, 42),
                open.Binding, [Material.DropdownMenuItem("save", "Save")], popup, _ => { }, metrics ?? normalSize);
            Frame(new MenuScreen(menu, origin, rtl), Idle, workArea: workArea);
            return Find("Measured popup", UiAccessibilityRole.Menu).Node.Bounds;
        }
        UiRect Position(Material3MenuAnchorPosition position, bool rtl = false)
            => MeasurePopup(new(position), anchor, rtl);
        check(Position(Material3MenuAnchorPosition.Below) == new UiRect(200, 207, 120, 100) &&
            Position(Material3MenuAnchorPosition.Above) == new UiRect(200, 65, 120, 100),
            "Material popup vertical placement aligns the menu start with its anchor");
        check(Position(Material3MenuAnchorPosition.Left, rtl: true) == new UiRect(80, 165, 120, 100) &&
            Position(Material3MenuAnchorPosition.Right, rtl: true) == new UiRect(280, 165, 120, 100) &&
            Position(Material3MenuAnchorPosition.Start, rtl: true) == new UiRect(280, 165, 120, 100) &&
            Position(Material3MenuAnchorPosition.End, rtl: true) == new UiRect(80, 165, 120, 100),
            "Material menu physical placement stays fixed while logical placement mirrors in RTL");
        check(MeasurePopup(new(), new(410, 340)) == new UiRect(370, 240, 120, 100) &&
            MeasurePopup(new(), new(418, 340)) == new UiRect(372, 240, 120, 100),
            "Material popups flip above independently of horizontal alignment and respect the window-edge margin");
        foreach (var anchored in new[] { false, true })
        {
            var open = new UiState<bool>(true);
            var trigger = Dux.SizedBox(Material.Text("Anchor"), 80, 42);
            var items = new[] { Material.DropdownMenuItem("save", "Save") };
            using var menu = anchored
                ? Material.DropdownMenuPopup("Inset menu", trigger, open.Binding, items, _ => { }, normalSize)
                : Material.DropdownMenu("Inset menu", trigger, open.Binding, items, _ => { });
            var screen = new MenuScreen(menu, new(200, 358));
            var workArea = new UiRect(20, 0, 140, 400);
            var insets = new UiWindowInsets(new(0, 25, 0, 20), new(0, 0, 0, 105));

            Frame(screen, Idle, workArea: workArea);
            var before = Find("Inset menu", UiAccessibilityRole.Menu).Node.Bounds;
            Frame(screen, Idle, workArea: workArea, insets: insets);
            var obstructed = Find("Inset menu", UiAccessibilityRole.Menu).Node.Bounds;
            Frame(screen, Idle, workArea: workArea);
            var restored = Find("Inset menu", UiAccessibilityRole.Menu).Node.Bounds;

            check(open.Value && before.X == 200 && obstructed.X == before.X && before.Y - obstructed.Y == 105 &&
                obstructed.Y + obstructed.Height == 400 - 105 - 48 && restored == before,
                $"A Material menu follows live system and keyboard insets without opting into the work area (anchored={anchored})");
        }
        foreach (var kind in new[] { "standard", "popup", "exposed" })
        {
            var open = new UiState<bool>(true);
            var selection = new UiState<string?>(null);
            var options = new[] { Material.DropdownMenuItem("save", "Save") };
            UiWidget Trigger() => Dux.SizedBox(Material.Text("Anchor"), 144, 42);
            void Select(string value) => selection.Value = value;
            using var menu = kind switch
            {
                "standard" => Material.DropdownMenu("Menu padding", Trigger(), open.Binding, options, Select),
                "popup" => Material.DropdownMenuPopup("Menu padding", Trigger(), open.Binding, options, Select),
                _ => Material.ExposedDropdownMenuBox("Menu padding", selection.Binding,
                    Material.ExposedDropdownMenu([new("save", "Save")], matchAnchorWidth: false),
                    open.Binding, width: 144, outlined: true)
            };
            var screen = new MenuScreen(menu, new(200, 120), rtl: true);
            Frame(screen, Idle);
            var surface = Find("Menu padding", kind == "exposed" ? UiAccessibilityRole.ListBox : UiAccessibilityRole.Menu).Node.Bounds;
            var row = Find("Save", kind == "exposed" ? UiAccessibilityRole.Option : UiAccessibilityRole.MenuItem).Node.Bounds;
            var pointer = new UiVector2(row.X + 2, row.Y + row.Height / 2);
            Frame(screen, Idle with { MousePosition = pointer, LeftMousePressed = true, LeftMouseDown = true });
            Frame(screen, Idle with { MousePosition = pointer, LeftMouseReleased = true });
            check(surface.Width == 112 && row.X == surface.X && row.Width == surface.Width &&
                row.Y == surface.Y + 8 && row.Height == 48 && surface.Height == 64 && selection.Value == "save" && !open.Value,
                $"The default Material {kind} uses a 112-unit minimum, vertical padding, and an edge-to-edge selectable row in RTL");
            if (kind == "exposed")
            {
                open.Value = true;
                Frame(screen, Idle);
                var selected = Find("Save", UiAccessibilityRole.Option).Node;
                check(selected.Selected == true && selected.Bounds == row,
                    "A plain exposed row keeps its dimensions and accessible selection after reopening");
            }
        }
        check(MeasurePopup(new(), anchor, metrics: new UiMenuOptions(500, 364, 8)) == new UiRect(0, 10, 500, 380),
            "An oversized Material popup is centered when neither edge margin fits");
        var offset = new Material3MenuPopupOptions(OffsetX: 10, OffsetY: 7);
        check(MeasurePopup(offset, anchor) == new UiRect(210, 214, 120, 100) &&
            MeasurePopup(offset, anchor, rtl: true) == new UiRect(150, 214, 120, 100),
            "Material popup offsets mirror only the horizontal axis");
        var custom = new Material3MenuPopupOptions(OffsetX: 5).WithPlacement(box =>
            new(box.Anchor.X + 30, box.Window.Y + 30));
        check(MeasurePopup(custom, anchor, rtl: true) == new UiRect(225, 30, 120, 100),
            "Material supports custom placement with the same logical offset contract");
        var workWindow = new UiRect(100, 20, 220, 320);
        var fixedPosition = new Material3MenuPopupOptions(OffsetX: 12, OffsetY: 10)
        {
            UseWindowWorkArea = true,
            WindowPosition = new(160, 260)
        };
        check(MeasurePopup(fixedPosition, anchor, workArea: workWindow) == new UiRect(200, 240, 120, 100),
            "An explicit Material popup fits fully inside the inset work area after applying offsets");
        check(MeasurePopup(fixedPosition with { ClippingEnabled = false }, anchor, workArea: workWindow)
                == new UiRect(272, 290, 120, 100)
            && MeasurePopup(fixedPosition with { WindowPosition = new(34, 30) }, anchor, rtl: true, workArea: workWindow)
                == new UiRect(122, 60, 120, 100),
            "Unclipped placement keeps the explicit point, and RTL mirrors the offset within the same work area");
        var pastDisplay = new Material3MenuPopupOptions().WithPlacement(_ => new(480, 380));
        check(MeasurePopup(pastDisplay, anchor) == new UiRect(380, 300, 120, 100) &&
            MeasurePopup(pastDisplay with { ClippingEnabled = false }, anchor) == new UiRect(480, 380, 20, 20),
            "The default fits a custom position to the display, while overflow remains clipped at the application framebuffer");
        foreach (var allowOverflow in new[] { false, true })
        {
            var open = new UiState<bool>(true);
            var selected = "";
            using var menu = Material.DropdownMenuPopup("Work area menu", Dux.SizedBox(Material.Text("Anchor"), 80, 42),
                open.Binding, [Material.DropdownMenuItem("save", "Save outside work area")],
                fixedPosition with { ClippingEnabled = !allowOverflow }, value => selected = value, normalSize);
            var screen = new MenuScreen(menu, anchor);
            Frame(screen, Idle, workArea: workWindow);
            var visible = Find("Save outside work area", UiAccessibilityRole.MenuItem).Node.Bounds;
            var pointer = new UiVector2(365, 310);
            Frame(screen, Idle with { MousePosition = pointer, LeftMousePressed = true, LeftMouseDown = true }, workArea: workWindow);
            Frame(screen, Idle with { MousePosition = pointer, LeftMouseReleased = true }, workArea: workWindow);
            check(!open.Value && (allowOverflow ? visible.X + visible.Width > 365 && selected == "save" :
                    visible.X + visible.Width <= 320 && selected == ""),
                $"Work area clipping and pointer selection use the same visible menu bounds (allowOverflow={allowOverflow})");
        }
        try
        {
            _ = MeasurePopup(fixedPosition with { HorizontalCandidates = [0] }, anchor);
            check(false, "Material popup rejects competing exact and candidate positions");
        }
        catch (ArgumentException)
        {
            check(true, "Material popup rejects competing exact and candidate positions");
        }
        var candidates = new Material3MenuPopupOptions(OffsetX: 8, OffsetY: 4)
        {
            HorizontalCandidates = [460, 60], VerticalCandidates = [5, 240, 85]
        };
        check(MeasurePopup(candidates, anchor) == new UiRect(68, 244, 120, 100) &&
            MeasurePopup(candidates, anchor, rtl: true) == new UiRect(52, 244, 120, 100),
            "Material popup fits each candidate axis in order and mirrors the horizontal offset only");
        check(MeasurePopup(candidates with { UseWindowWorkArea = true, MaximumWidth = 96 }, anchor,
                workArea: new(100, 20, 220, 320)) == new UiRect(168, 109, 96, 100),
            "Custom candidates use the work area origin and the explicit width before laying out rows");
        var dynamicPlacement = new Material3MenuPopupOptions().WithPlacementCandidates(box => new(
            new float[] { box.Anchor.X - box.Window.X + 10 }, new float[] { box.Anchor.Y - box.Window.Y - 20 }));
        check(MeasurePopup(dynamicPlacement, anchor) == new UiRect(210, 145, 120, 100) &&
            MeasurePopup(dynamicPlacement, new(310, 240)) == new UiRect(320, 220, 120, 100),
            "A candidate provider receives the latest anchor and measured popup dimensions");
        var lastCandidate = new Material3MenuPopupOptions { HorizontalCandidates = [700, -20], VerticalCandidates = [340] };
        check(MeasurePopup(lastCandidate, anchor) == new UiRect(8, 252, 120, 100) &&
            MeasurePopup(lastCandidate with { VerticalCandidates = [] }, anchor).Y == 0,
            "Material popup clamps the last candidate and uses the area origin for an empty axis");
        check(MeasurePopup(new() { HorizontalCandidates = [250], VerticalCandidates = [340] }, anchor,
                metrics: new UiMenuOptions(500, 364, 8)) == new UiRect(0, 10, 500, 380),
            "An oversized popup is centered when the candidate axis has no room for its margins");

        var exposedPopup = new Material3MenuPopupOptions { MatchExposedAnchorWidth = true };
        var insetArea = new UiRect(0, 15, 500, 245);
        check(MeasurePopup(exposedPopup, anchor, workArea: insetArea) == new UiRect(200, 65, 80, 100),
            "A custom anchor uses exposed height and placement, and matches the whole anchor width");
        check(MeasurePopup(exposedPopup with { MatchExposedAnchorWidth = false }, anchor, rtl: true,
                workArea: insetArea) == new UiRect(160, 65, 120, 100),
            "The intrinsic exposed popup still fits the available height and aligns to the RTL anchor end");
        check(MeasurePopup(exposedPopup with { MaximumWidth = 64 }, anchor, workArea: insetArea).Width == 64
            && MeasurePopup(exposedPopup, anchor, workArea: new(220, 15, 48, 245)).Width == 48,
            "The exposed popup honors both the explicit width cap and the usable window width");

        var exposedOpen = new UiState<bool>(true);
        var value = new UiState<string?>(null);
        using (var exposed = Material.ExposedDropdownMenuBox("Pick a file", value.Binding,
            Material.ExposedDropdownMenu([new("all", "All files")]), expanded: exposedOpen.Binding, width: 140))
        {
            Frame(new MenuScreen(exposed, new(100, 125)), Idle, height: 260);
            var field = Find("Pick a file", UiAccessibilityRole.ComboBox).Node.Bounds;
            var list = Find("Pick a file", UiAccessibilityRole.ListBox).Node.Bounds;
            check(list.Y == field.Y + field.Height && list.Y + list.Height > 260 - 48,
                "Exposed menus can attach to the text field inside the vertical fallback margin");
        }

        foreach (var outsideDismisses in new[] { true, false })
        {
            var open = new UiState<bool>(true);
            var selected = new UiState<string>("");
            var popup = new Material3MenuPopupOptions(Material3MenuAnchorPosition.End, OffsetX: 10, OffsetY: 7,
                DismissOnOutsidePress: outsideDismisses, DismissOnEscape: !outsideDismisses) { DismissOnBack = outsideDismisses };
            using var menu = Material.DropdownMenuPopup("Positioned menu",
                Material.Button("Anchor", () => open.Value = !open.Value), open.Binding, ["Save"], popup, selected.Binding);
            var screen = new MenuScreen(menu, new(120, 160));
            Frame(screen, Idle);
            var anchorBounds = Find("Anchor", UiAccessibilityRole.Button).Node.Bounds;
            var menuBounds = Find("Positioned menu", UiAccessibilityRole.Menu).Node.Bounds;
            check(menuBounds.X == anchorBounds.X + anchorBounds.Width + 10 && menuBounds.Y == anchorBounds.Y + 7,
                $"A configured Material popup uses the anchor's End placement (outsideDismisses={outsideDismisses})");
            Frame(screen, Idle with { MousePosition = new(12, 12), LeftMousePressed = true, LeftMouseDown = true });
            check(open.Value != outsideDismisses && selected.Value == string.Empty,
                $"Material menu outside dismissal follows its own option (outsideDismisses={outsideDismisses})");
            open.Value = true;
            Frame(screen, Idle);
            Frame(screen, Idle, inactive: true);
            check(open.Value != outsideDismisses && selected.Value == string.Empty,
                $"Material menu window deactivation follows its outside dismissal option (outsideDismisses={outsideDismisses})");
            open.Value = true;
            Frame(screen, Idle);
            Frame(screen, Idle with { KeyEvents = [new(UiKey.Escape, true, KeyModifiers.None)] });
            check(open.Value == outsideDismisses && selected.Value == string.Empty,
                $"Material menu Escape dismissal follows its own option (outsideDismisses={outsideDismisses})");
            open.Value = true;
            Frame(screen, Idle);
            Frame(screen, Idle with { KeyEvents = [new(UiKey.Backspace, true, KeyModifiers.None)] });
            check(open.Value, "Backspace is not a Material popup Back command");
            Frame(screen, Idle with { KeyEvents = [new(UiKey.BrowserBack, true, KeyModifiers.None)] });
            check(open.Value != outsideDismisses && selected.Value == string.Empty,
                $"Material menu Back dismissal follows its own option (backDismisses={outsideDismisses})");
            open.Value = true;
            Frame(screen, Idle);
            var option = Find("Save", UiAccessibilityRole.MenuItem);
            var result = tree.RequestAction(option.Node.Id, option.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
            Frame(screen, Idle);
            check(result == UiAccessibilityResult.Success && selected.Value == "Save" && !open.Value,
                $"Selecting an item still closes the Material menu (outsideDismisses={outsideDismisses})");
        }

        foreach (var kind in new[] { "Material", "Material popup", "Fluent" })
        {
            context.SetDesign(kind == "Fluent" ? Fluent2Theme.Light : Material3Theme.Light);
            var open = new UiState<bool>(true);
            var selected = "";
            var requests = 0;
            var accept = false;
            void Dismiss()
            {
                requests++;
                if (accept)
                    open.Value = false;
            }
            var popup = new Material3MenuPopupOptions { UseWindowWorkArea = true, OnDismissRequest = Dismiss };
            UiWidget Anchor() => Material.Button("Controlled anchor", () => open.Value = !open.Value);
            void Select(string value) => selected = value;
            var items = Enumerable.Range(1, 10).Select(i => Material.DropdownMenuItem($"row{i}", $"Command {i}")).ToArray();
            using var menu = kind switch
            {
                "Material" => Material.DropdownMenu("Controlled", Anchor(), open.Binding, items, Select, popup),
                "Material popup" => Material.DropdownMenuPopup("Controlled", Anchor(), open.Binding, items, popup, Select),
                _ => Fluent.Menu("Controlled", Fluent.Button("Controlled anchor", () => open.Value = !open.Value), open.Binding, items, Select,
                    onDismissRequest: Dismiss, useWindowWorkArea: true,
                    options: UiFluentMenuPresentation.DefaultOptions with { DismissOnBack = true })
            };
            var screen = new MenuScreen(menu, new(150, 90));
            var work = new UiRect(100, 20, 220, 320);
            var insets = new UiWindowInsets(new(0, 20, 0, 0), new(0, 0, 0, 90));
            Frame(screen, Idle, workArea: work, insets: insets);
            var visible = Find("Controlled", UiAccessibilityRole.Menu).Node.Bounds;
            check(visible.X >= 100 && visible.X + visible.Width <= 320 &&
                visible.Y >= 20 && visible.Y + visible.Height <= 310,
                $"The controlled {kind} menu constrains its viewport to the work area and insets ({visible})");
            Frame(screen, Idle with { MousePosition = new(10, 10), LeftMouseDown = true, LeftMousePressed = true });
            check(open.Value && requests == 1 && selected.Length == 0,
                $"An outside request leaves the {kind} menu open if its caller keeps the open binding");
            check(Find("Command 1", UiAccessibilityRole.MenuItem).Node.Focused,
                $"Rejecting an outside request preserves option focus in the {kind} menu");
            Frame(screen, Idle with { KeyEvents = [new(UiKey.LeftArrow, true, KeyModifiers.Alt)] });
            check(open.Value && requests == 2, $"The controlled {kind} menu can reject a Back request");
            accept = true;
            Frame(screen, Idle with { KeyEvents = [new(UiKey.Escape, true, KeyModifiers.None)] });
            check(!open.Value && requests == 3 && selected.Length == 0,
                $"The {kind} menu caller can accept an Escape dismissal");
            open.Value = true;
            Frame(screen, Idle);
            open.Value = false;
            Frame(screen, Idle);
            open.Value = true;
            Frame(screen, Idle);
            var item = Find("Command 1", UiAccessibilityRole.MenuItem);
            var action = tree.RequestAction(item.Node.Id, item.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
            Frame(screen, Idle);
            check(action == UiAccessibilityResult.Success && selected == "row1" && !open.Value && requests == 3,
                $"External closure and command selection in the {kind} menu do not issue a dismissal request");
            accept = false;
            open.Value = true;
            Frame(screen, Idle);
            Frame(screen, Idle, inactive: true);
            Frame(screen, Idle, inactive: true);
            check(open.Value && requests == 4 && selected == "row1",
                $"The {kind} caller can reject one dismissal request per window deactivation");
            Frame(screen, Idle);
            accept = true;
            Frame(screen, Idle, inactive: true);
            Frame(screen, Idle);
            check(!open.Value && requests == 5 && selected == "row1" &&
                !tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == "Controlled" && item.Node.Role == UiAccessibilityRole.Menu),
                $"An accepted window deactivation closes the {kind} menu without selecting or reopening it");
        }

        void Frame(UiScreen screen, UiInputState input, float height = 400, UiRect? workArea = null, UiWindowInsets insets = default,
            bool inactive = false)
        {
            context.NewFrame(new UiFrameInfo(1f / 60, new(window.Width, height), new(1, 1))
            { PrefersReducedMotion = true, PopupWorkArea = workArea, WindowInsets = insets, IsWindowInactive = inactive },
                input, new(0, 0, window.Width, height), UiTextSettings.Default);
            context.Render(screen);
            using var drawing = context.GetDrawData();
        }

        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Role == role && item.Node.Name == name);
    }

    private static void VerifyPointerMenu(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        ControlFontFixture.Configure(context);
        context.SetDesign(Material3Theme.Light);
        context.SetAccessibilityTree(tree);
        var open = new UiState<bool>(false);
        var text = new UiState<string>("");
        var selected = "";
        var embeddedInvocations = 0;
        using var editor = Material.OutlinedTextField("Draft", text.Binding, width: 200);
        using var menu = Material.DropdownMenuPopup("Pointer commands",
            Material.Button("Show commands", () => open.Value = !open.Value), open.Binding,
            [UiMenuOption.Embedded("preview", "Preview options", Material.Button("Refresh preview", () => embeddedInvocations++)),
                Material.DropdownMenuItem("save", "Save")],
            new Material3MenuPopupOptions(DismissOnOutsidePress: false, Focusable: false),
            value => selected = value);
        var screen = new PointerMenuScreen(editor, menu);
        void Frame(UiInputState input)
        {
            var size = new UiVector2(520, 400);
            context.NewFrame(new UiFrameInfo(1f / 60, size, new(1, 1)) { PrefersReducedMotion = true },
                input, new(0, 0, size.X, size.Y), UiTextSettings.Default);
            context.Render(screen);
            using var drawing = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Role == role && item.Node.Name == name);
        void Type(char letter) => Frame(Idle with { CharEvents = [new(letter)] });
        void Click(UiAccessibilityNode node)
        {
            var point = new UiVector2(node.Bounds.X + node.Bounds.Width / 2, node.Bounds.Y + node.Bounds.Height / 2);
            Frame(Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
            Frame(Idle with { MousePosition = point, LeftMouseReleased = true });
        }
        Frame(Idle);
        var draft = Find("Draft", UiAccessibilityRole.Edit);
        var focused = tree.RequestAction(draft.Node.Id, draft.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        Frame(Idle);
        Type('A');
        open.Value = true;
        Frame(Idle);
        Type('B');
        var save = Find("Save", UiAccessibilityRole.MenuItem);
        var refresh = Find("Refresh preview", UiAccessibilityRole.Button);
        check(focused == UiAccessibilityResult.Success && text.Value == "AB" && Find("Draft", UiAccessibilityRole.Edit).Node.Focused &&
            !save.Node.Focusable && !refresh.Node.Focusable,
            "A pointer-only Material menu preserves the active editor and removes menu controls from keyboard focus");
        var refused = tree.RequestAction(save.Node.Id, save.RuntimeId, UiAccessibilityAction.Focus, wait: false);
        check(refused == UiAccessibilityResult.InvalidArgument, "Accessibility cannot move keyboard focus into a pointer-only menu");
        var ime = new SingleLineImeTests.Handler { Preedit = "한" };
        context.SetImeHandler(ime);
        Frame(Idle);
        var originalOwner = ime.Owner;
        Click(refresh.Node);
        check(embeddedInvocations == 1 && open.Value && text.Value == "AB" && Find("Draft", UiAccessibilityRole.Edit).Node.Focused,
            "An embedded button in a pointer-only menu receives press and release without changing the editor focus");
        var compositionOwnerPreserved = originalOwner is not null && ime.Owner == originalOwner;
        ime.Preedit = null;
        ime.Pending = "한";
        Frame(Idle);
        check(compositionOwnerPreserved && ime.Pending is null && text.Value == "AB한",
            "A composition active during a pointer-only menu click still commits to the original editor");
        Click(save.Node);
        ime.Pending = "D";
        Frame(Idle);
        check(selected == "save" && !open.Value && ime.Owner == originalOwner && text.Value == "AB한D" &&
            Find("Draft", UiAccessibilityRole.Edit).Node.Focused,
            "Pointer selection closes the menu without interrupting subsequent text input");
        open.Value = true;
        Frame(Idle);
        Frame(Idle with { KeyEvents = [new(UiKey.Escape, true, KeyModifiers.None)] });
        check(open.Value, "Escape does not dismiss a menu that does not receive keyboard focus");
        save = Find("Save", UiAccessibilityRole.MenuItem);
        selected = "";
        var invoked = tree.RequestAction(save.Node.Id, save.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame(Idle);
        check(invoked == UiAccessibilityResult.Success && selected == "save" && !open.Value,
            "Accessibility can invoke an enabled item without moving keyboard focus into its menu");
    }

    private static void VerifyExposedAnchors(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        ControlFontFixture.Configure(context);
        context.SetDesign(Material3Theme.Light);
        context.SetAccessibilityTree(tree);
        var open = new UiState<bool>(false);
        var text = new UiState<string>("");
        var selected = new UiState<string?>(null);
        var items = Material.ExposedDropdownMenu([new("alpha", "Alpha"), new("beta", "Beta")]);
        using var editable = Material.ExposedDropdownMenuBox("Filter", text.Binding, selected.Binding, items, open.Binding);
        using var readOnly = Material.ExposedDropdownMenuBox("Destination", selected.Binding, items, open.Binding);
        var screen = new MenuScreen(editable, new(48, 48));
        var screenReader = false;
        void Frame(UiInputState input, UiWindowInsets windowInsets = default)
        {
            var size = new UiVector2(520, 400);
            context.NewFrame(new UiFrameInfo(1f / 60, size, new(1, 1))
            { PrefersReducedMotion = true, WindowInsets = windowInsets, ScreenReaderEnabled = screenReader },
                input, new(0, 0, size.X, size.Y), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(item =>
            item.Node.Role == role && item.Node.Name == name);
        static UiVector2 Center(UiAccessibilityNode node) => new(node.Bounds.X + node.Bounds.Width / 2, node.Bounds.Y + node.Bounds.Height / 2);
        void Press(UiVector2 point) => Frame(Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
        void Release(UiVector2 point) => Frame(Idle with { MousePosition = point, LeftMouseReleased = true });
        void Key(UiKey key) => Frame(Idle with { KeyEvents = [new(key, true, KeyModifiers.None)] });
        void EnterReleased() => Frame(Idle with { KeyEvents = [new(UiKey.Enter, false, KeyModifiers.None)] });
        Frame(Idle);
        var editor = Center(Find("Filter", UiAccessibilityRole.Edit).Node);
        var arrow = Center(Find("Show options", UiAccessibilityRole.Button).Node);
        Press(editor);
        check(!open.Value, "Material editable primary anchor waits for pointer release");
        Frame(Idle with { MousePosition = new(editor.X - 20, editor.Y), LeftMouseDown = true });
        Release(editor);
        check(!open.Value, "Dragging inside the Material editor does not toggle the exposed list");
        Press(editor);
        Release(new(editor.X - 20, editor.Y));
        check(!open.Value, "The Material editor cancels a tap when a fast drag only reports the final release position");
        Press(editor);
        Release(editor);
        check(open.Value && Find("Filter", UiAccessibilityRole.Edit).Node.Focused, "An editable primary anchor opens the list and keeps editor focus");
        Press(editor);
        Release(editor);
        check(!open.Value && Find("Filter", UiAccessibilityRole.Edit).Node.Focused, "A second primary click closes the list and keeps editor focus");
        EnterReleased();
        check(!open.Value, "An unpaired Enter release does not open an editable exposed list");
        Key(UiKey.Enter);
        Frame(Idle with { KeyEvents = [new(UiKey.Enter, true, KeyModifiers.None) { IsRepeat = true }] });
        check(!open.Value, "Pressing and holding Enter keeps the editable exposed list closed until release");
        EnterReleased();
        check(open.Value && selected.Value is null && Find("Filter", UiAccessibilityRole.Edit).Node.Focused,
            "Enter on the primary editable anchor opens without selecting a value");
        Key(UiKey.Enter);
        check(open.Value, "Pressing Enter keeps the editable exposed list open until release");
        EnterReleased();
        check(!open.Value && selected.Value is null && Find("Filter", UiAccessibilityRole.Edit).Node.Focused,
            "Enter from the editor closes the open list without selecting a value");
        var composingEnter = new SingleLineImeTests.Handler { Preedit = "한" };
        context.SetImeHandler(composingEnter);
        Frame(Idle);
        Key(UiKey.Enter);
        composingEnter.Preedit = null;
        EnterReleased();
        check(!open.Value, "Releasing the Enter that finished composition leaves the exposed list closed");
        context.SetImeHandler(null);
        Press(arrow);
        Release(arrow);
        Frame(Idle with { CharEvents = [new('A')] });
        check(open.Value && text.Value == "A" && Find("Filter", UiAccessibilityRole.Edit).Node.Focused,
            "The secondary pointer anchor opens without taking focus from the editable field");
        Key(UiKey.DownArrow);
        check(open.Value && !Find("Filter", UiAccessibilityRole.Edit).Node.Focused &&
            tree.CaptureSnapshot().Elements.Any(item => item.Node.Role == UiAccessibilityRole.Option && item.Node.Focused),
            "Navigating the exposed menu with an arrow key moves focus to a visible option");
        Key(UiKey.Escape);
        check(!open.Value && Find("Filter", UiAccessibilityRole.Edit).Node.Focused, "Escape returns focus to the editable field");
        Press(editor);
        Release(editor);
        Key(UiKey.Tab);
        check(open.Value && !Find("Filter", UiAccessibilityRole.Edit).Node.Focused &&
            tree.CaptureSnapshot().Elements.Any(item => item.Node.Role == UiAccessibilityRole.Option && item.Node.Focused),
            "Tab from an editable anchor enters the open option list");
        Key(UiKey.Tab);
        check(!open.Value, "A subsequent Tab leaves the option list");
        screenReader = true;
        Press(editor);
        Release(editor);
        check(open.Value && Find("Filter", UiAccessibilityRole.Edit).Node.Focused,
            "With a screen reader, the primary pointer anchor still keeps the editor focused");
        Press(arrow);
        Release(arrow);
        Press(arrow);
        Release(arrow);
        check(open.Value && !Find("Filter", UiAccessibilityRole.Edit).Node.Focused &&
            tree.CaptureSnapshot().Elements.Any(item => item.Node.Role == UiAccessibilityRole.Option && item.Node.Focused),
            "With a screen reader, the secondary pointer anchor focuses an option");
        if (open.Value)
            Key(UiKey.Escape);
        screenReader = false;
        var button = Find("Show options", UiAccessibilityRole.Button);
        var invoked = tree.RequestAction(button.Node.Id, button.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame(Idle);
        check(invoked == UiAccessibilityResult.Success && open.Value && !Find("Filter", UiAccessibilityRole.Edit).Node.Focused &&
            tree.CaptureSnapshot().Elements.Any(item => item.Node.Role == UiAccessibilityRole.Option && item.Node.Focused),
            "Invoking the secondary anchor through accessibility moves focus directly to a list option");
        Key(UiKey.Enter);
        check(!open.Value && selected.Value == "alpha" && text.Value == "Alpha" && Find("Filter", UiAccessibilityRole.Edit).Node.Focused,
            "Choosing an option from the keyboard writes both bindings and returns focus to the editor");
        var committedEditor = Find("Filter", UiAccessibilityRole.Edit).Node;
        check(committedEditor.TextLayout is { } committedLayout && committedLayout.Content.Text == "Alpha"
            && committedLayout.GetCharacterExtents(4).Width > 0,
            "Keyboard selection publishes new text with geometry for the complete label in the commit frame");
        tree.RequestAction(button.Node.Id, button.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame(Idle);
        var beta = Find("Beta", UiAccessibilityRole.Option);
        var picked = tree.RequestAction(beta.Node.Id, beta.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Frame(Idle);
        check(picked == UiAccessibilityResult.Success && !open.Value && selected.Value == "beta" && text.Value == "Beta" &&
            Find("Filter", UiAccessibilityRole.Edit).Node.Focused,
            "Selecting a Material dropdown option through accessibility returns focus to the editor");
        var ime = new SingleLineImeTests.Handler { Preedit = "한" };
        context.SetImeHandler(ime);
        Frame(Idle);
        var owner = ime.Owner;
        Press(arrow);
        var heldWithComposition = owner is not null && ime.Owner == owner;
        Release(arrow);
        Frame(Idle, new(default, new(0, 0, 0, 220)));
        var keyboardList = Find("Filter", UiAccessibilityRole.ListBox).Node;
        check(open.Value && keyboardList.Bounds.Y + keyboardList.Bounds.Height <= 180 && ime.Owner == owner &&
            Find("Filter", UiAccessibilityRole.Edit).Node.Focused,
            "The editable exposed menu respects a new keyboard inset without moving composition focus");
        ime.Preedit = null;
        ime.Pending = "한";
        Frame(Idle);
        check(heldWithComposition && open.Value && ime.Owner == owner && ime.Pending is null && text.Value.Contains('한'),
            "The Material secondary pointer anchor preserves the editor's IME owner from press through release");
        open.Value = false;
        Frame(Idle);
        screen = new MenuScreen(readOnly, new(48, 48));
        Frame(Idle);
        var readonlyField = Center(Find("Destination", UiAccessibilityRole.ComboBox).Node);
        Press(readonlyField);
        Release(readonlyField);
        check(open.Value && Find("Beta", UiAccessibilityRole.Option).Node.Focused,
            "A read-only primary anchor moves keyboard focus into the exposed list");
        var alpha = Find("Alpha", UiAccessibilityRole.Option);
        var pickedReadOnly = tree.RequestAction(alpha.Node.Id, alpha.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Frame(Idle);
        check(pickedReadOnly == UiAccessibilityResult.Success && selected.Value == "alpha" && !open.Value
            && Find("Alpha", UiAccessibilityRole.Option).Node.Offscreen
            && Find("Destination", UiAccessibilityRole.ComboBox).Node.Focused,
            "Accessibility selection closes the bound read-only exposed list and returns focus to its field");
    }

    private static void VerifyExposedDismissal(Action<bool, string> check)
    {
        const string name = "Controlled field";
        foreach (var editable in new[] { false, true })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            ControlFontFixture.Configure(context);
            context.SetDesign(Material3Theme.Light);
            context.SetAccessibilityTree(tree);
            var open = new UiState<bool>(false);
            var text = new UiState<string>("");
            var selected = new UiState<string?>(null);
            var requests = 0;
            var accept = false;
            var menu = Material.ExposedDropdownMenu([new("alpha", "Alpha"), new("beta", "Beta")])
                .WithDismissRequest(() =>
                {
                    requests++;
                    if (accept)
                        open.Value = false;
                });
            using var widget = editable
                ? Material.ExposedDropdownMenuBox(name, text.Binding, selected.Binding, menu, open.Binding)
                : Material.ExposedDropdownMenuBox(name, selected.Binding, menu, open.Binding);
            var screen = new MenuScreen(widget, new(48, 48));
            var enter = Idle with { KeyEvents = [new(UiKey.Enter, true, KeyModifiers.None)] };
            var escape = Idle with { KeyEvents = [new(UiKey.Escape, true, KeyModifiers.None)] };
            var outside = Idle with { MousePosition = new(10, 10), LeftMousePressed = true, LeftMouseDown = true };
            var type = editable ? "editable" : "read-only";
            Frame(Idle);
            Invoke("Show options", UiAccessibilityRole.Button, UiAccessibilityAction.Invoke);
            check(open.Value && OptionFocused(), $"The {type} controlled field focuses an option on opening");
            Frame(outside);
            check(open.Value && requests == 1 && OptionFocused(), $"An outside request can be rejected without dropping {type} option focus");
            Frame(escape);
            check(open.Value && requests == 2 && OptionFocused(), $"A rejected Escape preserves {type} option focus");
            Invoke(name, UiAccessibilityRole.ComboBox, UiAccessibilityAction.Collapse);
            check(open.Value && requests == 3 && OptionFocused(), $"A rejected accessibility Collapse preserves {type} option focus");
            Frame(Idle with { KeyEvents = [new(UiKey.UpArrow, true, KeyModifiers.Alt)] });
            check(open.Value && requests == 4 && OptionFocused(), $"A rejected Alt+Up preserves {type} option focus");
            accept = true;
            Frame(escape);
            check(!open.Value && requests == 5 && FieldFocused() && selected.Value is null,
                $"Accepting Escape dismisses the {type} menu and returns focus to the field");
            Invoke("Show options", UiAccessibilityRole.Button, UiAccessibilityAction.Invoke);
            Frame(enter);
            check(!open.Value && selected.Value == "alpha" && requests == 5, $"Selecting an option skips the {type} dismissal callback");
            open.Value = true;
            Frame(Idle);
            open.Value = false;
            Frame(Idle);
            check(requests == 5 && !OptionFocused(), $"Closing the {type} binding directly skips the dismissal callback");
            if (editable)
            {
                accept = false;
                Invoke(name, UiAccessibilityRole.ComboBox, UiAccessibilityAction.Focus);
                Frame(enter);
                Frame(Idle with { KeyEvents = [new(UiKey.Enter, false, KeyModifiers.None)] });
                var ime = new SingleLineImeTests.Handler { Preedit = "한" };
                context.SetImeHandler(ime);
                Frame(Idle);
                var owner = ime.Owner;
                Frame(outside);
                check(owner is not null && ime.Owner == owner, "A rejected outside request preserves the editor's IME session");
                ime.Preedit = null;
                ime.Pending = "한";
                Frame(Idle);
                check(open.Value && requests == 6 && FieldFocused() && ime.Pending is null && text.Value.Contains('한'),
                    "Rejecting an outside request while editing lets the active IME commit its text");
            }

            void Frame(UiInputState input)
            {
                context.NewFrame(new UiFrameInfo(1f / 60, new(520, 400), new(1, 1)) { PrefersReducedMotion = true },
                    input, new(0, 0, 520, 400), UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
            bool FieldFocused() => tree.CaptureSnapshot().Elements.Any(item => item.Node.Name == name &&
                item.Node.Role == (editable ? UiAccessibilityRole.Edit : UiAccessibilityRole.ComboBox) && item.Node.Focused);
            bool OptionFocused() => tree.CaptureSnapshot().Elements.Any(item => item.Node.Role == UiAccessibilityRole.Option && item.Node.Focused);
            void Invoke(string label, UiAccessibilityRole role, UiAccessibilityAction action)
            {
                var element = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == label && item.Node.Role == role);
                tree.RequestAction(element.Node.Id, element.RuntimeId, action, wait: false);
                Frame(Idle);
            }
        }
    }

    private static void VerifyScreenReaderPointerModality(Action<bool, string> check)
    {
        foreach (var kind in new[] { "Read-only", "Editable", "Custom" })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            ControlFontFixture.Configure(context);
            context.SetDesign(Material3Theme.Light);
            context.SetAccessibilityTree(tree);
            var opened = new UiState<bool>(false);
            var selected = new UiState<string?>(null);
            var text = new UiState<string>(string.Empty);
            var outsideClicks = 0;
            var dismissals = 0;
            var accept = false;
            var menu = Material.ExposedDropdownMenu([new("one", "First option")]).WithDismissRequest(() =>
            {
                dismissals++;
                if (accept)
                    opened.Value = false;
            });
            using var outside = Material.Button("Background action", () => outsideClicks++);
            using var field = kind switch
            {
                "Editable" => Material.ExposedDropdownMenuBox(kind, text.Binding, selected.Binding, menu, opened.Binding),
                "Custom" => Material.ExposedDropdownMenuBox(kind, Material.Button("Custom anchor", () => opened.Value = !opened.Value),
                    opened.Binding, selected.Binding, menu),
                _ => Material.ExposedDropdownMenuBox(kind, selected.Binding, menu, opened.Binding)
            };
            var screen = new MenuScreen(field, new(48, 112), measure: ui =>
            {
                ui.SetCursorScreenPos(new(20, 18));
                outside.Render(ui);
                ui.SetCursorScreenPos(new(48, 112));
            });
            Frame(Idle, true);
            opened.Value = true;
            Frame(Idle, true);
            Click("Background action", true);
            check(opened.Value && dismissals == 1 && outsideClicks == 0,
                $"A screen reader's {kind} menu consumes the outside press when the app keeps the popup open");
            accept = true;
            Click("Background action", true);
            check(!opened.Value && dismissals == 2 && outsideClicks == 0,
                $"A screen reader's {kind} menu consumes the click that dismisses it");
            Click("Background action", true);
            check(outsideClicks == 1, $"A subsequent click reaches the background after dismissing the {kind} menu");
            opened.Value = true;
            Frame(Idle, true);
            Click("First option", true);
            check(!opened.Value && selected.Value == "one" && dismissals == 2,
                $"A screen reader's {kind} menu still accepts a click on an option");
            opened.Value = true;
            Frame(Idle, true);
            Click("Background action", false);
            check(!opened.Value && dismissals == 3 && outsideClicks == 2,
                $"The {kind} menu stops consuming outside clicks when the screen reader is turned off");

            void Click(string label, bool reader)
            {
                var node = tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == label && !item.Node.Offscreen).Node;
                var point = new UiVector2(node.Bounds.X + node.Bounds.Width / 2, node.Bounds.Y + node.Bounds.Height / 2);
                Frame(Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true }, reader);
                Frame(Idle with { MousePosition = point, LeftMouseReleased = true }, reader);
            }

            void Frame(UiInputState input, bool reader)
            {
                context.NewFrame(new UiFrameInfo(1f / 60, new(520, 420), new(1, 1))
                    { PrefersReducedMotion = true, ScreenReaderEnabled = reader }, input, new(0, 0, 520, 420), UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
        }
    }

    private static void VerifyFluentSelectionWorkArea(Action<bool, string> check)
    {
        foreach (var kind in new[] { "Dropdown", "Combobox", "Select" })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            ControlFontFixture.Configure(context);
            context.SetDesign(Fluent2Theme.Light);
            context.SetAccessibilityTree(tree);
            var selected = new UiState<string?>(null);
            var text = new UiState<string>(string.Empty);
            UiSelectOption[] choices = [new("one", "First option"), new("two", "Second option"), new("three", "Third option")];
            var field = new UiDropdownOptions(Width: 180, ExpandLabel: "Expand choices");
            using UiWidget widget = kind switch
            {
                "Dropdown" => Fluent.Dropdown(kind, selected.Binding, choices, field),
                "Combobox" => Fluent.Combobox(kind, text.Binding, selected.Binding, choices, new(Field: field)),
                _ => Fluent.Select(kind, selected.Binding, choices, new(Width: 180, ExpandLabel: "Expand choices"))
            };
            var screen = new MenuScreen(widget, new(72, 140));
            var insets = new UiWindowInsets(default, new(0, 0, 0, 220));
            var workArea = new UiRect(100, 24, 150, 300);
            Frame(Idle, null, default);
            var arrow = Find("Expand choices", UiAccessibilityRole.Button).Node;
            var arrowPoint = new UiVector2(arrow.Bounds.X + arrow.Bounds.Width / 2, arrow.Bounds.Y + arrow.Bounds.Height / 2);
            Frame(Idle with { MousePosition = arrowPoint, LeftMousePressed = true, LeftMouseDown = true }, null, default);
            Frame(Idle with { MousePosition = arrowPoint, LeftMouseReleased = true }, null, default);
            var original = Find(kind, UiAccessibilityRole.ListBox).Node.Bounds;
            Frame(Idle, workArea, insets);
            var clamped = Find(kind, UiAccessibilityRole.ListBox).Node.Bounds;
            check(original.Y >= 164 && clamped.X >= workArea.X && clamped.X + clamped.Width <= workArea.X + workArea.Width &&
                clamped.Y >= workArea.Y && clamped.Y + clamped.Height <= 140,
                $"A Fluent {kind} moves above its field and fits the intersection of the work area and keyboard inset, {original} -> {clamped}");
            if (kind == "Combobox")
                check(Find(kind, UiAccessibilityRole.Edit).Node.Focused, "Resizing a Fluent combobox popup keeps the editor focused");
            Frame(Idle, null, default);
            check(Find(kind, UiAccessibilityRole.ListBox).Node.Bounds == original, $"A Fluent {kind} returns to its original position once space returns");

            UiAccessibilityElement Find(string label, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements.Single(item =>
                item.Node.Name == label && item.Node.Role == role && !item.Node.Offscreen);

            void Frame(UiInputState input, UiRect? work, UiWindowInsets insets)
            {
                context.NewFrame(new UiFrameInfo(1f / 60, new(480, 420), new(1, 1))
                    { PrefersReducedMotion = true, PopupWorkArea = work, WindowInsets = insets }, input, new(0, 0, 480, 420), UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
        }
    }

    private static void VerifyExposedAnchorAvailability(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        ControlFontFixture.Configure(context);
        context.SetDesign(Material3Theme.Light);
        context.SetAccessibilityTree(tree);
        var open = new UiState<bool>(false);
        var primary = new UiState<bool>(true);
        var secondary = new UiState<bool>(true);
        var text = new UiState<string>("");
        var selected = new UiState<string?>(null);
        var anchorOptions = new Material3ExposedMenuAnchors(PrimaryEnabledState: primary.Binding, SecondaryEnabledState: secondary.Binding);
        var items = Material.ExposedDropdownMenu([new("available", "Available"), new("blocked", "Unavailable", false)]);
        var disabledItems = Material.ExposedDropdownMenu([new("blocked", "Unavailable", false), new("expired", "Expired", false)]);
        using var editable = Material.ExposedDropdownMenuBox("Filters", text.Binding, selected.Binding, items,
            open.Binding, anchors: anchorOptions);
        using var readOnly = Material.ExposedDropdownMenuBox("Presets", selected.Binding, disabledItems,
            open.Binding, anchors: anchorOptions);
        var screen = new MenuScreen(editable, new(48, 48));

        void Frame(UiInputState input)
        {
            var size = new UiVector2(520, 420);
            context.NewFrame(new UiFrameInfo(1f / 60, size, new(1, 1)) { PrefersReducedMotion = true },
                input, new(0, 0, size.X, size.Y), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) =>
            tree.CaptureSnapshot().Elements.Single(item => item.Node.Role == role && item.Node.Name == name);
        bool HasArrow() => tree.CaptureSnapshot().Elements.Any(item => item.Node.Role == UiAccessibilityRole.Button && item.Node.Name == "Show options");
        static UiVector2 Center(UiAccessibilityNode node) => new(node.Bounds.X + node.Bounds.Width / 2, node.Bounds.Y + node.Bounds.Height / 2);
        void Click(UiVector2 point)
        {
            Frame(Idle with { MousePosition = point, LeftMousePressed = true, LeftMouseDown = true });
            Frame(Idle with { MousePosition = point, LeftMouseReleased = true });
        }
        void Key(UiKey key) => Frame(Idle with { KeyEvents = [new(key, true, KeyModifiers.None)] });

        Frame(Idle);
        var editor = Center(Find("Filters", UiAccessibilityRole.Edit).Node);
        var arrow = Center(Find("Show options", UiAccessibilityRole.Button).Node);
        secondary.Value = false;
        Frame(Idle);
        Click(arrow);
        check(!open.Value && !HasArrow(), "Disabling the secondary anchor hides its menu action and ignores a click");
        Click(editor);
        check(open.Value && Find("Filters", UiAccessibilityRole.Edit).Node.Focused,
            "Disabling the secondary anchor leaves the primary field and the editor usable");
        Key(UiKey.Escape);

        primary.Value = false;
        secondary.Value = true;
        Frame(Idle);
        Click(editor);
        Frame(Idle with { CharEvents = [new('A')] });
        Key(UiKey.DownArrow);
        Key(UiKey.Enter);
        var group = Find("Filters", UiAccessibilityRole.Group);
        check(!open.Value && text.Value == "A" && selected.Value is null && !group.Node.SupportsExpand &&
            group.Node.ControlledElementId is null && Find("Filters", UiAccessibilityRole.Edit).Node.Focused,
            "A disabled primary anchor preserves editing and hides expansion, without opening or selecting through the editor");
        Click(arrow);
        var unavailable = Find("Unavailable", UiAccessibilityRole.Option);
        check(open.Value && HasArrow() && !unavailable.Node.Enabled && !unavailable.Node.Offscreen,
            "The enabled secondary anchor opens a list that still shows unavailable entries");
        Click(Center(unavailable.Node));
        check(open.Value && selected.Value is null, "Clicking an unavailable exposed option leaves the selection unchanged");
        secondary.Value = false;
        Frame(Idle);
        check(open.Value && !HasArrow(), "Changing anchor availability leaves the controlled open value intact");
        Key(UiKey.Escape);
        check(!open.Value, "Escape dismisses an open dialog-style menu after both anchors are disabled");

        screen = new MenuScreen(readOnly, new(48, 48));
        Frame(Idle);
        var field = Find("Presets", UiAccessibilityRole.Edit);
        Click(Center(field.Node));
        Key(UiKey.DownArrow);
        check(!open.Value && !Find("Presets", UiAccessibilityRole.Edit).Node.SupportsExpand && !HasArrow(),
            "A disabled read-only anchor remains a field without exposing any dropdown action");
        open.Value = true;
        Frame(Idle);
        check(open.Value && !Find("Expired", UiAccessibilityRole.Option).Node.Offscreen,
            "Controlled open can show an all-disabled list even when the user anchor is disabled");
        Key(UiKey.Escape);
        primary.Value = true;
        Frame(Idle);
        Click(Center(Find("Presets", UiAccessibilityRole.ComboBox).Node));
        var rows = tree.CaptureSnapshot().Elements.Where(entry => entry.Node.Role == UiAccessibilityRole.Option).ToArray();
        check(open.Value && rows.Length == 2 && rows.All(entry => !entry.Node.Enabled && !entry.Node.Offscreen && !entry.Node.Focused),
            "A read-only list containing only disabled options renders every row without focusing one");
        Key(UiKey.DownArrow);
        Key(UiKey.Enter);
        check(open.Value && selected.Value is null, "Keyboard selection skips all disabled options");
        var disabled = Find("Expired", UiAccessibilityRole.Option);
        var request = tree.RequestAction(disabled.Node.Id, disabled.RuntimeId, UiAccessibilityAction.Select, wait: false);
        Frame(Idle);
        check(request == UiAccessibilityResult.Disabled && selected.Value is null, "Accessibility cannot select a disabled option");
        Key(UiKey.Escape);
        check(!open.Value, "The all-disabled list can still be dismissed");
    }

    private static void VerifyExposedIntrinsicWidth(Action<bool, string> check)
    {
        const string label = "Export to a file 1";
        foreach (var scale in new[] { 1f, 1.25f, 1.5f, 2f })
        foreach (var tracking in new[] { 0f, .1f })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            ControlFontFixture.Configure(context);
            context.SetAccessibilityTree(tree);
            context.SetDesign(Material3Theme.Light);
            var selected = new UiState<string?>(null);
            var open = new UiState<bool>(true);
            using var scope = Material.MaterialTheme(Material.ExposedDropdownMenuBox("Intrinsic menu", selected.Binding,
                Material.ExposedDropdownMenu([new("export", label)], matchAnchorWidth: false), open.Binding, width: 160),
                new(Typography: [new(Material3TextStyle.LabelLarge, new() { LetterSpacing = tracking })]));
            var width = 0f;
            var screen = new MenuScreen(scope, new(100, 180), rtl: true, measure: ui =>
            {
                var control = new UiControlContext(ui);
                using var font = control.BeginTypography<UiSemiboldTypeface>(14, 20, tracking);
                width = control.MeasureTextBlock(label).Size.X;
            });
            var window = new UiRect(0, 0, 500, 400);
            context.NewFrame(new UiFrameInfo(1f / 60, new(500, 400), new(scale, scale)) { PrefersReducedMotion = true },
                Idle, window, UiTextSettings.Default);
            context.Render(screen);
            using var frame = context.GetDrawData();
            var nodes = tree.CaptureSnapshot().Elements;
            var popup = nodes.Single(item => item.Node.Role == UiAccessibilityRole.ListBox).Node.Bounds;
            var field = nodes.Single(item => item.Node.Role == UiAccessibilityRole.ComboBox).Node.Bounds;
            var glyphPixels = tracking == 0 ? width * scale : MathF.Ceiling(width * scale) + 1;
            var expectedPixels = MathF.Max(112 * scale, MathF.Ceiling(glyphPixels + 24 * scale));
            check(MathF.Abs(popup.Width * scale - expectedPixels) < .001f &&
                MathF.Abs(popup.X + popup.Width - field.X - field.Width) < .001f,
                $"Exposed RTL menu preserves its trailing edge and intrinsic label width (framebuffer scale {scale}, tracking {tracking})");
        }
    }

    private static void VerifyExposedDescription(Action<bool, string> check)
    {
        // The description fits alone, but reserving its full width would split the label.
        const string detail = "macOS 27 · 34 widgets · 1 effect";
        foreach (var rtl in new[] { false, true })
        foreach (var width in new[] { 258, 440 })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            ControlFontFixture.Configure(context);
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            context.SetDesign(Material3Theme.Light);
            var selected = new UiState<string?>("all");
            var open = new UiState<bool>(true);
            using var menu = Material.ExposedDropdownMenuBox("Example filter", selected.Binding,
                Material.ExposedDropdownMenu([new("all", "All themes"), new("glass", "Liquid Glass") { Description = detail }]),
                open.Binding, width: width);
            context.NewFrame(new UiFrameInfo(1f / 60, new(600, 420), new(1, 1)) { PrefersReducedMotion = true },
                Idle, new(0, 0, 600, 420), UiTextSettings.Default);
            context.Render(new MenuScreen(menu, new(24, 30), rtl));
            using var frame = context.GetDrawData();
            var rows = tree.CaptureSnapshot().Elements.Select(e => e.Node).Where(n => n.Role == UiAccessibilityRole.Option).ToArray();
            var row = rows.Single(n => n.Name == "Liquid Glass");
            var first = rows.Single(n => n.Name == "All themes");
            check(row.Hint == detail && row.Bounds.Width == width && row.Bounds.Height <= first.Bounds.Height + 12 &&
                (width == 258 ? row.Bounds.Height > first.Bounds.Height : row.Bounds.Height == first.Bounds.Height),
                $"Exposed names and descriptions share one line only when both fit ({width}, RTL {rtl}, height {row.Bounds.Height})");
        }
    }

    private static void VerifyExposedMenuPixelLayout(Action<bool, string> check)
    {
        // Captured Android placements for slots with the measured label width and fixed system insets.
        var samples = new (int Dpi, int Rows, int LabelWidth, UiRect Anchor, float Top, float Bottom, UiRect Expected)[]
        {
            (163, 3, 16, new(82, 143, 147, 58), 56, 927, new(82, 201, 114, 163)),
            (166, 3, 140, new(83, 145, 149, 59), 56, 927, new(83, 204, 164, 166)),
            (177, 3, 143, new(89, 155, 159, 63), 56, 933, new(89, 218, 169, 177)),
            (166, 24, 16, new(83, 296, 149, 59), 44, 727, new(83, 355, 149, 322))
        };
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        ControlFontFixture.Configure(context);
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        foreach (var (dpi, rows, labelWidth, anchor, top, bottom, expected) in samples)
        {
            var scale = dpi / 160f;
            var options = new UiSelectOption[rows];
            for (var i = 0; i < options.Length; i++)
                options[i] = new($"row-{i}", $"Option {i}") { Slots = new() { Label = Dux.SizedBox(width: labelWidth / scale, height: 20) } };
            var open = new UiState<bool>(true);
            var selected = new UiState<string?>(null);
            using var menu = Material.ExposedDropdownMenuBox("Pixel layout", Dux.SizedBox(width: anchor.Width / scale, height: anchor.Height / scale),
                open.Binding, selected.Binding, Material.ExposedDropdownMenu(options, matchAnchorWidth: rows > 3));
            const float screenHeight = 960;
            var size = new UiVector2(640 / scale, screenHeight / scale);
            var insets = new UiEdgeInsets(0, top / scale, 0, (screenHeight - bottom) / scale);
            context.NewFrame(new UiFrameInfo(1f / 60, size, new(scale, scale))
                { PrefersReducedMotion = true, WindowInsets = new(insets, default) },
                Idle, new(0, 0, size.X, size.Y), UiTextSettings.Default);
            context.Render(new MenuScreen(menu, new(anchor.X / scale, anchor.Y / scale)));
            using var frame = context.GetDrawData();
            var bounds = tree.CaptureSnapshot().Elements.Single(item => item.Node.Role == UiAccessibilityRole.ListBox).Node.Bounds;
            check(MathF.Abs(bounds.X * scale - expected.X) < .001f &&
                MathF.Abs(bounds.Y * scale - expected.Y) < .001f &&
                MathF.Abs(bounds.Width * scale - expected.Width) < .001f &&
                MathF.Abs(bounds.Height * scale - expected.Height) < .001f,
                $"Exposed menu matches Android's pixel layout at {dpi} dpi with {rows} rows and a {labelWidth}px label: {bounds}");
        }
    }

    private static void VerifyExposedPopupWorkArea(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        ControlFontFixture.Configure(context);
        context.SetDesign(Material3Theme.Light);
        context.SetAccessibilityTree(tree);
        const string label = "Scrollable filters";
        var open = new UiState<bool>(true);
        var selected = new UiState<string?>(null);
        var query = new UiState<string>("");
        var entries = Enumerable.Range(1, 24).Select(index => new UiSelectOption($"row{index}", $"Row {index}")).ToArray();
        using var field = Material.ExposedDropdownMenuBox(label, selected.Binding,
            Material.ExposedDropdownMenu(entries), expanded: open.Binding, width: 200);
        using var compactMenu = Material.ExposedDropdownMenuBox(label, query.Binding, selected.Binding,
            Material.ExposedDropdownMenu(entries, matchAnchorWidth: false, maximumHeight: 80), expanded: open.Binding, width: 320);
        var screen = new MenuScreen(field, new(110, 180));
        void Frame(UiInputState input, UiRect? workArea = null, float height = 560, UiWindowInsets windowInsets = default)
        {
            context.NewFrame(new UiFrameInfo(1f / 60, new(500, height), new(1, 1))
            {
                PrefersReducedMotion = true,
                PopupWorkArea = workArea,
                WindowInsets = windowInsets
            }, input, new(0, 0, 500, height), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityNode Find(string name, UiAccessibilityRole role) =>
            tree.CaptureSnapshot().Elements.Single(entry => entry.Node.Name == name && entry.Node.Role == role).Node;
        UiRect List() => Find(label, UiAccessibilityRole.ListBox).Bounds;
        Frame(Idle);
        var original = List();
        check(original == new UiRect(110, 236, 200, 276) && Find("Row 24", UiAccessibilityRole.Option).Offscreen,
            $"A long exposed menu follows the 56-DIP field and scrolls inside the available client height ({original})");
        var wheel = Idle with { MousePosition = new(170, 330), MouseWheel = -1 };
        Frame(wheel);
        check(Find("Row 1", UiAccessibilityRole.Option).Offscreen && !Find("Row 5", UiAccessibilityRole.Option).Offscreen,
            "Wheel input scrolls the constrained list without moving its anchored surface");
        Frame(Idle with { KeyEvents = [new(UiKey.End, true, KeyModifiers.None)] });
        var lastRow = Find("Row 24", UiAccessibilityRole.Option);
        check(lastRow.Focused && !lastRow.Offscreen, "End reveals the last item of the long exposed menu");
        var keyboard = new UiWindowInsets(new(0, 15, 0, 28), new(0, 0, 0, 220));
        Frame(Idle, windowInsets: keyboard);
        var keyboardBounds = List();
        check(keyboardBounds == new UiRect(110, 63, 200, 117) && !Find("Row 24", UiAccessibilityRole.Option).Offscreen,
            $"Host system-bar and keyboard insets move the exposed list above the field and retain its visible selection ({keyboardBounds})");
        Frame(Idle, new(150, 15, 150, 425), windowInsets: keyboard);
        var intersection = List();
        check(intersection.X == 150 && intersection.Width == 150 && intersection.Y + intersection.Height <= 180,
            "A custom popup work area and the host keyboard inset both constrain the exposed list");
        Frame(Idle);
        check(open.Value && List() == original, "Hiding the keyboard restores the original exposed menu bounds");
        var reduced = new UiRect(85, 15, 280, 325);
        Frame(Idle, reduced);
        check(List() == new UiRect(110, 63, 200, 117) && !Find("Row 24", UiAccessibilityRole.Option).Offscreen,
            "A reduced visible client area flips the list above the field and keeps keyboard selection visible");
        Frame(Idle, height: 340);
        check(List() == new UiRect(110, 48, 200, 132),
            "Resizing the host recomputes the list height and preserves the vertical margin");
        Frame(Idle, new(85, 165, 280, 100));
        check(open.Value && Find(label, UiAccessibilityRole.ListBox).Offscreen,
            "An occluded exposed menu leaves its controlled state intact and publishes no visible list");
        Frame(Idle, new UiRect(0, 0, 500, 0));
        check(open.Value && Find(label, UiAccessibilityRole.ListBox).Offscreen,
            "An empty host work area suppresses the popup without invalidating the frame");
        Frame(Idle);
        check(open.Value && List() == original, "The controlled list reappears when the viewport has space again");
        Frame(Idle, new(150, 15, 150, 425));
        var clipped = List();
        check(clipped.X == 150 && clipped.Width == 150,
            "A work area narrower than the field constrains the menu to the visible width");
        Frame(Idle, windowInsets: new(default, new(0, 0, 0, 700)));
        check(open.Value && Find(label, UiAccessibilityRole.ListBox).Offscreen,
            "A keyboard covering the viewport suppresses the exposed menu without changing its controlled state");
        Frame(Idle);
        check(List() == original, "The exposed menu returns when the window is visible again");
        screen = new MenuScreen(compactMenu, new(110, 120), rtl: true);
        Frame(Idle);
        var editor = Find(label, UiAccessibilityRole.ComboBox).Bounds;
        var compactList = List();
        check(compactList.Width < editor.Width && compactList.Height == 80 &&
            compactList.X + compactList.Width == editor.X + editor.Width,
            "An intrinsic-width exposed menu follows RTL anchor alignment and its explicit maximum height");
        var wordy = Enumerable.Range(1, 20)
            .Select(index => new UiSelectOption($"wrapped{index}", $"Archived folder with a long descriptive name {index}")).ToArray();
        var wrappingOpen = new UiState<bool>(true);
        using var wrappingMenu = Material.ExposedDropdownMenuBox(label, selected.Binding,
            Material.ExposedDropdownMenu(wordy), expanded: wrappingOpen.Binding, width: 300);
        screen = new MenuScreen(wrappingMenu, new(110, 180));
        Frame(Idle);
        Frame(Idle with { KeyEvents = [new(UiKey.End, true, KeyModifiers.None)] });
        var wrappedBefore = Find(wordy[^1].Text, UiAccessibilityRole.Option);
        Frame(Idle, new(108, 0, 132, 560));
        var wrappedAfter = Find(wordy[^1].Text, UiAccessibilityRole.Option);
        check(wrappedBefore.Focused && !wrappedBefore.Offscreen && wrappedAfter.Focused && !wrappedAfter.Offscreen &&
            wrappedAfter.Bounds.Height > wrappedBefore.Bounds.Height && List().Width == 132,
            "Width-driven row wrapping keeps the keyboard-focused item in the resized viewport");
    }

    private static void VerifyMaterialMenuScrollState(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        ControlFontFixture.Configure(context);
        context.SetDesign(Material3Theme.Light);
        context.SetAccessibilityTree(tree);
        const string label = "Persistent menu";
        var open = new UiState<bool>(true);
        var selected = new UiState<string?>(null);
        var text = new UiState<string>("");
        var requested = 192f;
        var writes = 0;
        var offset = new UiBinding<float>(() => requested, value => { requested = value; writes++; });
        var entries = Enumerable.Range(1, 24).Select(index => new UiSelectOption($"row{index}", $"Row {index}", index < 21)).ToArray();
        using var menu = Material.ExposedDropdownMenuBox(label, selected.Binding,
            Material.ExposedDropdownMenu(entries, maximumHeight: 160, scrollOffset: offset), open.Binding);
        using var editable = Material.ExposedDropdownMenuBox(label, text.Binding, selected.Binding,
            Material.ExposedDropdownMenu(entries, maximumHeight: 160, scrollOffset: offset), open.Binding);
        var genericOpen = new UiState<bool>(true);
        using var generic = Material.DropdownMenuPopup("Unbound Material menu", Material.Text("Anchor"), genericOpen.Binding,
            entries.Select(entry => Material.DropdownMenuItem(entry.Value, entry.Text, entry.Enabled)).ToArray(), _ => { },
            new UiMenuOptions(160, 48, 8) { MaximumHeight = 160 });
        var screen = new MenuScreen(menu, new(90, 90));
        void Frame(UiInputState input)
        {
            var size = new UiVector2(520, 480);
            context.NewFrame(new UiFrameInfo(1f / 60, size, new(1, 1)) { PrefersReducedMotion = true },
                input, new(0, 0, size.X, size.Y), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        void Key(UiKey key) => Frame(Idle with { KeyEvents = [new(key, true, KeyModifiers.None)] });
        UiAccessibilityElement Find(string name, UiAccessibilityRole role) =>
            tree.CaptureSnapshot().Elements.Single(entry => entry.Node.Name == name && entry.Node.Role == role);
        UiAccessibilityElement List() => Find(label, UiAccessibilityRole.ListBox);
        void Wheel(UiRect bounds) => Frame(Idle with
        {
            MousePosition = new(bounds.X + 26, bounds.Y + 26),
            MouseWheel = -1
        });

        Frame(Idle);
        check(List().Node.Scroll?.Offset.Y == 192 && Find("Row 1", UiAccessibilityRole.Option).Node.Offscreen && writes == 0,
            "An external scroll offset opens the Material list at the requested row without rewriting the binding");
        var beforeWheel = requested;
        Wheel(List().Node.Bounds);
        check(requested > beforeWheel && List().Node.Scroll?.Offset.Y == requested && writes == 1,
            "The mouse wheel publishes the actual offset to the bound Material list");
        var beforeReopen = requested;
        Key(UiKey.Escape);
        open.Value = true;
        Frame(Idle);
        check(open.Value && List().Node.Scroll?.Offset.Y == beforeReopen && writes == 1 &&
            tree.CaptureSnapshot().Elements.Any(element => element.Node.Role == UiAccessibilityRole.Option && element.Node.Focused && !element.Node.Offscreen),
            "Reopening restores the bound offset and focuses a visible enabled option");
        var list = List();
        var action = tree.RequestScroll(list.Node.Id, list.RuntimeId, UiAccessibilityScrollCommand.ByPercent(-1, 100), wait: false);
        Frame(Idle);
        var scroll = List().Node.Scroll!.Value;
        var maximum = scroll.Content.Y - scroll.Viewport.Y;
        check(action == UiAccessibilityResult.Success && requested == maximum && writes == 2 &&
            !Find("Row 24", UiAccessibilityRole.Option).Node.Offscreen,
            "Accessibility scrolling writes the bound offset and reaches disabled rows at the end");
        Key(UiKey.Enter);
        check(open.Value && selected.Value is null && requested == maximum,
            "An all-disabled visible portion cannot activate an offscreen option");
        Key(UiKey.End);
        check(Find("Row 20", UiAccessibilityRole.Option).Node.Focused && !Find("Row 20", UiAccessibilityRole.Option).Node.Offscreen &&
            requested < maximum, "Keyboard navigation recovers from an all-disabled viewport and writes the new offset");
        Key(UiKey.Escape);
        requested = float.MaxValue;
        Frame(Idle);
        check(requested == float.MaxValue, "A closed menu retains an external offset request until it can measure the list");
        open.Value = true;
        Frame(Idle);
        check(requested == maximum && List().Node.Scroll?.Offset.Y == maximum,
            "Opening clamps the requested offset to the current range and writes it back");
        requested = 0;
        Frame(Idle);
        check(List().Node.Scroll?.Offset.Y == 0 && !Find("Row 1", UiAccessibilityRole.Option).Node.Offscreen,
            "Changing the external offset while open moves the list immediately");
        Key(UiKey.Escape);

        requested = 480;
        open.Value = true;
        screen = new MenuScreen(editable, new(90, 90));
        Frame(Idle);
        text.Value = "Row 24";
        Frame(Idle);
        check(open.Value && requested == 0 && !Find("Row 24", UiAccessibilityRole.Option).Node.Offscreen,
            "Filtering a scrolled editable menu clamps the offset to the smaller result set");
        Key(UiKey.Escape);

        screen = new MenuScreen(generic, new(90, 90));
        Frame(Idle);
        UiAccessibilityNode GenericMenu() => Find("Unbound Material menu", UiAccessibilityRole.Menu).Node;
        Wheel(GenericMenu().Bounds);
        var remembered = GenericMenu().Scroll!.Value.Offset.Y;
        Key(UiKey.Escape);
        genericOpen.Value = true;
        Frame(Idle);
        check(remembered > 0 && GenericMenu().Scroll?.Offset.Y == remembered,
            "A Material dropdown without an offset binding remembers scrolling when reopened");
    }

    private static void VerifyAnimatedMenuScroll(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        ControlFontFixture.Configure(context);
        context.SetDesign(Material3Theme.Light);
        context.SetAccessibilityTree(tree);
        const string label = "Animated menu";
        var open = new UiState<bool>(true);
        var selected = new UiState<string?>(null);
        var offset = new UiState<float>(48);
        var target = new UiState<float>(float.MaxValue);
        var maximum = new UiState<float>(-1);
        var viewport = new UiState<float>(-1);
        var animating = new UiState<bool>(false);
        var options = new UiMenuScrollOptions(target.Binding, maximum.Binding, viewport.Binding, animating.Binding,
            AnimationSeconds: .24f, Easing: UiAnimationEasing.Linear);
        var choices = Enumerable.Range(1, 24).Select(index => new UiSelectOption($"row{index}", $"Row {index}")).ToArray();
        using var menu = Material.ExposedDropdownMenuBox(label, selected.Binding,
            Material.ExposedDropdownMenu(choices, maximumHeight: 160, scrollOffset: offset.Binding, scroll: options), open.Binding);
        var screen = new MenuScreen(menu, new(90, 90));
        void Frame(float dt = .016f, UiInputState? input = null, bool reducedMotion = false)
        {
            var size = new UiVector2(520, 480);
            context.NewFrame(new UiFrameInfo(dt, size, new(1, 1)) { PrefersReducedMotion = reducedMotion },
                input ?? Idle, new(0, 0, size.X, size.Y), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement List() => tree.CaptureSnapshot().Elements.Single(
            entry => entry.Node.Name == label && entry.Node.Role == UiAccessibilityRole.ListBox);

        Frame();
        var range = List().Node.Scroll!.Value;
        check(offset.Value == 48 && animating.Value && maximum.Value > 48 && maximum.Value == range.Content.Y - range.Viewport.Y &&
            viewport.Value == range.Viewport.Y, "Animated Material scroll starts at the bound offset and exposes the laid-out range");
        Frame(.08f);
        var intermediate = offset.Value;
        check(intermediate > 48 && intermediate < maximum.Value && List().Node.Scroll?.Offset.Y == intermediate,
            "Animated Material scrolling publishes the intermediate position");
        target.Value = 160;
        Frame();
        check(animating.Value && offset.Value >= intermediate && offset.Value < maximum.Value,
            "Retargeting samples the in-flight scroll before starting the new transition");
        Frame(.25f);
        check(offset.Value == 160 && target.Value == 160 && !animating.Value,
            "A retargeted Material scroll settles at the new destination");
        target.Value = float.MaxValue;
        Frame();
        Frame(.25f);
        check(offset.Value == maximum.Value && target.Value == maximum.Value && !animating.Value,
            "An animated target beyond the Material menu range is clamped and written back");

        target.Value = 0;
        Frame();
        Frame(.06f);
        var beforeWheel = offset.Value;
        var bounds = List().Node.Bounds;
        Frame(input: Idle with { MousePosition = new(bounds.X + 26, bounds.Y + 26), MouseWheel = 1 });
        var afterWheel = offset.Value;
        Frame(.25f);
        check(afterWheel < beforeWheel && afterWheel > 0 && offset.Value == afterWheel && target.Value == afterWheel && !animating.Value,
            "The mouse wheel takes over immediately and stops animation at the actual offset");

        target.Value = 0;
        Frame();
        offset.Value = 192;
        Frame();
        Frame(.25f);
        check(offset.Value == 192 && target.Value == 192 && !animating.Value,
            "A direct scroll offset supersedes an animation in progress");
        target.Value = float.MaxValue;
        Frame();
        var list = List();
        var action = tree.RequestScroll(list.Node.Id, list.RuntimeId, UiAccessibilityScrollCommand.ByPercent(-1, 25), wait: false);
        Frame();
        var afterAssistiveScroll = offset.Value;
        Frame(.25f);
        check(action == UiAccessibilityResult.Success && afterAssistiveScroll == maximum.Value / 4 &&
            offset.Value == afterAssistiveScroll && target.Value == afterAssistiveScroll && !animating.Value,
            "Accessibility scrolling takes priority over a programmatic destination");

        target.Value = float.MaxValue;
        Frame();
        Frame(.08f);
        var beforeClose = offset.Value;
        open.Value = false;
        Frame();
        check(!animating.Value && target.Value == beforeClose && offset.Value == beforeClose,
            "Closing an animated Material menu cancels its consumed request at the last offset");
        open.Value = true;
        Frame();
        Frame(.25f);
        check(!animating.Value && offset.Value == beforeClose, "Reopening retains the interrupted scroll position");
        open.Value = false;
        Frame();
        target.Value = 0;
        open.Value = true;
        Frame(reducedMotion: true);
        check(offset.Value == 0 && !animating.Value, "A request made while closed is applied on opening and honors reduced motion");
    }

    private static void VerifyTouchMenuScroll(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        ControlFontFixture.Configure(context);
        context.SetDesign(Material3Theme.Light);
        context.SetAccessibilityTree(tree);
        var open = new UiState<bool>(true);
        var offset = new UiState<float>(0);
        var target = new UiState<float>(0);
        var animating = new UiState<bool>(false);
        var selected = new UiState<string?>(null);
        var rows = Enumerable.Range(1, 28).Select(i => new UiSelectOption($"row{i}", $"Row {i}")).ToArray();
        var scroll = new UiMenuScrollOptions(AnimatedTarget: target.Binding, IsAnimating: animating.Binding);
        using var exposed = Material.ExposedDropdownMenuBox("Touch list", selected.Binding,
            Material.ExposedDropdownMenu(rows, maximumHeight: 180, scrollOffset: offset.Binding, scroll: scroll), open.Binding);
        using var popup = Material.DropdownMenuPopup("Touch commands", Material.Text("Anchor"), open.Binding,
            rows.Select(row => Material.DropdownMenuItem(row.Value, row.Text)).ToArray(),
            new(ScrollOffset: offset.Binding, Focusable: false), value => selected.Value = value,
            new UiMenuOptions(160, 48, 8) { MaximumHeight = 180 });
        var screen = new MenuScreen(exposed, new(90, 90));
        void Frame(UiInputState input, float dt = .016f, bool reducedMotion = false)
        {
            var size = new UiVector2(520, 480);
            context.NewFrame(new UiFrameInfo(dt, size, new(1, 1)) { PrefersReducedMotion = reducedMotion },
                input, new(0, 0, size.X, size.Y), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityNode List(string label) => tree.CaptureSnapshot().Elements.Single(entry =>
            entry.Node.Name == label && entry.Node.Role is UiAccessibilityRole.ListBox or UiAccessibilityRole.Menu).Node;
        static UiInputState Touch(UiVector2 position, bool down = false, bool press = false, bool release = false)
            => Idle with { MousePosition = position, LeftMouseDown = down, LeftMousePressed = press,
                LeftMouseReleased = release, IsTouchContact = true };

        Frame(Idle);
        var bounds = List("Touch list").Bounds;
        var start = new UiVector2(bounds.X + 36, bounds.Y + 114);
        target.Value = 600;
        Frame(Idle);
        check(animating.Value, "The touch test starts a programmatic scroll that can be interrupted");
        Frame(Touch(start, down: true, press: true));
        check(!animating.Value && offset.Value == 0, "A touch press cancels programmatic scrolling at the last presented offset");
        Frame(Touch(new(start.X + 1, start.Y - 4), down: true));
        check(offset.Value == 0, $"Touch movement inside the scroll threshold keeps a pending tap (offset={offset.Value}, target={target.Value}, animation={animating.Value})");
        var moved = new UiVector2(start.X, start.Y - 28);
        Frame(Touch(moved, down: true));
        check(MathF.Abs(offset.Value - 28) < .001f && List("Touch list").Scroll?.Offset.Y == offset.Value,
            $"Touch drag updates the visible Material list and its two-way offset in the same frame (offset={offset.Value})");
        Frame(Touch(moved, release: true));
        check(open.Value && selected.Value is null, "Releasing a scroll drag does not choose the row where the touch began");
        var releaseOffset = offset.Value;
        Frame(Idle, .05f);
        var fling = offset.Value;
        check(fling >= releaseOffset + 4 && List("Touch list").Scroll?.Offset.Y == fling,
            $"The released Material list continues with spline inertia and reports its offset (release={releaseOffset}, sampled={fling})");
        Frame(Touch(start, down: true, press: true));
        Frame(Touch(start, down: true), .25f);
        check(MathF.Abs(offset.Value - fling) < .001f,
            $"A new touch stops the fling at the current list position (offset={offset.Value}, held={fling})");
        Frame(Touch(start, release: true));
        check(open.Value && selected.Value is null, "The touch used to stop a fling does not select an item");
        open.Value = false;
        Frame(Idle);
        offset.Value = 0;
        selected.Value = null;
        screen = new MenuScreen(popup, new(90, 90));
        open.Value = true;
        Frame(Idle, reducedMotion: true);
        bounds = List("Touch commands").Bounds;
        start = new(bounds.X + 36, bounds.Y + 114);
        moved = new(start.X, start.Y - 44);
        Frame(Touch(start, down: true, press: true), reducedMotion: true);
        Frame(Touch(moved, down: true), reducedMotion: true);
        Frame(Touch(moved, release: true), reducedMotion: true);
        Frame(Idle, .12f, reducedMotion: true);
        check(open.Value && selected.Value is null && offset.Value == 44 &&
            List("Touch commands").Scroll?.Offset.Y == 44,
            "A nonfocusable Material popup scrolls by touch and reduced motion skips the fling");
        var row = tree.CaptureSnapshot().Elements.First(entry => entry.Node.Role == UiAccessibilityRole.MenuItem &&
            !entry.Node.Offscreen && entry.Node.Bounds.Height > 26).Node;
        var center = new UiVector2(row.Bounds.X + row.Bounds.Width / 2, row.Bounds.Y + row.Bounds.Height / 2);
        Frame(Touch(center, down: true, press: true), reducedMotion: true);
        Frame(Touch(center, release: true), reducedMotion: true);
        check(!open.Value && selected.Value is not null, "A tap still selects an ordinary row and closes the Material popup");
    }

    private sealed class PointerMenuScreen(UiWidget editor, UiWidget menu) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            ui.SetCursorScreenPos(new(24, 36));
            editor.Render(ui);
            ui.SetCursorScreenPos(new(250, 100));
            menu.Render(ui);
        }
    }

    private sealed class MenuScreen(UiWidget menu, UiVector2 origin, bool rtl = false,
        Action<UiImmediateContext>? measure = null) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            ui.SetCursorScreenPos(origin);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            measure?.Invoke(ui);
            menu.Render(ui);
        }
    }
}
