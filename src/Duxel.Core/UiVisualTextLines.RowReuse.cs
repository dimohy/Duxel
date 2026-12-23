using System.Runtime.InteropServices;

namespace Duxel.Core;

internal sealed partial class UiVisualTextLines
{
    /// <summary>Everything outside the text that decides its rows. PushFont and text motion do not change the measurement key.</summary>
    internal readonly record struct PlainRowKey(UiLayoutMeasurementKey Measurement, UiFontAtlas Atlas, bool DistributesLigatureCarets);

    /// <summary>A measured row. Measured is the last source position whose text decided where the row ends.</summary>
    private readonly record struct PlainRow(int Start, int End, int Measured, float Width);

    /// <summary>The rows that an update kept at the start, removed and measured. All later rows moved by Delta characters.</summary>
    private readonly record struct PlainRowEdit(int Kept, int Removed, int Added, int Delta);

    /// <summary>Rows of unstyled text. An edit measures only rows whose text changed.</summary>
    private sealed class PlainRows
    {
        private readonly List<PlainRow> _rows = [];
        private readonly List<PlainRow> _added = [];
        private string? _text;
        private PlainRowKey _key;
        private float _width;
        private bool _wrap;

        internal int Count => _rows.Count;
        internal PlainRow this[int index] => _rows[index];

        internal bool Matches(PlainRowKey key, float width, bool wrap)
            => _text is not null && _key == key && _wrap == wrap && (!wrap || _width == width);

        internal void CopyFrom(PlainRows other)
        {
            Clear();
            _rows.AddRange(other._rows);
            (_text, _key, _width, _wrap) = (other._text, other._key, other._width, other._wrap);
        }

        internal void Clear()
        {
            _rows.Clear();
            _added.Clear();
            _text = null;
            _key = default;
        }

        /// <summary>Stops after the row that exceeds maximumRows, so that a height check does not measure the whole text.</summary>
        internal PlainRowEdit Update(UiImmediateContext ui, string text, int[] boundaries, float[] advances,
            PlainRowKey key, float width, bool wrap, bool retain, float[]? previousAdvances = null, double maximumRows = double.PositiveInfinity)
        {
            if (!Matches(key, width, wrap))
                Clear();
            var edit = _text is null ? default : UiTextEditRange.Between(_text, text);
            var unchanged = _text is not null && _text.Length == text.Length && edit.Prefix == text.Length;
            var knownRow = -1;
            var knownEnd = -1;
            _text = null;
            // The character at Measured can join or split the preceding text element, and it may be the first half of a surrogate pair.
            var kept = 0;
            while (kept < _rows.Count && (unchanged || _rows[kept].Measured + 1 < edit.Prefix))
                kept++;
            var next = kept;
            _added.Clear();
            var boundary = kept == 0 ? 0 : NextRow(_rows[kept - 1].End);
            // The first changed row keeps its advances up to the edit.
            if (previousAdvances is not null && kept < _rows.Count && _rows[kept].Start == boundaries[boundary])
                (knownRow, knownEnd) = (_rows[kept].Start, Math.Min(_rows[kept].End, edit.Prefix - 2));
            while (boundary >= 0 && kept + _added.Count <= maximumRows)
            {
                var start = boundaries[boundary];
                if (start >= text.Length - edit.Suffix)
                {
                    while (next < _rows.Count && _rows[next].Start + edit.Delta < start)
                        next++;
                    if (next < _rows.Count && _rows[next].Start + edit.Delta == start)
                        break;
                }
                var row = Measure(boundary);
                _added.Add(row);
                boundary = NextRow(row.End);
            }
            var rows = CollectionsMarshal.AsSpan(_rows);
            if (boundary < 0 || kept + _added.Count > maximumRows)
                next = rows.Length;
            else if (edit.Delta != 0)
                foreach (ref var row in rows[next..])
                    row = new(row.Start + edit.Delta, row.End + edit.Delta, row.Measured + edit.Delta, row.Width);
            var result = new PlainRowEdit(kept, next - kept, _added.Count, edit.Delta);
            _rows.RemoveRange(kept, next - kept);
            _rows.InsertRange(kept, _added);
            // A height check can have stopped before the end of the previous text.
            boundary = NextRow(_rows[^1].End);
            while (boundary >= 0 && _rows.Count <= maximumRows)
            {
                var row = Measure(boundary);
                _rows.Add(row);
                boundary = NextRow(row.End);
            }
            _added.Clear();
            if (retain)
                (_text, _key, _width, _wrap) = (text, key, width, wrap);
            return result;

            // The boundary where the row after this end starts, or -1 at the end of the text.
            int NextRow(int end)
                => end == text.Length ? -1 : Array.BinarySearch(boundaries, end) + (text[end] is '\n' or '\r' ? 1 : 0);

            PlainRow Measure(int begin)
            {
                var start = boundaries[begin];
                var end = begin;
                var whitespace = -1;
                var measured = 0f;
                var last = start;
                while (end < boundaries.Length - 1)
                {
                    last = boundaries[end];
                    if (text[last] is '\n' or '\r')
                        break;
                    var following = end + 1;
                    last = boundaries[following];
                    var candidate = start == knownRow && last <= knownEnd ? previousAdvances![following]
                        : ui.MeasureMultilineSpan(text.AsSpan(start, last - start));
                    if (!float.IsFinite(candidate) || candidate < 0)
                        throw new InvalidOperationException("Wrapped text returned invalid advance geometry.");
                    if (wrap && candidate > width && end > begin)
                        break;
                    measured = candidate;
                    advances[following] = candidate;
                    end = following;
                    if (char.IsWhiteSpace(text[last - 1]))
                        whitespace = end;
                    if (wrap && candidate > width)
                        break;
                }
                if (wrap && end < boundaries.Length - 1 && text[boundaries[end]] is not ('\n' or '\r')
                    && whitespace > begin && whitespace < end)
                {
                    end = whitespace;
                    measured = advances[end];
                }
                return new(start, boundaries[end], last, measured);
            }
        }
    }

