using Duxel.Core;
using Duxel.Material3;

internal static class Material3AutofillTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        ControlFontFixture.Configure(context);
        var value = new UiState<string>("old");
        var options = new Material3TextFieldOptions(
            InputRules: new(LetterCase: UiTextInputCase.Uppercase), AutofillHint: "fixture");
        using var single = Material.TextField("Field", value.Binding, options, maxLength: 16, width: 330);
        using var multiline = Material.OutlinedTextField("Field", value.Binding, options with { LineLimits = new(2, 3) }, width: 330);
        using var secure = Material.SecureTextField("Field", value.Binding,
            options with { ObfuscationMode = UiTextObfuscationMode.RevealLastTyped }, maxLength: 16, width: 330);
        using var readOnly = Material.TextField("Field", value.Binding, options, width: 330, readOnly: true);
        using var narrow = Material.TextField("Field", value.Binding, new Material3TextFieldOptions(AutofillHint: "fixture"),
            maxLength: 4, width: 330);
        UiWidget editor = single;
        using var wake = new ManualResetEventSlim();
        context.SetRequestFrameCallback(wake.Set);
        var time = 0d;
        void Frame(UiVector2 point = default, bool down = false, bool press = false, bool release = false, float elapsed = .02f,
            UiKeyEvent[]? keys = null, UiCharEvent[]? characters = null)
        {
            time += elapsed;
            var state = new UiInputState(point, down, false, press, release, false, false, 0, 0, keys ?? [], characters ?? [], default, default)
                { EventTimeSeconds = time, IsTouchContact = true };
            context.NewFrame(new(elapsed, new(560, 360), new(1, 1)), state, new(0, 0, 560, 360), UiTextSettings.Default);
            context.Render(new Screen(editor));
            using var data = context.GetDrawData();
        }
        UiAccessibilityNode Field() => tree.CaptureSnapshot().Elements.Single(e => e.Node.Name == "Field" && e.Node.Role == UiAccessibilityRole.Edit).Node;
        bool Highlighted() => context.State.GetEditBuffer(Field().Id, value.Value).IsAutofilled;
        bool HasFill() => context.State.TouchTextSelection.Toolbar is { } menu &&
            menu.Buttons.Take(menu.Count).Any(button => button.Action == UiTextEditCommand.Autofill);

        static UiVector2 Center(UiRect rect) => new(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        UiVector2 TextPoint()
        {
            var bounds = Field().Bounds;
            return Center(bounds) with { X = bounds.X + 30 };
        }
        void Hold()
        {
            var at = TextPoint();
            Frame(at, down: true, press: true, elapsed: .65f);
            Frame(at, down: true, elapsed: .55f);
            Frame(at, release: true);
        }
        void OpenFromCaret()
        {
            var at = TextPoint();
            Frame(at, down: true, press: true, elapsed: .65f);
            Frame(at, release: true);
            var grip = Center(context.State.TouchTextSelection.FirstHit);
            Frame(grip, down: true, press: true);
            Frame(grip, release: true);
        }
        (UiTextAutofillOperation Operation, PendingProvider Provider) StartFill(bool password = false, bool empty = false,
            bool pointer = false)
        {
            var provider = new PendingProvider();
            context.SetTextAutofillProvider(provider);
            Frame();
            if (empty) Hold(); else OpenFromCaret();
            var menu = context.State.TouchTextSelection.Toolbar!;
            var button = menu.Buttons.Take(menu.Count).Single(item => item.Action == UiTextEditCommand.Autofill);
            if (pointer)
                Frame(Center(button.Bounds), press: true, release: true);
            else
            {
                if (!tree.TryGet(button.Id, out var element) ||
                    tree.RequestAction(button.Id, element.RuntimeId, UiAccessibilityAction.Invoke, wait: false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException("The autofill command was unavailable through accessibility.");
                Frame();
            }
            var operation = context.State.TextAutofill ?? throw new InvalidOperationException("The editor did not request autofill.");
            check(provider.Request.Task.WaitAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult() ==
                new UiTextAutofillRequest("fixture", password), "Autofill sends field metadata to the chosen provider");
            return (operation, provider);
        }
        void Complete((UiTextAutofillOperation Operation, PendingProvider Provider) fill, string response)
        {
            wake.Reset();
            fill.Provider.Result.SetResult(response);
            fill.Operation.Completion.WaitAsync(TimeSpan.FromSeconds(2)).GetAwaiter().GetResult();
            if (!wake.Wait(TimeSpan.FromSeconds(2)))
                throw new TimeoutException("Autofill completion did not wake the host frame loop.");
            Frame();
        }

        Frame();
        OpenFromCaret();
        check(!HasFill(), "Autofill is unavailable until the app supplies a provider");
        context.SetTextAutofillProvider(new PendingProvider());
        Hold();
        check(!HasFill(), "Autofill is unavailable while text is selected");
        var first = StartFill(pointer: true);
        check(value.Value == "old", "The value remains unchanged while autofill is pending");
        Complete(first, "new");
        check(value.Value == "NEW" && !HasFill() && Highlighted(), "Autofill replaces and marks the value through existing input rules");
        Frame(keys: [new(UiKey.LeftArrow, true, KeyModifiers.None)]);
        Frame(elapsed: 10, keys: [new(UiKey.LeftArrow, false, KeyModifiers.None)]);
        check(Highlighted(), "Autofill highlighting survives caret movement and elapsed time");

        var stale = StartFill();
        value.Value = "external";
        Frame();
        check(stale.Provider.Token.IsCancellationRequested, "A changed binding cancels the old autofill request");
        Complete(stale, "late");
        check(value.Value == "external" && !Highlighted(), "A programmatic edit clears the highlight and rejects late results");

        editor = multiline;
        Frame();
        Complete(StartFill(), "line one\nline two");
        check(value.Value == "LINE ONE\nLINE TWO" && Highlighted(),
            "Multiline autofill marks the value, preserves line breaks and uses the editor transformation");

        editor = secure;
        value.Value = "";
        Complete(StartFill(password: true, empty: true), "protected");
        var protectedField = Field();
        var buffer = context.State.GetEditBuffer(protectedField.Id, value.Value);
        check(value.Value == "PROTECTED" && buffer.RevealDeadline == 0 && buffer.IsAutofilled &&
            buffer.VisualText(value.Value) == new string('•', value.Value.Length) && protectedField is { IsPassword: true, Value: null, TextInfo: null },
            "Secure autofill masks the whole value and retains password accessibility semantics");

        editor = narrow;
        value.Value = "old";
        Complete(StartFill(), "oversized");
        check(value.Value == "old" && !Highlighted(), "An oversized autofill value is neither applied nor highlighted");
        Complete(StartFill(), "old");
        check(value.Value == "old" && Highlighted(), "An accepted identical autofill value gains the same highlight without a text change");
        Frame(characters: [new('!')]);
        check(value.Value != "old" && !Highlighted(), "Typing clears the autofill highlight when the text changes");

        editor = readOnly;
        Frame();
        Hold();
        check(!HasFill(), "The application autofill provider cannot expose the command for a read-only field");
        context.SetRequestFrameCallback(null);
    }

    private sealed class PendingProvider : IUiTextAutofillProvider
    {
        internal readonly TaskCompletionSource<UiTextAutofillRequest> Request = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource<string?> Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal CancellationToken Token { get; private set; }

        public bool CanFill(UiTextAutofillRequest request) => request.Hint == "fixture";

        public ValueTask<string?> RequestTextAsync(UiTextAutofillRequest request, CancellationToken cancellationToken)
        {
            Token = cancellationToken;
            Request.SetResult(request);
            return new(Result.Task);
        }
    }

    private sealed class Screen(UiWidget field) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 24);
            field.Render(ui);
        }
    }
}
