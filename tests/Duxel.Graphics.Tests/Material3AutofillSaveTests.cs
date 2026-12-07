using Duxel.Core;
using Duxel.Gallery;
using Duxel.Material3;
using Duxel.Samples;

internal static class Material3AutofillSaveTests
{
    internal static void Run(Action<bool, string> check)
    {
        CheckSession(check);
        CheckNavigation(check);
        CheckApiDescription(check);
        CheckGallery(check);
    }

    private static void CheckSession(Action<bool, string> check)
    {
        var provider = new PendingSave();
        var username = new UiState<string>("");
        var password = new UiState<string>("");
        var secret = new UiTextAutofillRequest("fixture.password", true);
        var session = new UiTextAutofillSaveSession("fixture", provider,
            new(new("fixture.username", false), username.Binding), new(secret, password.Binding));
        check(!session.Commit() && !session.ConfirmAsync().Result, "The autofill save session skips empty and unsubmitted forms");
        username.Value = "demo-user";
        password.Value = "fixture-before-submit";
        check(session.Commit() && !session.Commit() && !provider.Submission.Task.IsCompleted,
            "Autofill submission waits for consent and ignores a second commit while the sheet is open");
        session.Cancel();
        check(!session.ConfirmAsync().Result && !provider.Submission.Task.IsCompleted,
            "Dismissing the prompt discards the pending values before they reach the provider");
        check(session.Commit(), "A dismissed autofill session accepts a new submission");
        password.Value = "fixture-after-submit";
        var confirmed = session.ConfirmAsync().AsTask();
        var (formId, fields) = provider.Submission.Task.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
        check(formId == "fixture" && fields.Count == 2 && fields[0].Text == "demo-user" &&
            fields[1].Request == secret && fields[1].Text == "fixture-before-submit",
            "The save provider receives the original value snapshot and password metadata after consent");
        check(!fields[1].ToString()!.Contains(fields[1].Text, StringComparison.Ordinal) &&
            !session.ConfirmAsync().Result && !session.Commit(),
            "The in-flight submission is single-shot and the value object's default string omits its contents");
        provider.Completion.SetResult();
        check(confirmed.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult() && session.Commit(),
            "Completing a save lets the same form start its next submission");
        session.Cancel();

        var failing = new UiTextAutofillSaveSession("fixture", new FailingSave(), new UiTextAutofillSaveField(secret, password.Binding));
        failing.Commit();
        var propagated = false;
        try { failing.ConfirmAsync().AsTask().GetAwaiter().GetResult(); }
        catch (IOException) { propagated = true; }
        check(propagated && !failing.ConfirmAsync().Result && failing.Commit(),
            "A failed provider save reports its error and permits a fresh submission after failure");
        failing.Cancel();
    }

    private static void CheckNavigation(Action<bool, string> check)
    {
        var provider = new PendingSave();
        var page = new UiState<int>(0);
        var username = new UiState<string>("existing");
        var password = new UiState<string>("");
        var prompts = 0;
        using var session = new UiTextAutofillSaveSession("navigation", provider,
            new(new("fixture.username", false), username.Binding), new(new("fixture.password", true), password.Binding));
        session.TrackNavigation(page, 0, () => prompts++, () => password.Value.Length > 0);
        page.Value = 1;
        page.Value = 0;
        username.Value = "updated";
        page.Value = 1;
        check(prompts == 0 && !session.ConfirmAsync().Result, "Leaving an unchanged or incomplete form produces no save prompt");
        page.Value = 0;
        password.Value = "first-draft";
        page.Value = 1;
        page.Value = 2;
        check(prompts == 1 && !provider.Submission.Task.IsCompleted, "Leaving an edited form opens one prompt and waits for consent");
        session.Cancel();
        page.Value = 0;
        page.Value = 1;
        check(prompts == 1 && !session.ConfirmAsync().Result, "A canceled save is discarded and an unchanged revisit does not prompt");
        page.Value = 0;
        password.Value = "at-departure";
        page.Value = 1;
        password.Value = "after-departure";
        var confirmed = session.ConfirmAsync().AsTask();
        var (formId, fields) = provider.Submission.Task.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
        check(prompts == 2 && formId == "navigation" && fields[0].Text == "updated" && fields[1].Text == "at-departure",
            "Consent after navigation saves the snapshot taken on departure");
        provider.Completion.SetResult();
        check(confirmed.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult(), "The save completes on the destination page");
        page.Value = 0;
        password.Value = "unconfirmed";
        page.Value = 1;
        session.Dispose();
        page.Value = 0;
        password.Value = "after-disposal";
        page.Value = 1;
        check(prompts == 3 && !session.ConfirmAsync().Result, "Disposing the session detaches navigation and drops unconfirmed values");
    }

