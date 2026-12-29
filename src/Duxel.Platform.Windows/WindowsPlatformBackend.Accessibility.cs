using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend : IPlatformAccessibilityBackend
{
    private readonly WindowsAccessibility? _accessibilityHost;
    private bool _screenReaderEnabled;
    public bool ScreenReaderEnabled => Volatile.Read(ref _screenReaderEnabled);

    private bool RefreshScreenReader()
    {
        var enabled = WindowsSystemTheme.GetScreenReaderEnabled();
        if (enabled == _screenReaderEnabled)
            return false;
        Volatile.Write(ref _screenReaderEnabled, enabled);
        return true;
    }
    internal (int Cached,int Retired,int Disconnected,int AlreadyUnavailable,int Capacity) AccessibilityStorage=>
        _accessibilityHost?.Storage??default;
    private const uint WmTimer = 0x0113;
    private const uint WmAccessibilityScroll = WmApp + 73;
    private const uint WmAccessibilityCleanup = WmApp + 71;

    // The render writer and the HWND belong to different threads. Arm once
    // on the window thread, so a long scroll cannot postpone the last update.
    private void RequestScrollFlush()
    {
        if (_disposed || _accessibilityHost is not { Serving : true }) return;
        if (!PostMessageW(_windowHandle, WmAccessibilityScroll, 0, 0))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
    }

    private void ProcessScrollFlush(nint hwnd, uint message)
    {
        if (_disposed) return;
        const uint intervalMs = 32;
        if (message == WmAccessibilityScroll)
        {
            if (SetTimer(hwnd, WmAccessibilityScroll, intervalMs, 0) != 0) return;
            // If Windows cannot allocate a timer, deliver this batch now.
        }
        else
        {
            _ = KillTimer(hwnd, WmAccessibilityScroll);
        }
        _accessibilityHost?.FlushScrollGeometry();
    }

    [LibraryImport("user32.dll")]
    private static partial nuint SetTimer(nint window, nuint id, uint milliseconds, nint callback);
    [LibraryImport("user32.dll")]
    private static partial int KillTimer(nint window, nuint id);

    private const uint WmAccessibilityFocus = WmApp + 72;
    private int _accessibilityFocusPosted;
    private void RequestAccessibilityFocusSync()
    {
        if (_disposed || _accessibilityHost is not { Serving : true }
            || Interlocked.Exchange(ref _accessibilityFocusPosted, 1) != 0) return;
        if (!PostMessageW(_windowHandle, WmAccessibilityFocus, 0, 0))
            throw new InvalidOperationException($"Posting UIA focus synchronization failed : {System.Runtime.InteropServices.Marshal.GetLastPInvokeError()}");
    }
    private void RequestAccessibilityCleanup()
    {
        if(!PostMessageW(_windowHandle,WmAccessibilityCleanup,0,0))
            throw new InvalidOperationException($"Posting UIA cleanup failed: {System.Runtime.InteropServices.Marshal.GetLastPInvokeError()}");
    }

    public UiAccessibilityTree AccessibilityTree =>
        _accessibilityHost?.Tree ?? throw new InvalidOperationException("The native window has not been created.");
}
