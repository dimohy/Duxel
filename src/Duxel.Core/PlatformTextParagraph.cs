using System.Buffers;
using System.Text;

namespace Duxel.Core;

public enum PlatformTextParagraphDirection
{
    LeftToRight,
    RightToLeft
}

/// <summary>A complete source interval with explicit typography; its index is also the paint-style slot.</summary>
public readonly record struct PlatformTextParagraphStyle(int Start, int Length, string FontPath,
    string? SecondaryFontPath, float FontSize)
{
    // Zero keeps the public contract of distinct style indices.
    internal int PaintGroup { get; init; }
    internal float LetterSpacing { get; init; }
    /// <summary>OpenType features in CSS font-feature-settings syntax for this source interval.</summary>
    public string? FontFeatureSettings { get; init; }
    /// <summary>Preferred BCP 47 language tags for this text interval.</summary>
    public string? LocaleList { get; init; }
    internal UiTextGeometricTransform? GeometricTransform { get; init; }

    internal bool SharesPaintWith(PlatformTextParagraphStyle other)
        => PaintGroup != 0 && PaintGroup == other.PaintGroup;
}

/// <summary>One U+FFFC source character reserved for an externally painted atomic object.</summary>
public readonly record struct PlatformTextParagraphObject(int Start, float Width, float Height, float Baseline);

/// <summary>Native top-left allocation, retained without an object handle or a glyph surrogate.</summary>
public readonly record struct PlatformTextParagraphObjectPlacement(int Start, UiRect Bounds, bool RightToLeft);

/// <summary>Immutable paragraph input. Width constrains native wrapping; infinity explicitly selects no wrapping.</summary>
public sealed class PlatformTextParagraphRequest
{
    private readonly PlatformTextParagraphStyle[] _styles;
    private readonly PlatformTextParagraphObject[] _objects;
    public string Text
    {
        get;
    }
    public ReadOnlyMemory<PlatformTextParagraphStyle> Styles => _styles;
    internal UiTextLocaleRange[] LocaleRanges { get; }
    internal bool HasGeometricTransform { get; }
    internal bool HasMixedHorizontalScale { get; }
    internal bool HasNonPositiveHorizontalScale { get; }
    internal int StyleIndexAt(int source)
    {
        var low = 0;
        var high = _styles.Length - 1;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (_styles[middle].Start + _styles[middle].Length <= source)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }
    public ReadOnlyMemory<PlatformTextParagraphObject> Objects => _objects;
    public float Width
    {
        get;
    }
    public PlatformTextParagraphDirection Direction
    {
        get;
    }
    /// <summary>Distributes extra space along wrapped lines. Requires a bounded layout width.</summary>
    public bool Justify { get; init; }
    internal bool AnalyzeLineBreaks { get; init; }
    internal bool SuppressNativeHyphens { get; init; }
    internal bool UseHintedAdvances { get; init; }

    public PlatformTextParagraphRequest(string text, ReadOnlySpan<PlatformTextParagraphStyle> styles,
        float width = float.PositiveInfinity, PlatformTextParagraphDirection direction = PlatformTextParagraphDirection.LeftToRight)
        : this(text, styles, [], width, direction)
    {
    }

