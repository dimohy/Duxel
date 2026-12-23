namespace Duxel.Core;

internal readonly record struct UiVisualTextLine(int Start, int End, string Text, float Width, float Y = 0, float Height = 0,
    int DisplayStart = -1, float HorizontalOffset = 0)
{
    internal float? FormattedOrigin { get; init; }
}

internal sealed partial class UiVisualTextLines
{
    internal bool Wrap => _wrap;
    private readonly List<UiVisualTextLine> _lines = [];
    private string? _text;
    internal string Text => _text ?? throw new InvalidOperationException("Visual text must be prepared before painting.");
    private int[] _boundaries = [];
    private (string Text, bool SeparatesCrLf)? _boundarySource;
    private float[] _advances = [];
    private UiLayoutMeasurementKey _key;
    private float _requestedWidth;
    private float _requestedHeight;
    private float _lineHeight;
    private float _gutter;
    private float _horizontalGutter;
    private bool _wrap = true;
    private bool _valid;
    private int _frame = -1;
    private int _affinityIndex = -1;
    private float? _verticalX;
    private int _verticalCaret = -1;
    private UiVisualTextLines? _composition;
    private UiVisualTextLines? _placeholder;
    private UiStyledTextSource? _styledSource;
    private UiDisplayStyledTextSource? _plainEditorSource;
    private bool _shapeEditor;
    private UiTextDisplayFormatter? _displayFormatter;
    internal UiTextDisplayProjection? DisplayProjection { get; private set; }
    private long _styledRevision;
    private int _activeSourceIndex = -1;
    private bool _preserveStyledBlock;
    private bool _measureInlineFit;
    private (UiLayoutMeasurementKey Key, long Revision, float Width, float LineHeight, float Height)? _codeMeasurement;
    internal UiStyledTextSource? StyledSource => _styledSource;
    internal bool HasUnwrappedOverflow
    {
        get; private set;
    }
    internal UiVisualTextLines Placeholder => _placeholder ??= new();
    internal void ClearPlaceholder()
    {
        _placeholder?.Clear();
        _placeholder = null;
    }
    internal int Count => _lines.Count;
    internal int Builds
    {
        get; private set;
    }
    internal int Version
    {
        get; private set;
    }
    internal int LayoutRevision
    {
        get; private set;
    }
    internal float Width
    {
        get; private set;
    }
    internal float Height
    {
        get; private set;
    }
    internal float Y(int line) => _lines[line].Y;
    internal float LineHeight(int line) => _lines[line].Height;
    internal float EffectiveWidth
    {
        get; private set;
    }
    internal float EffectiveHeight
    {
        get; private set;
    }
    internal UiVisualTextLine this[int index] => _lines[index];
    internal UiVisualTextLines Composition => _composition ??= new() { _compositionBase = this };
    internal void ClearComposition()
    {
        _composition?.Clear();
        _composition = null;
    }

    internal bool TryMeasureCodeHeight(UiImmediateContext ui, UiCodeDocument code, string text,
        float width, float lineHeight, out float height)
    {
        height = 0;
        if (!ui.CanRetainControlTextLayout)
            return false;
        code.Prepare(text, -1);
        var key = ui.LayoutMeasurementKey;
        if (MatchesCodeMeasurement(key, code, width, lineHeight))
        {
            height = _codeMeasurement!.Value.Height;
            return true;
        }
        if (!ui.TryMeasureNativeCodeHeight(code, width, lineHeight, key, out height))
            return false;
        _codeMeasurement = (key, code.Revision, width, lineHeight, height);
        Builds++;
        return true;
    }

    private bool MatchesCodeMeasurement(UiLayoutMeasurementKey key, UiCodeDocument code, float width, float lineHeight)
        => _codeMeasurement is { } measurement && measurement.Key == key && measurement.Revision == code.Revision
            && measurement.Width == width && measurement.LineHeight == lineHeight;

