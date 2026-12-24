using System.Diagnostics;
using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend : IPlatformVerticalBlankWaiter, IPlatformRefreshIntervalProvider
{
    // The interface and the renderer can wait on different threads.
    private readonly object _verticalBlankLock = new();
    private long _refreshIntervalReadAt;
    private double? _refreshInterval;
    private DisplaySleepDetector _displaySleep;
    private nint _verticalBlankMonitor;
    private uint _verticalBlankAdapter;
    private uint _verticalBlankSource;

    bool IPlatformVerticalBlankWaiter.TryWaitForVerticalBlank()
    {
        var start = Stopwatch.GetTimestamp();
        if (!TryWaitForDisplay())
            return false;
        var interval = RefreshInterval ?? 1d / 60;
        if (_displaySleep.Detect(start, Stopwatch.GetTimestamp(), interval))
            Thread.Sleep((int)Math.Ceiling(interval * 1000));
        return true;
    }

    private bool TryWaitForDisplay()
    {
        // The other thread can close the output of a display that the window has left.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            WaitForVerticalBlank wait;
            lock (_verticalBlankLock)
            {
                var monitor = MonitorFromWindow(_windowHandle, MonitorDefaultToNearest);
                if ((_verticalBlankAdapter == 0 || monitor != _verticalBlankMonitor)
                    && !TryOpenVerticalBlankOutput(monitor))
                    return false;
                wait = new() { Adapter = _verticalBlankAdapter, Source = _verticalBlankSource };
            }
            if (D3DKMTWaitForVerticalBlankEvent(in wait) == 0)
                return true;
            lock (_verticalBlankLock)
            {
                if (_verticalBlankAdapter == wait.Adapter)
                    CloseVerticalBlankOutput();
            }
        }
        return false;
    }

    double? IPlatformRefreshIntervalProvider.RefreshIntervalSeconds => RefreshInterval;

    private double? RefreshInterval
    {
        get
        {
            lock (_verticalBlankLock)
            {
                // The window can move to another display, and the user can change the rate of this one.
                if (_refreshIntervalReadAt == 0 || Stopwatch.GetElapsedTime(_refreshIntervalReadAt).TotalSeconds >= 1)
                {
                    _refreshIntervalReadAt = Stopwatch.GetTimestamp();
                    _refreshInterval = ReadRefreshInterval();
                }
                return _refreshInterval;
            }
        }
    }

    private unsafe double? ReadRefreshInterval()
    {
        var info = new MonitorInfoEx { Size = (uint)sizeof(MonitorInfoEx) };
        if (!GetMonitorInfoExW(MonitorFromWindow(_windowHandle, MonitorDefaultToNearest), ref info))
            return null;
        var mode = new DisplayMode { Size = (ushort)sizeof(DisplayMode) };
        if (!EnumDisplaySettingsW(info.DeviceName, CurrentDisplaySettings, ref mode))
            return null;
        return mode.Frequency switch
        {
            // Zero and one stand for the default rate of the hardware.
            0 or 1 => null,
            // Windows leaves out the fraction of rates such as 59.94 Hz.
            23 or 29 or 47 or 59 or 71 or 89 or 119 or 143 or 179 or 239 => 1.001 / (mode.Frequency + 1),
            _ => 1d / mode.Frequency
        };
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

    private const uint CurrentDisplaySettings = uint.MaxValue;

    // DEVMODEW: https://learn.microsoft.com/en-us/windows/win32/api/wingdi/ns-wingdi-devmodew
    [StructLayout(LayoutKind.Explicit, Size = 220)]
    private struct DisplayMode
    {
        [FieldOffset(68)] public ushort Size;
        [FieldOffset(184)] public uint Frequency;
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

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool EnumDisplaySettingsW(char* deviceName, uint mode, ref DisplayMode settings);

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTOpenAdapterFromGdiDisplayName(ref OpenDisplayAdapter adapter);

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTWaitForVerticalBlankEvent(in WaitForVerticalBlank wait);

    [LibraryImport("gdi32.dll")]
    private static partial int D3DKMTCloseAdapter(in uint adapter);
}
