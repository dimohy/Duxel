using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;

namespace Duxel.Browser;

/// <summary>Marshals text and reports errors during synchronous native WebAssembly calls.</summary>
public static partial class BrowserBridge
{
    [JSImport("argument", "duxel")]
    public static partial string Argument();

    [JSImport("returnText", "duxel")]
    public static partial void ReturnText(string value);

    // A managed exception must never escape an UnmanagedCallersOnly entry point.
    public static void Report(Exception error) => ReportError(error.Message);

    [JSImport("reportError", "duxel")]
    private static partial void ReportError(string message);
}

public static partial class BrowserApp
{
    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_Frame")]
    private static double NativeFrame(double time, double width, double height, double density, double idle, int inactive, int reduced)
    {
        try { return Frame(time, width, height, density, idle, inactive != 0, reduced != 0); }
        catch (Exception error) { BrowserBridge.Report(error); return 0; }
    }

    // The browser rejected drawing commands or the app failed to compose a frame.
    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_Repaint")]
    private static void NativeRepaint()
    {
        try { BrowserRenderer.Recover(); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_Pointer")]
    private static void NativePointer(double x, double y, int buttons, double wheelX, double wheelY, int modifiers, int touch)
    {
        try { Pointer(x, y, buttons, wheelX, wheelY, modifiers, touch != 0); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_CancelPointer")]
    private static void NativeCancelPointer()
    {
        try { CancelPointer(); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_BeginRelative")]
    private static int NativeBeginRelative()
    {
        try { return BeginRelative() ? 1 : 0; }
        catch (Exception error) { BrowserBridge.Report(error); return 0; }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_MoveRelative")]
    private static void NativeMoveRelative(int x, int y)
    {
        try { MoveRelative(x, y); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_EndRelative")]
    private static void NativeEndRelative(int cancelled)
    {
        try { EndRelative(cancelled != 0); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_Key")]
    private static void NativeKey(int down, int modifiers, int repeat)
    {
        try { Key(BrowserBridge.Argument(), down != 0, modifiers, repeat != 0); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_CompletePaste")]
    private static void NativeCompletePaste(int request)
    {
        try { Input.CompletePaste(request, _context?.State, BrowserBridge.Argument()); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_InsertText")]
    private static void NativeInsertText(int paste)
    {
        try { InsertText(BrowserBridge.Argument(), paste != 0); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_Compose")]
    private static void NativeCompose()
    {
        try { Compose(BrowserBridge.Argument()); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_Blur")]
    private static void NativeBlur()
    {
        try { Blur(); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }

    [UnmanagedCallersOnly(EntryPoint = "duxel_Host_Close")]
    private static void NativeClose()
    {
        try { Close(); }
        catch (Exception error) { BrowserBridge.Report(error); }
    }
}
