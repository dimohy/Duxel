using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend
{
    private sealed record WindowInsetState(UiWindowInsets Insets);
    private enum InputPaneRegistration { Unscheduled, Scheduled, Attempted }
    private WindowInsetState? _windowInsets;
    private WindowsInputPane? _inputPane;
    private InputPaneRegistration _inputPaneRegistration;

    public UiWindowInsets WindowInsets => Volatile.Read(ref _windowInsets)?.Insets ?? default;

    private void ScheduleInputPane(nint hwnd)
    {
        if (hwnd == _windowHandle && _inputPaneRegistration == InputPaneRegistration.Unscheduled && !_disposed &&
            PostMessageW(hwnd, WmAttachInputPane, 0, 0))
            _inputPaneRegistration = InputPaneRegistration.Scheduled;
    }

    private bool InitializeInputPane(nint hwnd)
    {
        if (_disposed || _inputPaneRegistration != InputPaneRegistration.Scheduled)
            return false;
        _inputPaneRegistration = InputPaneRegistration.Attempted;
        _inputPane = WindowsInputPane.TryAttach(hwnd, () => PostMessageW(hwnd, WmInputPaneChanged, 0, 0));
        return UpdateWindowInsets(hwnd, refreshSystemBars: false);
    }

    private bool UpdateWindowInsets(nint hwnd, bool refreshSystemBars = true)
    {
        var previous = WindowInsets;
        var bars = refreshSystemBars ? ReadSystemBarInsets(hwnd) : previous.SystemBars;
        var pane = _inputPane?.Bounds ?? default;
        var ime = pane.Width > 0 && pane.Height > 0 && TryReadClientBounds(hwnd, out var client)
            ? UiWindowInsets.FromInputPane(client, pane) : default;
        var insets = new UiWindowInsets(bars, ime);
        if (insets == previous)
            return false;
        Volatile.Write(ref _windowInsets, insets == default ? null : new(insets));
        return true;
    }

    private static unsafe UiEdgeInsets ReadSystemBarInsets(nint hwnd)
    {
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        var info = new MonitorInfo { cbSize = (uint)sizeof(MonitorInfo) };
        if (monitor == nint.Zero || !GetMonitorInfoW(monitor, ref info))
            return default;
        var bounds = info.rcMonitor;
        var work = info.rcWork;
        if (work.left == bounds.left && work.top == bounds.top && work.right == bounds.right && work.bottom == bounds.bottom)
            return default;
        if (!TryReadClientBounds(hwnd, out var client))
            return default;

        return UiWindowInsets.FromWorkArea(client,
            new(bounds.left, bounds.top, bounds.right - bounds.left, bounds.bottom - bounds.top),
            new(work.left, work.top, work.right - work.left, work.bottom - work.top));
    }

    private static bool TryReadClientBounds(nint hwnd, out UiRect bounds)
    {
        var origin = new Point();
        if (GetClientRect(hwnd, out var client) && ClientToScreen(hwnd, ref origin))
        {
            bounds = new(origin.x, origin.y, client.right, client.bottom);
            return true;
        }
        bounds = default;
        return false;
    }
}
