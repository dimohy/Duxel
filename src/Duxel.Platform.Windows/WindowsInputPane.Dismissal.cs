using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Duxel.Platform.Windows;

internal sealed unsafe partial class WindowsInputPane
{
    internal static bool TryShowForWindow(nint window) => TrySetVisibility(window, visible: true);
    internal static bool TryHideForWindow(nint window) => TrySetVisibility(window, visible: false);

    private static bool TrySetVisibility(nint window, bool visible)
    {
        var apartmentResult = CoGetApartmentType(out var apartment, out _);
        if (apartmentResult < 0 && apartmentResult != unchecked((int)0x800401F0))
            return false;
        var status = RoInitialize(apartmentResult >= 0 && apartment is 0 or 3 ? 0u : 1u);
        if (status < 0)
            return false;
        nint name = 0, interop = 0, pane = 0;
        try
        {
            const string className = "Windows.UI.ViewManagement.InputPane";
            fixed (char* chars = className)
                status = WindowsCreateString(chars, className.Length, out name);
            if (status < 0)
                return false;

            // inputpaneinterop.h and windows.ui.viewmanagement.h.
            var interopId = new Guid("75cf2c57-9195-4931-8332-f0b409e916af");
            if (RoGetActivationFactory(name, in interopId, out interop) < 0)
                return false;
            var paneId = new Guid("8a6b3f26-7090-4793-944c-c3f2cde26276");
            var getForWindow = (delegate* unmanaged[Stdcall]<nint, nint, Guid*, nint*, int>)(*(void***)interop)[6];
            status = getForWindow(interop, window, &paneId, &pane);
            if (status < 0)
                return false;

            // IInputPane2 exposes TryShow followed by TryHide.
            var setVisibility = (delegate* unmanaged[Stdcall]<nint, byte*, int>)(*(void***)pane)[visible ? 6 : 7];
            byte accepted = 0;
            status = setVisibility(pane, &accepted);
            if (status < 0)
                Debug.WriteLine($"Windows could not {(visible ? "show" : "dismiss")} the input pane: 0x{status:X8}.");
            return status >= 0 && accepted != 0;
        }
        finally
        {
            if (pane != 0) Marshal.Release(pane);
            if (interop != 0) Marshal.Release(interop);
            if (name != 0) WindowsDeleteString(name);
            RoUninitialize();
        }
    }

    [LibraryImport("ole32.dll")] private static partial int CoGetApartmentType(out int type, out int qualifier);
    [LibraryImport("combase.dll")] private static partial int RoInitialize(uint type);
    [LibraryImport("combase.dll")] private static partial void RoUninitialize();
    [LibraryImport("combase.dll")] private static partial int WindowsCreateString(char* text, int length, out nint value);
    [LibraryImport("combase.dll")] private static partial int WindowsDeleteString(nint value);
    [LibraryImport("combase.dll")] private static partial int RoGetActivationFactory(nint name, in Guid iid, out nint factory);
}
