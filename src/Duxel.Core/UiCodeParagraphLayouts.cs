namespace Duxel.Core;

// Hard newlines are independent shaping boundaries in C# source. Preserve their
// immutable native snapshots across source edits and viewport widths.
internal sealed class UiCodeParagraphLayouts
{
    private sealed class Line(int start, string text, int newline, PlatformTextParagraphStyle[] styles, int[] styleMap)
    {
        internal int Start = start, Newline = newline;
        internal readonly string Text = text;
        internal readonly PlatformTextParagraphStyle[] Styles = styles;
        // An edit above this line moves every document style index by the same amount.
        internal readonly int[] StyleMap = styleMap;
        internal int StyleShift;
        internal PlatformTextParagraphLayout? Natural, Wrapped;
        internal PlatformTextParagraphLayout Layout = null!;
        internal float WrappedWidth;
        internal (float Width, PlatformTextParagraphLayout Layout)? AlternateWrap;
        internal (PlatformTextParagraphLayout? Layout, float Top, int Start, int StyleShift) Position;
        internal PlatformTextParagraphRun[] PositionedRuns = [];

        internal bool TryMove(ReadOnlySpan<char> text, int start, int newline, PlatformTextParagraphStyle[] styles, int firstStyle)
        {
            if (!text.SequenceEqual(Text))
                return false;
            var end = start + text.Length;
            var count = 0;
            var shift = 0;
            for (var i = firstStyle; i < styles.Length && styles[i].Start < end; i++)
            {
                var from = Math.Max(start, styles[i].Start);
                var to = Math.Min(end, styles[i].Start + styles[i].Length);
                if (to <= from)
                    continue;
                if (count == 0)
                    shift = i - StyleMap[0];
                if (count == Styles.Length || i - StyleMap[count] != shift
                    || Styles[count] != styles[i] with { Start = from - start, Length = to - from })
                    return false;
                count++;
            }
            if (count == 0 ? Styles.Length != 1 || Styles[0] != styles[0] with { Start = 0, Length = 0 } : count != Styles.Length)
                return false;
            Start = start;
            Newline = newline;
            StyleShift = shift;
            return true;
        }
    }
    internal int NativeBuilds { get; private set; }
    private string? _text;
    private PlatformTextParagraphStyle[] _styles = [];
    private UiLayoutMeasurementKey _key;
    private bool _vector;
    private List<Line> _lines = [], _previousLines = [];

