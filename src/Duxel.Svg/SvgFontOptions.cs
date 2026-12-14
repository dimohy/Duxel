using Duxel.Core;

namespace Duxel.Svg;

/// <summary>Explicit family alias for one font file/collection face. Style comes from the font, not the host font manager.</summary>
public sealed record SvgFontFace(string Family, string Path, int CollectionIndex = 0)
{
    /// <summary>Use a host-managed vector face in place of a font file. Path identifies the resource in that backend.</summary>
    public IPlatformVectorTextBackend? PlatformBackend { get; init; }

    /// <summary>Weight of an explicitly registered host face. File-backed faces use their own metadata.</summary>
    public int PlatformWeight { get; init; } = 400;
}
/// <summary>Snapshots explicit font files when the store is created. The byte limit applies to each file.
/// Platform font backends must remain available for the lifetime of the store.</summary>
public sealed record SvgFontOptions(string DefaultFamily, IReadOnlyList<SvgFontFace> Faces,
    long MaximumFontBytes = 32 * 1024 * 1024);
/// <summary>Counts registered native faces, provider requests and cached glyph-coverage checks; not raster work.</summary>
public readonly record struct SvgFontStatistics(int LoadedFaces, long TypefaceRequests, long GlyphChecks);
