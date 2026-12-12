namespace Duxel.Core;

internal sealed partial class UiVisualTextLines
{
    internal int MoveHorizontal(int index, bool right, float? physicalX = null)
    {
        var line = FindLine(index);
        if (physicalX is { } requestedX)
        {
            _hitAffinityIndex = index;
            _hitAffinityLine = line;
            _hitAffinityX = requestedX;
        }
        _verticalX = null;
        _verticalCaret = -1;
        if (DisplayProjection is { } editor)
        {
            var start = editor.Display(index, end: true);
            var end = editor.Display(index);
            var current = ProjectedCaret(index);
            var target = right ? end : start;
            if (start != end && current == (right ? start : end))
            {
                var firstLine = DisplayCaretLine(start);
                var lastLine = DisplayCaretLine(end);
                if (firstLine != lastLine)
                {
                    PositionProjectedCaret(index, target, right ? lastLine : firstLine);
                    return index;
                }
            }
        }
        if (StyledTableRows.TryGetValue(line, out var table))
            return MoveTableHorizontal(index, line, table, right);
        if (_geometry.Count <= line || _geometry[line] is not { } geometry)
            return MoveLogical();
        if (geometry.Layout.IsHorizontallyCollapsed)
            return MoveLogical();
        var x = ((physicalX ?? X(index, line)) - _lines[line].HorizontalOffset) / geometry.Scale;
        while (geometry.Layout.MoveVisualCaret(x, right) is { } target)
        {
            var display = target.Position + geometry.DisplayStart;
            if (DisplayProjection is { } projection &&
                !projection.IsCaretBoundary(Snap(Math.Clamp(projection.Source(display), _lines[line].Start, _lines[line].End)), display))
            {
                x = target.X;
                continue;
            }
            var result = AcceptGeometryHit(target, line, geometry);
            _affinityIndex = result == _lines[line].End ? result : -1;
            return result;
        }
        var nextLine = line + (right ? 1 : -1);
        if (nextLine < 0 || nextLine >= Count)
            return index;
        if (DisplayProjection is { } formatted)
        {
            var row = _lines[nextLine];
            var edge = right ? row.DisplayStart : row.DisplayStart + row.Text.Length;
            if (formatted.IsCaretBoundary(index, edge) && ProjectedCaret(index) != edge)
            {
                PositionProjectedCaret(index, edge, nextLine);
                return index;
            }
        }
        ClearAffinity();
        var next = HitLine(right ? -1 : Width + 1, nextLine);
        _affinityIndex = next == _lines[nextLine].End ? next : -1;
        return next;

        int MoveLogical()
        {
            if (DisplayProjection is { } projection)
            {
                var original = ProjectedCaret(index);
                var display = projection.MoveDisplayCaret(original, right);
                var target = display == original ? index : Snap(projection.Source(display));
                ClearAffinity();
                PositionProjectedCaret(target, display);
                return target;
            }
            return right ? Next(index) : Previous(index);
        }
    }

    private int DisplayCaretLine(int display)
    {
        var first = 0;
        var last = Count - 1;
        while (first < last)
        {
            var middle = (first + last + 1) / 2;
            if (_lines[middle].DisplayStart <= display)
                first = middle;
            else
                last = middle - 1;
        }
        return first;
    }

    internal int CollapseHorizontal(int start, int end, bool right)
    {
        var firstLine = FindLine(start);
        var lastLine = FindLine(end);
        if (firstLine != lastLine || _geometry.Count > firstLine && _geometry[firstLine]?.Layout.IsHorizontallyCollapsed == true)
        {
            ClearAffinity();
            return right ? Math.Max(start, end) : Math.Min(start, end);
        }
        var firstX = X(start, firstLine);
        var lastX = X(end, lastLine);
        var useFirst = right ? firstX > lastX : firstX < lastX;
        var result = useFirst ? start : end;
        ClearAffinity();
        _hitAffinityIndex = result;
        _hitAffinityLine = firstLine;
        _hitAffinityX = useFirst ? firstX : lastX;
        _affinityIndex = result == _lines[firstLine].End ? result : -1;
        return result;
    }
}