    public PlatformTextParagraphRequest(string text, ReadOnlySpan<PlatformTextParagraphStyle> styles,
        ReadOnlySpan<PlatformTextParagraphObject> objects, float width = float.PositiveInfinity,
        PlatformTextParagraphDirection direction = PlatformTextParagraphDirection.LeftToRight)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (styles.IsEmpty || float.IsNaN(width) || width < 0 || (uint)direction > 1)
            throw new ArgumentException("A paragraph requires explicit styles, a nonnegative width and a valid base direction.");
        for (var position = 0; position < text.Length;)
        {
            if (Rune.DecodeFromUtf16(text.AsSpan(position), out _, out var consumed) != OperationStatus.Done)
                throw new ArgumentException("Paragraph source must contain valid UTF16.", nameof(text));
            position += consumed;
        }
        var firstScale = styles[0].GeometricTransform?.ScaleX ?? 1;
        var covered = 0;
        foreach (var style in styles)
        {
            if (style.Start != covered || style.Length < 0 || style.Length > text.Length - covered
                || string.IsNullOrWhiteSpace(style.FontPath)
                || style.SecondaryFontPath is not null && string.IsNullOrWhiteSpace(style.SecondaryFontPath)
                || !float.IsFinite(style.FontSize) || style.FontSize <= 0 || !float.IsFinite(style.LetterSpacing))
                throw new ArgumentException("Paragraph typography must cover valid original source intervals exactly.", nameof(styles));
            if (style.GeometricTransform is { } transform)
            {
                HasGeometricTransform |= !transform.IsIdentity;
                HasMixedHorizontalScale |= transform.ScaleX != firstScale;
                HasNonPositiveHorizontalScale |= transform.ScaleX <= 0;
            }
            else
                HasMixedHorizontalScale |= firstScale != 1;
            covered += style.Length;
            if (covered > 0 && covered < text.Length && char.IsHighSurrogate(text[covered - 1]) && char.IsLowSurrogate(text[covered]))
                throw new ArgumentException("A typography interval cannot split a UTF16 surrogate pair.", nameof(styles));
        }
        if (covered != text.Length)
            throw new ArgumentException("Paragraph typography omits original source text.", nameof(styles));
        var previousObject = -1;
        foreach (var item in objects)
        {
            if (item.Start <= previousObject || item.Start >= text.Length || text[item.Start] != '\uFFFC'
                || !float.IsFinite(item.Width) || item.Width < 0 || !float.IsFinite(item.Height) || item.Height < 0
                || !float.IsFinite(item.Baseline))
                throw new ArgumentException("Paragraph objects require ordered unique replacement characters and finite metrics.", nameof(objects));
            previousObject = item.Start;
        }
        Text = text;
        _styles = styles.ToArray();
        LocaleRanges = UiTextLocaleList.Resolve(text, _styles);
        _objects = objects.ToArray();
        Width = width;
        Direction = direction;
    }
}

/// <summary>Original native glyph order and offsets together with absolute paragraph positions.</summary>
public readonly record struct PlatformTextParagraphGlyph(uint Index, int SourcePosition, float Advance,
    float AdvanceOffset, float AscenderOffset, float X, float Y);

internal readonly record struct PlatformTextRunRasterContext(int LeftFromOrigin, int TopFromOrigin, int Width, int Height,
    bool PreviousInk);