    internal void Prepare(UiImmediateContext ui, string text, float width, float height, float lineHeight,
        float gutter, bool wrap = true, float horizontalGutter = 0, UiStyledTextSource? styled = null, int activeSourceIndex = -1,
        bool preserveActiveBlock = false, UiTextDisplayFormatter? formatter = null, UiTextDisplayProjection? projection = null,
        bool measureInlineFit = false, bool shapeEditor = false)
    {
        projection ??= formatter?.Project(text);
        styled ??= projection?.Styling;
        _shapeEditor = shapeEditor;
        var paragraphStyle = shapeEditor ? ui.EditorParagraphStyle : null;
        if (styled is UiDisplayStyledTextSource display && paragraphStyle is { } format)
            styled = display.WithDefaultParagraph(format);
        if (styled is null && shapeEditor && (ui.EditorUsesParagraphLayout || paragraphStyle.HasValue) && (projection?.Text ?? text).Length > 0)
        {
            if (projection is not null)
                styled = projection.PlainStyling(text, paragraphStyle);
            else
            {
                if (_plainEditorSource?.Source != text || _plainEditorSource.Paragraph != paragraphStyle)
                    _plainEditorSource = UiDisplayStyledTextSource.Plain(text, text, paragraph: paragraphStyle);
                styled = _plainEditorSource;
            }
        }
        if (!ReferenceEquals(styled, _plainEditorSource))
            _plainEditorSource = null;
        using var textMotion = ui.BeginParagraphTextMotion((styled as UiStyledTextSliceSource)?.TextMotion);
        styled?.Prepare(text, activeSourceIndex, preserveActiveBlock);
        _displayFormatter = formatter;
        _activeSourceIndex = activeSourceIndex;
        _preserveStyledBlock = preserveActiveBlock;
        var key = ui.LayoutMeasurementKey;
        var frame = ui.GetFrameCount();
        var same = _text == text && _key == key && _requestedWidth == width && _requestedHeight == height
            && _lineHeight == lineHeight && _gutter == gutter && _wrap == wrap && _horizontalGutter == horizontalGutter
            && ReferenceEquals(_styledSource, styled) && _styledRevision == (styled?.StyleLayoutRevision ?? 0)
            && ReferenceEquals(DisplayProjection, projection) && _measureInlineFit == measureInlineFit;
        var retain = ui.CanRetainControlTextLayout;
        if (same && (_valid && retain || _frame == frame && _valid == retain))
            return;
        // A left-aligned inline paragraph that already fits has identical line geometry
        // at any wider allocation, or at a narrower one that still fits its full advance.
        if (retain && _valid && wrap && _wrap && gutter == 0 && _gutter == 0
            && horizontalGutter == 0 && _horizontalGutter == 0 && height == _requestedHeight
            && styled is UiInlineFlowTextSource { RightToLeft: false, Objects.Count: 0 }
            && _text == text && _key == key && _lineHeight == lineHeight
            && ReferenceEquals(_styledSource, styled) && _styledRevision == styled.StyleLayoutRevision
            && _nativeParagraph is { Lines.Length: 1 } paragraph
            && paragraph.Lines.Span[0].Advance * _nativeParagraphScale < MathF.Min(_requestedWidth, width))
        {
            _requestedWidth = EffectiveWidth = width;
            _frame = frame;
            return;
        }
        // Editors can measure the natural height and arrange the same wrapped lines in a viewport.
        // Keep the physical bidi caret edge when this changes only the clipping height.
        if (retain && _valid && wrap && _wrap && _requestedWidth == width
            && EffectiveWidth == width && (gutter == 0 || Height <= height)
            && (horizontalGutter == 0 || Width <= width)
            && (styled is null or UiCodeDocument or UiDisplayStyledTextSource)
            && _text == text && _key == key && _lineHeight == lineHeight
            && ReferenceEquals(_styledSource, styled) && _styledRevision == (styled?.StyleLayoutRevision ?? 0)
            && ReferenceEquals(DisplayProjection, projection))
        {
            _requestedHeight = height;
            _gutter = gutter;
            _horizontalGutter = horizontalGutter;
            UpdateUnwrappedViewport(width, height, gutter, horizontalGutter);
            _frame = frame;
            return;
        }
        // Unwrapped plain/code paragraphs have no width-dependent objects or line breaks.
        if (!wrap && !_wrap && retain && _valid && (styled is null || styled is UiCodeDocument)
            && _text == text && _key == key && _lineHeight == lineHeight
            && ReferenceEquals(_styledSource, styled) && _styledRevision == (styled?.StyleLayoutRevision ?? 0)
            && ReferenceEquals(DisplayProjection, projection))
        {
            _requestedWidth = width;
            _requestedHeight = height;
            _gutter = gutter;
            _horizontalGutter = horizontalGutter;
            _frame = frame;
            UpdateUnwrappedViewport(width, height, gutter, horizontalGutter);
            return;
        }
        if (!same)
        {
            ClearAffinity();
            LayoutRevision++;
        }
        _valid = false;
        _frame = -1;
        _styledSource = styled;
        _styledRevision = styled?.StyleLayoutRevision ?? 0;
        _measureInlineFit = measureInlineFit;
        DisplayProjection = projection;
        _lineHeight = lineHeight;
        var separatesCrLf = projection?.KeepsCarriageReturns == true;
        if (_boundarySource != (text, separatesCrLf))
        {
            _boundaries = UiTextDisplayProjection.SourceBoundaries(text, separatesCrLf,
                _boundarySource is { } source && source.SeparatesCrLf == separatesCrLf ? source.Text : null, _boundaries);
            _boundarySource = (text, separatesCrLf);
        }
        _advances = new float[_boundaries.Length];
        var keepsScrollbar = KeepsScrollbar(ui, text, width, height, gutter, wrap, retain);
        Build(ui, text, keepsScrollbar ? MathF.Max(0, width - gutter) : width, wrap);
        EffectiveHeight = height;
        if (wrap && _tableSourceRows.Count > 0)
        {
            var vertical = false;
            var horizontal = false;
            for (var pass = 0; pass < 3; pass++)
            {
                horizontal |= Width - (width - (vertical ? gutter : 0)) > .5f;
                vertical |= Height - (height - (horizontal ? horizontalGutter : 0)) > .5f;
                var available = MathF.Max(0, width - (vertical ? gutter : 0));
                if (EffectiveWidth != available)
                    Build(ui, text, available, wrap);
            }
            EffectiveHeight = MathF.Max(0, height - (horizontal ? horizontalGutter : 0));
        }
        else if (wrap)
        {
            if (!keepsScrollbar && Height - height > 0.5f && gutter > 0)
                Build(ui, text, MathF.Max(0, width - gutter), wrap);
        }
        else
        {
            UpdateUnwrappedViewport(width, height, gutter, horizontalGutter);
        }
        if (!measureInlineFit)
        {
            PrepareGeometry(ui);
            if (styled is UiInlineTextSource { Paragraph: { } inlineOptions } inline)
                ApplyInlineParagraphOptions(ui, inline, inlineOptions, width, height, wrap);
        }
        if (_lines.Capacity > Math.Max(64, _lines.Count * 4L))
            _lines.Capacity = Math.Max(64, _lines.Count);
        _text = text;
        _key = key;
        _requestedWidth = width;
        _requestedHeight = height;
        _lineHeight = lineHeight;
        _gutter = gutter;
        _horizontalGutter = horizontalGutter;
        _wrap = wrap;
        _valid = retain;
        _frame = frame;
        if (styled is not UiCodeDocument code || !wrap || !retain || !MatchesCodeMeasurement(key, code, width, lineHeight))
            Builds++;
        Version++;
    }

