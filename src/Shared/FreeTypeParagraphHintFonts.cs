using System.Runtime.InteropServices;

namespace Duxel.Interop.Text;

/// <summary>Reads hinted horizontal metrics from the original faces for one paragraph batch.</summary>
internal sealed partial class FreeTypeParagraphHintFonts : IDisposable
{
#if DUXEL_FREETYPE_WINDOWS
    private const string FreeType = "freetype";
#else
    private const string FreeType = "libfreetype.so.6";
#endif
    private const int LoadNoScale = 1;
    private const int LoadIgnoreGlobalAdvanceWidth = 1 << 9;
    private const int LoadNoAutoHint = 1 << 15;
    private readonly Dictionary<string, Face> _faces = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    private nint _library;

    internal unsafe FreeTypeParagraphHintFonts()
    {
        Check(FT_Init_FreeType(out _library), "initialize");
        try
        {
            // Match the TrueType interpreter used by Android's FreeType text backend.
            uint version = 35;
            Check(FT_Property_Set(_library, "truetype", "interpreter-version", &version), "select TrueType interpreter");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal Face GetFace(string path)
    {
        if (_faces.TryGetValue(path, out var face))
            return face;

        var error = FT_New_Face(_library, path, default, out var handle);
        var pin = default(GCHandle);
        if (error != 0 && OperatingSystem.IsWindows() && path.Any(static character => character > 127))
        {
            // Windows FreeType builds may open narrow paths using the active ANSI code page.
            var bytes = File.ReadAllBytes(path);
            pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            error = FT_New_Memory_Face(_library, pin.AddrOfPinnedObject(), new(bytes.Length), default, out handle);
            if (error != 0)
                pin.Free();
        }
        Check(error, $"open '{path}'");
        face = new(handle, pin);
        _faces.Add(path, face);
        return face;
    }

    public void Dispose()
    {
        foreach (var face in _faces.Values)
            face.Dispose();
        _faces.Clear();
        if (_library != 0)
        {
            FT_Done_FreeType(_library);
            _library = 0;
        }
    }

    internal sealed class Face(nint handle, GCHandle pin) : IDisposable
    {
        private readonly Dictionary<uint, int> _designAdvances = [];
        private readonly Dictionary<(uint Glyph, uint Ppem), float> _hintedAdvances = [];
        private uint _ppem;

        internal float AdvanceDelta(uint glyph, uint ppem, float designScale, int nativeUnitsPerPixel = 0)
        {
            if (!_designAdvances.TryGetValue(glyph, out var design))
            {
                Check(FT_Get_Advance(handle, glyph, LoadNoScale, out var nativeDesign), $"read design advance for glyph {glyph}");
                design = checked((int)nativeDesign.Value);
                _designAdvances.Add(glyph, design);
            }
            if (!_hintedAdvances.TryGetValue((glyph, ppem), out var hinted))
            {
                if (_ppem != ppem)
                {
                    Check(FT_Set_Pixel_Sizes(handle, 0, ppem), $"set {ppem} pixels per em");
                    _ppem = ppem;
                }
                Check(FT_Get_Advance(handle, glyph, LoadNoAutoHint | LoadIgnoreGlobalAdvanceWidth, out var fixedAdvance),
                    $"read hinted advance for glyph {glyph}");
                hinted = (float)fixedAdvance.Value / 65536f;
                _hintedAdvances.Add((glyph, ppem), hinted);
            }
            var nominal = design * designScale;
            if (nativeUnitsPerPixel != 0)
                nominal = MathF.Round(nominal * nativeUnitsPerPixel, MidpointRounding.AwayFromZero) / nativeUnitsPerPixel;
            return hinted - nominal;
        }

        public void Dispose()
        {
            FT_Done_Face(handle);
            if (pin.IsAllocated)
                pin.Free();
        }
    }

    private static void Check(int error, string operation)
    {
        if (error != 0)
            throw new InvalidOperationException($"FreeType could not {operation}: error {error}.");
    }

    // FT_Long and FT_Fixed use the platform's C long, which differs between 64-bit Windows and Linux.
    [LibraryImport(FreeType)] private static partial int FT_Init_FreeType(out nint library);
    [LibraryImport(FreeType)] private static partial int FT_Done_FreeType(nint library);
    [LibraryImport(FreeType, StringMarshalling = StringMarshalling.Utf8)]
    private static unsafe partial int FT_Property_Set(nint library, string module, string property, void* value);
    [LibraryImport(FreeType, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int FT_New_Face(nint library, string path, CLong index, out nint face);
    [LibraryImport(FreeType)]
    private static partial int FT_New_Memory_Face(nint library, nint bytes, CLong length, CLong index, out nint face);
    [LibraryImport(FreeType)] private static partial int FT_Done_Face(nint face);
    [LibraryImport(FreeType)] private static partial int FT_Set_Pixel_Sizes(nint face, uint width, uint height);
    [LibraryImport(FreeType)] private static partial int FT_Get_Advance(nint face, uint glyph, int flags, out CLong advance);
}
