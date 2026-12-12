using System.Runtime.InteropServices;

namespace Duxel.Platform.Linux;

public sealed unsafe partial class LinuxX11PlatformBackend
{
    private const int XiTouchBegin = 18, XiTouchUpdate = 19, XiTouchEnd = 20;
    private int _touchOpcode;
    private (int Device, int Detail)? _activeTouch;
    private uint _touchTimestamp;
    private double _touchStartTime;

    private void InitializeXInput(nuint root)
    {
        if (X11Native.XQueryExtension(_display, "XInputExtension", out var opcode, out _, out _) == 0 ||
            !NativeLibrary.TryLoad(X11Native.XiLibrary, out var library))
            return;
        NativeLibrary.Free(library);

        var major = 2;
        var minor = 2;
        if (X11Native.XIQueryVersion(_display, ref major, ref minor) != 0 || major < 2)
            return;
        ObserveInputDevices(root, opcode);
        if (major == 2 && minor < 2)
            return;

        const int allMasterDevices = 1;
        byte* mask = stackalloc byte[3];
        mask[0] = mask[1] = 0;
        mask[2] = (1 << (XiTouchBegin - 16)) | (1 << (XiTouchUpdate - 16)) | (1 << (XiTouchEnd - 16));
        var events = new X11Native.XIEventMask(allMasterDevices, 3, mask);
        if (X11Native.XISelectEvents(_display, _window, in events, 1) == 0)
            _touchOpcode = opcode;
    }

    private bool ProcessTouchEvent(ref X11Native.GenericEventCookie cookie)
    {
        if (_touchOpcode == 0 || cookie.Extension != _touchOpcode || cookie.EventType is < XiTouchBegin or > XiTouchEnd ||
            X11Native.XGetEventData(_display, ref cookie) == 0)
            return false;
        try
        {
            if (cookie.Data == 0)
                return false;
            var touch = (X11Native.XIDeviceEventPrefix*)cookie.Data;
            if (touch->Window != _window)
                return false;
            var id = (touch->SourceId, touch->Detail);
            var timestamp = (uint)touch->Time;
            if (cookie.EventType == XiTouchBegin)
            {
                if (_activeTouch.HasValue || _input.HasPressedButton)
                    return false;
                _activeTouch = id;
                _touchTimestamp = timestamp;
                _touchStartTime = TimeSeconds;
            }
            else if (_activeTouch != id)
                return false;

            var before = _input.BeginEvent();
            var down = cookie.EventType != XiTouchEnd;
            _input.TouchContact(down, new((float)touch->EventX, (float)touch->EventY));
            _input.EndEvent(before, ContentScale, _touchStartTime + unchecked(timestamp - _touchTimestamp) / 1000d);
            if (!down)
                _activeTouch = null;
            return true;
        }
        finally
        {
            X11Native.XFreeEventData(_display, ref cookie);
        }
    }
}

internal static unsafe partial class X11Native
{
    internal const int GenericEvent = 35;
    internal const string XiLibrary = "libXi.so.6";

    [StructLayout(LayoutKind.Sequential)]
    internal struct GenericEventCookie
    {
        internal int Type;
        internal nuint Serial;
        internal int SendEvent;
        internal nint Display;
        internal int Extension, EventType;
        internal uint Cookie;
        internal nint Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XIDeviceEventPrefix
    {
        internal int Type;
        internal nuint Serial;
        internal int SendEvent;
        internal nint Display;
        internal int Extension, EventType;
        internal nuint Time;
        internal int DeviceId, SourceId, Detail;
        internal nuint Root, Window, Child;
        internal double RootX, RootY, EventX, EventY;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct XIEventMask(int deviceId, int maskLength, byte* mask)
    {
        internal readonly int DeviceId = deviceId;
        internal readonly int MaskLength = maskLength;
        internal readonly byte* Mask = mask;
    }

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int XQueryExtension(nint display, string name, out int opcode, out int firstEvent, out int firstError);
    [LibraryImport(Library)]
    internal static partial int XGetEventData(nint display, ref GenericEventCookie cookie);
    [LibraryImport(Library)]
    internal static partial void XFreeEventData(nint display, ref GenericEventCookie cookie);
    [LibraryImport(XiLibrary)]
    internal static partial int XIQueryVersion(nint display, ref int major, ref int minor);
    [LibraryImport(XiLibrary)]
    internal static partial int XISelectEvents(nint display, nuint window, in XIEventMask events, int count);
}
