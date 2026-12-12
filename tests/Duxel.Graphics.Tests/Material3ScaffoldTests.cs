using Duxel.Core;
using Duxel.Material3;

internal static class Material3ScaffoldTests
{
    internal static void Run(Action<bool, string> check)
    {
        foreach (var rtl in new[] { false, true })
        foreach (var position in Enum.GetValues<Material3FabPosition>())
            VerifySlots(check, position, rtl);
        VerifyPadding(check);
    }

    private static void VerifySlots(Action<bool, string> check, Material3FabPosition position, bool rtl)
    {
        using var view = new Fixture(rtl);
        var fabActivations = 0;
        var bottomActivations = 0;
        var fill = new UiColor(34, 61, 70);
        using var scaffold = Material.Scaffold(Button("Body", 80, 30),
            new Material3ScaffoldOptions(FabPosition: position, ContainerColor: fill),
            topBar: Button("Top bar", 320, 44), bottomBar: Button("Bottom bar", 320, 48, () => bottomActivations++),
            snackbarHost: Button("Snackbar", 94, 32), floatingAction: Button("Floating action", 52, 44, () => fabActivations++));
        view.Active = scaffold;
        view.Frame();
        var fab = view.Bounds("Floating action");
        var bottom = view.Bounds("Bottom bar");
        var overlay = position == Material3FabPosition.EndOverlay;
        var fabX = position == Material3FabPosition.Center ? 128 : (position == Material3FabPosition.Start) != rtl ? 36 : 220;
        var fabY = overlay ? 156 : 132;
        check(fab == new UiRect(fabX, fabY, 52, 44), $"Scaffold FAB placement matches {position} (RTL={rtl}, {fab})");
        check(view.Bounds("Snackbar") == new UiRect(107, fabY - 32, 94, 32),
            $"Snackbar centers inside the safe area above the {position} FAB (RTL={rtl})");
        check(view.Bounds("Body") == new UiRect(20, 44, 80, 30) && bottom.Y == 192 && view.Bounds("Top bar").Y == 0,
            $"App bars replace vertical body insets and keep the bottom bar docked ({position}, RTL={rtl})");
        check(view.Backgrounds.Any(rect => rect.Color == fill && rect.Rect == new UiRect(0, 0, 320, 240)),
            $"Scaffold paints its configured color across the allocation ({position}, RTL={rtl})");

        if (overlay)
        {
            var overlap = new UiVector2(fab.X + fab.Width / 2, bottom.Y + 3);
            view.Click(overlap);
            check(fabActivations == 1 && bottomActivations == 0,
                $"An overlapping FAB receives the pointer before the bottom bar (RTL={rtl})");
        }
        if (!rtl && position == Material3FabPosition.End)
        {
            foreach (var label in new[] { "Top bar", "Body", "Snackbar", "Floating action", "Bottom bar" })
            {
                view.Tab();
                check(view.Node(label).Focused, $"Scaffold traversal reaches {label} in slot order");
            }
        }
    }

    private static void VerifyPadding(Action<bool, string> check)
    {
        using var view = new Fixture(false);
        Material3ScaffoldPadding? padding = null;
        using var nested = Material.Scaffold(inner =>
        {
            padding = inner;
            return inner.Apply(Button("Nested body", 80, 30));
        });
        using var outer = Material.Scaffold(nested);
        view.Active = outer;
        view.Frame();
        check(view.Bounds("Nested body") == new UiRect(20, 10, 80, 30) && padding!.Insets == default,
            "Nested scaffold padding consumes the host insets only once");
        view.Insets = new(Left: 32, Top: 22, Right: 12, Bottom: 8);
        view.Frame();
        check(view.Bounds("Nested body") == new UiRect(32, 22, 80, 30) && padding!.Insets == default,
            "Changing the host insets updates already mounted scaffold content");

        using var manual = Material.Scaffold(bodyPadding => Button("Raw body", 70, 30),
            new Material3ScaffoldOptions(ContentWindowInsets: new(4, 8, 12, 16)),
            snackbarHost: Button("Bare snackbar", 80, 32));
        view.Active = manual;
        view.Frame();
        check(view.Bounds("Raw body") == new UiRect(0, 0, 70, 30) && view.Bounds("Bare snackbar") == new UiRect(116, 192, 80, 32),
            "A caller can choose where to apply body padding while a snackbar alone honors the configured insets");
    }

    private static UiWidget Button(string label, float width, float height, Action? action = null)
        => Dux.SizedBox(Material.TextButton(label, action ?? (static () => { })), width, height);

    private sealed class Fixture(bool rtl) : UiScreen, IDisposable
    {
        private readonly UiAccessibilityTree _tree = new();
        private readonly UiContext _context = new(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        private static readonly UiInputState Idle = new(new(-1, -1), false, false, false, false, false, false, 0, 0, [], [], default, default);
        private bool _configured;
        internal UiEdgeInsets Insets { get; set; } = new(20, 10, 32, 24);
        internal UiWidget? Active { get; set; }
        internal UiRectFilledPrimitive[] Backgrounds { get; private set; } = [];

        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            using var direction = ui.BeginFluentProvider(null, direction: rtl ? UiFlowDirection.RightToLeft : UiFlowDirection.Inherit);
            Active?.Render(ui);
        }

        internal void Frame(UiInputState? input = null)
        {
            if (!_configured)
            {
                _context.SetAccessibilityTree(_tree);
                _context.SetDesign(Material3Theme.Light);
                ControlFontFixture.Configure(_context);
                _configured = true;
            }
            _context.NewFrame(new UiFrameInfo(1f / 60, new(320, 240), new(1, 1))
            { WindowInsets = new(Insets, new(Bottom: 80)) }, input ?? Idle, new(0, 0, 320, 240), UiTextSettings.Default);
            _context.Render(this);
            using var draw = _context.GetDrawData();
            Backgrounds = draw.DrawLists.Where(list => list.RectFilledPrimitives is not null)
                .SelectMany(list => list.RectFilledPrimitives!).ToArray();
        }

        internal void Click(UiVector2 point)
        {
            Frame(Idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
            Frame(Idle with { MousePosition = point, LeftMouseReleased = true });
            Frame();
        }

        internal void Tab()
        {
            Frame(Idle with { KeyEvents = [new(UiKey.Tab, true, KeyModifiers.None)] });
            Frame(Idle with { KeyEvents = [new(UiKey.Tab, false, KeyModifiers.None)] });
        }

        internal UiAccessibilityNode Node(string name) => _tree.CaptureSnapshot().Elements.Single(item => item.Node.Name == name).Node;
        internal UiRect Bounds(string name) => Node(name).Bounds;

        public void Dispose()
        {
            _context.Dispose();
            _tree.Dispose();
        }
    }
}
