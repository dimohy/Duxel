namespace Duxel.Core;

internal sealed partial class UiVisualTextLines
{
    internal readonly record struct LineGeometry(PlatformTextLineGeometry Layout, int DisplayStart, float Scale);
    private readonly List<LineGeometry?> _geometry = [];
    private int _hitAffinityIndex = -1;
    private int _hitAffinityLine = -1;
    private int _hitAffinityDisplay = -1;
    private float _hitAffinityX;

    internal (PlatformTextLineGeometry? Geometry, float Scale) EditorLineGeometry(int line)
        => _geometry.Count > line && _geometry[line] is { } geometry ? (geometry.Layout, geometry.Scale) : (null, 1);

    private void PrepareGeometry(UiImmediateContext ui)
    {
        _geometry.Clear();
        if (_nativeParagraph is { } paragraph)
        {
            var editorText = (_styledSource as UiDisplayStyledTextSource)?.Projection.Text;
            var rows = paragraph.Lines.Span;
            for (var line = 0; line < rows.Length; line++)
            {
                var row = rows[line];
                var direction = EditorLineRightToLeft(row);
                var geometry = direction is { } rightToLeft
                    ? row.Geometry.WithParagraphPrimaryCarets(rightToLeft)
                    : row.Geometry;
                if (editorText is not null)
                {
                    var end = row.Start + row.Length;
                    if (Wrap && row.NewlineLength == 0 && line + 1 < rows.Length && rows[line + 1].Start == end)
                    {
                        // Native shapers disagree on the width of spaces consumed by a soft wrap.
                        var start = end;
                        while (start > row.Start && PlatformParagraphJustification.IsLineEndSpace(editorText[start - 1]))
                            start--;
                        if (start < end)
                            geometry = geometry.WithCollapsedTrailingSpaces(start - row.Start,
                                direction ?? _inlineIndentRightToLeft);
                    }
                    geometry = geometry.WithDistributedLigatureCarets(editorText, row.Start);
                }
                _geometry.Add(AtomicGeometry(new(geometry, row.Start, _nativeParagraphScale)));
            }
            return;
        }
        for (var line = 0; line < Count; line++)
        {
            if (StyledParagraphRows.TryGetValue(line, out var fragment))
            {
                var geometry = fragment.Layout._geometry[fragment.Line];
                _geometry.Add(geometry is { } native ? native with
                {
                    DisplayStart = native.DisplayStart + fragment.DisplayStart
                } : null);
                continue;
            }
            var row = _lines[line];
            if (_styledSource is not { } styled)
            {
                _geometry.Add(ui.TryPrepareLineGeometry(row.Text, out var plain, out var scale)
                    ? new(plain!, row.DisplayStart >= 0 ? row.DisplayStart : row.Start, scale) : null);
                continue;
            }
            var projection = styled.Projection;
            var start = row.DisplayStart >= 0 ? row.DisplayStart : projection.SourceToDisplay[row.Start];
            var end = row.DisplayStart >= 0 ? row.DisplayStart + row.Text.Length : projection.SourceToDisplay[row.End];
            var style = projection.StyleAt(start);
            var uniform = !StyledTableRows.ContainsKey(line) && style.ImageIndex == 0 && style.ObjectIndex == 0
                && (style.Flags & (UiStyledTextFlags.Task | UiStyledTextFlags.Rule)) == 0;
            foreach (var run in projection.Runs)
                if (run.Start < end && run.Start + run.Length > start && run.Style != style)
                    uniform = false;
            if (!uniform)
            {
                _geometry.Add(null);
                continue;
            }
            using var typography = ui.BeginStyledTypography(style);
            _geometry.Add(ui.TryPrepareLineGeometry(projection.Text[start..end], out var layout, out var logicalScale)
                ? AtomicGeometry(new(layout!, start, logicalScale)) : null);
        }
    }

    private int GeometryPosition(int source, LineGeometry geometry, bool end = false) =>
        DisplayProjection is { } projection
            ? Math.Clamp(projection.Display(source, end) - geometry.DisplayStart, 0, geometry.Layout.Length)
            : (_styledSource?.Projection.SourceToDisplay[source] ?? source) - geometry.DisplayStart;

