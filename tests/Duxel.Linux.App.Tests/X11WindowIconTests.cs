using Duxel.Platform.Linux;

internal static unsafe class X11WindowIconTests
{
    internal static void Run()
    {
        using (var plain = new LinuxX11PlatformBackend(new(Visible: false)))
        {
            if (plain.HasWindowIcon) throw new InvalidOperationException("Unexpected default icon.");
        }

        // Exercise a split property write and verify both endpoints through a second connection.
        const int side = 256;
        var rgba = new byte[side * side * 4];
        rgba[0] = 0x11; rgba[1] = 0x22; rgba[2] = 0x33; rgba[3] = 0x44;
        rgba[^4] = 0xAA; rgba[^3] = 0xBB; rgba[^2] = 0xCC; rgba[^1] = 0xFF;
        using var platform = new LinuxX11PlatformBackend(new(Visible: false) { Icon = new(side, side, rgba) });
        if (!platform.HasWindowIcon || platform.GetWindowIconImage().Width != side)
            throw new InvalidOperationException("The application cannot retrieve its window icon.");
        var display = X11Native.XOpenDisplay(0);
        if (display == 0) throw new InvalidOperationException("Cannot open X11 verification connection.");
        try
        {
            var name = X11Native.XInternAtom(display, "_NET_WM_ICON", 0);
            var cardinal = X11Native.XInternAtom(display, "CARDINAL", 0);
            const int length = 2 + side * side;
            int status = X11Native.XGetWindowProperty(display, platform.WindowHandle, name, 0, length, 0, cardinal,
                out var actual, out int format, out var count, out var remaining, out var data);
            try
            {
                if (status != 0 || actual != cardinal || format != 32 || count != length || remaining != 0 || data == 0)
                    throw new InvalidOperationException("Incorrect _NET_WM_ICON format, type or length.");
                var values = new ReadOnlySpan<nuint>((void*)data, length);
                if (values[0] != side || values[1] != side || (uint)values[2] != 0x44112233 || (uint)values[^1] != 0xFFAABBCC)
                    throw new InvalidOperationException("The X11 icon lost its dimensions or ARGB channels.");
                Console.WriteLine("PASS 256x256 X11 window icon survives multi-request upload and native readback");
            }
            finally { if (data != 0) X11Native.XFree(data); }
        }
        finally { X11Native.XCloseDisplay(display); }
    }
}