    private void UpdateUnwrappedViewport(float width, float height, float gutter, float horizontalGutter)
    {
        var vertical = false;
        var horizontal = false;
        for (var pass = 0; pass < 3; pass++)
        {
            horizontal |= Width - (width - (vertical ? gutter : 0)) > .5f;
            vertical |= Height - (height - (horizontal ? horizontalGutter : 0)) > .5f;
        }
        EffectiveWidth = MathF.Max(0, width - (vertical ? gutter : 0));
        EffectiveHeight = MathF.Max(0, height - (horizontal ? horizontalGutter : 0));
    }

    private void Build(UiImmediateContext ui, string text, float width, bool wrap)
    {
        ClearNativeParagraph();
        if (_styledSource is not null || DisplayProjection is not null)
            ClearPlainRows();
        if (_styledSource is UiInlineTextSource { ParagraphRanges.Length: > 0, Paragraph: { } options } inline)
        {
            BuildInlineParagraphRows(ui, inline, options, width, wrap);
            return;
        }
        if (_styledSource is UiDisplayStyledTextSource { Paragraphs.Length: > 0 } editor)
        {
            BuildEditorParagraphRows(ui, editor, width, wrap);
            return;
        }
        if (_styledSource is not null)
        {
            BuildStyled(ui, text, width, wrap);
            return;
        }
        ClearStyledTables();
        Width = 0;
        EffectiveWidth = width;
        wrap &= ui.EditorTextWraps;
        if (DisplayProjection is not { } projection)
        {
            BuildPlainRows(ui, text, width, wrap);
            Height = Count * _lineHeight;
            return;
        }
        _lines.Clear();
        var display = projection.Text;
        var keepsCarriageReturns = projection.KeepsCarriageReturns;
        var begin = 0;
        while (true)
        {
            var start = _boundaries[begin];
            var startsHardLine = start == 0 || IsLineBreak(text[start - 1]);
            var displayStart = projection.Display(start, end: startsHardLine);
            var end = begin;
            var whitespace = -1;
            var measured = 0f;
            while (end < _boundaries.Length - 1 && !IsLineBreak(text[_boundaries[end]]))
            {
                var next = end + 1;
                var visualEnd = projection.Display(_boundaries[next]);
                var candidate = ui.MeasureMultilineSpan(display.AsSpan(displayStart, visualEnd - displayStart));
                if (!float.IsFinite(candidate) || candidate < 0)
                    throw new InvalidOperationException("Wrapped text returned invalid advance geometry.");
                if (wrap && candidate > width && end > begin)
                    break;
                measured = candidate;
                _advances[next] = candidate;
                end = next;
                if (visualEnd > displayStart && char.IsWhiteSpace(display[visualEnd - 1]))
                    whitespace = end;
                if (wrap && candidate > width)
                    break;
            }
            if (wrap && end < _boundaries.Length - 1 && !IsLineBreak(text[_boundaries[end]])
                && whitespace > begin && whitespace < end)
            {
                end = whitespace;
                measured = _advances[end];
            }
            var stop = _boundaries[end];
            var displayEnd = projection.Display(stop);
            if (end == begin && displayEnd > displayStart)
                measured = ui.MeasureMultilineSpan(display.AsSpan(displayStart, displayEnd - displayStart));
            _lines.Add(new(start, stop, display[displayStart..displayEnd], measured, _lines.Count * _lineHeight, _lineHeight, displayStart));
            Width = MathF.Max(Width, measured);
            if (end == _boundaries.Length - 1)
                break;
            begin = IsLineBreak(text[_boundaries[end]]) ? end + 1 : end;
        }
        Height = Count * _lineHeight;
        if (Width > width + .5f)
            HasUnwrappedOverflow = true;

        bool IsLineBreak(char character) => character == '\n' || !keepsCarriageReturns && character == '\r';
    }

