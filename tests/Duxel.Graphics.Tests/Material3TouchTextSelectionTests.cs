using Duxel.Core;
using Duxel.Material3;

internal static class Material3TouchTextSelectionTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        var ime = new SingleLineImeTests.Handler();
        context.SetImeHandler(ime);
        var feedback = new List<UiHapticFeedbackKind>();
        context.SetHapticFeedback(feedback.Add);
        ControlFontFixture.Configure(context);
        var value = new UiState<string>("Alpha Beta Gamma");
        var handleColor = new UiColor(103, 80, 164);
        var selectionColors = new Material3TextFieldColors(ErrorCursor: new(241, 89, 17)) { SelectionHandle = handleColor };
        using var single = Material.TextField("Touch text", value.Binding,
            new Material3TextFieldOptions(Colors: selectionColors), width: 330, invalid: true);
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
        var viewport = new UiVector2(560, 360);
        UiWidgetDrawTransform? lens = null;
        UiVector2[] handleVertices = [];
        void Frame(UiVector2 point = default, bool down = false, bool press = false, bool release = false,
            bool touch = true, float elapsed = 1f / 60, UiKeyEvent[]? keys = null)
        {
            time += elapsed;
            var state = new UiInputState(point, down, false, press, release, false, false,
                0, 0, keys ?? [], [], default, default) { EventTimeSeconds = time, IsTouchContact = touch };
            context.NewFrame(new(elapsed, viewport, new(1, 1)), state, new(0, 0, viewport.X, viewport.Y), UiTextSettings.Default);
            context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 24);
                editor.Render(ui);
            }));
            using var data = context.GetDrawData();
            lens = data.DrawLists.Select(list => list.Scene3D?.WidgetTransform)
                .FirstOrDefault(transform => transform?.ToParent.M11 == 1.25f);
            handleVertices = data.DrawLists.SelectMany(list => list.Vertices)
                .Where(vertex => vertex.Color == handleColor).Select(vertex => vertex.Position).ToArray();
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
        check(ime.KeyboardShows == 0, "Touch down waits for a completed edit tap before showing the software keyboard");
        check(context.State.TouchTextSelection.Phase == UiTouchTextPhase.Pending &&
            context.State.NextScheduledFrameTimeSeconds.HasValue, "Touching a text field schedules a long press");
        Frame(beta, release: true);
        check(ime.KeyboardShows == 1 && ime.ShownInput == Field("Touch text").Id && ime.Owner == ime.ShownInput,
            "A Material text tap requests the software keyboard for its live input owner");
        var tap = context.State.TouchTextSelection;
        check(feedback.Count == 0, "A single touch tap does not request haptic feedback");
        check(lens is null, "A released touch tap shows a handle without a magnifier");
        check(tap.Shown && tap.FirstHit is { Width: > 0, Height: > 0 } && tap.SecondHit.Width == 0 &&
            Selection("Touch text").Length == 0,
            "A tap displays one painted cursor handle without selecting text");
        check(handleVertices.Length == 29 && tap.FirstHit is { Width: 40, Height: 40 }
            && GripSize(handleVertices) is { X: > 20 and < 21.1f, Y: > 24.9f and < 25.1f },
            "The cursor handle uses its selection color and Android footprint, independently of the error caret");
        var previous = Field("Touch text").TextInfo!.CaretUtf16;
        var cursorGrip = Center(tap.FirstHit);
        var singleBounds = Field("Touch text").Bounds;
        check(cursorGrip.Y > singleBounds.Y + singleBounds.Height,
            "The cursor handle has a hit target below the input frame");
        Frame(cursorGrip, down: true, press: true, elapsed: .6f);
        Frame(cursorGrip with { X = cursorGrip.X + 30 }, down: true);
        Frame(cursorGrip with { X = cursorGrip.X + 30 }, down: true);
        check(lens is { ParentClip: { X: >= 0, Y: >= 0, Width: > 0, Height: > 0 } },
            "A cursor drag displays a magnified sample inside the host viewport");
        Frame(cursorGrip with { X = cursorGrip.X + 30 }, release: true);
        check(ime.KeyboardShows == 1, "Dragging a selection handle does not request the software keyboard again");
        check(lens is null, "Releasing the cursor handle dismisses the magnifier");
        check(Field("Touch text").TextInfo!.CaretUtf16 > previous && Selection("Touch text").Length == 0,
            "Dragging the cursor handle moves the caret");
        check(feedback.SequenceEqual(new[] { UiHapticFeedbackKind.TextHandleMove }),
            "A cursor handle requests feedback only when its caret position changes");

        feedback.Clear();
        Frame(beta, down: true, press: true, elapsed: .6f);
        Frame(beta, down: true, elapsed: .55f);
        Frame(beta, release: true);
        var pair = context.State.TouchTextSelection;
        check(Selection("Touch text") == "Beta" && pair.FirstHit.Width > 0 && pair.SecondHit.Width > 0,
            "Holding a word selects it and draws both selection handles");
        check(feedback.SequenceEqual(new[] { UiHapticFeedbackKind.LongPress }),
            "A recognized touch hold requests long-press feedback once");
        check(handleVertices.Length == 58 && pair.FirstHit is { Width: 40, Height: 40 }
            && pair.SecondHit is { Width: 40, Height: 40 }
            && GripSize(handleVertices[..29]) is { X: > 24.9f and < 25.1f, Y: > 24.9f and < 25.1f }
            && GripSize(handleVertices[29..]) is { X: > 24.9f and < 25.1f, Y: > 24.9f and < 25.1f },
            "Both word selection handles draw the Android footprint inside separate touch targets");
        var end = Center(pair.SecondHit);
        feedback.Clear();
        Frame(end, down: true, press: true);
        Frame(end with { X = end.X + 42 }, down: true);
        Frame(end with { X = end.X + 42 }, down: true);
        Frame(end with { X = end.X + 42 }, release: true);
        check(Selection("Touch text").StartsWith("Beta G", StringComparison.Ordinal) && value.Value == "Alpha Beta Gamma",
            "Dragging an endpoint extends selection without modifying the binding");
        check(feedback.SequenceEqual(new[] { UiHapticFeedbackKind.TextHandleMove }),
            "The selection handle requests feedback when the selected range changes");
        Frame(keys: [new(UiKey.RightArrow, true, KeyModifiers.None)]);
        check(!context.State.TouchTextSelection.Shown && Selection("Touch text").Length == 0,
            "Keyboard navigation dismisses touch handles and collapses the selection");
        Frame(keys: [new(UiKey.RightArrow, false, KeyModifiers.None)]);
        feedback.Clear();

        Frame(beta, down: true, press: true, touch: false, elapsed: .6f);
        Frame(beta, release: true, touch: false);
        Frame(beta, down: true, press: true, touch: false);
        Frame(beta, release: true, touch: false);
        var mouseSelected = Selection("Touch text");
        check(mouseSelected == "Beta" && !context.State.TouchTextSelection.Shown,
            $"Mouse double click selects a word with no touch affordance (selected '{mouseSelected}', clicks {context.State.WidgetClickCount})");
        check(feedback.Count == 0, "A mouse double click does not request touch feedback");

        Frame(beta, down: true, press: true, elapsed: .6f);
        Frame(beta, release: true);
        Frame(beta, down: true, press: true);
        check(Selection("Touch text") == "Beta" && context.State.TouchTextSelection.Phase == UiTouchTextPhase.Word,
            "A second tap immediately starts word selection");
        check(feedback.SequenceEqual(new[] { UiHapticFeedbackKind.LongPress }),
            "A touch double tap requests the same feedback as a hold");
        var gamma = Point("Touch text", 13);
        Frame(gamma, down: true);
        Frame(gamma, release: true);
        check(Selection("Touch text") == "Beta Gamma", "Dragging from the second tap extends selection by whole words");
        value.Value = "Replaced";
        Frame();
        check(context.State.TouchTextSelection.Owner is null, "Replacing the value removes handles from the old input");
        var cancelAt = Point("Touch text", 2);
        feedback.Clear();
        var selectionBeforeCancel = Selection("Touch text");
        var caretBeforeCancel = Field("Touch text").TextInfo!.CaretUtf16;
        Frame(cancelAt, down: true, press: true);
        Frame(cancelAt, release: true, touch: false);
        check(context.State.TouchTextSelection.Owner is null && Selection("Touch text") == selectionBeforeCancel
            && Field("Touch text").TextInfo!.CaretUtf16 == caretBeforeCancel,
            "Cancelling a touch contact does not turn it into a tap");
        check(feedback.Count == 0, "Cancelling a touch before it selects text is silent");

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
        var firstLineLens = lens?.ParentClip;
        Frame(move, down: true);
        var firstCrossing = lens?.ParentClip;
        Frame(move, down: true, elapsed: .045f);
        var duringCrossing = lens?.ParentClip;
        Frame(move, down: true, elapsed: .23f);
        var secondLineLens = lens?.ParentClip;
        check(firstLineLens is { Width: 100, Height: 48 } beforeLens
            && firstCrossing is { } start && duringCrossing is { } during && secondLineLens is { } after
            && MathF.Abs(start.Y - beforeLens.Y) < .3f && start.Y < during.Y && during.Y < after.Y
            && MathF.Abs(after.X - start.X) < .25f,
            $"A multiline drag moves the magnifier horizontally at once and animates its vertical position ({firstLineLens}, {firstCrossing}, {duringCrossing}, {secondLineLens})");
        Frame(move, release: true);
        check(lens is null && Selection("Touch lines").Contains("\nDelta", StringComparison.Ordinal),
            "Releasing the multiline handle hides the magnifier and preserves the selection across a line break");
        check(!context.State.TouchTextSelection.Pan.IsCoasting, "Releasing a selection handle never flings the editor");
        var glyph = Field("Touch lines").TextLayout!.GetCharacterExtents(4);
        var pan = Center(glyph);
        feedback.Clear();
        Frame(pan, down: true, press: true);
        Frame(pan with { Y = pan.Y - 36 }, down: true, elapsed: .1f);
        Frame(pan with { Y = pan.Y - 36 }, release: true);
        check(Field("Touch lines").TextLayout!.GetCharacterExtents(4).Y < glyph.Y && !context.State.TouchTextSelection.Shown,
            "Moving before the long press pans the multiline editor without displaying handles");
        check(feedback.Count == 0, "A scroll gesture does not request haptic feedback");
        check(context.State.TouchTextSelection.Pan.IsCoasting, "A quick swipe continues after the finger is lifted");
        Frame(pan, down: true, press: true);
        check(!context.State.TouchTextSelection.Pan.IsCoasting, "Touching the editor again stops the fling");
        var stopped = pan with { Y = pan.Y + 24 };
        Frame(stopped, down: true);
        Frame(stopped, down: true, elapsed: .2f);
        Frame(stopped, release: true);
        check(!context.State.TouchTextSelection.Pan.IsCoasting, "Holding still before release does not launch a fling");

        var clipboard = new Clipboard();
        context.SetClipboard(clipboard);
        var formatted = new UiState<string>("Alpha");
        var editOptions = new Material3TextFieldOptions(
            InputRules: new(LetterCase: UiTextInputCase.Uppercase),
            DisplayGrouping: new(GroupSize: 2, Separator: "-"),
            ToolbarLabels: new Material3TextToolbarLabels(Name: "Edit text", Copy: "Copy selection") { TextActions = "More text actions" });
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

        clipboard.Text = "Clip";
        foreach (var (widget, title, binding) in new[]
        {
            (single, "Touch text", value),
            (multiline, "Touch lines", lines),
            (secure, "Touch password", secret)
        })
        {
            editor = widget;
            binding.Value = "Alpha Beta Gamma";
            Frame();
            var before = Field(title);
            var rowY = ReferenceEquals(widget, multiline) ? Point(title, 7).Y
                : ReferenceEquals(widget, secure) ? Center(before.Bounds).Y + 5 : Point(title, 7).Y;
            Hold(new(before.Bounds.X + before.Bounds.Width - 24, rowY));
            var cursor = context.State.GetSelection(before.Id);
            var handles = context.State.TouchTextSelection;
            check(cursor.Start == binding.Value.Length && cursor.End == cursor.Start
                && handles.FirstHit.Width > 0 && handles.SecondHit.Width == 0
                && Has(UiTextEditCommand.Paste) && Has(UiTextEditCommand.SelectAll)
                && !Has(UiTextEditCommand.Copy) && !Has(UiTextEditCommand.Cut),
                $"Holding after the final glyph in {title} keeps the caret and opens the insertion menu");
            Press(UiTextEditCommand.Paste);
            check(binding.Value == "Alpha Beta GammaClip",
                $"Pasting after holding in blank space in {title} appends without replacing text");
        }
        secret.Value = "Private example";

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

        var processed = new List<(string Label, UiTextProcessingRequest Request)>();
        context.SetTextProcessingActions([
            new("Inspect selection", request => processed.Add(("inspect", request))),
            new("Analyze selection", request => processed.Add(("analyze", request)))]);
        clipboard.Text = "";
        formatted.Value = "Alpha";
        editor = toolbarEditor;
        Frame();
        Hold(Point("Toolbar editor", 2));
        check(Has(UiTextEditCommand.TextActions) && tree.CaptureSnapshot().Elements.Any(element =>
            element.Node is { Name: "More text actions", Role: UiAccessibilityRole.Button, SupportsInvoke: true }),
            "A selected word exposes the localizable touch overflow button to accessibility");
        Press(UiTextEditCommand.TextActions);
        var snapshot = tree.CaptureSnapshot().Elements;
        var item = snapshot.SingleOrDefault(element => element.Node is { Name: "Analyze selection", Role: UiAccessibilityRole.MenuItem });
        check(item.Node.SupportsInvoke && snapshot.Any(element => element.Node.Name == "Inspect selection"),
            "Touch overflow offers both registered actions");
        var at = Center(item.Node.Bounds);
        Frame(at, down: true, press: true);
        Frame(at, release: true);
        check(processed.SequenceEqual(new[] { ("analyze", new UiTextProcessingRequest("Al-ph-a", false, false)) })
            && formatted.Value == "Alpha" && Selection("Toolbar editor") == "Al-ph-a" && clipboard.Text == "",
            "A touch action receives the display projection and preserves selection, source value, and clipboard");

        editor = secure;
        secret.Value = "Visible example";
        showSecret.Value = true;
        Frame();
        Hold(passwordPoint);
        Press(UiTextEditCommand.SelectAll);
        Press(UiTextEditCommand.TextActions);
        item = tree.CaptureSnapshot().Elements.Single(element => element.Node is { Name: "Inspect selection", Role: UiAccessibilityRole.MenuItem });
        check(tree.RequestAction(item.Node.Id, item.RuntimeId, UiAccessibilityAction.Invoke, wait: false) == UiAccessibilityResult.Success,
            "A password text action can be invoked through accessibility");
        Frame();
        check(processed.Count == 2 && processed[1] == ("inspect", new UiTextProcessingRequest(new string('•', secret.Value.Length), false, true))
            && secret.Value == "Visible example", "An explicitly shown password still supplies only masks to touch text actions");

        var requests = new System.Collections.Concurrent.ConcurrentQueue<UiSmartTextSelectionRequest>();
        context.SetSmartTextSelectionProvider(new SmartSelection((request, _) =>
        {
            requests.Enqueue(request);
            return ValueTask.FromResult<UiTextSelection?>(new(6, request.Text.Length));
        }));
        void FinishSmartSelection()
        {
            var pending = context.State.SmartTextSelection ?? throw new InvalidOperationException("No smart selection request was dispatched.");
            if (!SpinWait.SpinUntil(() => pending.Completion.IsCompleted, TimeSpan.FromSeconds(2)))
                throw new InvalidOperationException("The smart selection work did not finish.");
            Frame();
        }

        editor = single;
        value.Value = "Alpha Beta Gamma";
        Frame();
        beta = Point("Touch text", 7);
        Frame(beta, down: true, press: true, elapsed: .6f);
        Frame(beta, down: true, elapsed: .55f);
        check(Selection("Touch text") == "Beta" && context.State.SmartTextSelection is null,
            "Holding selects a word before requesting smart selection");
        Frame(beta, release: true);
        FinishSmartSelection();
        check(requests.TryDequeue(out var request) && request == new UiSmartTextSelectionRequest(value.Value, new(6, 10))
            && Selection("Touch text") == "Beta Gamma" && value.Value == "Alpha Beta Gamma" && Has(UiTextEditCommand.Copy),
            "Releasing a long press asynchronously extends the visible selection and keeps its editing toolbar");

        Frame(beta, touch: false);
        check(Selection("Touch text") == "Beta Gamma" && context.State.TouchTextSelection.Owner is null
            && handleVertices.Length == 0 && !Has(UiTextEditCommand.Copy),
            "Switching to the mouse hides touch grips and the toolbar without collapsing the selection");

        Frame(beta, down: true, press: true, touch: false, elapsed: .6f);
        Frame(beta, release: true, touch: false);
        Frame(beta, down: true, press: true, touch: false);
        check(Selection("Touch text") == "Beta" && context.State.SmartTextSelection is null, "Mouse double-click waits for release before asking for a range");
        Frame(beta, release: true, touch: false);
        FinishSmartSelection();
        check(requests.TryDequeue(out request) && request.Selection == new UiTextSelection(6, 10)
            && Selection("Touch text") == "Beta Gamma" && !context.State.TouchTextSelection.Shown,
            "Mouse double-click applies the same suggestion without showing touch controls");

        Frame(beta, down: true, press: true, elapsed: .6f);
        Frame(beta, down: true, elapsed: .55f);
        gamma = Point("Touch text", 13);
        Frame(gamma, down: true);
        Frame(gamma, release: true);
        check(context.State.SmartTextSelection is null && requests.IsEmpty, "Dragging a held selection suppresses a range suggestion");

        var delayed = new TaskCompletionSource<UiTextSelection?>(TaskCreationOptions.RunContinuationsAsynchronously);
        context.SetSmartTextSelectionProvider(new SmartSelection((_, _) => new(delayed.Task)));
        Hold(beta);
        var stale = context.State.SmartTextSelection ?? throw new InvalidOperationException("No held selection to cancel.");
        Frame(keys: [new(UiKey.RightArrow, true, KeyModifiers.None)]);
        delayed.SetResult(new(6, value.Value.Length));
        Frame(keys: [new(UiKey.RightArrow, false, KeyModifiers.None)]);
        check(context.State.SmartTextSelection is null && Selection("Touch text").Length == 0,
            "A caret move discards a suggestion for an earlier selection");

        delayed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Hold(beta);
        FinishSmartSelection();
        delayed.TrySetResult(new(6, value.Value.Length));
        Frame();
        check(Selection("Touch text") == "Beta" && context.State.SmartTextSelection is null,
            "A provider that misses its deadline leaves the original word selected");

        context.SetSmartTextSelectionProvider(new SmartSelection((request, _) =>
        {
            requests.Enqueue(request);
            return ValueTask.FromResult<UiTextSelection?>(new(0, request.Text.Length));
        }));
        formatted.Value = "Alpha Beta";
        editor = readonlyEditor;
        Frame();
        Hold(Point("Read only", 2));
        FinishSmartSelection();
        check(requests.TryDequeue(out request) && request.Text == Field("Read only").TextInfo!.Content.Text
            && request.Text != formatted.Value && Selection("Read only") == request.Text && formatted.Value == "Alpha Beta",
            "Suggestions use display offsets, map back to the source, and work in read-only fields");

        editor = secure;
        Frame();
        Hold(passwordPoint);
        check(requests.IsEmpty && context.State.SmartTextSelection is null && secret.Value == "Visible example",
            "A shown password never reaches the smart selection provider");

        var classified = new List<string>();
        var modes = new System.Collections.Concurrent.ConcurrentQueue<bool>();
        var primaryLabel = "Inspect address";
        var icon = UiMenuIcon.Create<RecommendationIcon, RecommendationIcon>();
        RecommendationIcon.Paints = 0;
        context.SetSmartTextSelectionProvider(new Material3TestTextClassifier((request, suggest, _) =>
        {
            modes.Enqueue(suggest);
            return ValueTask.FromResult<UiSmartTextClassification?>(new(new(6, request.Text.Length),
                [new(primaryLabel, request => classified.Add("inspect " + request.Text)) { Icon = icon },
                 new("Address details", request => classified.Add("details " + request.Text))]));
        }));
        editor = single;
        Frame();
        Hold(Point("Touch text", 7));
        FinishSmartSelection();
        var toolbar = context.State.TouchTextSelection.Toolbar!;
        check(toolbar.Buttons[0].Action == UiTextEditCommand.ClassifiedPrimary
            && tree.CaptureSnapshot().Elements.Any(element => element.Node is { Name: "Inspect address", Role: UiAccessibilityRole.Button })
            && Selection("Touch text") == "Beta Gamma" && modes.SequenceEqual(new[] { true }) && RecommendationIcon.Paints > 0,
            "The classifier can supply the suggested range and the leading toolbar action in one request");
        Press(UiTextEditCommand.ClassifiedPrimary);
        check(classified.SequenceEqual(new[] { "inspect Beta Gamma" }) && Selection("Touch text") == "Beta Gamma"
            && !context.State.TouchTextSelection.ToolbarRequested,
            "Invoking the leading toolbar action preserves the selection and closes the toolbar");

        Hold(Point("Touch text", 7));
        FinishSmartSelection();
        Press(UiTextEditCommand.TextActions);
        snapshot = tree.CaptureSnapshot().Elements;
        check(!snapshot.Any(element => element.Node is { Name: "Inspect address", Role: UiAccessibilityRole.MenuItem })
            && snapshot.Any(element => element.Node is { Name: "Address details", Role: UiAccessibilityRole.MenuItem }),
            "Touch overflow shows secondary recommendations and omits the command available inline");
        item = snapshot.Single(element => element.Node is { Name: "Address details", Role: UiAccessibilityRole.MenuItem });
        tree.RequestAction(item.Node.Id, item.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame();
        check(classified.SequenceEqual(new[] { "inspect Beta Gamma", "details Beta Gamma" }),
            "Invoking a secondary recommendation from the touch menu uses the same selected text");

        viewport = new(220, 360);
        primaryLabel = "Inspect the selected street address";
        Hold(Point("Touch text", 7));
        FinishSmartSelection();
        check(!Has(UiTextEditCommand.ClassifiedPrimary) && Has(UiTextEditCommand.TextActions),
            "A narrow toolbar moves a recommendation whose label does not fit into the overflow");
        Press(UiTextEditCommand.TextActions);
        check(tree.CaptureSnapshot().Elements.Any(element =>
            element.Node is { Name: "Inspect the selected street address", Role: UiAccessibilityRole.MenuItem, SupportsInvoke: true }),
            "The narrow-window overflow keeps the primary recommendation accessible");

        Frame(keys: [new(UiKey.Escape, true, KeyModifiers.None)]);
        Frame(keys: [new(UiKey.Escape, false, KeyModifiers.None)]);
        context.SetSmartTextSelectionProvider(null);
        context.SetTextProcessingActions(null);
        var installed = new Material3TestActionSource { Actions = [new("Installed touch command", request => classified.Add(request.Text))] };
        context.SetTextProcessingActionSource(installed);
        viewport = new(560, 360);
        Hold(Point("Touch text", 7));
        Frame();
        check(installed.Reads == 1 && Has(UiTextEditCommand.TextActions), "The touch toolbar discovers an external-only command once");
        Press(UiTextEditCommand.TextActions);
        item = tree.CaptureSnapshot().Elements.Single(element => element.Node is { Name: "Installed touch command", Role: UiAccessibilityRole.MenuItem });
        tree.RequestAction(item.Node.Id, item.RuntimeId, UiAccessibilityAction.Invoke, wait: false);
        Frame();
        check(installed.Reads == 1 && classified[^1] == "Beta",
            "The touch overflow reuses the toolbar catalog and invokes the chosen entry for the selected word");

        using var fluent = Fluent.Input("Fluent touch input", value.Binding, 256, 220);
        using var textarea = Fluent.Textarea("Fluent touch textarea", lines.Binding, 400, 240, 100);
        using var readOnly = Fluent.Input("Fluent read-only input", value.Binding, 256, 220, new UiInputOptions(UiInputTextFlags.ReadOnly));
        foreach (var (label, widget) in new[] { ("Fluent touch input", (UiWidget)fluent), ("Fluent touch textarea", textarea) })
        {
            editor = widget;
            Frame();
            var point = Center(Field(label).Bounds);
            var keyboardRequests = ime.KeyboardShows;
            Frame(point, down: true, press: true);
            Frame(point, release: true);
            check(ime.KeyboardShows == keyboardRequests + 1 && ime.ShownInput == Field(label).Id,
                label + " requests the software keyboard from the shared editor");
            Frame(point, down: true, press: true, touch: false);
            Frame(point, release: true, touch: false);
            Frame(point, down: true, press: true);
            Frame(point with { X = point.X + 18 }, down: true);
            Frame(point, release: true);
            Frame(point, down: true, press: true);
            Frame(point, down: true, elapsed: .55f);
            Frame(point, release: true);
            check(ime.KeyboardShows == keyboardRequests + 1, label + " ignores mouse, drag, and held press keyboard requests");
        }
        editor = readOnly;
        Frame();
        var readOnlyPoint = Center(Field("Fluent read-only input").Bounds);
        var beforeReadOnly = ime.KeyboardShows;
        Frame(readOnlyPoint, down: true, press: true);
        Frame(readOnlyPoint, release: true);
        check(ime.KeyboardShows == beforeReadOnly, "A read-only editor does not request the software keyboard on touch");
    }

    private static UiVector2 GripSize(UiVector2[] points)
        => new(points.Max(p => p.X) - points.Min(p => p.X), points.Max(p => p.Y) - points.Min(p => p.Y));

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

    private sealed class SmartSelection(
        Func<UiSmartTextSelectionRequest, CancellationToken, ValueTask<UiTextSelection?>> suggest) : IUiSmartTextSelectionProvider
    {
        public ValueTask<UiTextSelection?> SuggestSelectionAsync(UiSmartTextSelectionRequest request, CancellationToken cancellationToken)
            => suggest(request, cancellationToken);
    }

    private readonly struct RecommendationIcon : IUiButtonIcon
    {
        internal static int Paints;

        public static void Paint(UiControlContext context, UiRect bounds, UiColor color, UiButtonInteraction interaction)
        {
            Paints++;
            context.Line(new(bounds.X, bounds.Y), new(bounds.X + bounds.Width, bounds.Y + bounds.Height), color, 1);
        }
    }
}