    private readonly PlainRows _plainRows = new();
    // Rows at the full width, up to the first one below the viewport. They decide whether a scrollbar narrows the text.
    private PlainRows? _fullWidthRows;
    // The rows of _geometry that match _lines except for this edit.
    private PlainRowEdit? _geometryEdit;
    private float[] _plainAdvances = [];
    private float _plainRowHeight;
    private UiVisualTextLines? _compositionBase;

    private void ClearPlainRows()
    {
        _plainRows.Clear();
        _plainAdvances = [];
        _fullWidthRows = null;
        _geometryEdit = null;
    }

    /// <summary>Whether text that needed a scrollbar still needs one at the full width.</summary>
    private bool KeepsScrollbar(UiImmediateContext ui, string text, float width, float height, float gutter,
        bool wrap, bool retain)
    {
        wrap &= ui.EditorTextWraps;
        if (!retain || !wrap || gutter <= 0 || _styledSource is not null || DisplayProjection is not null || _measureInlineFit)
            return false;
        var key = ui.PlainRowKey;
        BorrowCompositionRows(key, MathF.Max(0, width - gutter), wrap);
        if (!_plainRows.Matches(key, MathF.Max(0, width - gutter), wrap))
            return false;
        if (_fullWidthRows is null)
        {
            _fullWidthRows = new();
            if (_compositionBase?._fullWidthRows is { } rows && rows.Matches(key, width, wrap))
                _fullWidthRows.CopyFrom(rows);
        }
        _fullWidthRows.Update(ui, text, _boundaries, _advances, key, width, wrap, retain, maximumRows: (height + .5) / _lineHeight);
        return _fullWidthRows.Count * _lineHeight - height > .5f;
    }

    // Text with an active composition starts from the rows of the same text without it.
    private void BorrowCompositionRows(PlainRowKey key, float width, bool wrap)
    {
        if (_plainRows.Matches(key, width, wrap) || _compositionBase is not { } source || source._plainRowHeight != _lineHeight
            || !source._plainRows.Matches(key, width, wrap) || source._geometryEdit is not null || source._geometry.Count != source._lines.Count)
            return;
        _plainRows.CopyFrom(source._plainRows);
        _lines.Clear();
        _lines.AddRange(source._lines);
        _geometry.Clear();
        _geometry.AddRange(source._geometry);
        _plainAdvances = source._plainAdvances;
        _plainRowHeight = source._plainRowHeight;
    }