    internal int FindLine(int index)
    {
        if (_hitAffinityIndex == index && _hitAffinityLine >= 0)
            return _hitAffinityLine;
        for (var line = 0; line < Count; line++)
        {
            var row = _lines[line];
            if (index < row.End || index == row.End
                && (line == Count - 1 || _lines[line + 1].Start > index || _affinityIndex == index))
                return line;
        }
        return Count - 1;
    }

    internal float X(int index, int line)
    {
        var row = _lines[line];
        if (_hitAffinityIndex == index && _hitAffinityLine == line)
            return _hitAffinityX;
        if (_geometry.Count > line && _geometry[line] is { } geometry)
            return row.HorizontalOffset + geometry.Layout.CaretX(GeometryPosition(Math.Clamp(index, row.Start, row.End), geometry,
                end: DisplayProjection is not null)) * geometry.Scale;
        return row.HorizontalOffset + (index <= row.Start ? 0 : AdvanceAt(_boundaries, _advances, Math.Min(index, row.End)));
    }

    private static float AdvanceAt(int[] boundaries, float[] advances, int index)
    {
        var boundary = Array.BinarySearch(boundaries, index);
        if (boundary < 0)
            boundary = ~boundary - 1;
        return advances[Math.Max(0, boundary)];
    }

    internal int Hit(float x, float y, float lineHeight, bool primaryCaret = false)
    {
        var line = LineAtY(y);
        ClearAffinity();
        var index = HitLine(x, line, primaryCaret);
        _affinityIndex = index == _lines[line].End ? index : -1;
        return index;
    }

