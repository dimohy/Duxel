using System.Globalization;
using System.Numerics;
using System.Text;
using Duxel.Core;
using Duxel.Svg.Managed;

namespace Duxel.Svg;

/// <summary>Adapt a host's glyph contours to the existing SVG text and textPath placement code.</summary>
internal sealed class SvgPlatformFont(IPlatformVectorTextBackend backend, string resource, int weight) : ISvgNativeFont
{
    private readonly Dictionary<(string, bool), SvgShapedGlyph> _cache = [];
    public int UnitsPerEm => 48;
    public int Weight => weight;
    public int Width => 5;
    public bool Italic => false;
    public bool Oblique => false;
    public bool IsDisposed { get; private set; }

    // A platform face can select fallback fonts for a whole text element.
    public bool Contains(uint codepoint) => Rune.IsValid((int)codepoint);

    public SvgShapedGlyph[] Shape(string text, bool rightToLeft)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        var elements = StringInfo.GetTextElementEnumerator(text);
        var result = new List<SvgShapedGlyph>();
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            if (!_cache.TryGetValue((element, rightToLeft), out var glyph))
            {
                glyph = Create(element, rightToLeft);
                if (_cache.Count >= 512) _cache.Clear();
                _cache.Add((element, rightToLeft), glyph);
            }
            result.Add(glyph with { Cluster = (uint)elements.ElementIndex });
        }
        if (rightToLeft) result.Reverse();
        return result.ToArray();
    }

    private SvgShapedGlyph Create(string text, bool rtl)
    {
        var mesh = backend.CreateTextMesh(new(resource, null, text, UnitsPerEm) { RightToLeft = rtl, OutlineOnly = true });
        var path = new List<SvgSegment>();
        foreach (ref readonly var glyph in mesh.Glyphs.Span)
        {
            var delta = new Vector2(glyph.Offset.X, glyph.Offset.Y - mesh.Baseline);
            Vector2 Point(UiVector2 point) => new Vector2(point.X, point.Y) + delta;
            UiVector2? previous = null;
            foreach (var curve in glyph.Outline.Curves.Span)
            {
                if (previous != curve.Start)
                {
                    if (previous.HasValue) path.Add(new(SvgSegmentKind.Close, default));
                    path.Add(new(SvgSegmentKind.Move, Point(curve.Start)));
                }
                path.Add(curve.IsCubic
                    ? new(SvgSegmentKind.Cubic, Point(curve.End), Point(curve.Control1), Point(curve.Control2))
                    : new(SvgSegmentKind.Line, Point(curve.End)));
                previous = curve.End;
            }
            if (previous.HasValue) path.Add(new(SvgSegmentKind.Close, default));
        }
        return new((uint)Rune.GetRuneAt(text, 0).Value, 0, new(mesh.Width, 0), default, new(path.ToArray()));
    }

    public void Dispose()
    {
        _cache.Clear();
        IsDisposed = true;
    }
}
