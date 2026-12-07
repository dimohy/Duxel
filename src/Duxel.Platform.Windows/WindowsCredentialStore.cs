using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Duxel.Core;

namespace Duxel.Platform.Windows;

/// <summary>Stores app-owned entries in Windows Credential Manager for the current user on this computer.</summary>
[SupportedOSPlatform("windows")]
public sealed unsafe partial class WindowsCredentialStore : IUiCredentialStore
{
    private const uint Generic = 1;
    private const uint PersistLocalMachine = 2;
    private const int NotFound = 1168;

    public byte[]? Read(UiCredentialScope scope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        cancellationToken.ThrowIfCancellationRequested();
        if (CredRead(scope.TargetName, Generic, 0, out var value) == 0)
        {
            var error = Marshal.GetLastPInvokeError();
            return error == NotFound ? null : throw new Win32Exception(error, "Could not read the app credential from Windows Credential Manager.");
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var credential = (Credential*)value;
            if (credential->Blob is null || credential->BlobSize == 0 || credential->BlobSize > UiCredentialAutofillProvider.MaximumEntryBytes)
                throw new InvalidDataException("Windows Credential Manager returned an invalid app credential entry.");
            return new ReadOnlySpan<byte>(credential->Blob, (int)credential->BlobSize).ToArray();
        }
        finally { CredFree(value); }
    }

    public void Write(UiCredentialScope scope, ReadOnlySpan<byte> data, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        cancellationToken.ThrowIfCancellationRequested();
        if (data.IsEmpty || data.Length > UiCredentialAutofillProvider.MaximumEntryBytes)
            throw new ArgumentOutOfRangeException(nameof(data), "A credential entry must contain 1 to 2560 bytes.");
        fixed (char* target = scope.TargetName)
        fixed (byte* blob = data)
        {
            var credential = new Credential { TargetName = target, Type = Generic, Persist = PersistLocalMachine, BlobSize = (uint)data.Length, Blob = blob };
            if (CredWrite(&credential, 0) == 0)
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "Could not save the app credential to Windows Credential Manager.");
        }
    }

    public bool Remove(UiCredentialScope scope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        cancellationToken.ThrowIfCancellationRequested();
        if (CredDelete(scope.TargetName, Generic, 0) != 0)
            return true;
        var error = Marshal.GetLastPInvokeError();
        return error == NotFound ? false : throw new Win32Exception(error, "Could not remove the app credential from Windows Credential Manager.");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Credential
    {
        internal uint Flags, Type;
        internal char* TargetName, Comment;
        internal uint LastWrittenLow, LastWrittenHigh, BlobSize;
        internal byte* Blob;
        internal uint Persist, AttributeCount;
        internal nint Attributes;
        internal char* TargetAlias, UserName;
    }

    [LibraryImport("advapi32.dll", EntryPoint = "CredReadW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CredRead(string target, uint type, uint flags, out nint credential);

    [LibraryImport("advapi32.dll", EntryPoint = "CredWriteW", SetLastError = true)]
    private static partial int CredWrite(Credential* credential, uint flags);

    [LibraryImport("advapi32.dll", EntryPoint = "CredDeleteW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial int CredDelete(string target, uint type, uint flags);

    [LibraryImport("advapi32.dll")]
    private static partial void CredFree(nint credential);
}