    private int HitLine(float x, int line, bool primaryCaret = false)
    {
        if (StyledTableRows.TryGetValue(line, out var table))
            return AtomicBoundary(HitStyledTableCell(x, line, table), forward: true);
        if (_geometry.Count > line && _geometry[line] is { } geometry)
            return HitGeometry(x, line, geometry, primaryCaret);
        var row = _lines[line];
        x -= row.HorizontalOffset;
        var first = Array.BinarySearch(_boundaries, row.Start);
        var last = Array.BinarySearch(_boundaries, row.End);
        var previous = 0f;
        for (var boundary = first + 1; boundary <= last; boundary++)
        {
            var next = _advances[boundary];
            if (x < (previous + next) * 0.5f)
                return AtomicBoundary(_boundaries[boundary - 1], forward: true);
            previous = next;
        }
        return row.End;
    }

    internal int MoveVertical(int index, int delta, bool extendSelection = false)
    {
        var from = FindLine(index);
        var target = Math.Clamp((long)from + delta, 0, Count - 1);
        if (_verticalCaret != index)
            _verticalX = null;
        var x = _verticalX ?? X(index, from);
        _verticalX = x;
        // Shift+Down on the last code row has no next row to hit. Include its
        // remaining text without changing the preferred column for moving back.
        var result = extendSelection && delta > 0 && from == Count - 1 && _styledSource is UiCodeDocument
            ? _lines[from].End
            : HitLine(x, (int)target);
        _verticalCaret = result;
        _affinityIndex = result == _lines[(int)target].End ? result : -1;
        return result;
    }