/// <summary>Managed paint data; no native font face, layout, callback or other handle may be retained.</summary>
public sealed class PlatformTextParagraphRun
{
    private PlatformTextParagraphGlyph[]? _positionedGlyphs;
    private readonly PlatformTextParagraphRun? _translationSource;
    private readonly int _sourceOffset;
    private readonly float _verticalOffset;
    private int _rasterHash;
    private bool _hasRasterHash;
    // Concurrent readers can both build this value. They publish identical immutable arrays.
    private PlatformTextParagraphGlyph[] _glyphs => Volatile.Read(ref _positionedGlyphs) ?? PositionGlyphs();
    internal int GlyphCount => (_translationSource ?? this)._glyphs.Length;
    internal int FirstSourcePosition => _translationSource is { } source
        ? _sourceOffset + source.FirstSourcePosition : _glyphs[0].SourcePosition;
    internal int RasterHash
    {
        get
        {
            if (!Volatile.Read(ref _hasRasterHash))
            {
                _rasterHash = ComputeRasterHash();
                Volatile.Write(ref _hasRasterHash, true);
            }
            return _rasterHash;
        }
    }
    internal PlatformTextRunRasterContext? RasterContext { get; }
    internal PlatformTextParagraphRun? NativePaintRun { get; private init; }
    internal UiTextGeometricTransform? GeometricTransform { get; private init; }
    private static UiVector2 Fraction(UiVector2 origin) => new(origin.X - MathF.Floor(origin.X), origin.Y - MathF.Floor(origin.Y));
    internal bool RasterEquals(PlatformTextParagraphRun other)
    {
        if (ReferenceEquals(this, other))
            return true;
        if (RasterHash != other.RasterHash || FontPath != other.FontPath || FontSize != other.FontSize
            || RasterContext != other.RasterContext || BidiLevel != other.BidiLevel || Fraction(Origin) != Fraction(other.Origin) || _glyphs.Length != other._glyphs.Length)
            return false;
        for (var i = 0; i < _glyphs.Length; i++)
        {
            var a = _glyphs[i];
            var b = other._glyphs[i];
            if (a.Index != b.Index || a.Advance != b.Advance || a.AdvanceOffset != b.AdvanceOffset
                || a.AscenderOffset != b.AscenderOffset || a.X - Origin.X != b.X - other.Origin.X
                || a.Y - Origin.Y != b.Y - other.Origin.Y)
                return false;
        }
        return true;
    }
    public int StyleIndex
    {
        get;
    }
    public string FontPath
    {
        get;
    }
    public float FontSize
    {
        get;
    }
    public uint BidiLevel
    {
        get;
    }
    public UiVector2 Origin
    {
        get;
    }
    public ReadOnlyMemory<PlatformTextParagraphGlyph> Glyphs => _glyphs;

    public PlatformTextParagraphRun(int styleIndex, string fontPath, float fontSize, uint bidiLevel,
        UiVector2 origin, ReadOnlySpan<PlatformTextParagraphGlyph> glyphs)
        : this(styleIndex, fontPath, fontSize, bidiLevel, origin, glyphs, null) { }

    internal PlatformTextParagraphRun(int styleIndex, string fontPath, float fontSize, uint bidiLevel,
        UiVector2 origin, ReadOnlySpan<PlatformTextParagraphGlyph> glyphs, PlatformTextRunRasterContext? rasterContext)
        : this(styleIndex, fontPath, fontSize, bidiLevel, origin, glyphs.ToArray(), rasterContext) { }

