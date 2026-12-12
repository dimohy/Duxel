using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend
{
    private sealed record WindowInsetState(UiWindowInsets Insets, UiRect? PopupWorkArea, UiRect? DisplayBounds);
    private enum InputPaneRegistration { Unscheduled, Scheduled, Attempted }
    private WindowInsetState? _windowInsets;
    private WindowsInputPane? _inputPane;
    private InputPaneRegistration _inputPaneRegistration;

    public UiWindowInsets WindowInsets => Volatile.Read(ref _windowInsets)?.Insets ?? default;
    public UiRect? PopupWorkArea => Volatile.Read(ref _windowInsets)?.PopupWorkArea;
    public UiRect? DisplayBoundsInClient => Volatile.Read(ref _windowInsets)?.DisplayBounds;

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
        var previous = Volatile.Read(ref _windowInsets);
        var bars = previous?.Insets.SystemBars ?? default;
        var popupWorkArea = previous?.PopupWorkArea;
        var displayBounds = previous?.DisplayBounds;
        var pane = _inputPane?.Bounds ?? default;
        var hasPane = pane is { Width: > 0, Height: > 0 };
        UiRect client = default;
        var hasClient = (refreshSystemBars || hasPane) && TryReadClientBounds(hwnd, out client);
        if (refreshSystemBars)
        {
            popupWorkArea = null;
            displayBounds = null;
            bars = hasClient ? ReadSystemBarInsets(hwnd, client, out popupWorkArea, out displayBounds) : default;
        }
        var ime = hasPane && hasClient
            ? UiWindowInsets.FromInputPane(client, pane) : default;
        var insets = new UiWindowInsets(bars, ime);
        if (insets == (previous?.Insets ?? default) && popupWorkArea == previous?.PopupWorkArea && displayBounds == previous?.DisplayBounds)
            return false;
        Volatile.Write(ref _windowInsets, new(insets, popupWorkArea, displayBounds));
        return true;
    }

    private static unsafe UiEdgeInsets ReadSystemBarInsets(nint hwnd, UiRect client, out UiRect? popupWorkArea, out UiRect? displayBounds)
    {
        popupWorkArea = null;
        displayBounds = null;
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        var info = new MonitorInfo { cbSize = (uint)sizeof(MonitorInfo) };
        if (monitor == nint.Zero || !GetMonitorInfoW(monitor, ref info))
            return default;
        var bounds = info.rcMonitor;
        var work = info.rcWork;
        var workArea = new UiRect(work.left, work.top, work.right - work.left, work.bottom - work.top);
        var monitorArea = new UiRect(bounds.left, bounds.top, bounds.right - bounds.left, bounds.bottom - bounds.top);
        displayBounds = monitorArea with { X = monitorArea.X - client.X, Y = monitorArea.Y - client.Y };
        popupWorkArea = workArea with { X = workArea.X - client.X, Y = workArea.Y - client.Y };
        if (work.left == bounds.left && work.top == bounds.top && work.right == bounds.right && work.bottom == bounds.bottom)
            return default;
        return UiWindowInsets.FromWorkArea(client, monitorArea, workArea);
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