    private void BuildPlainRows(UiImmediateContext ui, string text, float width, bool wrap)
    {
        var key = ui.PlainRowKey;
        var retain = ui.CanRetainControlTextLayout;
        if (retain)
            BorrowCompositionRows(key, width, wrap);
        var reuse = retain && _geometryEdit is null && _plainRows.Matches(key, width, wrap) && _plainRowHeight == _lineHeight
            && _lines.Count == _plainRows.Count && _geometry.Count == _lines.Count;
        if (!reuse)
        {
            _plainRows.Clear();
            _lines.Clear();
            _geometry.Clear();
        }
        _geometryEdit = null;
        var edit = _plainRows.Update(ui, text, _boundaries, _advances, key, width, wrap, retain && !_measureInlineFit,
            _plainAdvances);
        _plainRowHeight = _lineHeight;
        CopyAdvances(edit);
        _plainAdvances = _advances;
        _lines.RemoveRange(edit.Kept, edit.Removed);
        CollectionsMarshal.SetCount(_lines, _lines.Count + edit.Added);
        var lines = CollectionsMarshal.AsSpan(_lines);
        var moved = edit.Kept + edit.Added;
        lines[edit.Kept..^edit.Added].CopyTo(lines[moved..]);
        for (var line = edit.Kept; line < moved; line++)
        {
            var row = _plainRows[line];
            lines[line] = new(row.Start, row.End, text[row.Start..row.End], row.Width, line * _lineHeight, _lineHeight);
        }
        if (edit.Delta != 0 || edit.Added != edit.Removed)
            for (var line = moved; line < lines.Length; line++)
                lines[line] = lines[line] with { Start = _plainRows[line].Start, End = _plainRows[line].End, Y = line * _lineHeight };
        foreach (ref readonly var line in lines)
            Width = MathF.Max(Width, line.Width);
        if (reuse)
            _geometryEdit = edit;
    }

    private void CopyAdvances(PlainRowEdit edit)
    {
        var previous = _plainAdvances;
        var kept = edit.Kept == 0 ? 0 : Array.BinarySearch(_boundaries, _plainRows[edit.Kept - 1].End) + 1;
        previous.AsSpan(0, kept).CopyTo(_advances);
        var moved = edit.Kept + edit.Added;
        if (moved == _plainRows.Count)
            return;
        // The advance at the start of a wrapped row belongs to the row before it.
        var tail = _boundaries.Length - Array.BinarySearch(_boundaries, _plainRows[moved].Start) - 1;
        previous.AsSpan(previous.Length - tail).CopyTo(_advances.AsSpan(_advances.Length - tail));
    }

    private void PreparePlainGeometry(UiImmediateContext ui)
    {
        var edit = _geometryEdit ?? new(0, _geometry.Count, Count, 0);
        _geometryEdit = null;
        _geometry.RemoveRange(edit.Kept, edit.Removed);
        var added = new LineGeometry?[edit.Added];
        for (var index = 0; index < added.Length; index++)
        {
            var row = _lines[edit.Kept + index];
            added[index] = ui.TryPrepareLineGeometry(row.Text, out var layout, out var scale)
                ? new(layout!, row.DisplayStart >= 0 ? row.DisplayStart : row.Start, scale) : null;
        }
        _geometry.InsertRange(edit.Kept, added);
        if (edit.Delta != 0)
            foreach (ref var geometry in CollectionsMarshal.AsSpan(_geometry)[(edit.Kept + edit.Added)..])
                if (geometry is { } moved)
                    geometry = moved with { DisplayStart = moved.DisplayStart + edit.Delta };
    }
}

public sealed partial class UiImmediateContext
{
    internal UiVisualTextLines.PlainRowKey PlainRowKey => new(LayoutMeasurementKey, _fontAtlas, DistributesLigatureCarets);
}
