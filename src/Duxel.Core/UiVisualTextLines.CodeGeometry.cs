namespace Duxel.Core;

internal sealed partial class UiVisualTextLines
{
    /// <summary>The immutable parts of a code or unstyled layout that place accessible characters. It holds no UI context.</summary>
    internal sealed class CapturedGeometry(UiVisualTextLine[] lines, LineGeometry?[] geometry, int[] boundaries, float[] advances,
        UiStyledTextProjection? code, float textHeight, float scriptHeight, (int Index, int Line, float X) affinity)
    {
        internal int LineCount => lines.Length;

        internal UiAccessibilityTextGeometry Build(UiAccessibilityTextContent content, UiCompositionTextMap map, UiVector2 origin)
        {
            var text = content.Text;
            var characters = new UiRect[content.CharacterCount];
            var carets = new UiRect[content.CharacterCount + 1];
            var ranges = new UiAccessibilityTextLine[lines.Length];
            for (var line = 0; line < ranges.Length; line++)
                ranges[line] = new(content.GetCharacterOffset(map.Source(lines[line].Start)), content.GetCharacterOffset(map.Source(lines[line].End)),
                    line + 1 < lines.Length ? content.GetCharacterOffset(map.Source(lines[line + 1].Start)) : content.CharacterCount);
            var starts = map.Length == 0 && map.ReplacedLength == 0 ? boundaries.AsSpan(0, boundaries.Length - 1)
                : UiTextDisplayProjection.SourceElementStarts(text, false);
            var caretLine = 0;
            var elementLine = 0;
            var startBoundary = 0;
            var endBoundary = 0;
            var style = 0;
            for (var index = 0; index < starts.Length; index++)
            {
                var start = starts[index];
                var end = index + 1 < starts.Length ? starts[index + 1] : text.Length;
                var first = content.GetCharacterOffset(start);
                var last = content.GetCharacterOffset(end);
                var display = map.Display(start);
                var caret = Caret(display, LineInOrder(display, ref caretLine));
                if (map.ReplacedLength > 0 && start >= map.Start && start < map.SourceEnd && end <= map.SourceEnd)
                {
                    characters.AsSpan(first, last - first).Fill(caret);
                    carets.AsSpan(first, last - first).Fill(caret);
                    continue;
                }
                var displayStart = UiVisualTextLines.SnapInOrder(boundaries, display, ref startBoundary, forward: false);
                var displayEnd = UiVisualTextLines.SnapInOrder(boundaries, Math.Max(display, map.Display(end, true)), ref endBoundary, forward: true);
                var line = LineInOrder(displayStart, ref elementLine);
                var right = text[start] is '\n' or '\r' || code is null && map.Display(end, true) <= display ? caret.X : origin.X + X(displayEnd, line);
                var box = caret with { X = MathF.Min(caret.X, right), Width = MathF.Abs(right - caret.X) };
                // Unstyled characters fill the height of their row.
                if (code is { } projection)
                {
                    if (projection.Text.AsSpan(displayStart, displayEnd - displayStart).IndexOfAny('\r', '\n') >= 0 || displayStart == displayEnd)
                        box = box with { Width = 0 };
                    else
                    {
                        while (projection.Runs[style].Start + projection.Runs[style].Length <= displayStart)
                            style++;
                        var height = projection.Runs[style].Style.CodeScript ? scriptHeight : textHeight;
                        box = box with { Y = origin.Y + lines[line].Y + (lines[line].Height - height) / 2, Height = height };
                    }
                }
                characters.AsSpan(first, last - first).Fill(box);
                carets.AsSpan(first, last - first).Fill(caret);
            }
            var lastDisplay = map.Display(text.Length);
            carets[^1] = Caret(lastDisplay, LineInOrder(lastDisplay, ref caretLine));
            return new(characters, carets, ranges);

            UiRect Caret(int display, int line) => new(origin.X + X(display, line), origin.Y + lines[line].Y, 0, lines[line].Height);
        }

        private int LineInOrder(int index, ref int line)
        {
            while (line + 1 < lines.Length && index >= lines[line + 1].Start)
                line++;
            return line;
        }

        private float X(int index, int line)
        {
            if (affinity.Index == index && affinity.Line == line)
                return affinity.X;
            var row = lines[line];
            if (geometry[line] is { } shaped)
                return row.HorizontalOffset + shaped.Layout.CaretX(Math.Clamp(index, row.Start, row.End) - shaped.DisplayStart) * shaped.Scale;
            return row.HorizontalOffset + (index <= row.Start ? 0 : AdvanceAt(boundaries, advances, Math.Min(index, row.End)));
        }
    }

    internal CapturedGeometry? CaptureGeometry(UiImmediateContext ui)
    {
        if (_styledSource is null && DisplayProjection is null)
            return _geometry.Count != _lines.Count ? null : new([.. _lines], [.. _geometry], _boundaries, _advances, null, 0, 0,
                (_hitAffinityIndex, _hitAffinityLine, _hitAffinityX));
        if (_styledSource is not UiCodeDocument { Projection: var projection } || DisplayProjection is not null || _nativeParagraph is null
            || _geometry.Count != _lines.Count || projection.Text.Length != projection.SourceToDisplay.Length - 1)
            return null;
        var geometry = new LineGeometry?[_geometry.Count];
        for (var line = 0; line < geometry.Length; line++)
        {
            if (_geometry[line] is not { } row)
                return null;
            geometry[line] = row;
        }
        return new([.. _lines], geometry, _boundaries, _advances, projection, Height(script: false), Height(script: true),
            (_hitAffinityIndex, _hitAffinityLine, _hitAffinityX));

        float Height(bool script)
        {
            using var typography = ui.BeginStyledTypography(new(CodeToken: UiCodeToken.Plain, CodeScript: script));
            return typography.LineHeight;
        }
    }
}
