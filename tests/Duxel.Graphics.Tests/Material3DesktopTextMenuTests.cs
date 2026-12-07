using Duxel.Core;
using Duxel.Material3;

internal static class Material3DesktopTextMenuTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        ControlFontFixture.Configure(context);
        var clipboard = new Clipboard();
        context.SetClipboard(clipboard);
        var raw = new UiState<string>("Alpha Beta");
        var lines = new UiState<string>("First line\nSecond line");
        var secret = new UiState<string>("Secret");
        var labels = new Material3TextToolbarLabels(Name: "Edit menu", Copy: "Copy field", Paste: "Paste field");
        var options = new Material3TextFieldOptions(ToolbarLabels: labels);
        using var single = Material.TextField("Editor", raw.Binding, options, width: 330);
        using var multiline = Material.OutlinedTextField("Editor", lines.Binding, options with { LineLimits = new(2, 3) }, width: 330);
        using var secure = Material.SecureTextField("Editor", secret.Binding, options, width: 330);
        using var readOnly = Material.OutlinedTextField("Editor", raw.Binding, options, width: 330, readOnly: true);
        UiWidget editor = single;

        void Frame(UiVector2 pointer = default, bool left = false, bool leftPress = false, bool leftRelease = false,
            bool right = false, bool rightPress = false, bool rightRelease = false, UiKeyEvent[]? keys = null)
        {
            var input = new UiInputState(pointer, left, right, leftPress, leftRelease, rightPress, rightRelease,
                0, 0, keys ?? [], [], default, default);
            context.NewFrame(new(.03f, new(600, 400), new(1, 1)), input, new(0, 0, 600, 400), UiTextSettings.Default);
            context.Render(new Screen(editor));
            using var draw = context.GetDrawData();
        }
        UiAccessibilityNode Field() => tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Edit && e.Node.Name == "Editor").Node;
        UiAccessibilityNode? Menu(string name = "Edit menu") => tree.CaptureSnapshot().Elements
            .Where(e => e.Node.Role == UiAccessibilityRole.Menu && e.Node.Name == name)
            .Select(e => (UiAccessibilityNode?)e.Node).SingleOrDefault();
        UiAccessibilityNode? Item(string name) => tree.CaptureSnapshot().Elements
            .Where(e => e.Node.Role == UiAccessibilityRole.MenuItem && e.Node.Name == name)
            .Select(e => (UiAccessibilityNode?)e.Node).SingleOrDefault();
        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        UiVector2 Glyph(int index) => Center(Field().TextLayout!.GetCharacterExtents(index));
        UiTextSelection Selection() => context.State.GetSelection(Field().Id);

        void Press(UiKey key, KeyModifiers modifiers = KeyModifiers.None)
        {
            Frame(keys: [new(key, true, modifiers)]);
            Frame(keys: [new(key, false, modifiers)]);
        }
        void Click(UiVector2 at)
        {
            Frame(at, left: true, leftPress: true);
            Frame(at, leftRelease: true);
        }
        void RightClick(UiVector2 at)
        {
            Frame(at, right: true, rightPress: true);
            Frame(at, rightRelease: true);
        }
        string Selected()
        {
            var selection = Selection();
            return raw.Value[Math.Min(selection.Start, selection.End)..Math.Max(selection.Start, selection.End)];
        }

        Frame();
        var first = Glyph(0);
        var last = Glyph(5);
        Frame(first, rightRelease: true);
        check(Menu() is null, "A release without a right-button press does not open the edit menu");
        Frame(first, right: true, rightPress: true);
        Frame(new(590, 390), rightRelease: true);
        check(Menu() is null, "A right drag ending outside its field does not open the edit menu");
        Frame(first, left: true, leftPress: true);
        Frame(last, left: true);
        Frame(last, leftRelease: true);
        var selected = Selected();
        var selectedRange = Selection();
        var caret = context.State.GetCursor(Field().Id, 0);
        var at = Glyph(2);
        RightClick(at);
        check(selected.Length > 0 && Selection() == selectedRange
            && Menu() is { Bounds: { Width: > 0, Height: > 0 } } && Item("Copy field") is { SupportsInvoke: true },
            "Right click preserves existing text selection and exposes an invokable menu item");
        Press(UiKey.DownArrow);
        check(Selection() == selectedRange && context.State.GetCursor(Field().Id, 0) == caret,
            "Menu arrow navigation leaves the input caret and selection untouched");
        Press(UiKey.Enter);
        check(clipboard.Text == selected && Menu() is null && context.State.FocusedId == Field().Id && raw.Value == "Alpha Beta",
            $"Enter invokes the highlighted Copy command and restores editor focus (clipboard '{clipboard.Text}', selected '{selected}', open {Menu() is not null}, focus {context.State.FocusedId == Field().Id})");

        clipboard.Text = "!";
        var target = Glyph(1);
        RightClick(target);
        caret = context.State.GetCursor(Field().Id, -1);
        var paste = Item("Paste field") ?? throw new InvalidOperationException("The desktop menu did not offer Paste.");
        Click(Center(paste.Bounds));
        Frame();
        check(caret is > 0 and < 4 && raw.Value == "Alpha Beta".Insert(caret, "!") && Menu() is null,
            $"Right click moves a collapsed caret to its own hit position and a pointer Paste inserts there (caret {caret}, text '{raw.Value}', open {Menu() is not null}, item {paste.Bounds})");

        Click(Glyph(3));
        Press(UiKey.F10, KeyModifiers.Shift);
        var anchor = Menu();
        check(anchor is { Bounds: { Height: > 40 } } && context.State.FocusedId != Field().Id,
            "Shift+F10 opens the vertical editing popup from the focused input");
        Press(UiKey.Escape);
        check(Menu() is null && context.State.FocusedId == Field().Id, "Escape dismisses the edit menu and restores its editor");

        editor = multiline;
        Frame();
        var secondLine = Glyph(12);
        Click(secondLine);
        Press(UiKey.ContextMenu);
        check(Menu() is { } menu && menu.Bounds.Y >= secondLine.Y && Item("Select all") is { SupportsInvoke: true },
            "The menu key anchors a multiline edit menu to its current line");
        Press(UiKey.End);
        Press(UiKey.Enter);
        check(Menu() is null && Selection() == new UiTextSelection(0, lines.Value.Length),
            "The keyboard menu applies Select All to the multiline binding");

        editor = secure;
        Frame();
        Click(Center(Field().Bounds));
        Press(UiKey.A, KeyModifiers.Ctrl);
        Press(UiKey.ContextMenu);
        check(Item("Copy field") is null && Item("Cut") is null && Item("Paste field") is not null
            && Field() is { IsPassword: true, Value: null, TextInfo: null },
            "The password menu protects the value and does not offer export commands");
        Press(UiKey.Enter);
        check(secret.Value == "!" && clipboard.Text == "!" && Menu() is null, "Password Paste uses the shared edit transaction");

        editor = readOnly;
        Frame();
        Click(Glyph(1));
        Press(UiKey.A, KeyModifiers.Ctrl);
        Press(UiKey.ContextMenu);
        check(Item("Copy field") is not null && Item("Cut") is null && Item("Paste field") is null,
            "A read-only field offers Copy without offering changes");
        Press(UiKey.Escape);
    }

    private sealed class Clipboard : IUiClipboard
    {
        internal string Text = "";
        public string GetText() => Text;
        public void SetText(string text) => Text = text;
    }

    private sealed class Screen(UiWidget editor) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 24);
            editor.Render(ui);
        }
    }
}
