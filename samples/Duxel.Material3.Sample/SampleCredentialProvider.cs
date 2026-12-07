using Duxel.Core;
using Duxel.Samples;

internal sealed class SampleCredentialProvider : IUiTextAutofillSaveProvider, IUiTextAutofillSuggestionProvider, IUiTextPasswordGenerationProvider
{
    private readonly DemoTextAutofill _demo = DemoTextAutofill.Instance;
    private readonly UiCredentialAutofillProvider? _protected;

    internal SampleCredentialProvider(bool useProtectedStorage)
    {
        if (useProtectedStorage)
            _protected = new(CreateSystemStore(), new("Duxel.Material3.Sample", DemoTextAutofill.FormId),
                DemoTextAutofill.UsernameHint, DemoTextAutofill.PasswordHint);
    }

    public bool CanFill(UiTextAutofillRequest request) => _protected?.CanFill(request) == true || _demo.CanFill(request);

    public ValueTask<string?> RequestTextAsync(UiTextAutofillRequest request, CancellationToken cancellationToken) =>
        (_protected?.CanFill(request) == true ? (IUiTextAutofillProvider)_protected : _demo).RequestTextAsync(request, cancellationToken);

    public ValueTask SaveAsync(string formId, IReadOnlyList<UiTextAutofillSavedValue> values, CancellationToken cancellationToken) =>
        ((IUiTextAutofillSaveProvider?)_protected ?? _demo).SaveAsync(formId, values, cancellationToken);

    public ValueTask<bool> HasSavedTextAsync(UiTextAutofillRequest request, string prefix, CancellationToken cancellationToken) =>
        (_protected?.CanFill(request) == true ? (IUiTextAutofillSuggestionProvider)_protected : _demo)
            .HasSavedTextAsync(request, prefix, cancellationToken);

    public bool CanGeneratePassword(UiTextAutofillRequest request) => _demo.CanGeneratePassword(request);

    public ValueTask<string?> GeneratePasswordAsync(UiTextAutofillRequest request, CancellationToken cancellationToken) =>
        _demo.GeneratePasswordAsync(request, cancellationToken);

    internal Task ForgetAsync()
    {
        if (_protected is { } provider)
            return provider.ForgetAsync();
        _demo.Forget();
        return Task.CompletedTask;
    }

    private static IUiCredentialStore CreateSystemStore()
    {
#if DUXEL_SAMPLE_WINDOWS
        if (OperatingSystem.IsWindows()) return new Duxel.Platform.Windows.WindowsCredentialStore();
#else
        if (OperatingSystem.IsLinux()) return new Duxel.Platform.Linux.LinuxSecretServiceCredentialStore();
#endif
        throw new PlatformNotSupportedException("Run the sample's protected storage on Windows or Linux.");
    }
}
