using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Linux;

public sealed unsafe partial class LinuxX11PlatformBackend : IPlatformRefreshIntervalProvider
{
    private const string XrandrLibrary = "libXrandr.so.2";
    private const uint RandrInterlace = 0x10, RandrDoubleScan = 0x20;
    private const int RandrScreenChangeMask = 1, RandrCrtcChangeMask = 2;
    private nuint _randrRoot;
    private int _randrEvent, _randrError;
    // Xlib error handlers are process-wide, so only one lookup can replace the handler at a time.
    private static readonly object RandrErrorLock = new();
    private static nint _randrErrorDisplay;
    private static int _randrErrorBase;
    private static delegate* unmanaged<nint, XErrorEvent*, int> _previousErrorHandler;
    private (long Left, long Top, long Right, long Bottom, double Rate)[] _displays = [];

    double? IPlatformRefreshIntervalProvider.RefreshIntervalSeconds
    {
        get
        {
            var window = Volatile.Read(ref _windowGeometry);
            int x = window.X + window.Width / 2, y = window.Y + window.Height / 2;
            double rate = 0, fastest = 0;
            foreach (var display in Volatile.Read(ref _displays))
            {
                fastest = Math.Max(fastest, display.Rate);
                if (x >= display.Left && x < display.Right && y >= display.Top && y < display.Bottom)
                    rate = Math.Max(rate, display.Rate);
            }
            if (rate == 0)
                rate = fastest;
            return rate > 0 ? 1 / rate : null;
        }
    }

    private void InitializeRefreshInterval(nuint root)
    {
        try
        {
            if (XRRQueryExtension(_display, out var randrEvent, out var randrError) == 0
                || XRRQueryVersion(_display, out var major, out var minor) == 0 || (major, minor).CompareTo((1, 3)) < 0)
                return;
            _randrRoot = root;
            _randrError = randrError;
            _randrEvent = randrEvent;
            XRRSelectInput(_display, root, RandrScreenChangeMask | RandrCrtcChangeMask);
            UpdateRefreshInterval();
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            // RandR is optional. The renderer uses its default interval.
            _randrEvent = 0;
        }
    }

    // RRScreenChangeNotify, followed by RRNotify for CRTC changes.
    private bool IsRefreshIntervalEvent(in X11Native.Event value)
        => _randrEvent != 0 && (value.Type == _randrEvent || value.Type == _randrEvent + 1);

    private void UpdateRefreshInterval()
    {
        var resources = XRRGetScreenResourcesCurrent(_display, _randrRoot);
        if (resources == null)
            return;
        var displays = new List<(long, long, long, long, double)>();
        // A display removed after the list was read makes its CRTC lookup fail.
        // The default Xlib handler ends the process for such an error.
        Monitor.Enter(RandrErrorLock);
        _randrErrorDisplay = _display;
        _randrErrorBase = _randrError;
        _previousErrorHandler = XSetErrorHandler(&HandleRandrError);
        try
        {
            for (var i = 0; i < resources->CrtcCount; i++)
            {
                var crtc = XRRGetCrtcInfo(_display, resources, resources->Crtcs[i]);
                if (crtc == null)
                    continue;
                if (crtc->Mode != 0)
                    for (var mode = 0; mode < resources->ModeCount; mode++)
                        // Virtual displays can report a zero or meaningless pixel clock.
                        if (resources->Modes[mode].Id == crtc->Mode && RefreshRate(in resources->Modes[mode]) is >= 20 and <= 1000 and var rate)
                            displays.Add((crtc->X, crtc->Y, (long)crtc->X + crtc->Width, (long)crtc->Y + crtc->Height, rate));
                XRRFreeCrtcInfo(crtc);
            }
        }
        finally
        {
            XSetErrorHandler(_previousErrorHandler);
            Monitor.Exit(RandrErrorLock);
            XRRFreeScreenResources(resources);
        }
        Volatile.Write(ref _displays, [.. displays]);
    }

    [UnmanagedCallersOnly]
    private static int HandleRandrError(nint display, XErrorEvent* error)
    {
        // BadRROutput, BadRRCrtc and BadRRMode.
        if (display == _randrErrorDisplay && error->ErrorCode >= _randrErrorBase && error->ErrorCode <= _randrErrorBase + 2)
            return 0;
        return _previousErrorHandler(display, error);
    }

    private static double RefreshRate(in RandrMode mode)
    {
        var lines = mode.VerticalTotal * ((mode.Flags & RandrDoubleScan) != 0 ? 2d : 1d) / ((mode.Flags & RandrInterlace) != 0 ? 2d : 1d);
        return mode.HorizontalTotal == 0 || lines == 0 ? 0 : mode.DotClock / (mode.HorizontalTotal * lines);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RandrResources
    {
        public nuint Timestamp, ConfigTimestamp;
        public int CrtcCount;
        public nuint* Crtcs;
        public int OutputCount;
        public nuint* Outputs;
        public int ModeCount;
        public RandrMode* Modes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RandrMode
    {
        public nuint Id;
        public uint Width, Height;
        public nuint DotClock;
        public uint HorizontalSyncStart, HorizontalSyncEnd, HorizontalTotal, HorizontalSkew;
        public uint VerticalSyncStart, VerticalSyncEnd, VerticalTotal;
        public nint Name;
        public uint NameLength;
        public nuint Flags;
    }

    // Leading fields of the library-owned XRRCrtcInfo.
    [StructLayout(LayoutKind.Sequential)]
    private struct RandrCrtc
    {
        public nuint Timestamp;
        public int X, Y;
        public uint Width, Height;
        public nuint Mode;
    }

    // Leading fields of XErrorEvent.
    [StructLayout(LayoutKind.Sequential)]
    private struct XErrorEvent
    {
        public int Type;
        public nint Display;
        public nuint Resource, Serial;
        public byte ErrorCode;
    }

    [LibraryImport("libX11.so.6")]
    private static partial delegate* unmanaged<nint, XErrorEvent*, int> XSetErrorHandler(delegate* unmanaged<nint, XErrorEvent*, int> handler);

    [LibraryImport(XrandrLibrary)]
    private static partial int XRRQueryExtension(nint display, out int eventBase, out int errorBase);

    [LibraryImport(XrandrLibrary)]
    private static partial int XRRQueryVersion(nint display, out int major, out int minor);

    [LibraryImport(XrandrLibrary)]
    private static partial void XRRSelectInput(nint display, nuint window, int mask);

    [LibraryImport(XrandrLibrary)]
    private static partial RandrResources* XRRGetScreenResourcesCurrent(nint display, nuint window);

    [LibraryImport(XrandrLibrary)]
    private static partial void XRRFreeScreenResources(RandrResources* resources);

    [LibraryImport(XrandrLibrary)]
    private static partial RandrCrtc* XRRGetCrtcInfo(nint display, RandrResources* resources, nuint crtc);

    [LibraryImport(XrandrLibrary)]
    private static partial void XRRFreeCrtcInfo(RandrCrtc* crtc);
}
