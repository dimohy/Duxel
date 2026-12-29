using System.Runtime.InteropServices;
using Duxel.Core;
using LibTessDotNet;
using static Duxel.MacOS.App.MacNative;

namespace Duxel.MacOS.App;

internal sealed unsafe partial class MacTextBackend
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Curve
    {
        internal UiVector2 Start, Control1, Control2, End;
        internal int Cubic, Glyph;
    }

    public PlatformTextMeshResult CreateTextMesh(in PlatformTextMeshRequest request)
    {
        var t = Layout(new(request.FontPath, request.SecondaryFontPath, request.Text, request.FontSize)
            { LetterSpacing = request.LetterSpacing, RightToLeft = request.RightToLeft }, false, vector: true);
        return CreateMesh(t, request.OutlineOnly);
    }

    private static PlatformTextMeshResult CreateMesh(Text t, bool outlineOnly)
    {
        try
        {
            var input = new ReadOnlySpan<Curve>(t.Pixels, t.CurveCount);
            List<PlatformTextGlyphMesh> glyphs = [];
            for (int start = 0; start < input.Length;)
            {
                int end = start + 1;
                while (end < input.Length && input[end].Glyph == input[start].Glyph) end++;
                var curves = new UiVectorCurve[end - start];
                for (int i = start; i < end; i++)
                {
                    ref readonly var c = ref input[i];
                    curves[i - start] = new(c.Start, c.Control1, c.Control2, c.End, c.Cubic != 0);
                }
                var mesh = outlineOnly ? new PlatformTextGlyphMesh(default, default, default) : Triangulate(curves);
                glyphs.Add(mesh with { Outline = new(curves) });
                start = end;
            }
            return new(default, t.Width, t.Height, t.Baseline) { Glyphs = glyphs.ToArray() };
        }
        finally { dx_free(t.Pixels); }
    }

    private static PlatformTextGlyphMesh Triangulate(UiVectorCurve[] curves)
    {
        var tess = new Tess(new NullPool()) { NoEmptyPolygons = true };
        foreach (var contour in UiTextStrokeGeometry.FlattenContours(curves))
        {
            var vertices = new ContourVertex[contour.Points.Count];
            for (int i = 0; i < vertices.Length; i++)
                vertices[i].Position = new((float)contour.Points[i].x, (float)contour.Points[i].y, 0);
            if (vertices.Length >= 3) tess.AddContour(vertices);
        }
        tess.Tessellate(WindingRule.NonZero, ElementType.Polygons, 3, normal: new Vec3(0, 0, 1));
        var points = new UiVector2[tess.VertexCount];
        for (int i = 0; i < points.Length; i++)
            points[i] = new(tess.Vertices[i].Position.X, tess.Vertices[i].Position.Y);
        var indices = new uint[checked(tess.ElementCount * 3)];
        for (int i = 0; i < indices.Length; i++) indices[i] = checked((uint)tess.Elements[i]);
        return new(points, indices, default);
    }
}
