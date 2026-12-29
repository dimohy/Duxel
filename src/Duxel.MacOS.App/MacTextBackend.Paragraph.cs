using System.Globalization;
using System.Runtime.InteropServices;
using Duxel.Core;
using static Duxel.MacOS.App.MacNative;

namespace Duxel.MacOS.App;

internal sealed unsafe partial class MacTextBackend : IPlatformTextParagraphBackend, IPlatformTextGeometryBackend,
    IPlatformTextParagraphWidthReuseBackend, IPlatformTextParagraphOutlineBackend
{
    public PlatformTextLineGeometry CreateLineGeometry(in PlatformTextMeasureRequest request, bool vectorMetrics)
    {
        var text = request.Text;
        var style = new PlatformTextParagraphStyle(0, text.Length, request.FontPath, request.SecondaryFontPath, request.FontSize)
            { LetterSpacing = request.LetterSpacing };
        return CreateParagraph(new(text, [style], direction: request.RightToLeft
            ? PlatformTextParagraphDirection.RightToLeft : PlatformTextParagraphDirection.LeftToRight), vectorMetrics).Lines.Span[0].Geometry;
    }

    public PlatformTextParagraphLayout CreateParagraph(PlatformTextParagraphRequest request, bool vectorMetrics)
    {
        var text = request.Text;
        nint builder;
        fixed (char* p = text)
            builder = dx_paragraph(p, text.Length, request.Direction == PlatformTextParagraphDirection.RightToLeft ? 1 : 0);
        if (builder == 0) throw new InvalidOperationException("Could not create a Core Text paragraph.");
        try
        {
            foreach (ref readonly var style in request.Styles.Span)
            {
                var (face, simulation) = Resolve(style.FontPath);
                var fallback = style.SecondaryFontPath is { } name ? Resolve(name).Face : null;
                var features = UiOpenTypeFontFeatures.Parse(style.FontFeatureSettings);
                string? locale = style.LocaleList;
                if (locale?.IndexOf(',') is >= 0 and var comma) locale = locale[..comma];
                fixed (UiOpenTypeFontFeature* f = features)
                    if (dx_style(builder, style.Start, style.Length, face, fallback, style.FontSize, simulation,
                            style.LetterSpacing, locale, f, features.Length) == 0)
                        throw new InvalidOperationException($"Core Text could not load '{style.FontPath}' at {style.FontSize}.");
            }
            ParagraphData result;
            fixed (PlatformTextParagraphObject* objects = request.Objects.Span)
                if (dx_shape(builder, request.Width, request.Justify ? 1 : 0, objects, request.Objects.Length, out result) == 0)
                    throw new InvalidOperationException("Core Text could not shape a paragraph.");
            return CopyParagraph(request, result);
        }
        finally { dx_releaseText(builder); }
    }

    private static PlatformTextParagraphLayout CopyParagraph(PlatformTextParagraphRequest request, ParagraphData data)
    {
        var rows = new PlatformTextParagraphLine[data.LineCount];
        var placements = new PlatformTextParagraphObjectPlacement[request.Objects.Length];
        var positions = new PlatformTextParagraphCaret[request.Text.Length + 1];
        var caret = data.Carets;
        float width = 0, top = 0;
        int obj = 0;
        for (int r = 0; r < rows.Length; r++)
        {
            ref readonly var row = ref data.Lines[r];
            var offsets = new float[row.Length + 1];
            var characters = new PlatformTextCharacterGeometry[row.Length];
            var source = request.Text.AsSpan(row.Start, row.Length);
            for (int i = 0; i <= row.Length; i++)
            {
                offsets[i] = caret[i].Primary;
                positions[row.Start+i] = new(offsets[i], top);
            }
            int characterCount = 0;
            for (int i = 0; i < row.Length;)
            {
                int span = StringInfo.GetNextTextElementLength(source[i..]);
                int end = i + span;
                bool rtl = caret[i].Rtl != 0;
                // At a bidi boundary Core Text supplies both carets. Use the
                // edge belonging to this run for selection and inline objects.
                float a = offsets[i], b = offsets[end];
                if (i > 0 && caret[i-1].Rtl != caret[i].Rtl && Math.Abs(caret[i].Secondary-b) < Math.Abs(a-b))
                    a = caret[i].Secondary;
                if (end < row.Length && caret[end].Rtl != caret[i].Rtl && Math.Abs(caret[end].Secondary-a) < Math.Abs(b-a))
                    b = caret[end].Secondary;
                float x = Math.Min(a,b);
                characters[characterCount++] = new(i, span, x, Math.Abs(a-b), rtl ? 1u : 0);
                if (obj < placements.Length && request.Objects.Span[obj].Start == row.Start + i)
                {
                    var item = request.Objects.Span[obj];
                    placements[obj++] = new(item.Start, new(x, top+row.Ascent-item.Baseline, item.Width, item.Height), rtl);
                }
                i = end;
            }
            for (int n = 1; n <= row.Newline; n++) positions[row.Start+row.Length+n] = new(offsets[^1],top);
            var geometry = new PlatformTextLineGeometry(row.Advance, offsets, characters.AsSpan(0,characterCount));
            rows[r] = new(row.Start, row.Length, row.Newline, top, row.Ascent+row.Descent, row.Ascent, geometry)
                { WidthWithoutTrailingWhitespace = row.Trimmed };
            top += rows[r].Height;
            width = Math.Max(width, row.Advance);
            caret += row.Length+1;
        }
        if (obj != placements.Length) throw new InvalidOperationException("Core Text omitted an inline object.");
        var runs = new PlatformTextParagraphRun[data.RunCount];
        for (int i = 0; i < runs.Length; i++)
        {
            ref readonly var run = ref data.Runs[i];
            var glyphs = new ReadOnlySpan<PlatformTextParagraphGlyph>(data.Glyphs+run.First, run.Count);
            string face = Marshal.PtrToStringUTF8(run.Fallback) ?? request.Styles.Span[run.Style].FontPath;
            runs[i] = new(run.Style, face, run.Size, (uint)run.Rtl, new(run.Origin, glyphs[0].Y+glyphs[0].AscenderOffset), glyphs);
        }
        return new(runs, rows, positions, width, top, placements);
    }

    private static Text PaintRun(PlatformTextParagraphRun run, TextMode mode)
    {
        var (face, simulation) = Resolve(run.FontPath);
        fixed (PlatformTextParagraphGlyph* glyphs = run.Glyphs.Span)
        {
            if (dx_paintRun(face, run.FontSize, simulation, glyphs, run.Glyphs.Length, mode, out var result) == 0)
                throw new InvalidOperationException($"Core Text could not draw a run with '{face}'.");
            return result;
        }
    }

    public PlatformTextParagraphRaster RasterizeParagraphRun(PlatformTextParagraphRun run) =>
        RasterizeParagraphRun(run, 0);

    public PlatformTextParagraphRaster RasterizeParagraphRun(PlatformTextParagraphRun run, byte tone)
    {
        var t = PaintRun(run, tone == 0 ? TextMode.LightInk : TextMode.DarkInk);
        try
        {
            if (t.Pixels == null) return default;
            var rgba = new byte[checked(t.Width * t.Height * 4)];
            for (int i = 0; i < rgba.Length; i += 4)
                rgba[i] = rgba[i+1] = rgba[i+2] = rgba[i+3] = t.Pixels[i/4];
            return new(t.Width,t.Height,rgba,new(t.OriginX,-t.Baseline));
        }
        finally { dx_free(t.Pixels); }
    }

    public PlatformTextMeshResult CreateParagraphRunMesh(PlatformTextParagraphRun run, float flatteningTolerance = .001f) =>
        CreateMesh(PaintRun(run, TextMode.Outline), outlineOnly: false);

    public PlatformTextMeshResult CreateParagraphRunOutline(PlatformTextParagraphRun run) =>
        CreateMesh(PaintRun(run, TextMode.Outline), outlineOnly: true);
}

internal static unsafe partial class MacNative
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Row
    {
        internal int Start, Length, Newline;
        internal float Ascent, Descent, Advance, Trimmed;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Run
    {
        internal int Style, First, Count, Rtl;
        internal nint Fallback;
        internal float Size, Origin;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Caret
    {
        internal float Primary, Secondary;
        internal int Rtl;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ParagraphData
    {
        internal Row* Lines;
        internal Caret* Carets;
        internal PlatformTextParagraphGlyph* Glyphs;
        internal Run* Runs;
        internal int LineCount, RunCount;
    }

    [LibraryImport(Library)] internal static partial nint dx_paragraph(char* text, int length, int rtl);
    [LibraryImport(Library)] internal static partial void dx_releaseText(nint builder);
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int dx_style(nint builder, int start, int length, string font, string? secondary, float size,
        int simulation, float tracking, string? language, UiOpenTypeFontFeature* features, int count);
    [LibraryImport(Library)] internal static partial int dx_shape(nint builder, float width, int justify,
        PlatformTextParagraphObject* objects, int count, out ParagraphData data);
    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int dx_paintRun(string font, float size, int simulation, PlatformTextParagraphGlyph* glyphs,
        int count, TextMode mode, out Text text);
}