    internal int Home(int index)
    {
        var result = _lines[FindLine(index)].Start;
        ClearAffinity();
        return DisplayProjection is { } projection ? projection.Source(projection.Display(result, end: true)) : result;
    }
    internal (int Start, int End) HardLineRange(int index)
    {
        var first = FindLine(index);
        var last = first;
        while (first > 0 && _lines[first].Start == _lines[first - 1].End)
            first--;
        while (last < Count - 1 && _lines[last + 1].Start == _lines[last].End)
            last++;
        return (_lines[first].Start, _lines[last].End);
    }
    internal int End(int index)
    {
        var result = _lines[FindLine(index)].End;
        ClearAffinity();
        _affinityIndex = result;
        return result;
    }
    internal int Previous(int index)
    {
        ClearAffinity();
        var atomicBoundary = AtomicBoundary(index, forward: false);
        if (atomicBoundary != index)
            return atomicBoundary;
        var position = Array.BinarySearch(_boundaries, index);
        position = Math.Max(0, position >= 0 ? position - 1 : ~position - 1);
        if (_styledSource is { } styled)
        {
            var display = styled.Projection.SourceToDisplay;
            while (position > 0 && display[_boundaries[position]] == display[index])
                position--;
        }
        return AtomicBoundary(_boundaries[position], forward: false);
    }
    internal int Next(int index)
    {
        ClearAffinity();
        var atomicBoundary = AtomicBoundary(index, forward: true);
        if (atomicBoundary != index)
            return atomicBoundary;
        var position = Array.BinarySearch(_boundaries, index);
        position = Math.Min(_boundaries.Length - 1, position >= 0 ? position + 1 : ~position);
        if (_styledSource is { } styled)
        {
            var display = styled.Projection.SourceToDisplay;
            while (position < _boundaries.Length - 1 && display[_boundaries[position]] == display[index])
                position++;
        }
        return AtomicBoundary(_boundaries[position], forward: true);
    }
    internal void ClearAffinity()
    {
        _hitAffinityIndex = _hitAffinityLine = _hitAffinityDisplay = -1;
        _affinityIndex = -1;
        _verticalX = null;
        _verticalCaret = -1;
    }
    internal void Refresh(UiImmediateContext ui, string text, int caretIndex) =>
        Prepare(ui, text, _requestedWidth, _requestedHeight, _lineHeight, _gutter, _wrap, _horizontalGutter,
            _styledSource is UiDisplayStyledTextSource && (_displayFormatter is not null || ReferenceEquals(_styledSource, _plainEditorSource))
                ? null : _styledSource,
            _activeSourceIndex < 0 ? -1 : caretIndex, _preserveStyledBlock, _displayFormatter, shapeEditor: _shapeEditor);
    internal int Snap(int index)
    {
        var position = Array.BinarySearch(_boundaries, index);
        return position >= 0 ? index : _boundaries[Math.Clamp(~position - 1, 0, _boundaries.Length - 1)];
    }
    internal int SnapUp(int index)
    {
        var position = Array.BinarySearch(_boundaries, index);
        return position >= 0 ? index : _boundaries[Math.Clamp(~position, 0, _boundaries.Length - 1)];
    }

    // Used when visiting successive graphemes. Each cursor sees nondecreasing offsets.
    internal int SnapInOrder(int index, ref int boundary, bool forward) => SnapInOrder(_boundaries, index, ref boundary, forward);

    private static int SnapInOrder(int[] boundaries, int index, ref int boundary, bool forward)
    {
        while (boundary + 1 < boundaries.Length && boundaries[boundary + 1] <= index)
            boundary++;
        if (forward && boundary + 1 < boundaries.Length && boundaries[boundary] < index)
            return boundaries[boundary + 1];
        return boundaries[boundary];
    }

    internal UiTextSelection AlignSelection(UiTextSelection selection) => selection.Start <= selection.End
        ? new(SnapCaret(selection.Start, forward: false), SnapCaret(selection.End, forward: true))
        : new(SnapCaret(selection.Start, forward: true), SnapCaret(selection.End, forward: false));
    internal void Clear()
    {
        ClearAlignment();
        ClearNativeParagraph();
        ClearPlainRows();
        ClearPlaceholder();
        _lines.Clear();
        _lines.Capacity = 0;
        _boundaries = [];
        _boundarySource = null;
        _advances = [];
        _geometry.Clear();
        _text = null;
        _styledSource = null;
        _plainEditorSource = null;
        _shapeEditor = false;
        DisplayProjection = null;
        _displayFormatter = null;
        ClearStyledTables();
        _styledRevision = 0;
        _codeMeasurement = null;
        _activeSourceIndex = -1;
        _preserveStyledBlock = false;
        _measureInlineFit = false;
        InlineAutoSize = null;
        Height = 0;
        _key = default;
        _valid = false;
        _frame = -1;
        ClearAffinity();
        _composition?.Clear();
        _composition = null;
        Version++;
    }
}

public sealed partial class UiImmediateContext
{
    internal float MeasureMultilineSpan(ReadOnlySpan<char> text) => MeasureTextWidthSpan(text);
}