    private PlatformTextParagraphRun(int styleIndex, string fontPath, float fontSize, uint bidiLevel,
        UiVector2 origin, PlatformTextParagraphGlyph[] glyphs, PlatformTextRunRasterContext? rasterContext)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fontPath);
        if (styleIndex < 0 || !float.IsFinite(fontSize) || fontSize <= 0 || !float.IsFinite(origin.X) || !float.IsFinite(origin.Y))
            throw new ArgumentException("Paragraph runs require a valid style, explicit font and finite native origin.");
        foreach (var glyph in glyphs)
            if (glyph.SourcePosition < 0 || !float.IsFinite(glyph.Advance) || glyph.Advance < 0
                || !float.IsFinite(glyph.AdvanceOffset) || !float.IsFinite(glyph.AscenderOffset)
                || !float.IsFinite(glyph.X) || !float.IsFinite(glyph.Y))
                throw new ArgumentException("Paragraph glyphs require original source positions and finite native placement.", nameof(glyphs));
        StyleIndex = styleIndex;
        FontPath = fontPath;
        FontSize = fontSize;
        BidiLevel = bidiLevel;
        Origin = origin;
        _positionedGlyphs = glyphs;
        RasterContext = rasterContext;
    }

    private PlatformTextParagraphRun(PlatformTextParagraphRun source, int styleIndex, int sourceOffset, float verticalOffset)
    {
        StyleIndex = styleIndex;
        FontPath = source.FontPath;
        FontSize = source.FontSize;
        BidiLevel = source.BidiLevel;
        Origin = new(source.Origin.X, source.Origin.Y + verticalOffset);
        RasterContext = source.RasterContext;
        NativePaintRun = source.NativePaintRun;
        GeometricTransform = source.GeometricTransform;
        _translationSource = source;
        _sourceOffset = sourceOffset;
        _verticalOffset = verticalOffset;
    }

    // Off-screen document lines keep only their translation. The glyph positions follow when a line is painted.
    internal PlatformTextParagraphRun Translate(int styleIndex, int sourceOffset, float verticalOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(styleIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceOffset);
        return new(this, styleIndex, sourceOffset, verticalOffset);
    }

    private PlatformTextParagraphGlyph[] PositionGlyphs()
    {
        var glyphs = _translationSource!.Reposition(StyleIndex, _sourceOffset, _verticalOffset)._glyphs;
        Volatile.Write(ref _positionedGlyphs, glyphs);
        return glyphs;
    }

    private int ComputeRasterHash()
    {
        // Pixel content follows glyph geometry and subpixel phase, independently
        // of source/style indices and whole-pixel placement after paragraph reflow.
        var hash = new HashCode();
        hash.Add(FontPath);
        hash.Add(FontSize);
        hash.Add(BidiLevel);
        hash.Add(RasterContext);
        hash.Add(Fraction(Origin));
        foreach (var glyph in _glyphs)
        {
            hash.Add(glyph.Index);
            hash.Add(glyph.Advance);
            hash.Add(glyph.AdvanceOffset);
            hash.Add(glyph.AscenderOffset);
            hash.Add(glyph.X - Origin.X);
            hash.Add(glyph.Y - Origin.Y);
        }
        return hash.ToHashCode();
    }

    internal PlatformTextParagraphRun Reposition(int styleIndex, int sourceOffset, float verticalOffset,
        int sourceLimit = int.MaxValue, int addedPrefix = 0, PlatformParagraphJustification? spacing = null)
    {
        var source = _glyphs;
        var glyphs = new PlatformTextParagraphGlyph[source.Length];
        var originX = spacing?.ProjectX(Origin.X) ?? Origin.X;
        var sign = (BidiLevel & 1) == 0 ? 1 : -1;
        for (var i = 0; i < glyphs.Length; i++)
        {
            var glyph = source[i];
            var x = spacing?.ProjectX(glyph.X) ?? glyph.X;
            glyphs[i] = glyph with
            {
                SourcePosition = sourceOffset + Math.Clamp(glyph.SourcePosition - addedPrefix, 0, sourceLimit - 1),
                X = x,
                // DirectWrite places raster glyphs from the origin and native offsets; Linux uses X.
                AdvanceOffset = glyph.AdvanceOffset + sign * ((x - glyph.X) - (originX - Origin.X)),
                Y = glyph.Y + verticalOffset
            };
        }
        var paint = NativePaintRun;
        if (paint is not null && spacing is not null && GeometricTransform is { ScaleX: not 0 } transform)
        {
            var paintGlyphs = paint._glyphs.ToArray();
            for (var i = 0; i < paintGlyphs.Length; i++)
            {
                var shift = ((glyphs[i].X - _glyphs[i].X) - (originX - Origin.X)) / transform.ScaleX;
                paintGlyphs[i] = paintGlyphs[i] with { X = paintGlyphs[i].X + shift,
                    AdvanceOffset = paintGlyphs[i].AdvanceOffset + sign * shift };
            }
            paint = new(paint.StyleIndex, paint.FontPath, paint.FontSize, paint.BidiLevel, paint.Origin, paintGlyphs, null);
        }
        return new(styleIndex, FontPath, FontSize, BidiLevel, new(originX, Origin.Y + verticalOffset),
            glyphs, spacing is null ? RasterContext : null) { NativePaintRun = paint, GeometricTransform = GeometricTransform };
    }

    internal PlatformTextParagraphRun TransformGeometry(float originX, UiTextGeometricTransform transform, float verticalOffset)
    {
        if (transform.IsIdentity && originX == Origin.X && verticalOffset == 0)
            return this;
        var glyphs = new PlatformTextParagraphGlyph[_glyphs.Length];
        for (var index = 0; index < glyphs.Length; index++)
        {
            var glyph = _glyphs[index];
            var offset = transform.Apply(new(glyph.X - Origin.X, glyph.Y - Origin.Y));
            glyphs[index] = glyph with { X = originX + offset.X, Y = glyph.Y + verticalOffset,
                Advance = glyph.Advance * transform.AdvanceScale, AdvanceOffset = glyph.AdvanceOffset * transform.ScaleX };
        }
        return new(StyleIndex, FontPath, FontSize, BidiLevel, new(originX, Origin.Y + verticalOffset), glyphs, null)
        {
            NativePaintRun = this,
            GeometricTransform = transform
        };
    }
}

