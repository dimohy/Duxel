using Duxel.Core;

namespace Duxel.Platform.Linux;

public sealed unsafe partial class LinuxX11PlatformBackend
{
    private sealed record WindowInsetState(UiEdgeInsets Edges, UiRect? PopupWorkArea, UiRect? DisplayBounds);
    private WindowInsetState? _windowInsets;
    private nuint _workAreaRoot, _workAreaAtom, _currentDesktopAtom;
    private UiRect _workAreaDisplay;
    private UiRect? _workArea;

    public UiWindowInsets WindowInsets => new(Volatile.Read(ref _windowInsets)?.Edges ?? default, default);
    public UiRect? PopupWorkArea => Volatile.Read(ref _windowInsets)?.PopupWorkArea;
    public UiRect? DisplayBoundsInClient => Volatile.Read(ref _windowInsets)?.DisplayBounds;

    private void InitializeWorkArea(int screen, nuint root)
    {
        _workAreaRoot = root;
        _workAreaAtom = X11Native.XInternAtom(_display, "_NET_WORKAREA", 0);
        _currentDesktopAtom = X11Native.XInternAtom(_display, "_NET_CURRENT_DESKTOP", 0);
        _workAreaDisplay = new(0, 0, X11Native.XDisplayWidth(_display, screen), X11Native.XDisplayHeight(_display, screen));
        RefreshWorkArea();
        UpdateSystemBarInsets();
    }

    private bool IsWorkAreaEvent(in X11Native.Event value)
    {
        if (value.Type == 22 && value.Configure.Window == _workAreaRoot)
        {
            _workAreaDisplay = new(0, 0, value.Configure.Width, value.Configure.Height);
            return true;
        }
        return value.Type == 28 && value.Property.Window == _workAreaRoot &&
            (value.Property.Atom == _workAreaAtom || value.Property.Atom == _currentDesktopAtom);
    }

    private void RefreshWorkArea()
    {
        _workArea = null;
        Span<uint> desktop = stackalloc uint[1];
        if (!TryReadCardinals(_currentDesktopAtom, 0, desktop) || desktop[0] > (int.MaxValue - 4) / 4)
            return;
        Span<uint> work = stackalloc uint[4];
        if (!TryReadCardinals(_workAreaAtom, (int)desktop[0] * 4, work) || work[2] == 0 || work[3] == 0 ||
            (double)work[0] + work[2] > _workAreaDisplay.Width || (double)work[1] + work[3] > _workAreaDisplay.Height)
            return;
        _workArea = new UiRect(work[0], work[1], work[2], work[3]);
    }

    private bool TryReadCardinals(nuint atom, int offset, Span<uint> values)
    {
        const nuint cardinal = 6;
        // Read from zero: the work-area property can shrink before the current-desktop value changes.
        var required = offset + values.Length;
        var result = X11Native.XGetWindowProperty(_display, _workAreaRoot, atom, 0, required, 0, cardinal,
            out var type, out var format, out var count, out _, out var data);
        try
        {
            if (result != 0 || type != cardinal || format != 32 || count < (nuint)required || data == 0)
                return false;
            // Xlib returns each 32-bit value in a native long.
            var source = (nuint*)data;
            for (var i = 0; i < values.Length; i++)
                values[i] = (uint)source[offset + i];
            return true;
        }
        finally
        {
            if (data != 0)
                X11Native.XFree(data);
        }
    }

    private bool UpdateSystemBarInsets()
    {
        UiEdgeInsets edges = default;
        UiRect? popupWorkArea = null;
        UiRect? displayBounds = null;
        if (_window != 0)
        {
            var client = Volatile.Read(ref _windowGeometry);
            var work = _workArea ?? _workAreaDisplay;
            popupWorkArea = work with { X = work.X - client.X, Y = work.Y - client.Y };
            displayBounds = _workAreaDisplay with { X = _workAreaDisplay.X - client.X, Y = _workAreaDisplay.Y - client.Y };
            if (work != _workAreaDisplay)
                edges = UiWindowInsets.FromWorkArea(new(client.X, client.Y, client.Width, client.Height), _workAreaDisplay, work);
        }
        var previous = Volatile.Read(ref _windowInsets);
        if (edges == (previous?.Edges ?? default) && popupWorkArea == previous?.PopupWorkArea && displayBounds == previous?.DisplayBounds)
            return false;
        Volatile.Write(ref _windowInsets, new(edges, popupWorkArea, displayBounds));
        return true;
    }
}