    private void PrepareLines(IPlatformTextParagraphBackend backend, string text,
        PlatformTextParagraphStyle[] styles, float width, bool vector, UiLayoutMeasurementKey key,
        UiCodeLineLayoutCache? shared = null)
    {
        if (_text != text || _key != key || _vector != vector || !_styles.AsSpan().SequenceEqual(styles))
        {
            var reuse = _key == key && _vector == vector;
            _text = text;
            _styles = styles;
            _key = key;
            _vector = vector;
            (_previousLines, _lines) = (_lines, _previousLines);
            _lines.Clear();
            if (!reuse)
                _previousLines.Clear();
            var source = text.AsSpan();
            // Lines above an edit keep their number. Lines below it keep their distance from the end.
            var moved = _previousLines.Count - (source.Count('\n') + 1);
            var beforeEdit = true;
            var nextPrevious = 0;
            var firstStyle = 0;
            for (var start = 0; start <= text.Length;)
            {
                var length = source[start..].IndexOf('\n');
                var newline = length < 0 ? 0 : 1;
                var end = length < 0 ? text.Length : start + length;
                // Display styles cover ordered source intervals. Revisit only
                // styles that can overlap this line, including spanning styles.
                while (firstStyle < styles.Length && styles[firstStyle].Start + styles[firstStyle].Length <= start)
                    firstStyle++;
                var line = beforeEdit ? TryMovePrevious(_lines.Count) : null;
                if (line is null)
                {
                    beforeEdit = false;
                    line = TryMovePrevious(_lines.Count + moved) ?? CreateLine(source[start..end], start, newline, styles, firstStyle);
                }
                _lines.Add(line);
                if (newline == 0) break;
                start = end + 1;

                Line? TryMovePrevious(int index)
                {
                    if (index < nextPrevious || index >= _previousLines.Count
                        || !_previousLines[index].TryMove(text.AsSpan(start, end - start), start, newline, styles, firstStyle))
                        return null;
                    nextPrevious = index + 1;
                    return _previousLines[index];
                }
            }
            _previousLines.Clear();
        }
        IDisposable? paragraphBatch = null;
        var reuseWidthFit = backend is IPlatformTextParagraphWidthReuseBackend;
        try
        {
            foreach (var line in _lines)
            {
                if (reuseWidthFit && line.Natural is null)
                {
                    line.Natural = shared?.FindNatural(line.Text, line.Styles, vector, key);
                    if (line.Natural is null && float.IsFinite(width))
                    {
                        // Keep two wrapped snapshots until one fits without wrapping.
                        // The natural snapshot then takes the second slot.
                        if (line.Wrapped is { } initial && line.WrappedWidth == width)
                            line.Layout = initial;
                        else if (line.AlternateWrap is { } alternate && alternate.Width == width)
                            line.Layout = alternate.Layout;
                        else
                        {
                            var bounded = CreateLineLayout(line, width);
                            if (UiCodeLineLayoutCache.FitsWidth(bounded, width))
                            {
                                line.Natural = bounded;
                                line.AlternateWrap = null;
                            }
                            else if (line.Wrapped is null)
                            {
                                line.Wrapped = bounded;
                                line.WrappedWidth = width;
                            }
                            else
                                line.AlternateWrap = (width, bounded);
                            line.Layout = bounded;
                        }
                        continue;
                    }
                    line.AlternateWrap = null;
                }
                if (line.Natural is null)
                    line.Natural = CreateLineLayout(line, float.PositiveInfinity);
                var natural = line.Natural;
                var layout = natural;
                if (float.IsFinite(width) && natural.Width > width)
                {
                    if (line.Wrapped is null || line.WrappedWidth != width)
                    {
                        line.Wrapped = CreateLineLayout(line, width);
                        line.WrappedWidth = width;
                    }
                    layout = line.Wrapped;
                }
                line.Layout = layout;
            }
        }
        finally
        {
            paragraphBatch?.Dispose();
        }

        PlatformTextParagraphLayout CreateLineLayout(Line line, float layoutWidth)
        {
            paragraphBatch ??= (backend as IPlatformTextParagraphBatchBackend)?.BeginParagraphBatch();
            if (shared is null)
            {
                NativeBuilds++;
                return backend.CreateParagraph(new(line.Text, line.Styles, layoutWidth), vector);
            }
            var result = shared.Create(backend, line.Text, line.Styles, layoutWidth, vector, key, out var built, reuseWidthFit);
            if (built)
                NativeBuilds++;
            return result;
        }
    }

    private static Line CreateLine(ReadOnlySpan<char> text, int start, int newline, PlatformTextParagraphStyle[] styles, int firstStyle)
    {
        var end = start + text.Length;
        var local = new List<PlatformTextParagraphStyle>();
        var map = new List<int>();
        for (var i = firstStyle; i < styles.Length && styles[i].Start < end; i++)
        {
            var from = Math.Max(start, styles[i].Start);
            var to = Math.Min(end, styles[i].Start + styles[i].Length);
            if (to <= from) continue;
            local.Add(styles[i] with { Start = from - start, Length = to - from });
            map.Add(i);
        }
        if (local.Count == 0)
        {
            local.Add(styles[0] with { Start = 0, Length = 0 });
            map.Add(0);
        }
        return new(start, text.ToString(), newline, local.ToArray(), map.ToArray());
    }

