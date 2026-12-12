using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Linux;

public sealed unsafe partial class LinuxX11PlatformBackend
{
    private const int XiHierarchyChanged = 11;
    private const int XiAllDevices = 0;
    private const int XiSlavePointer = 3, XiSlaveKeyboard = 4;
    private const int XiKeyClass = 0, XiValuatorClass = 2, XiTouchClass = 8;
    private const int XiRelativeMode = 0, XiDirectTouch = 1;
    private int _inputDevicesOpcode;
    private nuint _relativePointerX, _relativePointerY;
    private volatile UiInputDevices _inputDevices;

    public UiInputDevices InputDevices => _inputDevices;

    private void ObserveInputDevices(nuint root, int opcode)
    {
        byte* mask = stackalloc byte[2];
        mask[0] = 0;
        mask[1] = 1 << (XiHierarchyChanged - 8);
        var events = new X11Native.XIEventMask(XiAllDevices, 2, mask);
        if (X11Native.XISelectEvents(_display, root, in events, 1) == 0)
        {
            _inputDevicesOpcode = opcode;
            _relativePointerX = X11Native.XInternAtom(_display, "Rel X", 0);
            _relativePointerY = X11Native.XInternAtom(_display, "Rel Y", 0);
            RefreshInputDevices();
        }
    }

    private bool IsInputDeviceHierarchyEvent(in X11Native.GenericEventCookie cookie)
        => _inputDevicesOpcode != 0 && cookie.Extension == _inputDevicesOpcode && cookie.EventType == XiHierarchyChanged;

    private bool RefreshInputDevices()
    {
        var devices = X11Native.XIQueryDevice(_display, XiAllDevices, out var count);
        if (devices == null)
            return false;

        var flags = UiInputDevices.None;
        try
        {
            for (var index = 0; index < count; index++)
            {
                ref var device = ref devices[index];
                if (device.Enabled == 0 || device.Use is not (XiSlavePointer or XiSlaveKeyboard) ||
                    Marshal.PtrToStringUTF8(device.Name)?.Contains(" XTEST ", StringComparison.Ordinal) == true)
                    continue;
                flags |= device.Use == XiSlaveKeyboard ? Keyboard(device) : Mouse(device);
                if (flags == (UiInputDevices.Keyboard | UiInputDevices.Mouse))
                    break;
            }
        }
        finally
        {
            X11Native.XIFreeDeviceInfo(devices);
        }

        if (flags == _inputDevices)
            return false;
        _inputDevices = flags;
        return true;
    }

    private static UiInputDevices Keyboard(in X11Native.XIDeviceInfo device)
    {
        for (var index = 0; index < device.ClassCount; index++)
        {
            var type = device.Classes[index];
            if (*type == XiKeyClass && ((X11Native.XIKeyClassInfo*)type)->KeyCount > 0)
                return UiInputDevices.Keyboard;
        }
        return UiInputDevices.None;
    }

    private UiInputDevices Mouse(in X11Native.XIDeviceInfo device)
    {
        var relativeX = false;
        var relativeY = false;
        for (var index = 0; index < device.ClassCount; index++)
        {
            var type = device.Classes[index];
            // A direct-touch screen or drawing tablet is not a precision pointer.
            if (*type == XiTouchClass && ((X11Native.XITouchClassInfo*)type)->Mode == XiDirectTouch)
                return UiInputDevices.None;
            if (*type != XiValuatorClass)
                continue;
            var axis = (X11Native.XIValuatorClassInfo*)type;
            if (axis->Mode != XiRelativeMode)
                continue;
            // A relative scroll wheel on an absolute pointer does not supply cursor motion.
            relativeX |= axis->Label == _relativePointerX || axis->Label == 0 && axis->Number == 0;
            relativeY |= axis->Label == _relativePointerY || axis->Label == 0 && axis->Number == 1;
        }
        return relativeX && relativeY ? UiInputDevices.Mouse : UiInputDevices.None;
    }
}

internal static unsafe partial class X11Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct XIDeviceInfo
    {
        internal int Id;
        internal nint Name;
        internal int Use, Attachment, Enabled, ClassCount;
        internal int** Classes;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XIKeyClassInfo
    {
        internal int Type, SourceId, KeyCount;
        internal int* Keycodes;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XITouchClassInfo
    {
        internal int Type, SourceId, Mode, TouchCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct XIValuatorClassInfo
    {
        internal int Type, SourceId, Number;
        internal nuint Label;
        internal double Minimum, Maximum, Value;
        internal int Resolution, Mode;
    }

    [LibraryImport(XiLibrary)]
    internal static partial XIDeviceInfo* XIQueryDevice(nint display, int deviceId, out int count);
    [LibraryImport(XiLibrary)]
    internal static partial void XIFreeDeviceInfo(XIDeviceInfo* devices);
}
