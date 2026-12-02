using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend : IPlatformVerticalBlankWaiter
{
    private nint _verticalBlankMonitor;
    private uint _verticalBlankAdapter;
    private uint _verticalBlankSource;

    bool IPlatformVerticalBlankWaiter.TryWaitForVerticalBlank()
    {
        var monitor = MonitorFromWindow(_windowHandle, MonitorDefaultToNearest);
        if ((_verticalBlankAdapter == 0 || monitor != _verticalBlankMonitor)
            && !TryOpenVerticalBlankOutput(monitor))
            return false;

        var wait = new WaitForVerticalBlank
        {
            Adapter = _verticalBlankAdapter,
            Source = _verticalBlankSource
        };
        if (D3DKMTWaitForVerticalBlankEvent(in wait) == 0)
            return true;

        CloseVerticalBlankOutput();
        return false;
    }

    private unsafe bool TryOpenVerticalBlankOutput(nint monitor)
    {
        CloseVerticalBlankOutput();
        if (monitor == 0)
            return false;

        var info = new MonitorInfoEx { Size = (uint)sizeof(MonitorInfoEx) };
        if (!GetMonitorInfoExW(monitor, ref info))
            return false;

        var open = new OpenDisplayAdapter();
        new ReadOnlySpan<char>(info.DeviceName, 32).CopyTo(new Span<char>(open.DeviceName, 32));
        if (D3DKMTOpenAdapterFromGdiDisplayName(ref open) != 0 || open.Adapter == 0)
            return false;

        _verticalBlankMonitor = monitor;
        _verticalBlankAdapter = open.Adapter;
        _verticalBlankSource = open.Source;
        return true;
    }

    private void CloseVerticalBlankOutput()
    {
        if (_verticalBlankAdapter == 0)
            return;

        _ = D3DKMTCloseAdapter(in _verticalBlankAdapter);
        _verticalBlankAdapter = 0;
        _verticalBlankMonitor = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct MonitorInfoEx
    {
        public uint Size;
        public Rect Monitor;
        public Rect WorkArea;
        public uint Flags;
        public fixed char DeviceName[32];
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct OpenDisplayAdapter
    {
        public fixed char DeviceName[32];
        public uint Adapter;
        public uint LuidLowPart;
        public int LuidHighPart;
        public uint Source;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaitForVerticalBlank
    {
        public uint Adapter;
        public uint Device;
        public uint Source;
    }

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfoExW(nint monitor, ref MonitorInfoEx info);

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTOpenAdapterFromGdiDisplayName(ref OpenDisplayAdapter adapter);

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTWaitForVerticalBlankEvent(in WaitForVerticalBlank wait);

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTCloseAdapter(in uint adapter);
}
