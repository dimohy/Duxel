namespace Duxel.Core;

internal static class PlatformParagraphAdvanceProjection
{
    internal readonly record struct LineBounds(float Left, float VisibleLeft);
    private readonly record struct AdvanceInterval(float Left, float Right, float Delta);

    internal static float Apply(Span<PlatformTextParagraphRun> runs,
        List<PlatformTextParagraphLine> lines, List<LineBounds> bounds, PlatformTextParagraphCaret[] carets,
        PlatformTextParagraphObjectPlacement[] objects, bool rtlInReadingOrder,
        Func<PlatformTextParagraphRun, Func<uint, float>> getAdvanceDelta)
    {
        var intervals = new List<AdvanceInterval>?[lines.Count];
        var adjusted = new PlatformTextParagraphGlyph[runs.Length][];
        var runLines = new int[runs.Length];
        for (var index = 0; index < runs.Length; index++)
        {
            var run = runs[index];
            if (run.Glyphs.IsEmpty)
                continue;
            var source = run.Glyphs.Span;
            var row = FindParagraphLine(lines, source[0].SourcePosition);
            runLines[index] = row;
            var direction = rtlInReadingOrder && (run.BidiLevel & 1) != 0 ? -1 : 1;
            var position = run.Origin.X;
            var glyphs = adjusted[index] = source.ToArray();
            var advanceDelta = getAdvanceDelta(run);
            for (var glyphIndex = 0; glyphIndex < glyphs.Length; glyphIndex++)
            {
                var glyph = glyphs[glyphIndex];
                var next = position + direction * glyph.Advance;
                // A zero-width mark or format glyph already has its intended GPOS advance.
                if (glyph.Advance > 0)
                {
                    var advance = MathF.Max(0, glyph.Advance + advanceDelta(glyph.Index));
                    var delta = advance - glyph.Advance;
                    if (delta != 0)
                    {
                        (intervals[row] ??= []).Add(new(MathF.Min(position, next), MathF.Max(position, next), delta));
                        glyphs[glyphIndex] = glyph with { Advance = advance };
                    }
                }
                position = next;
            }
        }

        var maps = Array.ConvertAll(intervals, static row => row is null ? null : new AdvanceProjection(row));
        var width = 0f;
        for (var row = 0; row < lines.Count; row++)
        {
            var line = lines[row];
            if (maps[row] is { } map)
            {
                var geometry = line.Geometry;
                var positions = new float[line.Length + 1];
                for (var i = 0; i < positions.Length; i++)
                    positions[i] = map.Project(geometry.CaretX(i));
                var characters = geometry.Characters.ToArray();
                for (var i = 0; i < characters.Length; i++)
                {
                    var item = characters[i];
                    var left = map.Project(item.Left);
                    var right = map.Project(item.Left + item.Width);
                    characters[i] = item with
                    {
                        Left = left, Width = right - left,
                        HitBoundaryX = item.HitBoundaryX is { } hit ? Math.Clamp(map.Project(hit), left, right) : null
                    };
                }
                var advance = map.Width(bounds[row].Left, line.Advance);
                line = lines[row] = line with
                {
                    Geometry = new(advance, positions, characters),
                    WidthWithoutTrailingWhitespace = map.Width(bounds[row].VisibleLeft, line.WidthWithoutTrailingWhitespace)
                };
                var end = line.Start + line.Length + line.NewlineLength;
                if (row == lines.Count - 1)
                    end++;
                for (var i = line.Start; i < end; i++)
                    carets[i] = carets[i] with { X = map.Project(carets[i].X) };
            }
            width = MathF.Max(width, line.Advance);
        }

        for (var index = 0; index < runs.Length; index++)
        {
            if (adjusted[index] is not { } glyphs || maps[runLines[index]] is not { } map)
                continue;
            var run = runs[index];
            var origin = run.Origin with { X = map.Project(run.Origin.X) };
            var position = origin.X;
            var rtl = rtlInReadingOrder && (run.BidiLevel & 1) != 0;
            for (var i = 0; i < glyphs.Length; i++)
            {
                var glyph = glyphs[i];
                if (rtl)
                    position -= glyph.Advance;
                glyphs[i] = glyph with { X = position + (rtl ? -glyph.AdvanceOffset : glyph.AdvanceOffset) };
                if (!rtl)
                    position += glyph.Advance;
            }
            runs[index] = new(run.StyleIndex, run.FontPath, run.FontSize, run.BidiLevel, origin, glyphs);
        }

        for (var i = 0; i < objects.Length; i++)
        {
            var item = objects[i];
            if (maps[FindParagraphLine(lines, item.Start)] is { } map)
                objects[i] = item with { Bounds = item.Bounds with { X = map.Project(item.Bounds.X) } };
        }
        return width;
    }

    private static int FindParagraphLine(List<PlatformTextParagraphLine> lines, int source)
    {
        var low = 0;
        var high = lines.Count;
        while (low + 1 < high)
        {
            var mid = low + (high - low) / 2;
            if (lines[mid].Start <= source)
                low = mid;
            else
                high = mid;
        }
        return low;
    }

    // Index adjusted visual pen intervals so hit testing and run origins read the same continuous X map.
    private sealed class AdvanceProjection
    {
        private readonly List<AdvanceInterval> _intervals;
        private readonly float[] _before;

        internal AdvanceProjection(List<AdvanceInterval> intervals)
        {
            intervals.Sort(static (a, b) => a.Left.CompareTo(b.Left));
            _intervals = intervals;
            _before = new float[intervals.Count + 1];
            for (var i = 0; i < intervals.Count; i++)
            {
                var item = intervals[i];
                // Adjacent float sums can put one boundary a few ulps inside its neighbor.
                var left = i == 0 ? item.Left : Math.Clamp(item.Left, MathF.Min(intervals[i - 1].Right, item.Right), item.Right);
                intervals[i] = item with { Left = left, Delta = MathF.Max(left - item.Right, item.Delta) };
                _before[i + 1] = _before[i] + intervals[i].Delta;
            }
        }

        internal float Width(float left, float advance) => MathF.Max(0, Project(left + advance) - Project(left));

        internal float Project(float x)
        {
            var low = 0;
            var high = _intervals.Count;
            while (low < high)
            {
                var mid = low + (high - low) / 2;
                if (x < _intervals[mid].Right)
                    high = mid;
                else
                    low = mid + 1;
            }
            if (low < _intervals.Count && _intervals[low] is var item && x > item.Left)
                return x + _before[low] + item.Delta * ((x - item.Left) / (item.Right - item.Left));
            return x + _before[low];
        }
    }
}
