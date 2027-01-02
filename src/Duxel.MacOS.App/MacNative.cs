using System.Runtime.InteropServices;
using System.Runtime.Versioning;

[assembly: SupportedOSPlatform("macos")]

namespace Duxel.MacOS.App;

internal static unsafe partial class MacNative
{
    private const string Library = "libDuxelMac.dylib";
    [StructLayout(LayoutKind.Sequential)]
    internal struct Event
    {
        internal int Kind, Code, Modifiers, Repeat;
        internal float X, Y;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct State
    {
        internal int Width, Height, Close, Inactive, Hidden, Resizing, Dark, ReduceMotion;
        internal float Scale;
        internal int ReduceTransparency, HighContrast;
        internal uint Accent, Invalidation;
        internal double Refresh;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Text
    {
        internal int Width, Height;
        internal float Baseline, Ascent, Descent, Leading, Advance, OriginX, Underline, Thickness;
        internal byte* Pixels;
        internal int CurveCount;
    }
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint dx_create(string title, int width, int height, int minWidth, int minHeight, int flags);
    [LibraryImport(Library)] internal static partial nint dx_layer(nint window);
    [LibraryImport(Library)] internal static partial void dx_close(nint window);
    [LibraryImport(Library)] internal static partial void dx_relative(nint window, nint enabled);
    [LibraryImport(Library)] internal static partial void dx_wake();
    [LibraryImport(Library)] internal static partial int dx_pump(nint window, int waitMs, out State state, out Event* events, nint tracking);
    [LibraryImport(Library)] internal static partial void dx_cursor(int cursor);
    [LibraryImport(Library)] internal static partial void dx_caret(nint window, float x, float y, float width, float height);
    [LibraryImport(Library)] internal static partial nint dx_preedit(nint window, out int caret);
    [LibraryImport(Library)] internal static partial void dx_discard(nint window);
    [LibraryImport(Library)] internal static partial nint dx_paste();
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int dx_panel(nint window, int kind, int multiple, string? title, string? directory,
        string? suggested, string? extension, byte* filters, out byte* result);
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)] internal static partial void dx_copy(string text);
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int dx_text(string font, string? secondary, int simulation, char* text, int length,
        float size, float tracking, int rtl, TextMode mode, float offsetX, out Text output);
    internal enum TextMode { Measure, LightInk, Outline, DarkInk }
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int dx_image(string path, out int width, out int height, out byte* data);
    [LibraryImport(Library)] internal static partial void dx_free(void* data);
}
