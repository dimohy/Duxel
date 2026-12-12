namespace Duxel.Core;

internal static class PlatformParagraphGeometry
{
    private static readonly UiTextGeometricTransform Identity = new();

    internal static PlatformTextParagraphLayout Shape(IPlatformTextParagraphBackend backend,
        PlatformTextParagraphRequest request, bool vector)
    {
        if (!request.HasGeometricTransform)
            return backend.CreateParagraph(request, vector);

        var styles = request.Styles.Span;
        var mixed = request.HasMixedHorizontalScale;
        var scale = mixed ? 1 : styles[0].GeometricTransform?.ScaleX ?? 1;
        var nativeWidth = mixed || scale <= 0 ? float.PositiveInfinity : request.Width / scale;
        var nativeObjects = request.Objects.ToArray();
        if (!mixed && scale > 0)
            for (var i = 0; i < nativeObjects.Length; i++)
                nativeObjects[i] = nativeObjects[i] with { Width = nativeObjects[i].Width / scale };
        var source = backend.CreateParagraph(new(request.Text, styles, nativeObjects, nativeWidth, request.Direction)
        {
            AnalyzeLineBreaks = request.AnalyzeLineBreaks,
            SuppressNativeHyphens = request.SuppressNativeHyphens,
            UseHintedAdvances = request.UseHintedAdvances,
            Justify = request.Justify && float.IsFinite(nativeWidth)
        }, vector);
        return Project(request, source, scale, mixed || scale <= 0 && nativeObjects.Length != 0);
    }

    private static PlatformTextParagraphLayout Project(PlatformTextParagraphRequest request,
        PlatformTextParagraphLayout source, float scale, bool mixed)
    {
        var lines = source.Lines.ToArray();
        var carets = source.Carets.ToArray();
        var objects = source.Objects.ToArray();
        var runs = source.Runs.ToArray();
        var maps = mixed ? new ScaleMap[lines.Length] : null;
        var offsets = request.HasNonPositiveHorizontalScale ? new float[lines.Length] : null;
        var width = 0f;
        var verticalOffset = 0f;
        for (var row = 0; row < lines.Length; row++)
        {
            var line = lines[row];
            var map = mixed ? new ScaleMap(request, line) : null;
            if (maps is not null)
                maps[row] = map!;
            float ProjectX(float x) => map?.Project(x) ?? x * scale;
            var geometry = line.Geometry;
            var positions = new float[line.Length + 1];
            for (var i = 0; i <= line.Length; i++)
                positions[i] = ProjectX(geometry.CaretX(i));
            var characters = geometry.Characters.ToArray();
            for (var i = 0; i < characters.Length; i++)
            {
                var character = characters[i];
                var first = ProjectX(character.Left);
                var last = ProjectX(character.Left + character.Width);
                var left = MathF.Min(first, last);
                var right = MathF.Max(first, last);
                characters[i] = character with { Left = left, Width = right - left,
                    BidiLevel = first > last ? character.BidiLevel ^ 1u : character.BidiLevel,
                    AdvancesBackwards = first > last,
                    HitBoundaryX = character.HitBoundaryX is { } hit ? Math.Clamp(ProjectX(hit), left, right) : null };
            }
            var advance = MathF.Abs(ProjectX(line.Advance));
            var formatted = MathF.Abs(map is null ? line.WidthWithoutTrailingWhitespace * scale
                : line.WidthWithoutTrailingWhitespace + map.InkAdvanceDelta);
            var collapsed = map?.HasCollapsedText ?? scale == 0;
            var height = collapsed ? 1f : line.Height;
            var baseline = collapsed ? height : line.Baseline;
            var baselineOffset = verticalOffset + baseline - line.Baseline;
            if (offsets is not null)
                offsets[row] = baselineOffset;
            lines[row] = line with
            {
                Top = line.Top + verticalOffset, Height = height, Baseline = baseline, HasCollapsedText = collapsed,
                Geometry = new(advance, positions, characters) { UsesProjectedPointer = request.HasNonPositiveHorizontalScale },
                WidthWithoutTrailingWhitespace = formatted
            };
            verticalOffset += height - line.Height;
            width = MathF.Max(width, advance);
            var end = line.Start + line.Length + line.NewlineLength;
            for (var i = line.Start; i <= end; i++)
                carets[i] = source.Carets.Span[i] with { X = ProjectX(source.Carets.Span[i].X), Y = source.Carets.Span[i].Y + baselineOffset };
        }
        for (var i = 0; i < runs.Length; i++)
        {
            var run = runs[i];
            var line = run.Glyphs.IsEmpty ? 0 : FindLine(source.Lines.Span, run.Glyphs.Span[0].SourcePosition);
            var map = maps?[line];
            var x = map?.Project(run.Origin.X) ?? run.Origin.X * scale;
            runs[i] = run.TransformGeometry(x, request.Styles.Span[run.StyleIndex].GeometricTransform ?? Identity,
                offsets?[line] ?? 0);
        }
        for (var i = 0; i < objects.Length; i++)
        {
            var item = objects[i];
            var line = FindLine(source.Lines.Span, item.Start);
            var map = maps?[line];
            var x = map?.Project(item.Bounds.X) ?? item.Bounds.X * scale;
            objects[i] = item with { Bounds = item.Bounds with { X = x, Y = item.Bounds.Y + (offsets?[line] ?? 0),
                Width = map is null ? item.Bounds.Width * scale : item.Bounds.Width } };
        }
        return new(runs, lines, carets, mixed || scale <= 0 ? width : source.Width * scale, source.Height + verticalOffset, objects)
        {
            BreakPositions = source.BreakPositions
        };
    }

