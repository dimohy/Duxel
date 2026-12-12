using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend
{
    private const uint ExcludeCaptureAffinity = 0x11;

    public bool IsWindowCaptureExcluded { get; }

    private static bool SupportsOwnedPopupCapturePolicy => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041);

    private static void ApplyOwnedWindowCaptureExclusion(nint window, bool excludeFromCapture)
    {
        if (!excludeFromCapture || SetWindowDisplayAffinity(window, ExcludeCaptureAffinity))
            return;

        var error = Marshal.GetLastPInvokeError();
        _ = DestroyWindow(window);
        throw new Win32Exception(error, "The owned surface could not be excluded from capture.");
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowDisplayAffinity(nint window, uint affinity);
}
