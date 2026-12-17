using System.ComponentModel;
using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend
{
    private List<nint>? _ownedCursors;

    // An application can opt in per window by supplying companion files next
    // to its .ico. Leave shared cursors and all non-client hit tests alone.
    private void LoadCompanionCursors(string? iconPath)
    {
        if (string.IsNullOrWhiteSpace(iconPath)) return;
        Load(UiMouseCursor.Arrow, "arrow.cur");
        Load(UiMouseCursor.Hand, "hand.cur");
        Load(UiMouseCursor.TextInput, "text.cur");

        void Load(UiMouseCursor role, string extension)
        {
            const uint imageCursor = 2, defaultSize = 0x0040;
            string path = Path.ChangeExtension(iconPath, extension);
            if (!File.Exists(path)) return;
            nint handle = LoadImageW(0, path, imageCursor, 0, 0, LrLoadFromFile | defaultSize);
            if (handle == 0)
                throw new Win32Exception(Marshal.GetLastPInvokeError(), $"Cannot load cursor '{path}'.");
            (_ownedCursors ??= []).Add(handle);
            _cursorHandles[role] = handle;
        }
    }

    private void ReleaseCompanionCursors()
    {
        if (_ownedCursors is not { } owned) return;
        if (owned.Contains(GetCursor())) _ = SetCursor(LoadSystemCursor(IdcArrow));
        foreach (nint handle in owned) _ = DestroyCursor(handle);
        _ownedCursors = null;
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetCursor();

    [LibraryImport("user32.dll")]
    private static partial int DestroyCursor(nint handle);
}
