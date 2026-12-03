using System.Runtime.InteropServices;

namespace Duxel.Platform.Linux;

public sealed unsafe partial class LinuxX11PlatformBackend
{
    private nint _randrLibrary;

    private (int X, int Y) GetInitialWindowPosition(int screen, nuint root)
    {
        var desktop = new MonitorBounds(0, 0, X11Native.XDisplayWidth(_display, screen), X11Native.XDisplayHeight(_display, screen));
        var monitor = FindStartupMonitor(root) ?? desktop;
        return (monitor.X + Math.Max(0, monitor.Width - _size.Width) / 2,
            monitor.Y + Math.Max(0, monitor.Height - _size.Height) / 2);
    }

    private MonitorBounds? FindStartupMonitor(nuint root)
    {
        // XRandR registers a close-display hook in Xlib. Keep its code loaded until XCloseDisplay returns.
        if (!NativeLibrary.TryLoad("libXrandr.so.2", out _randrLibrary))
            return null;

        if (!NativeLibrary.TryGetExport(_randrLibrary, "XRRQueryVersion", out var querySymbol)
            || !NativeLibrary.TryGetExport(_randrLibrary, "XRRGetMonitors", out var getSymbol)
            || !NativeLibrary.TryGetExport(_randrLibrary, "XRRFreeMonitors", out var freeSymbol))
            return null;

        var query = (delegate* unmanaged[Cdecl]<nint, int*, int*, int>)querySymbol;
        int major, minor;
        if (query(_display, &major, &minor) == 0 || major < 1 || (major == 1 && minor < 5))
            return null;

        var get = (delegate* unmanaged[Cdecl]<nint, nuint, int, int*, XRandRMonitor*>)getSymbol;
        var free = (delegate* unmanaged[Cdecl]<XRandRMonitor*, void>)freeSymbol;
        int count;
        var monitors = get(_display, root, 1, &count);
        if (monitors == null)
            return null;

        try
        {
            var hasPointer = X11Native.XQueryPointer(_display, root, out _, out _, out int x, out int y,
                out _, out _, out _) != 0;
            MonitorBounds? first = null;
            MonitorBounds? primary = null;
            for (int i = 0; i < count; i++)
            {
                ref var info = ref monitors[i];
                if (info.Width <= 0 || info.Height <= 0)
                    continue;
                var bounds = new MonitorBounds(info.X, info.Y, info.Width, info.Height);
                if (hasPointer && x >= bounds.X && x < (long)bounds.X + bounds.Width
                    && y >= bounds.Y && y < (long)bounds.Y + bounds.Height)
                    return bounds;

                first ??= bounds;
                if (info.Primary != 0)
                    primary = bounds;
            }
            return primary ?? first;
        }
        finally
        {
            free(monitors);
        }
    }

    private readonly record struct MonitorBounds(int X, int Y, int Width, int Height);

    [StructLayout(LayoutKind.Sequential)]
    private struct XRandRMonitor
    {
        internal nuint Name;
        internal int Primary, Automatic, OutputCount;
        internal int X, Y, Width, Height, MillimeterWidth, MillimeterHeight;
        internal nint Outputs;
    }
}
