using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend
{
    private readonly UiRelativePointer? _relativePointer;
    private Rect _pointerAnchor;
    private Point? _absoluteSample;

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseRegistration
    {
        public ushort Page, Usage;
        public uint Flags;
        public nint Window;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader
    {
        public uint Type, Size;
        public nint Device, Parameter;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawMousePacket
    {
        public RawInputHeader Header;
        public ushort Flags, Padding;
        public uint Buttons, RawButtons;
        public int X, Y;
        public uint Extra;
    }

    // Registration is per process and usage class. Never replace another window or library's mouse registration.
    private static unsafe bool CanRegisterMouse()
    {
        uint count = 0, size = (uint)sizeof(MouseRegistration);
        if (GetRegisteredRawInputDevices(null, ref count, size) == uint.MaxValue || count > 256) return false;
        if (count == 0) return true;
        var registrations = stackalloc MouseRegistration[(int)count];
        uint length = GetRegisteredRawInputDevices(registrations, ref count, size);
        if (length == uint.MaxValue) return false;
        for (int i = 0; i < length; i++)
            if (registrations[i].Page == 1 && registrations[i].Usage is 0 or 2) return false;
        return true;
    }

    private static unsafe bool RegisterMouse(nint window)
    {
        var entry = new MouseRegistration { Page = 1, Usage = 2, Window = window,
            Flags = window == 0 ? 1u : 0u }; // RIDEV_REMOVE or foreground-only delivery
        return RegisterRawInputDevices(&entry, 1, (uint)sizeof(MouseRegistration)) != 0;
    }

    private unsafe void BeginRelativePointer(nint hwnd, nint position)
    {
        var p = PointFromLParam(position);
        if (GetForegroundWindow() != hwnd || GetCapture() != hwnd || !GetClientRect(hwnd, out var client) ||
            p.x < 0 || p.y < 0 || p.x >= client.right || p.y >= client.bottom || !ClientToScreen(hwnd, ref p) ||
            !CanRegisterMouse() || !RegisterMouse(hwnd))
            return;
        var anchor = new Rect { left = p.x, top = p.y, right = p.x + 1, bottom = p.y + 1 };
        if (ClipCursor(&anchor) == 0)
        {
            RegisterMouse(0);
            return;
        }
        _pointerAnchor = anchor;
        _absoluteSample = null;
        _relativePointer!.Begin();
        _ = SetCursor(0);
    }

    private unsafe void EndRelativePointer(bool cancelled)
    {
        if (_relativePointer?.Captured != true) return;
        _relativePointer.End(cancelled);
        // Only release a constraint we still own. Windows may have already released it on deactivation.
        if (GetClipCursor(out var bounds) != 0 && bounds.left == _pointerAnchor.left && bounds.top == _pointerAnchor.top &&
            bounds.right == _pointerAnchor.right && bounds.bottom == _pointerAnchor.bottom)
            _ = ClipCursor(null);
        RegisterMouse(0);
        if (_cursorHandles.TryGetValue(_currentCursor, out nint cursor)) _ = SetCursor(cursor);
        if (cancelled) _inputBackend.CancelMouseButtons();
        _frameInvalidated?.Invoke();
    }

    private unsafe bool DispatchRelativePointer(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        switch (message)
        {
            case WmSetCursor:
                _ = SetCursor(0);
                return true;
            case WmRButtonUp:
                EndRelativePointer(cancelled: false);
                break;
            case WmCaptureChanged when lParam != hwnd:
            case WmCancelMode:
            case WmDestroy:
            case 0x0008: // WM_KILLFOCUS
            case 0x0006 when (wParam & 0xffff) == 0: // WA_INACTIVE
            case 0x001c when wParam == 0: // WM_ACTIVATEAPP
                EndRelativePointer(cancelled: true);
                break;
            case 0x00ff when wParam == 0: // WM_INPUT, RIM_INPUT
                RawMousePacket packet;
                uint bytes = (uint)sizeof(RawMousePacket);
                if (GetRawInputData(lParam, 0x10000003, &packet, ref bytes, (uint)sizeof(RawInputHeader)) != sizeof(RawMousePacket)
                    || packet.Header.Type != RawMouse) break;
                if ((packet.Flags & 1) == 0)
                {
                    _absoluteSample = null;
                    _relativePointer!.Move(packet.X, packet.Y);
                }
                else
                {
                    // Absolute devices (including remote desktops) report values from 0 to 65535.
                    bool desktop = (packet.Flags & 2) != 0;
                    var p = new Point { x = (int)(packet.X * (long)GetSystemMetrics(desktop ? 78 : 0) / 65535),
                        y = (int)(packet.Y * (long)GetSystemMetrics(desktop ? 79 : 1) / 65535) };
                    if (_absoluteSample is { } previous) _relativePointer!.Move(p.x - previous.x, p.y - previous.y);
                    _absoluteSample = p;
                }
                _frameInvalidated?.Invoke();
                break; // Foreground WM_INPUT still needs DefWindowProc cleanup.
        }
        return false;
    }

    [LibraryImport("user32.dll")] private static partial nint GetCapture();
    [LibraryImport("user32.dll")] private static partial nint GetForegroundWindow();
    [LibraryImport("user32.dll")] private static unsafe partial int ClipCursor(Rect* rect);
    [LibraryImport("user32.dll")] private static partial int GetClipCursor(out Rect rect);
    [LibraryImport("user32.dll")] private static unsafe partial int RegisterRawInputDevices(MouseRegistration* devices, uint count, uint size);
    [LibraryImport("user32.dll")] private static unsafe partial uint GetRegisteredRawInputDevices(MouseRegistration* devices, ref uint count, uint size);
    [LibraryImport("user32.dll")] private static unsafe partial uint GetRawInputData(nint input, uint command, RawMousePacket* packet, ref uint size, uint header);
}
