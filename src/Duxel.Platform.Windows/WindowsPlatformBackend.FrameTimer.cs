using System.Runtime.InteropServices;
using Duxel.Core;
using Microsoft.Win32.SafeHandles;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend : IPlatformFrameTimer
{
    private readonly WaitHandle[] _frameWaits = new WaitHandle[2];
    private FrameTimer? _frameTimer;
    private bool _frameTimerUnavailable;

    bool IPlatformFrameTimer.TryWait(WaitHandle? signal, TimeSpan time)
    {
        if (_frameTimerUnavailable)
            return false;
        _frameTimer ??= new();
        if (!_frameTimer.Start(time))
        {
            // Windows 10 before version 1803
            _frameTimerUnavailable = true;
            return false;
        }
        if (signal is null)
            return _frameTimer.WaitOne();
        _frameWaits[0] = signal;
        _frameWaits[1] = _frameTimer;
        _ = WaitHandle.WaitAny(_frameWaits);
        return true;
    }

    private sealed partial class FrameTimer : WaitHandle
    {
        private const uint HighResolution = 2, AllAccess = 0x1F0003;

        public FrameTimer() => SafeWaitHandle = new SafeWaitHandle(CreateWaitableTimerExW(0, 0, HighResolution, AllAccess), true);

        // A negative time counts from now.
        public bool Start(TimeSpan time) => !SafeWaitHandle.IsInvalid && SetWaitableTimer(SafeWaitHandle, -time.Ticks, 0, 0, 0, false);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        private static partial nint CreateWaitableTimerExW(nint attributes, nint name, uint flags, uint access);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool SetWaitableTimer(SafeWaitHandle timer, in long dueTime, int period, nint completion, nint argument,
            [MarshalAs(UnmanagedType.Bool)] bool resume);
    }
}
