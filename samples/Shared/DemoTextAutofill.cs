using Duxel.Core;
using System.Security.Cryptography;

namespace Duxel.Samples;

// The demos use process-local, synthetic credentials so they never access a desktop credential store.
internal sealed class DemoTextAutofill : IUiTextAutofillSaveProvider, IUiTextAutofillSuggestionProvider, IUiTextPasswordGenerationProvider
{
    internal static DemoTextAutofill Instance { get; } = new();
    internal const string FormId = "demo.credential";
    internal const string UsernameHint = "demo.username";
    internal const string PasswordHint = "demo.password";
    internal const string NewPasswordHint = "demo.new-password";
    private IReadOnlyList<UiTextAutofillSavedValue>? _saved;

    public bool CanFill(UiTextAutofillRequest request) => request switch
    {
        ("demo.reference", false) or ("demo.access-code", true) => true,
        (UsernameHint, false) or (PasswordHint, true) => Volatile.Read(ref _saved) is not null,
        _ => false
    };

    public ValueTask<string?> RequestTextAsync(UiTextAutofillRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(request switch
        {
            ("demo.reference", false) => "QZ204060",
            ("demo.access-code", true) => "DEMO-2468",
            (UsernameHint, false) or (PasswordHint, true) => Volatile.Read(ref _saved)?.FirstOrDefault(x => x.Request == request)?.Text,
            _ => null
        });
    }

    public ValueTask SaveAsync(string formId, IReadOnlyList<UiTextAutofillSavedValue> values, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (formId != FormId || values.Count != 2 || values[0].Request != new UiTextAutofillRequest(UsernameHint, false)
            || values[1].Request != new UiTextAutofillRequest(PasswordHint, true))
            throw new ArgumentException("The demonstration accepts only its own credential fields.", nameof(values));
        Volatile.Write(ref _saved, values);
        return ValueTask.CompletedTask;
    }

    internal void Forget() => Volatile.Write(ref _saved, null);

    public bool CanGeneratePassword(UiTextAutofillRequest request) => request is (NewPasswordHint, true);

    public ValueTask<string?> GeneratePasswordAsync(UiTextAutofillRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!CanGeneratePassword(request)) return ValueTask.FromResult<string?>(null);

        Span<byte> random = stackalloc byte[24];
        Span<char> encoded = stackalloc char[32];
        try
        {
            RandomNumberGenerator.Fill(random);
            if (!Convert.TryToBase64Chars(random, encoded, out var written) || written != encoded.Length)
                throw new InvalidOperationException("The demo password could not be encoded.");
            encoded.Replace('+', '-');
            encoded.Replace('/', '_');
            return ValueTask.FromResult<string?>(new string(encoded));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(random);
            CryptographicOperations.ZeroMemory(System.Runtime.InteropServices.MemoryMarshal.AsBytes(encoded));
        }
    }

    public ValueTask<bool> HasSavedTextAsync(UiTextAutofillRequest request, string prefix, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var item = Volatile.Read(ref _saved)?.FirstOrDefault(value => value.Request == request);
        return ValueTask.FromResult(item is not null && (request.IsPassword ? prefix.Length == 0
            : item.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)));
    }
}
