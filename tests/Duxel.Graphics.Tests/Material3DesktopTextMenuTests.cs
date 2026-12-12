using Duxel.Core;
using Duxel.Material3;

internal static class Material3DesktopTextMenuTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var primaryContext = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var primaryTree = new UiAccessibilityTree();
        var context = primaryContext;
        var tree = primaryTree;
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
        check(!context.State.NavCursorVisible, "A pointer-opened Material edit menu does not show keyboard focus styling");
        Press(UiKey.DownArrow);
        check(context.State.NavCursorVisible, "Keyboard navigation in the pointer-opened Material edit menu reveals focus styling");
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
        check(anchor is { Bounds: { Height: > 40 } } && context.State.FocusedId != Field().Id && context.State.NavCursorVisible,
            "Shift+F10 opens the vertical editing popup with keyboard focus styling");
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

        var processed = new List<UiTextProcessingRequest>();
        context.SetTextProcessingActions([new("Inspect text", processed.Add)]);
        var readOnlySelection = Selection();
        RightClick(Glyph(2));
        check(Item("Inspect text") is { SupportsInvoke: true }, "A right-click menu exposes registered text actions");
        Click(Center(Item("Inspect text")!.Value.Bounds));
        Frame();
        check(processed.SequenceEqual(new[] { new UiTextProcessingRequest(raw.Value, true, false) })
            && Selection() == readOnlySelection && Menu() is null && context.State.FocusedId == Field().Id,
            "A pointer action receives the selected read-only text and preserves the selection and focus");

        editor = single;
        Frame();
        Click(Glyph(1));
        Press(UiKey.ContextMenu);
        check(Item("Inspect text") is null, "A collapsed caret does not offer a text processing action");
        Press(UiKey.Escape);

        editor = multiline;
        Frame();
        Click(Glyph(12));
        Press(UiKey.A, KeyModifiers.Ctrl);
        Press(UiKey.ContextMenu);
        Press(UiKey.End);
        Press(UiKey.Enter);
        check(processed.Count == 2 && processed[1] == new UiTextProcessingRequest(lines.Value, false, false)
            && Selection() == new UiTextSelection(0, lines.Value.Length),
            "A keyboard action gets the complete multiline selection, including its newline");

        Press(UiKey.ContextMenu);
        context.SetTextProcessingActions([new("Other action", processed.Add)]);
        Press(UiKey.Enter);
        check(processed.Count == 2 && Menu() is null, "Replacing registrations invalidates open actions before invocation");

        editor = secure;
        secret.Value = "Secret";
        Frame();
        Click(Center(Field().Bounds));
        Press(UiKey.A, KeyModifiers.Ctrl);
        Press(UiKey.ContextMenu);
        Press(UiKey.End);
        Press(UiKey.Enter);
        check(processed.Count == 3 && processed[2] == new UiTextProcessingRequest("••••••", false, true)
            && secret.Value == "Secret" && clipboard.Text == "!", "An obscured password action only receives masks and changes neither field nor clipboard");

        var classified = new List<string>();
        var suggestions = new UiSmartTextClassification(Actions:
        [
            new("Inspect address", request => classified.Add("inspect " + request.Text)),
            new("Address details", request => classified.Add("details " + request.Text))
        ]);
        var delayed = new TaskCompletionSource<UiSmartTextClassification?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = new System.Collections.Concurrent.ConcurrentQueue<(UiSmartTextSelectionRequest Request, bool Suggest)>();
        var classifier = new Material3TestTextClassifier((request, suggest, _) =>
        {
            requests.Enqueue((request, suggest));
            return new(delayed.Task);
        });
        context.SetSmartTextSelectionProvider(classifier);
        void ReceiveClassification(UiSmartTextClassification? result)
        {
            var pending = context.State.SmartTextSelection ?? throw new InvalidOperationException("No menu classification was requested.");
            delayed.SetResult(result);
            if (!SpinWait.SpinUntil(() => pending.Completion.IsCompleted, TimeSpan.FromSeconds(2)))
                throw new InvalidOperationException("Menu classification did not finish.");
            Frame();
        }

        editor = readOnly;
        Frame();
        Click(Glyph(1));
        Press(UiKey.A, KeyModifiers.Ctrl);
        RightClick(Glyph(2));
        check(Item("Copy field") is not null && Item("Inspect address") is null,
            "Existing edit commands are usable before desktop classification finishes");
        Press(UiKey.Home);
        ReceiveClassification(suggestions);
        var primary = Item("Inspect address")!.Value.Bounds;
        var copy = Item("Copy field")!.Value.Bounds;
        var secondary = Item("Address details")!.Value.Bounds;
        var app = Item("Other action")!.Value.Bounds;
        check(primary.Y < copy.Y && copy.Y < secondary.Y && secondary.Y < app.Y
            && copy.Y - primary.Y > primary.Height && secondary.Y - copy.Y > copy.Height
            && requests.SequenceEqual(new[] { (new UiSmartTextSelectionRequest(raw.Value, new(0, raw.Value.Length)), false) }),
            "Desktop classification orders primary, divided stock and secondary commands, then application actions");
        Press(UiKey.Enter);
        check(classified.Count == 0 && clipboard.Text == raw.Value && Menu() is null,
            "Adding a primary recommendation preserves the keyboard's previously focused edit command");

        delayed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Press(UiKey.A, KeyModifiers.Ctrl);
        RightClick(Glyph(2));
        ReceiveClassification(suggestions);
        var keptSelection = Selection();
        Click(Center(Item("Address details")!.Value.Bounds));
        Frame();
        check(classified.SequenceEqual(new[] { "details " + raw.Value }) && Selection() == keptSelection && Menu() is null,
            "Clicking a classified menu command invokes it with the selected text and leaves the selection intact");

        delayed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        editor = multiline;
        Frame();
        Click(Glyph(12));
        Press(UiKey.A, KeyModifiers.Ctrl);
        Press(UiKey.ContextMenu);
        var canceled = context.State.SmartTextSelection ?? throw new InvalidOperationException("No keyboard menu classification was requested.");
        Press(UiKey.Escape);
        delayed.SetResult(suggestions);
        Frame();
        check(canceled.Cancellation.IsCancellationRequested && context.State.SmartTextSelection is null
            && Menu() is null && context.State.SmartTextSelectionActions is null,
            "Closing a menu cancels its classification and an old response cannot reopen it");

        delayed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Press(UiKey.ContextMenu);
        var oldText = context.State.SmartTextSelection ?? throw new InvalidOperationException("No classification to replace.");
        lines.Value = "A new value";
        Frame();
        delayed.SetResult(suggestions);
        Frame();
        check(oldText.Cancellation.IsCancellationRequested && Item("Inspect address") is null && Menu() is null,
            "Changing an open menu's text discards a pending recommendation for the previous value");

        using var recommendationOnly = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var recommendationTree = new UiAccessibilityTree();
        using var recommendationEditor = Material.OutlinedTextField("Editor", raw.Binding, options, width: 330, readOnly: true);
        context = recommendationOnly;
        tree = recommendationTree;
        editor = recommendationEditor;
        context.SetAccessibilityTree(tree);
        context.SetSmartTextSelectionProvider(classifier);
        ControlFontFixture.Configure(context);
        delayed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Frame();
        Click(Glyph(1));
        Press(UiKey.A, KeyModifiers.Ctrl);
        RightClick(Glyph(1));
        check(Menu() is null && context.State.SmartTextSelection is not null, "An empty edit menu waits for pending recommendations without opening a blank popup");
        ReceiveClassification(suggestions);
        check(Menu() is not null && Item("Inspect address") is not null && Item("Copy field") is null,
            "An edit menu with only recommendations opens when classification finishes");

        Press(UiKey.Escape);
        context.SetSmartTextSelectionProvider(null);
        context.SetTextProcessingActions([new("Host command", _ => { })]);
        var source = new Material3TestActionSource { Actions = [new("Installed command", processed.Add)] };
        context.SetTextProcessingActionSource(source);
        Click(Glyph(0));
        RightClick(Glyph(0));
        check(source.Reads == 0 && Item("Installed command") is null, "A caret-only menu never asks the installed handler catalog");
        Press(UiKey.Escape);
        Press(UiKey.A, KeyModifiers.Ctrl);
        RightClick(Glyph(2));
        var hostCommand = Item("Host command")!.Value.Bounds;
        var externalCommand = Item("Installed command")!.Value.Bounds;
        source.Actions = [new("Replacement command", processed.Add)];
        Frame();
        check(source.Reads == 1 && externalCommand.Y - hostCommand.Y > hostCommand.Height && Item("Replacement command") is null,
            "Discovered commands are separated from host commands and stay stable until the menu is dismissed");
        Press(UiKey.Escape);
        RightClick(Glyph(2));
        check(source.Reads == 2 && Item("Installed command") is null && Item("Replacement command") is not null,
            "Reopening a desktop selection menu uses the current installed handler catalog");
        Click(Center(Item("Replacement command")!.Value.Bounds));
        Frame();
        check(processed.Count == 4 && processed[^1] == new UiTextProcessingRequest(raw.Value, true, false)
            && Selection().HasSelection && Menu() is null, "Invoking a discovered entry passes the selected text without replacing it");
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

internal sealed class Material3TestTextClassifier(
    Func<UiSmartTextSelectionRequest, bool, CancellationToken, ValueTask<UiSmartTextClassification?>> classify) : IUiSmartTextClassificationProvider
{
    public ValueTask<UiSmartTextClassification?> ClassifyTextAsync(UiSmartTextSelectionRequest request, bool suggestSelection,
        CancellationToken cancellationToken) => classify(request, suggestSelection, cancellationToken);
}

internal sealed class Material3TestActionSource : IUiTextProcessingActionSource
{
    internal int Reads { get; private set; }
    internal UiTextProcessingAction[] Actions { get; set; } = [];

    public IReadOnlyList<UiTextProcessingAction> GetActions()
    {
        Reads++;
        return Actions;
    }
}
