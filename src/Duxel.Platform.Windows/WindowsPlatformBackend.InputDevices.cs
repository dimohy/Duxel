using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend
{
    private const uint WmDeviceChange = 0x0219;
    private const uint DeviceNodesChanged = 7;
    private const uint RawMouse = 0, RawKeyboard = 1;
    private volatile UiInputDevices _inputDevices;
    private bool _inputDevicesDirty;

    public UiInputDevices InputDevices => _inputDevices;

    private bool RefreshInputDevices()
    {
        if (QueryInputDevices() is not { } devices || devices == _inputDevices)
            return false;
        _inputDevices = devices;
        return true;
    }

    private static unsafe UiInputDevices? QueryInputDevices()
    {
        const int insufficientBuffer = 122;
        var entrySize = (uint)sizeof(RawInputDeviceListEntry);
        uint count = 0;
        if (GetRawInputDeviceList(null, ref count, entrySize) == uint.MaxValue)
            return null;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (count == 0)
                return UiInputDevices.None;
            var entries = new RawInputDeviceListEntry[count];
            uint actual;
            fixed (RawInputDeviceListEntry* buffer = entries)
                actual = GetRawInputDeviceList(buffer, ref count, entrySize);
            if (actual != uint.MaxValue)
            {
                var result = UiInputDevices.None;
                foreach (var entry in entries.AsSpan(0, (int)actual))
                    result |= entry.Type switch
                    {
                        RawMouse => UiInputDevices.Mouse,
                        RawKeyboard => UiInputDevices.Keyboard,
                        _ => UiInputDevices.None
                    };
                return result;
            }
            // A device may arrive after the size query. Win32 reports the new count.
            if (Marshal.GetLastPInvokeError() != insufficientBuffer)
                break;
        }
        return null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDeviceListEntry
    {
        internal nint Device;
        internal uint Type;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static unsafe partial uint GetRawInputDeviceList(RawInputDeviceListEntry* entries, ref uint count, uint entrySize);
}