    internal float MeasureHeight(IPlatformTextParagraphBackend backend, string text,
        PlatformTextParagraphStyle[] styles, float width, bool vector, UiLayoutMeasurementKey key,
        UiCodeLineLayoutCache? shared, float lineHeight, float[] styleHeights)
    {
        PrepareLines(backend, text, styles, width, vector, key, shared);
        var height = 0f;
        var firstStyle = 0;
        // Preserve the row order and the logical typography heights of the full
        // layout without building document-wide carets or positioned glyph runs.
        foreach (var line in _lines)
            foreach (var row in line.Layout.Lines.Span)
            {
                var rowHeight = lineHeight;
                var start = line.Start + row.Start;
                var end = start + row.Length;
                while (firstStyle < styles.Length && styles[firstStyle].Start + styles[firstStyle].Length <= start)
                    firstStyle++;
                for (var style = firstStyle; style < styles.Length && styles[style].Start < end; style++)
                    rowHeight = MathF.Max(rowHeight, styleHeights[style]);
                height += rowHeight;
            }
        return height;
    }

    internal PlatformTextParagraphLayout Prepare(IPlatformTextParagraphBackend backend, string text,
        PlatformTextParagraphStyle[] styles, float width, bool vector, UiLayoutMeasurementKey key,
        UiCodeLineLayoutCache? shared = null)
    {
        PrepareLines(backend, text, styles, width, vector, key, shared);
        var rowCount = 0;
        foreach (var line in _lines)
            rowCount += line.Layout.Lines.Length;
        var outputLines = new PlatformTextParagraphLine[rowCount];
        var hardLines = new (int Start, PlatformTextParagraphLayout Layout)[_lines.Count];
        var outputRow = 0;
        var runCount = 0;
        var height = 0f;
        var maximum = 0f;
        for (var index = 0; index < hardLines.Length; index++)
        {
            var line = _lines[index];
            var layout = line.Layout;
            hardLines[index] = (line.Start, layout);
            maximum = MathF.Max(maximum, layout.Width);
            var rows = layout.Lines.Span;
            var top = height;
            var firstRow = outputRow;
            for (var row = 0; row < rows.Length; row++)
            {
                outputLines[outputRow++] = rows[row] with
                {
                    Start = line.Start + rows[row].Start,
                    Top = height,
                    NewlineLength = rows[row].NewlineLength + (row == rows.Length - 1 ? line.Newline : 0)
                };
                height += rows[row].Height;
            }
            // Edits and width changes often leave the earlier hard lines and their origins intact.
            // Reuse their positioned runs, including the raster cache identities.
            var position = (layout, top, line.Start, line.StyleShift);
            if (line.Position != position)
            {
                line.PositionedRuns = PositionLineRuns(line, layout, rows, outputLines.AsSpan(firstRow, rows.Length));
                line.Position = position;
            }
            runCount += line.PositionedRuns.Length;
        }
        var outputRuns = new PlatformTextParagraphRun[runCount];
        var outputRun = 0;
        foreach (var line in _lines)
        {
            line.PositionedRuns.CopyTo(outputRuns, outputRun);
            outputRun += line.PositionedRuns.Length;
        }
        return new(outputRuns, outputLines, hardLines, text.Length, maximum, height);
    }

    private static PlatformTextParagraphRun[] PositionLineRuns(Line line, PlatformTextParagraphLayout layout,
        ReadOnlySpan<PlatformTextParagraphLine> rows, ReadOnlySpan<PlatformTextParagraphLine> positioned)
    {
        var runs = layout.Runs.Span;
        var count = 0;
        foreach (var run in runs)
            if (run.GlyphCount > 0)
                count++;
        var output = new PlatformTextParagraphRun[count];
        var next = 0;
        foreach (var run in runs)
        {
            if (run.GlyphCount == 0) continue;
            var first = run.FirstSourcePosition;
            var row = 0;
            while (row + 1 < rows.Length && first >= rows[row + 1].Start)
                row++;
            output[next++] = run.Translate(line.StyleMap[run.StyleIndex] + line.StyleShift, line.Start,
                positioned[row].Top - rows[row].Top);
        }
        return output;
    }
}
