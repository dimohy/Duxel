using System.Runtime.InteropServices;
using System.Text;

namespace Duxel.Core;

internal interface IParagraphUnicode
{
    int Property(int rune, int property);
    string? LikelyScript(string name);
    int[] Boundaries(string text, string locale);
}

internal interface IBrowserUnicode : IParagraphUnicode
{
    string NormalizeCompatibility(string text, bool decompose);
}

internal sealed class IcuUnicode(nint library, string suffix) : IParagraphUnicode
{
    internal static IBrowserUnicode? Browser { get; set; }
    internal static readonly Lazy<IParagraphUnicode> Instance = new(() => OperatingSystem.IsBrowser()
        ? Browser ?? throw new PlatformNotSupportedException("Start the Duxel browser host before formatting text.")
        : Load());

    private const int LineIterator = 2;
    private readonly Open _open = Export<Open>(library, "ubrk_open" + suffix);
    private readonly Next _next = Export<Next>(library, "ubrk_next" + suffix);
    private readonly Close _close = Export<Close>(library, "ubrk_close" + suffix);
    private readonly GetProperty _property = Export<GetProperty>(library, "u_getIntPropertyValue" + suffix);
    private readonly AddLikelySubtags _addLikelySubtags = Export<AddLikelySubtags>(library, "uloc_addLikelySubtags" + suffix);

    public int Property(int rune, int property) => _property(rune, property);

    public string? LikelyScript(string name)
    {
        var buffer = new byte[256];
        var status = 0;
        var length = _addLikelySubtags(name, buffer, buffer.Length, ref status);
        if (status > 0 || length <= 0 || length >= buffer.Length)
            return null;
        var locale = Encoding.UTF8.GetString(buffer, 0, length);
        var separator = locale.IndexOf('_');
        return separator >= 0 && separator + 5 < locale.Length && locale[separator + 5] == '_'
            ? locale.Substring(separator + 1, 4) : null;
    }

    public int[] Boundaries(string text, string locale)
    {
        var buffer = GCHandle.Alloc(text, GCHandleType.Pinned);
        nint iterator = 0;
        try
        {
            var status = 0;
            iterator = _open(LineIterator, locale, buffer.AddrOfPinnedObject(), text.Length, ref status);
            if (iterator == 0 || status > 0)
                throw new InvalidOperationException($"ICU could not open line breaking for '{locale}' (status {status}).");
            var offsets = new List<int>();
            for (var offset = _next(iterator); offset >= 0; offset = _next(iterator))
                offsets.Add(offset);
            return offsets.ToArray();
        }
        finally
        {
            if (iterator != 0)
                _close(iterator);
            buffer.Free();
        }
    }

    private static IcuUnicode Load()
    {
        if (OperatingSystem.IsWindows())
        {
            foreach (var name in new[] { "icu.dll", "icuuc.dll" })
                if (TryLoad(Path.Combine(Environment.SystemDirectory, name), "", out var iterator))
                    return iterator!;
        }
        else if (OperatingSystem.IsMacOS())
        {
            if (TryLoad("/usr/lib/libicucore.A.dylib", "", out var iterator))
                return iterator!;
        }
        else if (OperatingSystem.IsLinux())
        {
            // ICU's runtime package installs a major-version soname. The unversioned symlink
            // may require the distribution's development package.
            for (var version = 120; version >= 71; version--)
                if (TryLoad($"libicuuc.so.{version}", $"_{version}", out var iterator))
                    return iterator!;
        }
        throw new PlatformNotSupportedException("Unicode paragraph options require system ICU with line iteration and character property support.");
    }

    private static bool TryLoad(string path, string suffix, out IcuUnicode? iterator)
    {
        iterator = null;
        if (!NativeLibrary.TryLoad(path, out var library))
            return false;
        if (NativeLibrary.TryGetExport(library, "ubrk_open" + suffix, out _) &&
            NativeLibrary.TryGetExport(library, "ubrk_next" + suffix, out _) &&
            NativeLibrary.TryGetExport(library, "ubrk_close" + suffix, out _) &&
            NativeLibrary.TryGetExport(library, "u_getIntPropertyValue" + suffix, out _) &&
            NativeLibrary.TryGetExport(library, "uloc_addLikelySubtags" + suffix, out _))
        {
            iterator = new(library, suffix);
            return true;
        }
        NativeLibrary.Free(library);
        return false;
    }

    private static T Export<T>(nint library, string symbol) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, symbol));

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint Open(int type, [MarshalAs(UnmanagedType.LPUTF8Str)] string locale, nint text, int length, ref int status);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Next(nint iterator);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Close(nint iterator);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate int GetProperty(int rune, int property);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int AddLikelySubtags([MarshalAs(UnmanagedType.LPUTF8Str)] string locale, [Out] byte[] result,
        int capacity, ref int status);
}
