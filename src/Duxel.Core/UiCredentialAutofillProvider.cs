using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Duxel.Core;

/// <summary>Identifies one app-owned credential entry. Use stable application and form IDs.</summary>
public sealed class UiCredentialScope
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public UiCredentialScope(string applicationId, string formId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(formId);
        ApplicationId = applicationId;
        FormId = formId;
        var identity = FormattableString.Invariant($"{applicationId.Length}:{applicationId}{formId}");
        TargetName = "Duxel.Autofill.v1/" + Convert.ToHexString(SHA256.HashData(Utf8.GetBytes(identity)));
    }

    public string ApplicationId { get; }
    public string FormId { get; }
    internal string TargetName { get; }
}

/// <summary>Stores one complete credential entry in a platform-protected store. Call methods on a worker.</summary>
public interface IUiCredentialStore
{
    /// <summary>Returns an owned buffer for the caller to clear, or null if no entry exists.</summary>
    byte[]? Read(UiCredentialScope scope, CancellationToken cancellationToken);

    /// <summary>Replaces the complete entry in one store operation.</summary>
    void Write(UiCredentialScope scope, ReadOnlySpan<byte> data, CancellationToken cancellationToken);

    /// <summary>Removes the matching entry and reports whether it was removed.</summary>
    bool Remove(UiCredentialScope scope, CancellationToken cancellationToken);
}

/// <summary>Supplies a single username and password pair from a protected store after a user requests autofill.</summary>
public sealed class UiCredentialAutofillProvider : IUiTextAutofillSaveProvider, IUiTextAutofillSuggestionProvider
{
    internal const int MaximumEntryBytes = 2560;
    private const int HeaderBytes = 5;
    private const byte FormatVersion = 1;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly IUiCredentialStore _store;
    private readonly UiCredentialScope _scope;
    private readonly UiTextAutofillRequest _username, _password;

    public UiCredentialAutofillProvider(IUiCredentialStore store, UiCredentialScope scope, string usernameHint, string passwordHint)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _scope = scope ?? throw new ArgumentNullException(nameof(scope));
        ArgumentException.ThrowIfNullOrWhiteSpace(usernameHint);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHint);
        _username = new(usernameHint, false);
        _password = new(passwordHint, true);
    }

    /// <summary>Checks field metadata only. The protected store is read when the user requests the value.</summary>
    public bool CanFill(UiTextAutofillRequest request) => request == _username || request == _password;

    public ValueTask<string?> RequestTextAsync(UiTextAutofillRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!CanFill(request) || _store.Read(_scope, cancellationToken) is not { } data)
            return ValueTask.FromResult<string?>(null);

        try
        {
            var usernameBytes = GetUsernameLength(data);
            cancellationToken.ThrowIfCancellationRequested();
            var chosen = request == _username ? data.AsSpan(HeaderBytes, usernameBytes) : data.AsSpan(HeaderBytes + usernameBytes);
            return ValueTask.FromResult<string?>(Utf8.GetString(chosen));
        }
        finally { CryptographicOperations.ZeroMemory(data); }
    }

    public ValueTask<bool> HasSavedTextAsync(UiTextAutofillRequest request, string prefix, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        cancellationToken.ThrowIfCancellationRequested();
        if (!CanFill(request) || request.IsPassword && prefix.Length != 0 || _store.Read(_scope, cancellationToken) is not { } data)
            return ValueTask.FromResult(false);

        try
        {
            var usernameBytes = GetUsernameLength(data);
            cancellationToken.ThrowIfCancellationRequested();
            if (prefix.Length == 0)
                return ValueTask.FromResult(true);
            Span<char> username = stackalloc char[usernameBytes];
            try
            {
                var written = Utf8.GetChars(data.AsSpan(HeaderBytes, usernameBytes), username);
                return ValueTask.FromResult(((ReadOnlySpan<char>)username[..written]).StartsWith(prefix.AsSpan(), StringComparison.OrdinalIgnoreCase));
            }
            finally { CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(username)); }
        }
        finally { CryptographicOperations.ZeroMemory(data); }
    }

    private static int GetUsernameLength(ReadOnlySpan<byte> data)
    {
        if (data.Length <= HeaderBytes + 1 || data.Length > MaximumEntryBytes || data[0] != FormatVersion)
            throw new InvalidDataException("The stored credential entry has an unsupported format.");
        var usernameBytes = BinaryPrimitives.ReadInt32LittleEndian(data[1..HeaderBytes]);
        if (usernameBytes <= 0 || usernameBytes >= data.Length - HeaderBytes)
            throw new InvalidDataException("The stored credential field lengths are invalid.");
        return usernameBytes;
    }

    public ValueTask SaveAsync(string formId, IReadOnlyList<UiTextAutofillSavedValue> values, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(values);
        if (!string.Equals(formId, _scope.FormId, StringComparison.Ordinal) || values.Count != 2)
            throw new ArgumentException("The submission does not match the registered credential form.", nameof(values));

        var usernameIndex = values[0].Request == _username ? 0 : 1;
        var username = values[usernameIndex];
        var password = values[1 - usernameIndex];
        if (username.Request != _username || password.Request != _password || string.IsNullOrWhiteSpace(username.Text) || password.Text.Length == 0)
            throw new ArgumentException("Submit both registered credential fields with nonempty values.", nameof(values));

        var usernameBytes = Utf8.GetByteCount(username.Text);
        var passwordBytes = Utf8.GetByteCount(password.Text);
        if ((long)usernameBytes + passwordBytes + HeaderBytes > MaximumEntryBytes)
            throw new ArgumentException("The encoded form exceeds the 2560-byte protected entry limit.", nameof(values));

        Span<byte> data = stackalloc byte[HeaderBytes + usernameBytes + passwordBytes];
        try
        {
            data[0] = FormatVersion;
            BinaryPrimitives.WriteInt32LittleEndian(data[1..HeaderBytes], usernameBytes);
            Utf8.GetBytes(username.Text, data.Slice(HeaderBytes, usernameBytes));
            Utf8.GetBytes(password.Text, data[(HeaderBytes + usernameBytes)..]);
            _store.Write(_scope, data, cancellationToken);
        }
        finally { CryptographicOperations.ZeroMemory(data); }
        return ValueTask.CompletedTask;
    }

    /// <summary>Remove this app's entry after an explicit forget action.</summary>
    public Task<bool> ForgetAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => _store.Remove(_scope, cancellationToken), cancellationToken);
}
