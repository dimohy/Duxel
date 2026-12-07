using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Duxel.Core;

namespace Duxel.Platform.Linux;

/// <summary>Stores app-owned entries in the default Secret Service collection using libsecret 0.19 or newer.</summary>
[SupportedOSPlatform("linux")]
public sealed unsafe partial class LinuxSecretServiceCredentialStore : IUiCredentialStore
{
    private const string Libsecret = "libsecret-1.so.0";
    private const string Glib = "libglib-2.0.so.0";
    private const string Gio = "libgio-2.0.so.0";
    private const string Gobject = "libgobject-2.0.so.0";

    public byte[]? Read(UiCredentialScope scope, CancellationToken cancellationToken)
    {
        using var call = new Request(scope, cancellationToken);
        var value = secret_password_lookupv_binary_sync(0, call.Attributes, call.Cancellable, out var error);
        try
        {
            Check(error, cancellationToken, "read");
            if (value == 0)
                return null;
            cancellationToken.ThrowIfCancellationRequested();
            var data = secret_value_get(value, out var size);
            if (data is null || size == 0 || size > UiCredentialAutofillProvider.MaximumEntryBytes)
                throw new InvalidDataException("Secret Service returned an invalid app credential entry.");
            return new ReadOnlySpan<byte>(data, (int)size).ToArray();
        }
        finally { if (value != 0) secret_value_unref(value); }
    }

    public void Write(UiCredentialScope scope, ReadOnlySpan<byte> data, CancellationToken cancellationToken)
    {
        if (data.IsEmpty || data.Length > UiCredentialAutofillProvider.MaximumEntryBytes)
            throw new ArgumentOutOfRangeException(nameof(data), "A credential entry must contain 1 to 2560 bytes.");
        using var call = new Request(scope, cancellationToken);
        nint value;
        fixed (byte* bytes = data)
            value = secret_value_new(bytes, data.Length, "application/octet-stream");
        if (value == 0)
            throw new InvalidOperationException("libsecret could not create the credential value.");
        try
        {
            var stored = secret_password_storev_binary_sync(0, call.Attributes, 0, scope.TargetName,
                value, call.Cancellable, out var error);
            Check(error, cancellationToken, "save");
            if (stored == 0)
                throw new IOException("Secret Service did not save the app credential.");
        }
        finally { secret_value_unref(value); }
    }

    public bool Remove(UiCredentialScope scope, CancellationToken cancellationToken)
    {
        using var call = new Request(scope, cancellationToken);
        var removed = secret_password_clearv_sync(0, call.Attributes, call.Cancellable, out var error);
        Check(error, cancellationToken, "remove");
        return removed != 0;
    }

    private static void Check(GError* error, CancellationToken cancellationToken, string action)
    {
        if (error is null)
            return;
        var code = error->Code;
        var domain = error->Domain;
        g_error_free(error);
        cancellationToken.ThrowIfCancellationRequested();
        throw new IOException($"Could not {action} the app credential using Secret Service (domain {domain}, code {code}).");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GError
    {
        internal uint Domain;
        internal int Code;
        internal nint Message;
    }

    private sealed class Request : IDisposable
    {
        private static readonly Lazy<(nint Hash, nint Equal)> StringFunctions = new(() =>
        {
            // GLib keeps the function pointers in the hash table. Keep its module loaded.
            var library = NativeLibrary.Load(Glib);
            return (NativeLibrary.GetExport(library, "g_str_hash"), NativeLibrary.GetExport(library, "g_str_equal"));
        });
        private CancellationTokenRegistration _registration;
        private readonly nint _key, _value;
        internal nint Attributes { get; }
        internal nint Cancellable { get; }

        internal Request(UiCredentialScope scope, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(scope);
            cancellationToken.ThrowIfCancellationRequested();
            var functions = StringFunctions.Value;
            try
            {
                Attributes = g_hash_table_new(functions.Hash, functions.Equal);
                _key = Marshal.StringToCoTaskMemUTF8("duxel-autofill-scope");
                _value = Marshal.StringToCoTaskMemUTF8(scope.TargetName);
                g_hash_table_insert(Attributes, _key, _value);
                if (cancellationToken.CanBeCanceled)
                {
                    Cancellable = g_cancellable_new();
                    _registration = cancellationToken.UnsafeRegister(static state => g_cancellable_cancel((nint)state!), Cancellable);
                }
            }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            _registration.Dispose();
            if (Cancellable != 0) g_object_unref(Cancellable);
            if (Attributes != 0) g_hash_table_unref(Attributes);
            Marshal.FreeCoTaskMem(_value);
            Marshal.FreeCoTaskMem(_key);
        }
    }

    [LibraryImport(Libsecret)]
    private static partial nint secret_password_lookupv_binary_sync(nint schema, nint attributes, nint cancellable, out GError* error);

    [LibraryImport(Libsecret, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int secret_password_storev_binary_sync(nint schema, nint attributes, nint collection, string label,
        nint value, nint cancellable, out GError* error);

    [LibraryImport(Libsecret)]
    private static partial int secret_password_clearv_sync(nint schema, nint attributes, nint cancellable, out GError* error);

    [LibraryImport(Libsecret, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint secret_value_new(byte* data, nint length, string contentType);

    [LibraryImport(Libsecret)] private static partial byte* secret_value_get(nint value, out nuint length);
    [LibraryImport(Libsecret)] private static partial void secret_value_unref(nint value);
    [LibraryImport(Glib)] private static partial nint g_hash_table_new(nint hash, nint equal);
    [LibraryImport(Glib)] private static partial int g_hash_table_insert(nint attributes, nint key, nint value);
    [LibraryImport(Glib)] private static partial void g_hash_table_unref(nint attributes);
    [LibraryImport(Glib)] private static partial void g_error_free(GError* error);
    [LibraryImport(Gio)] private static partial nint g_cancellable_new();
    [LibraryImport(Gio)] private static partial void g_cancellable_cancel(nint cancellable);
    [LibraryImport(Gobject)] private static partial void g_object_unref(nint instance);
}
