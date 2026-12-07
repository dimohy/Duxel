using System.Collections.Concurrent;
using Duxel.Core;
using Duxel.Material3;

internal static class Material3AutofillSuggestionTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        context.SetDesign(Material3Theme.Light);
        ControlFontFixture.Configure(context);
        using var provider = new Provider();
        context.SetTextAutofillProvider(provider);
        var value = new UiState<string>("");
        var protectedValue = new UiState<string>("");
        var multiValue = new UiState<string>("");
        var newPassword = new UiState<string>("");
        var options = new Material3TextFieldOptions(ReducedMotion: true, AutofillHint: "username",
            InputRules: new(LetterCase: UiTextInputCase.Uppercase)) { AutofillSuggestionLabel = "Use saved name" };
        using var fields = Dux.Column(new UiFlexOptions(Spacing: 52),
            Material.OutlinedTextField("User", value.Binding, options, width: 340),
            Material.OutlinedSecureTextField("Password", protectedValue.Binding,
                options with { AutofillHint = "password", InputRules = null, AutofillSuggestionLabel = "Use saved password" }, width: 340),
            Material.OutlinedTextField("Notes", multiValue.Binding,
                options with { AutofillHint = "note", LineLimits = new(2, 3), AutofillSuggestionLabel = "Use saved note" }, width: 340),
            Material.OutlinedSecureTextField("New password", newPassword.Binding,
                options with { AutofillHint = "new-password", InputRules = null, GeneratePassword = true,
                    AutofillSuggestionLabel = "Use a strong password" }, width: 340));
        var screen = new Screen(fields);
        var time = 0d;

        void Frame(UiVector2? point = null, bool press = false, bool release = false, UiKeyEvent? key = null, char? character = null)
        {
            time += .12;
            var input = new UiInputState(point ?? new(-100, -100), press, false, press, release, false, false, 0, 0,
                key.HasValue ? [key.Value] : [], character.HasValue ? [new(character.Value)] : [], default, default) { EventTimeSeconds = time };
            context.NewFrame(new(.12f, new(700, 520), new(1, 1)), input, new(0, 0, 700, 520), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement? Find(string label) => tree.CaptureSnapshot().Elements.Where(x => x.Node.Name == label)
            .Select(x => (UiAccessibilityElement?)x).SingleOrDefault();
        void Send(string label, UiAccessibilityAction action)
        {
            var element = Find(label) ?? throw new InvalidOperationException($"The field or suggestion '{label}' was missing.");
            if (tree.RequestAction(element.Node.Id, element.RuntimeId, action, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException($"Could not request {action} for '{label}'.");
            Frame();
        }
        void Complete(Probe probe, bool available)
        {
            var current = context.State.TextAutofillSuggestion ?? throw new InvalidOperationException("The focused editor did not query for a suggestion.");
            probe.Result.SetResult(available);
            current.Availability.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            Frame();
        }
        void CompleteFill()
        {
            var operation = context.State.TextAutofill;
            if (operation is not null)
                operation.Completion.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            Frame();
        }

        Frame();
        check(provider.Probes.Count == 0 && Find("Use saved name") is null, "Unfocused editors make no autofill suggestion requests");
        Send("User", UiAccessibilityAction.Focus);
        var pending = provider.TakeProbe();
        check(pending.Request == new UiTextAutofillRequest("username", false) && pending.Prefix == ""
            && Find("Use saved name") is null && provider.Fills == 0, "Focusing an empty editor checks availability before painting or retrieving text");

        Frame(character: 's');
        var matching = provider.TakeProbe();
        check(matching.Prefix == "S" && SpinWait.SpinUntil(() => pending.Token.IsCancellationRequested, TimeSpan.FromSeconds(3)),
            "Typing starts a query for the new prefix and cancels the preceding query");
        pending.Result.TrySetResult(true);
        Complete(matching, available: false);
        check(Find("Use saved name") is null && provider.Fills == 0, "A superseded result cannot display a nonmatching suggestion");

        Frame(character: 'a');
        var precise = provider.TakeProbe();
        Complete(precise, available: true);
        var editor = Find("User")!.Value.Node;
        var chip = Find("Use saved name")!.Value.Node;
        check(chip.Role == UiAccessibilityRole.Button && chip.ParentId == editor.Id && chip.Bounds.Y > editor.Bounds.Y
            && editor.Focused && provider.Fills == 0, "An available result paints an anchored invokable action while focus stays on the editor");
        for (var i = 0; i < 6; i++) Frame();
        check(provider.Probes.Count == 0, "Stable focused frames reuse the completed availability query");
        var point = new UiVector2(chip.Bounds.X + chip.Bounds.Width / 2, chip.Bounds.Y + chip.Bounds.Height / 2);
        Frame(point, press: true);
        check(provider.Fills == 0, "Pressing the recommendation retains focus and waits for release");
        Frame(point, release: true);
        CompleteFill();
        check(value.Value == "SAVED USER" && provider.Fills == 1 && Find("Use saved name") is null && Find("User")!.Value.Node.Focused,
            "Mouse release uses the normal edit transaction and uppercases the saved value without moving focus");

        Send("Password", UiAccessibilityAction.Focus);
        var secure = provider.TakeProbe();
        check(secure.Request == new UiTextAutofillRequest("password", true) && secure.Prefix == "",
            "A secure editor makes a metadata-only availability query with an empty prefix");
        Complete(secure, available: true);
        check(Find("Use saved password")!.Value.Node.Value is null && provider.Fills == 1,
            "The secure autofill suggestion exposes only its label before invocation");
        Frame(character: 'q');
        check(Find("Use saved password") is null && protectedValue.Value == "q" && provider.Probes.Count == 0,
            "Typing into a secure editor dismisses suggestions without sending any password characters to the provider");
        protectedValue.Value = "";
        Frame();
        Complete(provider.TakeProbe(), available: true);
        Send("Use saved password", UiAccessibilityAction.Invoke);
        CompleteFill();
        var secureField = Find("Password")!.Value.Node;
        check(protectedValue.Value == "protected demo" && secureField.IsPassword && secureField.Value is null,
            "Invoking a password suggestion fills the model while retaining accessibility protections");

        Send("Notes", UiAccessibilityAction.Focus);
        Complete(provider.TakeProbe(), available: true);
        Frame(key: new(UiKey.DownArrow, true, KeyModifiers.Alt));
        CompleteFill();
        check(multiValue.Value == "SAVED\nNOTE" && provider.Fills == 3 && Find("Use saved note") is null,
            "Alt+Down accepts a multiline suggestion through the normal edit transaction");

        Send("New password", UiAccessibilityAction.Focus);
        check(Find("Use a strong password") is null && provider.Probes.Count == 0 && provider.GenerationRequests.Count == 0,
            "A provider without password generation for this field does not offer a saved password in its place");
        provider.CanGenerate = true;
        Frame();
        check(Find("Use a strong password") is { } offer && offer.Node.Value is null && provider.Probes.Count == 0
            && provider.GenerationRequests.Count == 0, "A supported new-password field offers an action without retrieving or generating a secret");
        Send("Use a strong password", UiAccessibilityAction.Invoke);
        var discarded = provider.TakeGeneration();
        check(discarded.Request == new UiTextAutofillRequest("new-password", true) && newPassword.Value == "",
            "Selecting the action requests generation with secure field metadata");
        Frame(character: 'x');
        check(SpinWait.SpinUntil(() => discarded.Token.IsCancellationRequested, TimeSpan.FromSeconds(3)) &&
            newPassword.Value == "x" && Find("Use a strong password") is null,
            "Typing cancels a pending generated password and preserves the user's input");
        discarded.Result.TrySetResult("discarded-value");
        newPassword.Value = "";
        Frame();
        Frame(key: new(UiKey.DownArrow, true, KeyModifiers.Alt));
        var accepted = provider.TakeGeneration();
        accepted.Result.SetResult("synthetic-generated-value");
        CompleteFill();
        var generatedField = Find("New password")!.Value.Node;
        check(newPassword.Value == "synthetic-generated-value" && generatedField.IsPassword && generatedField.Value is null
            && Find("Use a strong password") is null && provider.Fills == 3,
            "The selected generated password enters the secure editor without accessing saved credentials or exposing its value");
    }

    private sealed record Probe(UiTextAutofillRequest Request, string Prefix, CancellationToken Token, TaskCompletionSource<bool> Result);
    private sealed record Generation(UiTextAutofillRequest Request, CancellationToken Token, TaskCompletionSource<string?> Result);

    private sealed class Provider : IUiTextAutofillSuggestionProvider, IUiTextPasswordGenerationProvider, IDisposable
    {
        internal readonly BlockingCollection<Probe> Probes = new();
        internal readonly BlockingCollection<Generation> GenerationRequests = new();
        internal bool CanGenerate { get; set; }
        private int _fills;
        internal int Fills => Volatile.Read(ref _fills);
        public bool CanFill(UiTextAutofillRequest request) => true;

        public async ValueTask<bool> HasSavedTextAsync(UiTextAutofillRequest request, string prefix, CancellationToken cancellationToken)
        {
            var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Probes.Add(new(request, prefix, cancellationToken, result), cancellationToken);
            return await result.Task.WaitAsync(cancellationToken);
        }

        public ValueTask<string?> RequestTextAsync(UiTextAutofillRequest request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _fills);
            return ValueTask.FromResult<string?>(request.Hint switch
            {
                "password" => "protected demo",
                "note" => "Saved\nnote",
                _ => "saved user"
            });
        }

        internal Probe TakeProbe() => Probes.TryTake(out var probe, TimeSpan.FromSeconds(3))
            ? probe : throw new TimeoutException("The provider received no focus suggestion request.");

        public bool CanGeneratePassword(UiTextAutofillRequest request) => CanGenerate && request is ("new-password", true);

        public async ValueTask<string?> GeneratePasswordAsync(UiTextAutofillRequest request, CancellationToken cancellationToken)
        {
            var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            GenerationRequests.Add(new(request, cancellationToken, result), cancellationToken);
            return await result.Task.WaitAsync(cancellationToken);
        }

        internal Generation TakeGeneration() => GenerationRequests.TryTake(out var request, TimeSpan.FromSeconds(3))
            ? request : throw new TimeoutException("The provider received no generation request.");

        public void Dispose()
        {
            Probes.Dispose();
            GenerationRequests.Dispose();
        }
    }

    private sealed class Screen(UiWidget fields) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 16);
            fields.Render(ui);
        }
    }
}
