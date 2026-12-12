using Duxel.Core;
using Duxel.Material3;

internal static class Material3SheetCustomizationTests
{
    internal static void Run(Action<bool, string> check)
    {
        foreach (var type in new[] { "standalone", "scaffold", "modal" })
            CheckSheet(check, type);
        CheckModalScrim(check);
        CheckModalWindowBars(check);
    }

    private static void CheckModalWindowBars(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.Configure(context);
        var light = Material3Theme.Light;
        var palette = new UiForcedColorPalette(new(4, 8, 16), new(240, 230, 220), new(110, 120, 130),
            new(10, 90, 180), new(250, 240, 230), new(30, 200, 220), new(20, 30, 40), new(210, 220, 230));
        context.SetDesign(light);
        var first = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
        var second = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
        using var layout = Dux.Column(new UiFlexOptions(),
            Sheet("First sheet", first, true), Sheet("Second sheet", second, false));
        var screen = new Screen(layout);
        var black = new UiColor(0, 0, 0);
        var white = new UiColor(255, 255, 255);
        var firstBars = new UiWindowBarAppearance(black, white);
        var secondBars = new UiWindowBarAppearance(white, black);

        check(Frame() is null, "Closed modals leave the host's bar colors in place");
        first.Value = Material3SheetValue.Expanded;
        check(Frame() == firstBars, "A modal applies the two bar colors independently");
        second.Value = Material3SheetValue.Expanded;
        check(Frame() == secondBars, "The top modal supplies both bar colors");

        context.SetDesign(light with { Theme = palette.Apply(light.Theme) });
        check(Frame() is null && context.GetStyle().WindowTitleText == palette.CanvasText,
            "System contrast colors take precedence over the active modal's custom bar colors");
        context.SetDesign(light);
        check(Frame() == secondBars, "Removing forced colors restores the top modal's bar colors");

        second.Value = Material3SheetValue.Hidden;
        check(Frame() == firstBars, "Closing the top modal restores the lower modal's bar colors");
        first.Value = Material3SheetValue.Hidden;
        check(Frame() is null, "Closing the last modal restores the host's paint settings");

        static UiWidget Sheet(string title, UiState<Material3SheetValue> position, bool lightStatus)
            => Material.ModalBottomSheet(title, position.Binding, Material.Text(title),
                new(ReducedMotion: true)
                {
                    IsAppearanceLightStatusBars = lightStatus,
                    IsAppearanceLightNavigationBars = !lightStatus
                });

        UiWindowBarAppearance? Frame()
        {
            var viewport = new UiRect(0, 0, 640, 480);
            var input = new UiInputState(new(-100, -100), false, false, false, false, false, false,
                0, 0, [], [], default, default);
            context.NewFrame(new(1f / 60, new(640, 480), new(1, 1)), input, viewport, UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
            return context.WindowBarAppearance;
        }
    }

    private static void CheckModalScrim(Action<bool, string> check)
    {
        foreach (var (show, outside, color, mode) in new (bool, bool, UiColor?, string)[]
        {
            (true, true, null, "default"),
            (true, true, new UiColor(0, 0, 0, 0), "transparent"),
            (true, false, null, "decorative"),
            (false, true, null, "omitted")
        })
        {
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            context.SetDesign(Material3Theme.Light);
            ControlFontFixture.Configure(context);
            var state = new UiState<Material3SheetValue>(Material3SheetValue.Hidden);
            var dismissals = 0;
            var opens = 0;
            using var layout = Dux.Column(new UiFlexOptions(), Material.Button("Start modal", () =>
            {
                opens++;
                state.Value = Material3SheetValue.Expanded;
            }), Material.ModalBottomSheet("Scrim example", state.Binding,
                Dux.SizedBox(Material.Text("Details"), height: 100),
                new(MaxWidth: 300, SkipPartiallyExpanded: true, ReducedMotion: true, ScrimColor: color, DismissOnOutside: outside)
                { ShowScrim = show, ScrimDismissLabel = "Dismiss details" }, onDismiss: () => dismissals++));
            var screen = new Screen(layout);
            Frame();
            var opener = Find("Start modal")!.Value;
            var start = new UiVector2(opener.Node.Bounds.X + opener.Node.Bounds.Width / 2,
                opener.Node.Bounds.Y + opener.Node.Bounds.Height / 2);
            Click();
            var panel = Find("Scrim example")!.Value.Node;
            var backdrop = Find("Dismiss details");
            var canDismiss = show && outside;
            check(backdrop.HasValue == canDismiss, $"The {mode} scrim only exposes an action when outside dismissal is available");
            if (backdrop is { } action)
            {
                var geometry = action.Node.GetPointGeometry();
                check(action.Node.SupportsInvoke && !action.Node.Focusable && geometry is not null &&
                    geometry.ContainsPoint(start.X, start.Y) &&
                    !geometry.ContainsPoint(panel.Bounds.X + panel.Bounds.Width / 2, panel.Bounds.Y + panel.Bounds.Height / 2),
                    $"The {mode} scrim action covers the backdrop outside the sheet without a tab stop");
                var result = tree.RequestAction(action.Node.Id, action.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
                Frame();
                check(result == UiAccessibilityResult.Success && dismissals == 1 && Find("Dismiss details") is null
                    && Find("Scrim example") is null && Find("Start modal") is { Node.Focused: true },
                    $"Invoking the {mode} scrim closes it once and restores focus to the opener");
                Click();
            }
            Click();
            check(opens == (canDismiss ? 2 : 1) && dismissals == (canDismiss ? 2 : 0) &&
                (state.Value == Material3SheetValue.Hidden) == canDismiss,
                $"Clicking the {mode} backdrop respects outside dismissal and blocks the underlying button");

            UiAccessibilityElement? Find(string name) => tree.CaptureSnapshot().Elements
                .Where(element => element.Node.Name == name).Select(element => (UiAccessibilityElement?)element).SingleOrDefault();
            void Click()
            {
                Frame(start, press: true);
                Frame(start, release: true);
                Frame();
            }
            void Frame(UiVector2? point = null, bool press = false, bool release = false)
            {
                var input = new UiInputState(point ?? new(-100, -100), press, false, press, release, false, false,
                    0, 0, [], [], default, default);
                context.NewFrame(new(1f / 60, new(640, 480), new(1, 1)), input, new(0, 0, 640, 480), UiTextSettings.Default);
                context.Render(screen);
                using var data = context.GetDrawData();
            }
        }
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
            UiKey? key = null, bool? down = null, bool touch = false)
        {
            time += elapsed;
            var input = new UiInputState(point ?? new(-100, -100), down ?? (point.HasValue && !release), false,
                press, release, false, false, 0, 0, key is { } pressed ? [new(pressed, true, KeyModifiers.None)] : [],
                [], default, default) { EventTimeSeconds = time, IsTouchContact = touch };
            context.NewFrame(new(elapsed, new(640, 480), new(1, 1)), input, new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
        }
        UiAccessibilityNode Node(string name, UiAccessibilityRole role) =>
            tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name && item.Node.Role == role).Node;
        UiAccessibilityNode? Tooltip() => tree.CaptureSnapshot().Elements
            .Where(item => item.Node is { Name: "Drag handle", Role: UiAccessibilityRole.Tooltip })
            .Select(item => (UiAccessibilityNode?)item.Node).SingleOrDefault();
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
        Frame(start, down: false);
        var tooltip = Tooltip();
        check(tooltip is { } help && help.Bounds.Y + help.Bounds.Height <= grip.Bounds.Y &&
            Math.Abs(help.Bounds.X + help.Bounds.Width / 2 - start.X) < 1,
            $"The {type} handle's help is centered above the custom visual ({tooltip?.Bounds})");
        Frame(new UiVector2(12, 28), down: false);
        Frame(start, down: false, elapsed: .04f);
        check(Tooltip().HasValue, $"A quick pointer reentry keeps the {type} handle tooltip visible");
        Frame(new UiVector2(12, 28), down: false);
        Frame(new UiVector2(12, 28), down: false, elapsed: .2f);
        check(!Tooltip().HasValue, $"The {type} handle tooltip closes on the final pointer leave");

        Frame(start, press: true, touch: true);
        Frame(start, elapsed: .49f, touch: true);
        check(!Tooltip().HasValue && state.Value == Material3SheetValue.Expanded,
            $"Touch on the {type} handle waits for the long-press threshold");
        Frame(start, elapsed: .02f, touch: true);
        check(Tooltip().HasValue, $"Holding the {type} handle shows its help");
        Frame(start, release: true, touch: true);
        Frame(start, down: false);
        var helpAfterRelease = Tooltip().HasValue;
        check(!helpAfterRelease && state.Value == Material3SheetValue.Expanded,
            $"Releasing a long press closes {type} handle help without activating the sheet (tooltip: {helpAfterRelease}, state: {state.Value})");

        Frame(start, press: true, touch: true);
        Frame(start, release: true, elapsed: .6f, touch: true);
        check(!Tooltip().HasValue && state.Value == Material3SheetValue.Expanded,
            $"A {type} long press completed between frames does not click or reopen help");
        Frame(start, press: true, touch: true);
        Frame(start with { Y = start.Y + 11 }, elapsed: .25f, touch: true);
        Frame(start, elapsed: .35f, touch: true);
        Frame(start, release: true, touch: true);
        Frame();
        check(!Tooltip().HasValue && state.Value == Material3SheetValue.Expanded,
            $"A {type} touch drag cancels pending help even when it returns to the starting point");

        Frame(new UiVector2(12, 28), down: false);
        Frame(start, down: false);
        var end = start with { Y = start.Y + 160 };
        Frame(start, press: true);
        check(!Tooltip().HasValue, $"A mouse press closes the {type} handle tooltip before a drag");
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