    private static void CheckApiDescription(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        ControlFontFixture.Configure(context);
        var example = MaterialWidgetExamples.All.Single(x => x.Name == "Save autofill values");
        using var page = new MaterialWidgetPage(example);
        using var scroll = Dux.ScrollView(page.MeasureRoot);
        var input = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        context.NewFrame(new(.016f, new(420, 520), new(1, 1)), input, new(0, 0, 420, 520), UiTextSettings.Default);
        context.Render(new Screen(scroll));
        using var draw = context.GetDrawData();
        check(tree.CaptureSnapshot().Elements.Any(x => x.Node.Name == example.ApiText && x.Node.Bounds is { Width: > 0 and <= 420, Height: > 25 }),
            "The actual Material Gallery page wraps its complete API description in a narrow viewport");
    }

    private static void CheckGallery(Action<bool, string> check)
    {
        var provider = DemoTextAutofill.Instance;
        foreach (var language in Enum.GetValues<GalleryLanguage>().OrderBy(language => language != GalleryLanguage.English))
        {
            using var local = GalleryText.Use(language);
            using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            using var tree = new UiAccessibilityTree();
            context.SetAccessibilityTree(tree);
            context.SetDesign(Material3Theme.Light);
            context.SetTextAutofillProvider(provider);
            ControlFontFixture.Configure(context);
            var fonts = GalleryText.ConfigureFonts(new());
            context.SetDirectTextSecondaryFontPath(fonts.DirectTextSecondaryFontPath);
            context.SetTypographyFonts(fonts.Typography);
            using var preview = MaterialWidgetExamples.All.Single(x => x.Name == "Save autofill values").CreateSample();
            var screen = new Screen(preview.PreviewLayout);
            var time = 0d;
            void Frame(UiKey? key = null)
            {
                time += .08;
                var input = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0,
                    key is { } pressed ? [new(pressed, true, KeyModifiers.None)] : [], [], default, default) { EventTimeSeconds = time };
                context.NewFrame(new(.08f, new(720, 520), new(1, 1)), input, new(0, 0, 720, 520), UiTextSettings.Default);
                context.Render(screen);
                using var draw = context.GetDrawData();
            }
            UiAccessibilityElement Find(string label, UiAccessibilityRole role) => tree.CaptureSnapshot().Elements
                .Single(x => x.Node.Name == GalleryText.Get(label) && x.Node.Role == role);
            void Send(string label, UiAccessibilityRole role, UiAccessibilityAction action)
            {
                var element = Find(label, role);
                if (tree.RequestAction(element.Node.Id, element.RuntimeId, action, wait: false) != UiAccessibilityResult.Success)
                    throw new InvalidOperationException($"Could not queue {action} for the preview control.");
                Frame();
            }
            void Click(string label) => Send(label, UiAccessibilityRole.Button, UiAccessibilityAction.Invoke);
            void SelectPage(string label) => Send(label, UiAccessibilityRole.Tab, UiAccessibilityAction.Select);
            void Settle()
            {
                for (var i = 0; i < 12; i++) Frame();
            }
            bool IsOpen() => tree.CaptureSnapshot().Elements.Any(x => x.Node.Role == UiAccessibilityRole.Dialog &&
                x.Node.Name == GalleryText.Get("Save autofill values"));
            void CheckGeneratedOffer()
            {
                SelectPage("Create password");
                Frame();
                Send("New demo password", UiAccessibilityRole.Edit, UiAccessibilityAction.Focus);
                var field = Find("New demo password", UiAccessibilityRole.Edit).Node;
                var offer = Find("Use a strong password", UiAccessibilityRole.Button).Node;
                check(field.IsPassword && offer.ParentId == field.Id && offer.Value is null,
                    $"The Gallery offers password generation in the selected language ({language})");
            }
            bool IsReviewOpen() => tree.CaptureSnapshot().Elements.Any(x => x.Node.Role == UiAccessibilityRole.Dialog &&
                x.Node.Name == GalleryText.Get("Review generated password"));
            void OpenReview()
            {
                Send("New demo password", UiAccessibilityRole.Edit, UiAccessibilityAction.Focus);
                Frame();
                Click("Use a strong password");
                context.State.TextAutofill?.Completion.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                Settle();
                var candidate = Find("Generated password", UiAccessibilityRole.Edit).Node;
                var accept = Find("Use password", UiAccessibilityRole.Button).Node;
                check(IsReviewOpen() && candidate.IsPassword && candidate.ReadOnly && candidate.Value is null &&
                    accept.Name == GalleryText.Get("Use password") && context.State.TextAutofill?.Proposal is { Accepted: null },
                    $"The generated password is masked in the localized review while the original editor waits ({language})");
            }
            Frame();
            Click("Use sample values");
            if (language == GalleryLanguage.English) Click("Submit demo form");
            else SelectPage("Other page");
            Settle();
            check(IsOpen() && Find("Save", UiAccessibilityRole.Button).Node.Name == GalleryText.Get("Save") &&
                Find("Cancel", UiAccessibilityRole.Button).Node.Name == GalleryText.Get("Cancel"),
                $"The Material save sheet exposes its localized dialog and actions ({language})");
            if (language != GalleryLanguage.English)
            {
                Click("Cancel");
                Settle();
                check(!IsOpen() && !tree.CaptureSnapshot().Elements.Any(x => x.Node.Role == UiAccessibilityRole.Edit),
                    $"Cancel closes the localized prompt while the destination page stays active ({language})");
                SelectPage("Credential form");
                Frame();
                Click("Clear");
                Send("Demo username", UiAccessibilityRole.Edit, UiAccessibilityAction.Focus);
                var suggestion = context.State.TextAutofillSuggestion ?? throw new InvalidOperationException("The localized field did not request a suggestion.");
                suggestion.Availability.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
                Frame();
                check(Find("Use saved username", UiAccessibilityRole.Button).Node.Name == GalleryText.Get("Use saved username"),
                    $"The focused field offers its saved-value action in the selected language ({language})");
                CheckGeneratedOffer();
                OpenReview();
                Click("Cancel");
                Settle();
                check(!IsReviewOpen() && context.State.TextAutofill is null,
                    $"Cancel dismisses the localized review and discards its proposal ({language})");
                continue;
            }
            Frame(UiKey.Escape);
            Settle();
            var username = new UiTextAutofillRequest(DemoTextAutofill.UsernameHint, false);
            check(!IsOpen() && !provider.CanFill(username), "Escape dismisses the demo sheet without making a value available for autofill");
            SelectPage("Other page");
            Settle();
            check(IsOpen() && !tree.CaptureSnapshot().Elements.Any(x => x.Node.Role == UiAccessibilityRole.Edit),
                "Selecting another page opens consent after the credential fields leave the tree");
            Click("Save");
            Settle();
            check(!IsOpen() && SpinWait.SpinUntil(() => provider.CanFill(username), TimeSpan.FromSeconds(3)),
                "User consent closes the demo sheet and makes the saved form available");
            SelectPage("Credential form");
            Frame();
            Click("Clear");
            Send("Demo username", UiAccessibilityRole.Edit, UiAccessibilityAction.Focus);
            Frame(UiKey.ContextMenu);
            Send("Autofill", UiAccessibilityRole.MenuItem, UiAccessibilityAction.Invoke);
            var operation = context.State.TextAutofill ?? throw new InvalidOperationException("The save preview did not request autofill.");
            operation.Completion.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            Frame();
            var field = Find("Demo username", UiAccessibilityRole.Edit).Node;
            check(field.Value == "duxel-demo" && context.State.GetEditBuffer(field.Id, field.Value).IsAutofilled,
                "The saved username returns through the normal edit menu and carries the autofill marker");
            CheckGeneratedOffer();
            OpenReview();
            Frame(UiKey.Escape);
            Settle();
            check(!IsReviewOpen() && context.State.TextAutofill is null,
                "Escape discards the generated candidate and closes the review");
            OpenReview();
            Click("Use password");
            Settle();
            var secure = Find("New demo password", UiAccessibilityRole.Edit).Node;
            var password = new UiTextAutofillRequest(DemoTextAutofill.PasswordHint, true);
            check(!IsReviewOpen() && provider.RequestTextAsync(password, default).Result == "DEMO-4278" && secure.IsPassword && secure.Value is null,
                "Applying the reviewed value keeps it protected and preserves the saved password before consent");
            Click("Submit demo form");
            Settle();
            Click("Save");
            Settle();
            check(SpinWait.SpinUntil(() => provider.RequestTextAsync(password, default).Result is { Length: 32 }, TimeSpan.FromSeconds(3)),
                "The generated 32-character password is saved only after approving the form");
            Click("Clear");
            OpenReview();
            var abandoned = context.State.TextAutofill?.Proposal;
            screen.Widget = null;
            Frame();
            check(context.State.TextAutofill is null && abandoned is { Accepted: false, Text.Length: 0 },
                "Leaving the editor's page clears its unapproved generated password");
        }
    }

    private sealed class PendingSave : IUiTextAutofillSaveProvider
    {
        internal TaskCompletionSource<(string, IReadOnlyList<UiTextAutofillSavedValue>)> Submission { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool CanFill(UiTextAutofillRequest request) => false;
        public ValueTask<string?> RequestTextAsync(UiTextAutofillRequest request, CancellationToken cancellationToken) => ValueTask.FromResult<string?>(null);
        public async ValueTask SaveAsync(string formId, IReadOnlyList<UiTextAutofillSavedValue> values, CancellationToken cancellationToken)
        {
            Submission.SetResult((formId, values));
            await Completion.Task.WaitAsync(cancellationToken);
        }
    }

    private sealed class FailingSave : IUiTextAutofillSaveProvider
    {
        public bool CanFill(UiTextAutofillRequest request) => false;
        public ValueTask<string?> RequestTextAsync(UiTextAutofillRequest request, CancellationToken cancellationToken) => ValueTask.FromResult<string?>(null);
        public ValueTask SaveAsync(string formId, IReadOnlyList<UiTextAutofillSavedValue> values, CancellationToken cancellationToken) =>
            ValueTask.FromException(new IOException("Injected provider failure."));
    }

    private sealed class Screen(UiWidget widget) : UiScreen
    {
        internal UiWidget? Widget { get; set; } = widget;

        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 14);
            Widget?.Render(ui);
        }
    }
}
