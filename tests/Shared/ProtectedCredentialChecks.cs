using Duxel.Core;

internal static class ProtectedCredentialChecks
{
    internal static void Run(IUiCredentialStore store, Action<bool, string> check)
    {
        var id = "Duxel.Tests." + Guid.NewGuid().ToString("N");
        var scope = new UiCredentialScope(id, "fixture.login");
        var otherApp = new UiCredentialScope(id.ToUpperInvariant(), scope.FormId);
        var otherForm = new UiCredentialScope(id, "fixture.other");
        UiCredentialAutofillProvider Create(UiCredentialScope selected) => new(store, selected, "username", "password");
        var first = Create(scope);
        var other = Create(otherApp);
        var username = new UiTextAutofillRequest("username", false);
        var password = new UiTextAutofillRequest("password", true);
        const string initial = "synthetic 한글 𝄞";
        const string replacement = "synthetic replacement";
        var user = new UiState<string>("fixture-user");
        var secret = new UiState<string>(initial);
        var form = new UiTextAutofillSaveSession(scope.FormId, first, new(password, secret.Binding), new(username, user.Binding));
        string? Read(UiCredentialAutofillProvider provider, UiTextAutofillRequest request) => provider.RequestTextAsync(request, default).GetAwaiter().GetResult();
        bool Confirm() => form.ConfirmAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(12)).GetAwaiter().GetResult();

        try
        {
            check(first.CanFill(password) && !first.CanFill(password with { IsPassword = false }) && Read(first, password) is null,
                "A fresh app scope has no saved value and checks hints with the original password flag");
            form.Commit();
            form.Cancel();
            check(!Confirm() && Read(first, username) is null, "Canceling the confirmation creates no protected entry");
            check(form.Commit() && Confirm(), "Explicit consent writes an app-owned credential into the protected store");
            var second = Create(new(scope.ApplicationId, scope.FormId));
            check(Read(second, username) == user.Value && Read(second, password) == initial,
                "A new provider reads both values exactly from the existing protected entry");
            check(Read(other, password) is null && Read(Create(otherForm), username) is null,
                "Other application and form IDs resolve to different entries, including application ID case");

            secret.Value = new string('x', 2560);
            form.Commit();
            var oversized = false;
            try { Confirm(); }
            catch (ArgumentException) { oversized = true; }
            check(oversized && Read(second, password) == initial, "An oversized submission leaves the existing complete entry intact");

            secret.Value = replacement;
            user.Value = "updated-fixture";
            check(form.Commit() && Confirm() && Read(second, username) == user.Value && Read(second, password) == replacement,
                "Saving again replaces both fields in the same protected entry");
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();
            var rejected = false;
            try { first.ForgetAsync(canceled.Token).GetAwaiter().GetResult(); }
            catch (OperationCanceledException) { rejected = true; }
            check(rejected && Read(second, password) == replacement, "Cancellation before deletion leaves the protected entry available");

            check(second.ForgetAsync().GetAwaiter().GetResult() && Read(first, password) is null &&
                !first.ForgetAsync().GetAwaiter().GetResult(), "Forgetting removes the exact entry and repeated deletion reports it absent");
        }
        finally { first.ForgetAsync().GetAwaiter().GetResult(); }
    }
}