    private static int FindLine(ReadOnlySpan<PlatformTextParagraphLine> lines, int source)
    {
        var low = 0;
        var high = lines.Length;
        while (low + 1 < high)
        {
            var middle = low + (high - low) / 2;
            if (source < lines[middle].Start)
                high = middle;
            else
                low = middle;
        }
        return low;
    }

    /// <summary>Integrates per-cluster scale in visual order while keeping shared caret boundaries continuous.</summary>
    private sealed class ScaleMap
    {
        private readonly record struct Interval(float Left, float Right, float PriorDelta, float Scale);
        private readonly List<Interval> _intervals = [];
        internal float InkAdvanceDelta { get; }
        internal bool HasCollapsedText { get; }

        internal ScaleMap(PlatformTextParagraphRequest request, in PlatformTextParagraphLine line)
        {
            var characters = line.Geometry.Characters.ToArray();
            Array.Sort(characters, static (a, b) => a.Left == b.Left ? a.Start.CompareTo(b.Start) : a.Left.CompareTo(b.Left));
            var inkEnd = request.Text.AsSpan(line.Start, line.Length).TrimEnd().Length;
            var end = float.NegativeInfinity;
            var delta = 0f;
            var inkDelta = 0f;
            var collapsed = (request.Styles.Span[request.StyleIndexAt(line.Start)].GeometricTransform?.ScaleX ?? 1) == 0;
            foreach (var character in characters)
            {
                var source = line.Start + character.Start;
                var style = request.Styles.Span[request.StyleIndexAt(source)];
                var scale = request.Text[source] == '\uFFFC' ? 1 : style.GeometricTransform?.ScaleX ?? 1;
                collapsed &= scale == 0;
                var left = MathF.Max(end, character.Left);
                var right = character.Left + character.Width;
                if (right <= left)
                    continue;
                end = right;
                if (scale == 1)
                    continue;
                _intervals.Add(new(left, right, delta, scale));
                var extra = (right - left) * (scale - 1);
                delta += extra;
                if (character.Start < inkEnd)
                    inkDelta += extra;
            }
            InkAdvanceDelta = inkDelta;
            HasCollapsedText = collapsed;
        }

        internal float Project(float x)
        {
            var low = 0;
            var high = _intervals.Count;
            while (low < high)
            {
                var middle = low + (high - low) / 2;
                if (x < _intervals[middle].Left)
                    high = middle;
                else
                    low = middle + 1;
            }
            if (low == 0)
                return x;
            var interval = _intervals[low - 1];
            return x + interval.PriorDelta + (MathF.Min(x, interval.Right) - interval.Left) * (interval.Scale - 1);
        }
    }
}
