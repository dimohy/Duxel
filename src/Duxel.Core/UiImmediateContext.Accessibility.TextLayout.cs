using System.Globalization;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private UiAccessibilityTextLayout? CaptureInputTextLayout(string id, UiAccessibilityTextInfo? info,
        in UiInputLayout layout, in UiInputEditResult edit)
    {
        if (info is null)
            return null;
        var lineLayout = edit.LineLayout;
        lineLayout?.Prepare(this, edit.Text);
        if (lineLayout?.Geometry is null)
            lineLayout = null;
        if (edit.CompositionLayout is { } composition && edit.CompositionText is { Length: > 0 } preedit)
        {
            composition.Prepare(this, edit.Text, edit.CaretIndex, preedit);
            lineLayout = composition.Layout.Geometry is not null ? composition.Layout : null;
        }
        _accessibility!.CaptureTextViewport(id, layout.Content);
        return CaptureTextLayout(id, info.Content, new(layout.Content.X + edit.AlignmentOffset - edit.ScrollX, layout.Content.Y),
            IntersectRect(CurrentClipRect, layout.EditingBounds), layout.LineHeight,
            composition: edit.CompositionText is { Length: > 0 } text ? new(info.CaretUtf16, text, edit.CompositionWidth) : null,
            singleLine: lineLayout, displayProjection: info.Content.DisplayProjection is null ? edit.DisplayProjection : null);
    }

    private UiAccessibilityTextLayout? CaptureMultilineTextLayout(string id, UiAccessibilityTextInfo? info,
        in UiMultilineInputLayout layout, in UiMultilineEditResult edit, bool reusePositionIndependentGeometry = false)
    {
        if (info is null)
            return null;
        var content = edit.VisualContent ?? layout.ContentBounds;
        _accessibility!.CaptureTextViewport(id, content);
        var lines = edit.CompositionLines ?? edit.VisualLines;
        if (lines is null)
        {
            // Custom composing snapshots must supply the same display map used by their painter.
            if (!string.IsNullOrEmpty(edit.CompositionText))
                return null;
            lines = _accessibility!.GetUnwrappedTextLines(id);
            lines.Prepare(this, info.Content.Text, content.Width, content.Height, layout.LineHeight, 0, wrap: false);
        }
        var clip = IntersectRect(CurrentClipRect, layout.Field);
        if (edit.VisualLines is not null)
            clip = IntersectRect(clip, content);
        return CaptureTextLayout(id, info.Content, new(content.X - edit.ScrollX, content.Y - edit.ScrollY),
            clip, layout.LineHeight, lines,
            edit.CompositionText is { Length: > 0 } text
                ? new(info.Content.DisplayProjection?.Display(edit.CaretIndex) ?? edit.CaretIndex, text, edit.CompositionWidth) : null,
            reusePositionIndependentGeometry: reusePositionIndependentGeometry);
    }

    private UiAccessibilityTextLayout CaptureTextLayout(string id, UiAccessibilityTextContent content, UiVector2 origin,
        UiRect clip, float height, UiVisualTextLines? visual = null, UiAccessibilityTextComposition? composition = null,
        UiSingleLineTextLayout? singleLine = null, bool reusePositionIndependentGeometry = false,
        UiTextDisplayProjection? displayProjection = null)
    {
        var key = LayoutMeasurementKey;
        UiAccessibilityTextVisualKey? visualKey = visual is null ? null : new(visual.EffectiveWidth, visual.Wrap, visual.StyledSource?.Projection);
        var previous = _accessibility!.TryGet(id, out var published) ? published.Node.TextLayout : null;
        if (reusePositionIndependentGeometry)
        {
            var clipped = TakeClippedCodeLayout(id);
            previous ??= clipped;
        }
        if (previous is not null && ReferenceEquals(previous.Content, content) && previous.MeasurementKey == key
            && previous.LineHeight == height
            && previous.VisualKey == visualKey && previous.VisualVersion == (visual?.Version ?? singleLine?.Version ?? 0)
            && previous.Composition == composition && ReferenceEquals(previous.DisplayProjection, displayProjection))
        {
            if (previous.Origin == origin && previous.ClipBounds == clip)
                return previous;
            if (reusePositionIndependentGeometry && previous.WithViewport(origin, clip) is { } moved)
                return moved;
        }
        var text = content.Text;
        var projectedRows = visual is not null && content.DisplayProjection is not null;
        var displayText = displayProjection?.Text ?? text;
        var compositionDisplayStart = composition is { } composing
            ? displayProjection?.Display(composing.StartUtf16) ?? composing.StartUtf16 : 0;
        var compositionMap = new UiCompositionTextMap(compositionDisplayStart, composition?.Text.Length ?? 0);
        var suffix = composition is not null ? displayText[compositionDisplayStart..] : null;
        int Display(int offset, bool end = false) => compositionMap.Display(displayProjection?.Display(offset, end) ?? offset, end);
        int Committed(int offset) => compositionMap.Source(offset);
        float SingleX(int offset, bool end = false) => singleLine is not null ? origin.X
            + (composition is { } preedit && offset == preedit.StartUtf16 && !end
                ? singleLine.Geometry!.TrailingCaretX(Display(offset)) * singleLine.Scale : singleLine.X(Display(offset, end)))
            : composition is not { } c
            || offset < c.StartUtf16 || offset == c.StartUtf16 && end ? origin.X + MeasureTextWidth(displayText, Display(offset, end))
            : InputCompositionSuffixX(origin.X, displayText, compositionDisplayStart, c.Width)
                + MeasureTextWidth(suffix!, (displayProjection?.Display(offset, end) ?? offset) - compositionDisplayStart);
        var characters = new UiRect[content.CharacterCount];
        var carets = new UiRect[content.CharacterCount + 1];
        var lineRanges = new UiAccessibilityTextLine[visual?.Count ?? 1];
        int RowStart(int line) => projectedRows ? visual![line].DisplayStart : visual![line].Start;
        int RowEnd(int line) => projectedRows ? RowStart(line) + visual![line].Text.Length : visual![line].End;
        for (var index = 0; index < lineRanges.Length; index++)
            lineRanges[index] = visual is null ? new(0, content.CharacterCount, content.CharacterCount)
                : new(content.GetCharacterOffset(Committed(RowStart(index))), content.GetCharacterOffset(Committed(RowEnd(index))), index + 1 < visual.Count
                    ? content.GetCharacterOffset(Committed(RowStart(index + 1))) : content.CharacterCount);
        int LineInOrder(int index, ref int line)
        {
            if (visual is not null)
                while (line + 1 < visual.Count && index >= RowStart(line + 1))
                    line++;
            return line;
        }
        float VisualX(int offset, int line) => projectedRows ? visual!.DisplayedCaretX(this, offset, line) : visual!.X(offset, line);
        UiRect Caret(int index, int display, int line)
            => visual is null ? new(SingleX(index), origin.Y, 0, height)
                : new(origin.X + VisualX(display, line), origin.Y + visual.Y(line), 0, visual.LineHeight(line));
        var starts = StringInfo.ParseCombiningCharacters(text);
        var caretLine = 0;
        var elementLine = 0;
        var startBoundary = 0;
        var endBoundary = 0;
        for (var index = 0; index < starts.Length; index++)
        {
            var start = starts[index];
            var end = index + 1 < starts.Length ? starts[index + 1] : text.Length;
            var first = content.GetCharacterOffset(start);
            var last = content.GetCharacterOffset(end);
            var display = Display(start);
            var caret = Caret(start, display, LineInOrder(display, ref caretLine));
            var displayStart = projectedRows ? display : visual?.SnapInOrder(display, ref startBoundary, forward: false) ?? start;
            var displayEnd = projectedRows ? Display(end, true) : visual?.SnapInOrder(Display(end, true), ref endBoundary, forward: true) ?? end;
            var line = LineInOrder(displayStart, ref elementLine);
            var right = text[start] is '\r' or '\n' ? caret.X : visual is null
                ? SingleX(end, true) : origin.X + VisualX(displayEnd, line);
            var box = caret with
            {
                X = MathF.Min(caret.X, right),
                Width = MathF.Abs(right - caret.X)
            };
            if (singleLine is { Geometry: { } geometry })
            {
                var fragments = geometry.SelectionFragments(Display(start), Display(end, true));
                if (fragments.Length > 0)
                {
                    var left = fragments.Min(fragment => fragment.Left);
                    var edge = fragments.Max(fragment => fragment.Left + fragment.Width);
                    box = box with
                    {
                        X = origin.X + left * singleLine.Scale,
                        Width = (edge - left) * singleLine.Scale
                    };
                }
            }
            if (visual?.DisplayProjection is not null)
            {
                var firstInRow = Math.Max(RowStart(line), displayStart);
                var lastInRow = Math.Min(RowEnd(line), displayEnd);
                var fragments = projectedRows ? visual.DisplayedSelectionFragments(firstInRow, lastInRow, line)
                    : visual.SelectionFragments(firstInRow, lastInRow, line);
                if (fragments.Length > 0)
                {
                    var left = fragments.Min(fragment => fragment.Left);
                    var edge = fragments.Max(fragment => fragment.Left + fragment.Width);
                    box = box with { X = origin.X + left, Width = edge - left };
                }
            }
            if (visual?.StyledSource is not null)
                box = CaptureStyledTextElement(visual, line, displayStart, displayEnd, origin, box);
            for (var scalar = first; scalar < last; scalar++)
            {
                characters[scalar] = box;
                carets[scalar] = caret;
            }
        }
        var lastDisplay = Display(text.Length);
        carets[^1] = Caret(text.Length, lastDisplay, LineInOrder(lastDisplay, ref caretLine));
        return new(content, key, origin, clip, height, visual?.Version ?? singleLine?.Version ?? 0, characters, carets, lineRanges)
        {
            Composition = composition,
            VisualKey = visualKey,
            DisplayProjection = displayProjection,
        };
    }

    private UiRect CaptureStyledTextElement(UiVisualTextLines visual, int line, int start, int end,
        UiVector2 origin, UiRect bounds)
    {
        var projection = visual.StyledSource!.Projection;
        var first = projection.SourceToDisplay[start];
        var last = projection.SourceToDisplay[end];
        if (first == last)
            return bounds with
            {
                Width = 0
            };
        var displayed = projection.Text.AsSpan(first, last - first);
        if (displayed.Contains('\r') || displayed.Contains('\n'))
            return bounds with
            {
                Width = 0
            };
        if (visual.StyledTableRows.ContainsKey(line))
        {
            var fragments = visual.SelectionFragments(start, end, line);
            if (fragments.Length == 0)
                return bounds with
                {
                    Width = 0
                };
            var left = fragments.Min(fragment => fragment.Left);
            var right = fragments.Max(fragment => fragment.Left + fragment.Width);
            bounds = bounds with
            {
                X = origin.X + left,
                Width = right - left
            };
        }
        var style = projection.StyleAt(first);
        using var typography = BeginStyledTypography(style);
        var height = typography.LineHeight;
        if (IsStyledImage(displayed, style))
        {
            if (visual.TryComposedObjectBounds(start, line, out var objectBounds))
                return objectBounds with
                {
                    X = origin.X + objectBounds.X,
                    Y = origin.Y + objectBounds.Y
                };
            height = StyledImageSize(projection.Images[style.ImageIndex - 1], visual.EffectiveWidth).Y;
        }
        else if (IsStyledTask(displayed, style))
            height = bounds.Width;
        return bounds with
        {
            Y = origin.Y + visual.Y(line) + (visual.LineHeight(line) - height) / 2,
            Height = height
        };
    }
}
