using Duxel.Core;
using Duxel.Material3;

internal static class Material3TouchTextSelectionTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        ControlFontFixture.Configure(context);
        var value = new UiState<string>("Alpha Beta Gamma");
        using var single = Material.TextField("Touch text", value.Binding, width: 330);
        var lines = new UiState<string>("Alpha Beta Gamma\nDelta Epsilon\nZeta Eta\nTheta Iota");
        using var multiline = Material.OutlinedTextField("Touch lines", lines.Binding,
            new Material3TextFieldOptions(LineLimits: new(MinLines: 2, MaxLines: 2)), width: 330);
        var secret = new UiState<string>("Private example");
        var showSecret = new UiState<bool>(false);
        using var secure = Material.SecureTextField("Touch password", secret.Binding,
            new Material3TextFieldOptions(ObfuscationMode: UiTextObfuscationMode.RevealLastTyped),
            width: 330, showText: showSecret.Binding);
        UiWidget editor = single;
        var time = 0d;
        UiWidgetDrawTransform? lens = null;
        void Frame(UiVector2 point = default, bool down = false, bool press = false, bool release = false,
            bool touch = true, float elapsed = 1f / 60, UiKeyEvent[]? keys = null)
        {
            time += elapsed;
            var state = new UiInputState(point, down, false, press, release, false, false,
                0, 0, keys ?? [], [], default, default) { EventTimeSeconds = time, IsTouchContact = touch };
            context.NewFrame(new(elapsed, new(560, 360), new(1, 1)), state, new(0, 0, 560, 360), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 24);
                editor.Render(ui);
            }));
            using var data = context.GetDrawData();
            lens = data.DrawLists.Select(list => list.Scene3D?.WidgetTransform)
                .FirstOrDefault(transform => transform?.ToParent.M11 == 1.65f);
        }

        UiAccessibilityNode Field(string label)
        {
            var entries = new Stack<string>();
            if (tree.Root.First is { } first)
                entries.Push(first);
            while (entries.TryPop(out var id) && tree.TryGet(id, out var item))
            {
                if (item.Node.Name == label && item.Node.Role == UiAccessibilityRole.Edit)
                    return item.Node;
                if (item.Next is { } next)
                    entries.Push(next);
                if (item.FirstChild is { } child)
                    entries.Push(child);
            }
            throw new InvalidOperationException($"Missing touch editor {label}.");
        }

        static UiVector2 Center(UiRect bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        UiVector2 Point(string label, int index) => Center(Field(label).TextLayout!.GetCharacterExtents(index));
        string Selection(string label)
        {
            var snapshot = Field(label).TextInfo!;
            return snapshot.Content.GetText(Math.Min(snapshot.CaretCharacterOffset, snapshot.AnchorCharacterOffset),
                Math.Max(snapshot.CaretCharacterOffset, snapshot.AnchorCharacterOffset));
        }

        Frame();
        var beta = Point("Touch text", 7);
        Frame(beta, down: true, press: true);
        check(context.State.TouchTextSelection.Phase == UiTouchTextPhase.Pending &&
            context.State.NextScheduledFrameTimeSeconds.HasValue, "Touching a text field schedules a long press");
        Frame(beta, release: true);
        var tap = context.State.TouchTextSelection;
        check(lens is null, "A released touch tap shows a handle without a magnifier");
        check(tap.Shown && tap.FirstHit is { Width: > 0, Height: > 0 } && tap.SecondHit.Width == 0 &&
            Selection("Touch text").Length == 0,
            "A tap displays one painted cursor handle without selecting text");
        var previous = Field("Touch text").TextInfo!.CaretUtf16;
        var cursorGrip = Center(tap.FirstHit);
        Frame(cursorGrip, down: true, press: true, elapsed: .6f);
        Frame(cursorGrip with { X = cursorGrip.X + 30 }, down: true);
        check(lens is { ParentClip: { X: >= 0, Y: >= 0, Width: > 0, Height: > 0 } },
            "A cursor drag displays a magnified sample inside the host viewport");
        Frame(cursorGrip with { X = cursorGrip.X + 30 }, release: true);
        check(lens is null, "Releasing the cursor handle dismisses the magnifier");
        check(Field("Touch text").TextInfo!.CaretUtf16 > previous && Selection("Touch text").Length == 0,
            "Dragging the cursor handle moves the caret");

        Frame(beta, down: true, press: true, elapsed: .6f);
        Frame(beta, down: true, elapsed: .55f);
        Frame(beta, release: true);
        var pair = context.State.TouchTextSelection;
        check(Selection("Touch text") == "Beta" && pair.FirstHit.Width > 0 && pair.SecondHit.Width > 0,
            "Holding a word selects it and draws both selection handles");
        var end = Center(pair.SecondHit);
        Frame(end, down: true, press: true);
        Frame(end with { X = end.X + 42 }, down: true);
        Frame(end with { X = end.X + 42 }, release: true);
        check(Selection("Touch text").StartsWith("Beta G", StringComparison.Ordinal) && value.Value == "Alpha Beta Gamma",
            "Dragging an endpoint extends selection without modifying the binding");
        Frame(keys: [new(UiKey.RightArrow, true, KeyModifiers.None)]);
        check(!context.State.TouchTextSelection.Shown && Selection("Touch text").Length == 0,
            "Keyboard navigation dismisses touch handles and collapses the selection");
        Frame(keys: [new(UiKey.RightArrow, false, KeyModifiers.None)]);

        Frame(beta, down: true, press: true, touch: false, elapsed: .6f);
        Frame(beta, release: true, touch: false);
        Frame(beta, down: true, press: true, touch: false);
        Frame(beta, release: true, touch: false);
        var mouseSelected = Selection("Touch text");
        check(mouseSelected == "Beta" && !context.State.TouchTextSelection.Shown,
            $"Mouse double click selects a word with no touch affordance (selected '{mouseSelected}', clicks {context.State.WidgetClickCount})");

        Frame(beta, down: true, press: true, elapsed: .6f);
        Frame(beta, release: true);
        Frame(beta, down: true, press: true);
        check(Selection("Touch text") == "Beta" && context.State.TouchTextSelection.Phase == UiTouchTextPhase.Word,
            "A second tap immediately starts word selection");
        var gamma = Point("Touch text", 13);
        Frame(gamma, down: true);
        Frame(gamma, release: true);
        check(Selection("Touch text") == "Beta Gamma", "Dragging from the second tap extends selection by whole words");
        value.Value = "Replaced";
        Frame();
        check(context.State.TouchTextSelection.Owner is null, "Replacing the value removes handles from the old input");
        var cancelAt = Point("Touch text", 2);
        var selectionBeforeCancel = Selection("Touch text");
        var caretBeforeCancel = Field("Touch text").TextInfo!.CaretUtf16;
        Frame(cancelAt, down: true, press: true);
        Frame(cancelAt, release: true, touch: false);
        check(context.State.TouchTextSelection.Owner is null && Selection("Touch text") == selectionBeforeCancel
            && Field("Touch text").TextInfo!.CaretUtf16 == caretBeforeCancel,
            "Cancelling a touch contact does not turn it into a tap");

        editor = multiline;
        Frame();
        beta = Point("Touch lines", 7);
        Frame(beta, down: true, press: true);
        Frame(beta, down: true, elapsed: .55f);
        Frame(beta, release: true);
        pair = context.State.TouchTextSelection;
        var multilineSelected = Selection("Touch lines");
        check(multilineSelected == "Beta" && pair.SecondHit.Width > 0,
            $"The multiline editor paints its selection handles (selected '{multilineSelected}', handle {pair.SecondHit})");
        end = Center(pair.SecondHit);
        var onSecondLine = Point("Touch lines", 23);
        var move = new UiVector2(end.X + onSecondLine.X - pair.SecondAnchor.X,
            end.Y + onSecondLine.Y - pair.SecondAnchor.Y);
        Frame(end, down: true, press: true);
        Frame(move, down: true);
        check(lens is not null, "An endpoint drag to the next line displays a magnified sample");
        Frame(move, release: true);
        check(Selection("Touch lines").Contains("\nDelta", StringComparison.Ordinal),
            "A multiline selection handle crosses a line break");
        var glyph = Field("Touch lines").TextLayout!.GetCharacterExtents(4);
        var pan = Center(glyph);
        Frame(pan, down: true, press: true);
        Frame(pan with { Y = pan.Y - 36 }, down: true, elapsed: .1f);
        Frame(pan with { Y = pan.Y - 36 }, release: true);
        check(Field("Touch lines").TextLayout!.GetCharacterExtents(4).Y < glyph.Y && !context.State.TouchTextSelection.Shown,
            "Moving before the long press pans the multiline editor without displaying handles");

        var clipboard = new Clipboard();
        context.SetClipboard(clipboard);
        var formatted = new UiState<string>("Alpha");
        var editOptions = new Material3TextFieldOptions(
            InputRules: new(LetterCase: UiTextInputCase.Uppercase),
            DisplayGrouping: new(GroupSize: 2, Separator: "-"),
            ToolbarLabels: new(Name: "Edit text", Copy: "Copy selection"));
        using var toolbarEditor = Material.OutlinedTextField("Toolbar editor", formatted.Binding, editOptions, width: 330);
        using var readonlyEditor = Material.OutlinedTextField("Read only", formatted.Binding, editOptions, width: 330, readOnly: true);
        using var multiEditor = Material.TextField("Toolbar multiline", formatted.Binding,
            editOptions with { LineLimits = new(2, 3), DisplayGrouping = null }, width: 330);

        void Hold(UiVector2 at)
        {
            Frame(at, down: true, press: true, elapsed: .6f);
            Frame(at, down: true, elapsed: .55f);
            Frame(at, release: true);
        }
        bool Has(UiTextEditCommand command) => context.State.TouchTextSelection is { ToolbarRequested: true, Toolbar: { } menu }
            && menu.Buttons.AsSpan(0, menu.Count).ToArray().Any(button => button.Action == command);
        void Press(UiTextEditCommand command)
        {
            var menu = context.State.TouchTextSelection.Toolbar!;
            var button = menu.Buttons.AsSpan(0, menu.Count).ToArray().Single(button => button.Action == command);
            var at = Center(button.Bounds);
            Frame(at, down: true, press: true);
            Frame(at, release: true);
        }

        editor = secure;
        Frame();
        var password = Field("Touch password");
        var passwordPoint = Center(password.Bounds) with { X = password.Bounds.X + 45 };
        clipboard.Text = "replacement";
        Frame(passwordPoint, down: true, press: true, elapsed: .6f);
        Frame(passwordPoint, down: true, elapsed: .55f);
        var protectedSelection = context.State.GetSelection(password.Id);
        check(lens is not null && Math.Abs(protectedSelection.End - protectedSelection.Start) == secret.Value.Length,
            "Password touch magnifies the displayed masks and uses their word boundaries instead of the secret");
        Frame(passwordPoint, release: true);
        check(Has(UiTextEditCommand.Paste) && !Has(UiTextEditCommand.Copy)
            && !Has(UiTextEditCommand.Cut) && !Has(UiTextEditCommand.SelectAll),
            "A fully selected password offers only Paste from a populated clipboard");
        Press(UiTextEditCommand.Paste);
        var passwordBuffer = context.State.GetEditBuffer(password.Id, secret.Value);
        check(secret.Value == "replacement" && clipboard.Text == "replacement" && passwordBuffer.RevealDeadline == 0
            && passwordBuffer.VisualText(secret.Value) == new string('•', secret.Value.Length),
            "Touch paste replaces a password without copying or briefly revealing characters");
        Frame(passwordPoint, down: true, press: true, elapsed: .6f);
        Frame(passwordPoint, release: true);
        var passwordGrip = Center(context.State.TouchTextSelection.FirstHit);
        var oldCaret = context.State.GetCursor(password.Id, 0);
        Frame(passwordGrip, down: true, press: true);
        Frame(passwordGrip with { X = passwordGrip.X + 20 }, down: true);
        Frame(passwordGrip with { X = passwordGrip.X + 20 }, release: true);
        check(context.State.GetCursor(password.Id, 0) > oldCaret, "A password touch handle moves the caret across the masks");

        showSecret.Value = true;
        secret.Value = "Visible example";
        Frame();
        Hold(passwordPoint);
        password = Field("Touch password");
        check(password is { IsPassword: true, Value: null, TextInfo: null, TextLayout: null } &&
            Has(UiTextEditCommand.Paste) && Has(UiTextEditCommand.SelectAll)
            && !Has(UiTextEditCommand.Copy) && !Has(UiTextEditCommand.Cut),
            "An explicitly shown password keeps protected accessibility and touch menu actions");
        Press(UiTextEditCommand.SelectAll);
        protectedSelection = context.State.GetSelection(password.Id);
        check(Math.Abs(protectedSelection.End - protectedSelection.Start) == secret.Value.Length
            && Has(UiTextEditCommand.Paste) && !Has(UiTextEditCommand.SelectAll),
            "Password Select All leaves Paste available and does not export the selected text");
        clipboard.Text = "";

        editor = toolbarEditor;
        Frame();
        Hold(Point("Toolbar editor", 2));
        check(Has(UiTextEditCommand.Copy) && Has(UiTextEditCommand.Cut)
            && !Has(UiTextEditCommand.Paste) && !Has(UiTextEditCommand.SelectAll),
            "A full editable selection offers only copy and cut for an empty clipboard");
        Press(UiTextEditCommand.Copy);
        check(clipboard.Text == "Al-ph-a" && formatted.Value == "Alpha" && Selection("Toolbar editor").Length == 0
            && !context.State.TouchTextSelection.ToolbarRequested,
            $"Touch copy copies the displayed projection, collapses and dismisses (clipboard '{clipboard.Text}', focus '{context.State.FocusedId}')");
        var caretGrip = Center(context.State.TouchTextSelection.FirstHit);
        Frame(caretGrip, down: true, press: true);
        Frame(caretGrip, release: true);
        check(Has(UiTextEditCommand.Paste) && Has(UiTextEditCommand.SelectAll) && !Has(UiTextEditCommand.Copy),
            "A stationary cursor-handle tap reopens the toolbar with the new clipboard availability");
        Frame(caretGrip, down: true, press: true);
        Frame(caretGrip, release: true);
        check(!context.State.TouchTextSelection.ToolbarRequested, "Tapping the cursor handle again dismisses the toolbar");
        Hold(Point("Toolbar editor", 2));
        Press(UiTextEditCommand.Paste);
        check(formatted.Value == "AL-PH-A", "Touch paste applies the shared input transformation");
        formatted.Value = "Alpha";
        Frame();
        Hold(Point("Toolbar editor", 2));
        var cut = context.State.TouchTextSelection.Toolbar!.Buttons[0];
        check(tree.TryGet(cut.Id, out var cutNode) && cutNode.Node.SupportsInvoke
            && tree.RequestAction(cut.Id, cutNode.RuntimeId, UiAccessibilityAction.Invoke, wait: false) == UiAccessibilityResult.Success,
            "Touch cut publishes an invokable accessibility button");
        Frame();
        check(formatted.Value.Length == 0 && clipboard.Text == "Al-ph-a",
            "Invoking touch cut edits the binding and preserves the displayed selection on the clipboard");
        Hold(Center(Field("Toolbar editor").Bounds));
        check(Has(UiTextEditCommand.Paste) && !Has(UiTextEditCommand.Copy), "An empty field offers paste on a long press");
        Press(UiTextEditCommand.Paste);
        check(formatted.Value == "AL-PH-A", "Touch paste can insert into an empty editor");

        formatted.Value = "Alpha Beta";
        editor = readonlyEditor;
        Frame();
        Hold(Point("Read only", 2));
        check(Has(UiTextEditCommand.Copy) && Has(UiTextEditCommand.SelectAll)
            && !Has(UiTextEditCommand.Cut) && !Has(UiTextEditCommand.Paste), "Read-only touch actions exclude edits");
        Press(UiTextEditCommand.SelectAll);
        check(Selection("Read only") == Field("Read only").TextInfo!.Content.Text && !Has(UiTextEditCommand.SelectAll)
            && Has(UiTextEditCommand.Copy), "Select All keeps the toolbar open with the new selection");

        formatted.Value = "Alpha\nBeta";
        clipboard.Text = "one\ntwo";
        editor = multiEditor;
        Frame();
        Hold(Point("Toolbar multiline", 0));
        Press(UiTextEditCommand.SelectAll);
        Press(UiTextEditCommand.Paste);
        check(formatted.Value == "ONE\nTWO", "The multiline toolbar shares editing commands and preserves line breaks");
    }

    private sealed class Screen(Action<UiImmediateContext> render) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => render(ui);
    }

    private sealed class Clipboard : IUiClipboard
    {
        public string Text = string.Empty;
        public string GetText() => Text;
        public void SetText(string text) => Text = text;
    }
}