    internal int ProjectedCaret(int source) =>
        DisplayProjection is { } projection
            ? _hitAffinityIndex == source && projection.IsCaretBoundary(source, _hitAffinityDisplay)
                ? _hitAffinityDisplay
                : projection.Display(source, end: true)
            : source;

    internal void PositionProjectedCaret(int source, int display, int? targetLine = null)
    {
        if (DisplayProjection is not { } projection)
            return;
        var line = targetLine ?? FindLine(source);
        var row = _lines[line];
        var geometry = _geometry.Count > line ? _geometry[line] : null;
        display = Math.Clamp(display, row.DisplayStart, row.DisplayStart + row.Text.Length);
        _hitAffinityDisplay = projection.SnapCaret(source, display, geometry?.Layout, row.DisplayStart);
        _hitAffinityIndex = source;
        _hitAffinityLine = line;
        var local = Math.Clamp(_hitAffinityDisplay - row.DisplayStart, 0, row.Text.Length);
        _hitAffinityX = row.HorizontalOffset + (geometry is { } measured ? measured.Layout.CaretX(local) * measured.Scale
            : _advances[Array.BinarySearch(_boundaries, source)]);
    }

    internal PlatformTextSelectionFragment[] SelectionFragments(int start, int end, int line)
    {
        if (_ellipsisLine is { } ellipsis && ellipsis.Line == line)
            return EllipsisFragments(ellipsis, start, end);
        if (StyledTableRows.TryGetValue(line, out var table))
        {
            var fragments = new List<PlatformTextSelectionFragment>();
            for (var column = 0; column < table.Source.Cells.Length; column++)
            {
                var cell = table.Source.Cells[column];
                var first = Math.Max(start, cell.Start);
                var last = Math.Min(end, cell.End);
                if (first >= last)
                    continue;
                foreach (var fragment in table.CellLayouts[column].SelectionFragments(first - cell.Start, last - cell.Start, 0))
                    fragments.Add(fragment with
                    {
                        Left = table.CellX[column] + fragment.Left
                    });
            }
            return fragments.ToArray();
        }
        if (_geometry.Count > line && _geometry[line] is { } geometry)
        {
            var first = GeometryPosition(start, geometry);
            var last = GeometryPosition(end, geometry, end: true);
            if (DisplayProjection is not null && first >= last)
                return [];
            return ScaleSelectionFragments(geometry, first, last, _lines[line].HorizontalOffset);
        }
        var left = X(start, line);
        return [new(left, MathF.Max(0, X(end, line) - left))];
    }

    internal (float X, bool RightToLeft)? SelectionEdge(int source, int line, bool trailing)
        => _geometry.Count > line && _geometry[line] is { } geometry
            && geometry.Layout.SelectionEdge(GeometryPosition(source, geometry, trailing), trailing) is { } edge
                ? (_lines[line].HorizontalOffset + edge.X * geometry.Scale, edge.RightToLeft) : null;

    internal float DisplayedCaretX(UiImmediateContext ui, int offset, int line)
    {
        var row = _lines[line];
        var local = Math.Clamp(offset - row.DisplayStart, 0, row.Text.Length);
        return row.HorizontalOffset + (_geometry.Count > line && _geometry[line] is { } geometry
            ? geometry.Layout.CaretX(local) * geometry.Scale
            : ui.MeasureMultilineSpan(row.Text.AsSpan(0, local)));
    }

    internal PlatformTextSelectionFragment[] DisplayedSelectionFragments(int start, int end, int line)
        => end > start && _geometry.Count > line && _geometry[line] is { } geometry
            ? ScaleSelectionFragments(geometry, start - geometry.DisplayStart, end - geometry.DisplayStart, _lines[line].HorizontalOffset)
            : [];