/// <summary>A visual line in original source coordinates; Length excludes its hard newline.</summary>
public readonly record struct PlatformTextParagraphLine(int Start, int Length, int NewlineLength,
    float Top, float Height, float Baseline, PlatformTextLineGeometry Geometry)
{
    public float Advance => Geometry.Advance;
    /// <summary>Native formatted width excluding trailing whitespace; source carets and Advance still include it.</summary>
    public float WidthWithoutTrailingWhitespace
    {
        get; init;
    }
    internal bool HasDiscretionaryHyphen { get; init; }
    internal bool HasCollapsedText { get; init; }
    internal bool? ResolvedRightToLeft { get; init; }
}
public readonly record struct PlatformTextParagraphCaret(float X, float Y);

/// <summary>Immutable native paragraph snapshot shared by measurement, painting and source-based interaction.</summary>
public sealed class PlatformTextParagraphLayout
{
    internal ReadOnlyMemory<int> BreakPositions { get; init; }
    private readonly PlatformTextParagraphRun[] _runs;
    private readonly PlatformTextParagraphLine[] _lines;
    private readonly int _length;
    private PlatformTextParagraphCaret[]? _carets;
    private readonly (int Start, PlatformTextParagraphLayout Layout)[]? _hardLines;
    private readonly PlatformTextParagraphObjectPlacement[] _objects;
    public ReadOnlyMemory<PlatformTextParagraphRun> Runs => _runs;
    public ReadOnlyMemory<PlatformTextParagraphLine> Lines => _lines;
    public ReadOnlyMemory<PlatformTextParagraphCaret> Carets => Volatile.Read(ref _carets) ?? PositionCarets();
    public ReadOnlyMemory<PlatformTextParagraphObjectPlacement> Objects => _objects;
    public float Width
    {
        get;
    }
    public float Height
    {
        get;
    }

    public PlatformTextParagraphLayout(ReadOnlySpan<PlatformTextParagraphRun> runs,
        ReadOnlySpan<PlatformTextParagraphLine> lines, ReadOnlySpan<PlatformTextParagraphCaret> carets, float width, float height)
        : this(runs, lines, carets, width, height, [])
    {
    }

    public PlatformTextParagraphLayout(ReadOnlySpan<PlatformTextParagraphRun> runs,
        ReadOnlySpan<PlatformTextParagraphLine> lines, ReadOnlySpan<PlatformTextParagraphCaret> carets, float width, float height,
        ReadOnlySpan<PlatformTextParagraphObjectPlacement> objects)
        : this(runs.ToArray(), lines.ToArray(), carets.ToArray(), width, height, objects.ToArray())
    {
    }

    // The caller transfers freshly assembled arrays and must not write to them again.
    internal static PlatformTextParagraphLayout FromOwnedArrays(PlatformTextParagraphRun[] runs,
        PlatformTextParagraphLine[] lines, PlatformTextParagraphCaret[] carets, float width, float height)
        => new(runs, lines, carets, width, height, Array.Empty<PlatformTextParagraphObjectPlacement>());

    // Every hard line is a validated snapshot, so its glyphs and carets are not visited again here.
    internal PlatformTextParagraphLayout(PlatformTextParagraphRun[] runs, PlatformTextParagraphLine[] lines,
        (int Start, PlatformTextParagraphLayout Layout)[] hardLines, int length, float width, float height)
    {
        ValidateLines(lines, length, width, height);
        _objects = [];
        _runs = runs;
        _lines = lines;
        _hardLines = hardLines;
        _length = length;
        Width = width;
        Height = height;
    }

    private PlatformTextParagraphCaret[] PositionCarets()
    {
        var carets = new PlatformTextParagraphCaret[_length + 1];
        var firstRow = 0;
        foreach (var (start, layout) in _hardLines!)
        {
            var rows = layout.Lines.Span;
            PositionLineCarets(layout.Carets.Span, rows, _lines.AsSpan(firstRow, rows.Length), carets.AsSpan(start));
            firstRow += rows.Length;
        }
        Volatile.Write(ref _carets, carets);
        return carets;
    }

    // Keep the per-character loops at line scope. Accumulating all backedges
    // in the outer method can trigger synchronous JIT compilation.
    private static void PositionLineCarets(ReadOnlySpan<PlatformTextParagraphCaret> local, ReadOnlySpan<PlatformTextParagraphLine> rows,
        ReadOnlySpan<PlatformTextParagraphLine> positioned, Span<PlatformTextParagraphCaret> document)
    {
        var row = 0;
        for (var i = 0; i < local.Length; i++)
        {
            while (row + 1 < rows.Length && i >= rows[row + 1].Start)
                row++;
            document[i] = local[i] with { Y = local[i].Y + (positioned[row].Top - rows[row].Top) };
        }
    }

    private PlatformTextParagraphLayout(PlatformTextParagraphRun[] runs,
        PlatformTextParagraphLine[] lines, PlatformTextParagraphCaret[] carets, float width, float height,
        PlatformTextParagraphObjectPlacement[] objects)
    {
        ValidateLines(lines, carets.Length - 1, width, height);
        foreach (var caret in carets)
            if (!float.IsFinite(caret.X) || !float.IsFinite(caret.Y))
                throw new ArgumentException("Paragraph carets must be finite.");
        foreach (var run in runs)
        {
            ArgumentNullException.ThrowIfNull(run);
            foreach (var glyph in run.Glyphs.Span)
                if (glyph.SourcePosition >= carets.Length - 1)
                    throw new ArgumentException("Paragraph glyph source position exceeds the original input.");
        }
        var previousObject = -1;
        foreach (var item in objects)
        {
            var bounds = item.Bounds;
            if (item.Start <= previousObject || item.Start >= carets.Length - 1
                || !float.IsFinite(bounds.X) || !float.IsFinite(bounds.Y)
                || !float.IsFinite(bounds.Width) || bounds.Width < 0 || !float.IsFinite(bounds.Height) || bounds.Height < 0)
                throw new ArgumentException("Paragraph object allocations require ordered source positions and finite bounds.", nameof(objects));
            previousObject = item.Start;
        }
        _objects = objects;
        _runs = runs;
        _lines = lines;
        _carets = carets;
        _length = carets.Length - 1;
        Width = width;
        Height = height;
    }