    private static PlatformTextSelectionFragment[] ScaleSelectionFragments(LineGeometry geometry, int first, int last, float offset)
    {
        var fragments = geometry.Layout.SelectionFragments(first, last);
        for (var index = 0; index < fragments.Length; index++)
        {
            var fragment = fragments[index];
            fragments[index] = new(offset + fragment.Left * geometry.Scale, fragment.Width * geometry.Scale);
        }
        return fragments;
    }

    private int HitGeometry(float x, int line, LineGeometry geometry, bool primaryCaret)
    {
        x = (x - _lines[line].HorizontalOffset) / geometry.Scale;
        var hit = primaryCaret ? geometry.Layout.HitTestPrimaryCaret(x) : geometry.Layout.HitTestCaret(x);
        return AcceptGeometryHit(hit, line, geometry);
    }

    private int AcceptGeometryHit(PlatformTextHitTestResult hit, int line, LineGeometry geometry)
    {
        var display = hit.Position + geometry.DisplayStart;
        var row = _lines[line];
        var source = DisplayProjection is { } projection ? Math.Clamp(projection.Source(display), row.Start, row.End) : display;
        if (DisplayProjection is null && _styledSource is { } styled)
        {
            var low = _lines[line].Start;
            var high = _lines[line].End;
            var map = styled.Projection.SourceToDisplay;
            while (low < high)
            {
                var middle = low + (high - low) / 2;
                if (map[middle] < display)
                    low = middle + 1;
                else
                    high = middle;
            }
            source = low;
            if (!hit.Trailing)
                while (source < _lines[line].End && map[source + 1] == display)
                    source++;
        }
        source = AtomicBoundary(Snap(source), forward: hit.Trailing);
        _hitAffinityIndex = source;
        _hitAffinityLine = line;
        _hitAffinityDisplay = DisplayProjection?.SnapCaret(source, display, geometry.Layout, geometry.DisplayStart) ?? -1;
        var mapped = DisplayProjection is not null
            ? Math.Clamp(_hitAffinityDisplay - geometry.DisplayStart, 0, geometry.Layout.Length) : hit.Position;
        _hitAffinityX = row.HorizontalOffset + (mapped == hit.Position ? hit.X : geometry.Layout.CaretX(mapped)) * geometry.Scale;
        return source;
    }
}

public sealed partial class UiImmediateContext
{
    internal bool TryGetInputGlyphCoverage(string text, out IPlatformTextGlyphCoverageBackend backend,
        out PlatformTextMeasureRequest request)
    {
        if (_platformTextBackend is IPlatformTextGlyphCoverageBackend coverage && ShouldUseDirectTextForText(text, _textSettings))
        {
            backend = coverage;
            request = new(_directTextPrimaryFontPath!, _directTextSecondaryFontPath, text, ResolveDirectTextFontSize(_textSettings));
            return true;
        }
        backend = null!;
        request = default;
        return false;
    }

    internal bool TryPrepareLineGeometry(string text, out PlatformTextLineGeometry? geometry, out float scale)
    {
        geometry = null;
        var horizontalScale = _editorTextGeometry?.ScaleX ?? 1;
        scale = (horizontalScale > 0 ? horizontalScale : 1) / _contentScale;
        if (text.Length == 0 || _platformTextBackend is not IPlatformTextGeometryBackend backend
            || !ShouldUseDirectTextForText(text, _textSettings))
            return false;
        ShareParagraphFonts();
        geometry = backend.CreateLineGeometry(new(_directTextPrimaryFontPath!, _directTextSecondaryFontPath,
            text, ResolveDirectTextFontSize(_textSettings)) { LetterSpacing = _controlLetterSpacing }, IsVectorTextLayer());
        if (geometry.Length != text.Length)
            throw new InvalidOperationException("Line geometry must preserve every original UTF16 source boundary.");
        if (horizontalScale != 0 && (_editorTextGeometry is not null ||
            (_paragraphTextMotion ?? _controlTextMotion ?? TextDefaults.TextMotion) is UiTextMotion.Animated))
            geometry = geometry.WithDistributedLigatureCarets(text);
        if (horizontalScale <= 0)
            geometry = geometry.ProjectHorizontal(horizontalScale);
        return true;
    }
}