    private static void ValidateLines(PlatformTextParagraphLine[] lines, int length, float width, float height)
    {
        if (lines.Length == 0 || length < 0 || !float.IsFinite(width) || width < 0 || !float.IsFinite(height) || height < 0)
            throw new ArgumentException("Paragraph output requires native lines, all source carets and finite dimensions.");
        var covered = 0;
        var bottom = 0f;
        foreach (var line in lines)
        {
            if (line.Geometry is null || line.Geometry.Length != line.Length
                || line.Start != covered || line.Length < 0 || line.NewlineLength < 0
                || line.Length > length - covered || line.NewlineLength > length - covered - line.Length
                || !float.IsFinite(line.Top) || line.Top < bottom || !float.IsFinite(line.Height) || line.Height < 0
                || !float.IsFinite(line.Baseline) || line.Baseline < 0 || line.Baseline > line.Height
                || !float.IsFinite(line.Advance) || line.Advance < 0)
                throw new ArgumentException("Native paragraph lines must cover the complete original source without gaps.");
            if (!float.IsFinite(line.WidthWithoutTrailingWhitespace) || line.WidthWithoutTrailingWhitespace < 0)
                throw new ArgumentException("Native formatted line width must be finite and nonnegative.");
            covered += line.Length + line.NewlineLength;
            bottom = line.Top + line.Height;
        }
        if (covered != length || bottom > height + .001f)
            throw new ArgumentException("Native paragraph output omits source text or exceeds its declared height.");
    }
}

public readonly record struct PlatformTextParagraphRaster(int Width, int Height, ReadOnlyMemory<byte> RgbaPixels, UiVector2 Origin)
{
    public IMemoryOwner<byte>? PixelOwner
    {
        get; init;
    }
}

internal readonly record struct PlatformTextParagraphCoverage(int Width, int Height, ReadOnlyMemory<byte> Pixels, UiVector2 Origin)
{
    internal PlatformTextParagraphRaster ToRgba()
    {
        var coverage = Pixels.Span;
        var rgba = new byte[checked(coverage.Length * 4)];
        for (var i = 0; i < coverage.Length; i++)
            rgba.AsSpan(i * 4, 4).Fill(coverage[i]);
        return new(Width, Height, rgba, Origin);
    }
}

internal interface IPlatformTextWholeParagraphRasterizer
{
    PlatformTextParagraphCoverage RasterizeWholeParagraphCoverage(PlatformTextParagraphRequest request);
}

internal sealed class WholeParagraphMaskKey
{
    internal PlatformTextParagraphRequest Request { get; }
    internal int RasterHash { get; }

    internal WholeParagraphMaskKey(PlatformTextParagraphRequest request)
    {
        Request = request;
        var hash = new HashCode();
        hash.Add(request.Text, StringComparer.Ordinal);
        hash.Add(request.Width);
        hash.Add(request.Direction);
        hash.Add(request.Justify);
        hash.Add(request.SuppressNativeHyphens);
        foreach (var style in request.Styles.Span)
            hash.Add(style);
        foreach (var item in request.Objects.Span)
            hash.Add(item);
        RasterHash = hash.ToHashCode();
    }

    internal bool RasterEquals(WholeParagraphMaskKey other)
        => RasterHash == other.RasterHash && Request.Text == other.Request.Text
            && Request.Width == other.Request.Width && Request.Direction == other.Request.Direction && Request.Justify == other.Request.Justify
            && Request.SuppressNativeHyphens == other.Request.SuppressNativeHyphens
            && Request.Styles.Span.SequenceEqual(other.Request.Styles.Span)
            && Request.Objects.Span.SequenceEqual(other.Request.Objects.Span);
}

/// <summary>Shapes full styled paragraphs once; painting must consume the returned glyphs without reshaping substrings.</summary>
public interface IPlatformTextParagraphBackend
{
    PlatformTextParagraphLayout CreateParagraph(PlatformTextParagraphRequest request, bool vectorMetrics);
    PlatformTextParagraphRaster RasterizeParagraphRun(PlatformTextParagraphRun run);
    PlatformTextMeshResult CreateParagraphRunMesh(PlatformTextParagraphRun run, float flatteningTolerance = .001f);
}

internal interface IPlatformTextParagraphOutlineBackend
{
    PlatformTextMeshResult CreateParagraphRunOutline(PlatformTextParagraphRun run);
}

internal interface IPlatformTextParagraphBatchBackend
{
    IDisposable BeginParagraphBatch();
}

// An unbroken row that fits the requested width is identical to an unbounded row.
internal interface IPlatformTextParagraphWidthReuseBackend;
