using System.Numerics;

namespace Duxel.Core;

internal readonly record struct UiTouchTextMagnifierStyle(UiColor Surface, UiColor Outline);

public sealed partial class UiImmediateContext
{
    private readonly record struct TouchTextMagnifierGeometry(
        UiRect SampleClip, UiRect Lens, Matrix3x2 Magnification, UiRect Viewport, UiTouchTextMagnifierStyle Style);

    private bool ShowsTouchTextMagnifier(string id, int textLength, string? composition, UiTouchTextMagnifierStyle? style)
        => IsPresentationPass && style.HasValue && textLength != 0 && string.IsNullOrEmpty(composition)
            && _leftMouseDown && IsHostWindowActive && IsTouchTextDrag(id);

    private TouchTextMagnifierGeometry? ArrangeTouchTextMagnifier(string id, UiRect line, UiRect visible,
        UiTouchTextMagnifierStyle style)
    {
        const float zoom = 1.65f;
        var viewport = new UiRect(0, 0, _displaySize.X, _displaySize.Y);
        var width = MathF.Min(112, viewport.Width - 8);
        var height = MathF.Min(48, viewport.Height - 8);
        if (width <= 8 || height <= 8 || visible.Width <= 0 || visible.Height <= 0 || line.Height <= 0
            || line.Y + line.Height <= visible.Y || line.Y >= visible.Y + visible.Height)
            return null;

        var drag = TextDragPoint(id);
        var lineX = Math.Clamp(drag.X, line.X, line.X + line.Width);
        if (MathF.Abs(drag.X - lineX) > width / 2)
            return null;
        var center = new UiVector2(Math.Clamp(lineX, visible.X, visible.X + visible.Width),
            Math.Clamp(line.Y + line.Height / 2, visible.Y, visible.Y + visible.Height));
        var sample = new UiRect(center.X - width / zoom / 2, center.Y - height / zoom / 2, width / zoom, height / zoom);
        var clip = IntersectRect(sample, visible);
        if (clip.Width <= 0 || clip.Height <= 0)
            return null;

        var screenCenter = WidgetScreenPoint(center);
        var finger = WidgetScreenPoint(_mousePosition);
        var anchor = new UiRect(screenCenter.X, MathF.Min(screenCenter.Y, finger.Y), 1, MathF.Abs(screenCenter.Y - finger.Y));
        var lens = UiPopupPlacement.Arrange(anchor, new(width, height), viewport,
            new()
            {
                Position = UiPopupPosition.Above,
                Gap = 16,
                TetherMode = UiPopupTetherMode.DisabledAllAxes,
                OverflowBoundaryPadding = new(4)
            }).Bounds;
        var matrix = Matrix3x2.CreateTranslation(-center.X, -center.Y) * Matrix3x2.CreateScale(zoom)
            * Matrix3x2.CreateTranslation(lens.X + lens.Width / 2, lens.Y + lens.Height / 2);
        return new(clip, lens, matrix, viewport, style);
    }

    // The lens reuses the current text geometry and paints into a temporary command buffer.
    // It has no widget, input region, or accessibility node of its own.
    private UiDrawListBuilder BeginTouchMagnifierSample(TouchTextMagnifierGeometry geometry)
    {
        var capture = BeginInputSlotCapture();
        capture.SetLayerScene3D(null);
        capture._SetClipRect(geometry.SampleClip);
        _builder = capture;
        return capture;
    }

    private void EndTouchMagnifierSample(UiDrawListBuilder capture, UiDrawListBuilder parent,
        TouchTextMagnifierGeometry geometry, bool completed)
    {
        _builder = parent;
        var consumed = false;
        try
        {
            if (!completed)
                return;
            PushPopup();
            PushClipRect(geometry.Viewport, false);
            try
            {
                var bounds = geometry.Lens;
                var radius = bounds.Height / 2;
                var inner = AddDesignedFrame(bounds, geometry.Style.Surface, geometry.Style.Outline, radius, 1);
                using var mask = _builder.RoundedClip(inner, radius - 1);
                _builder.AppendTransformedWidget(capture, geometry.Magnification, _displaySize, inner);
                consumed = true;
            }
            finally
            {
                PopClipRect();
                PopPopup();
            }
        }
        finally { EndInputSlotCapture(capture, consumed); }
    }

    private void PaintSingleLineTouchMagnifier(string id, string text, UiVector2 origin, float lineHeight,
        UiRect visible, UiSingleLineTextLayout? layout, UiTextSelection selection, int caret,
        in UiInputTextPaint paint, UiColor? selectedForeground, PlatformTextSelectionFragment[]? fragments, float scale)
    {
        if (paint.TouchMagnifier is not { } style)
            return;
        var width = layout?.Width ?? MeasureTextWidth(text, text.Length);
        if (ArrangeTouchTextMagnifier(id, new(origin.X, origin.Y, width, lineHeight), visible, style) is not { } lens)
            return;

        var parent = _builder;
        var capture = BeginTouchMagnifierSample(lens);
        var completed = false;
        try
        {
            var clip = lens.SampleClip;
            if (selection.HasSelection)
            {
                var (start, end) = GetSelectionRange(selection);
                if (fragments is not null)
                {
                    foreach (var fragment in fragments)
                        _builder.AddRectFilled(new(origin.X + fragment.Left * scale, origin.Y, fragment.Width * scale, lineHeight),
                            paint.Selection, _whiteTexture, clip);
                }
                else
                {
                    var x = MeasureTextWidth(text, start);
                    var w = MeasureTextWidth(text, end) - x;
                    _builder.AddRectFilled(new(origin.X + x, origin.Y, w, lineHeight), paint.Selection, _whiteTexture, clip);
                }
            }
            if (selectedForeground is { } selectedColor)
                PaintSelectedInputRun(text, origin, paint.Text, selectedColor, clip, paint.Typography, fragments, scale);
            else
                PaintInputRun(text, origin, paint.Text, clip, paint.Typography);
            if (!selection.HasSelection)
            {
                var x = origin.X + (layout?.X(caret) ?? MeasureTextWidth(text, caret));
                PaintInputCaret(new(x, origin.Y + 1, 1, MathF.Max(1, lineHeight - 2)), paint.Caret, clip);
            }
            completed = true;
        }
        finally { EndTouchMagnifierSample(capture, parent, lens, completed); }
    }

    private void PaintMultilineTouchMagnifier(string id, string text, UiVector2 origin, UiRect visible,
        UiVisualTextLines? lines, in UiMultilineInputLayout layout, UiTextSelection selection, int caret,
        in UiInputTextPaint paint, UiColor? selectedForeground)
    {
        if (paint.TouchMagnifier is not { } style)
            return;
        var offset = _state.TouchTextSelection.Phase == UiTouchTextPhase.Anchor ? selection.Start : caret;
        UiRect row;
        float caretX;
        if (lines is not null)
        {
            var index = lines.FindLine(offset);
            row = new(origin.X, origin.Y + lines.Y(index), lines[index].Width, lines.LineHeight(index));
            caretX = row.X + lines.X(offset, index);
        }
        else
        {
            var start = GetLineStartIndex(text, offset);
            var end = GetLineEndIndex(text, offset);
            var (x, y) = GetCaretPositionMultiline(text, offset, origin.X, origin.Y, layout.LineHeight);
            row = new(origin.X, y, MeasureTextWidthSpan(text.AsSpan(start, end - start)), layout.LineHeight);
            caretX = x;
        }
        if (ArrangeTouchTextMagnifier(id, row, visible, style) is not { } lens)
            return;

        var parent = _builder;
        var capture = BeginTouchMagnifierSample(lens);
        var completed = false;
        try
        {
            var clip = lens.SampleClip;
            if (lines is not null)
            {
                if (selection.HasSelection)
                    PaintVisualSelection(lines, text, selection, origin, layout.LineHeight, clip, paint.Selection);
                PaintVisualLines(lines, origin, layout.LineHeight, paint.Text, clip, paint.Typography, selection, selectedForeground);
            }
            else
            {
                if (selection.HasSelection)
                    DrawSelectionMultiline(text, selection, origin.X, origin.Y, layout.LineHeight, clip, paint.Selection);
                PaintMultilineRun(text, origin, paint.Text, clip, layout, paint.Typography, selection, selectedForeground);
            }
            if (!selection.HasSelection)
                PaintInputCaret(new(caretX, row.Y + 2, 1, MathF.Max(1, row.Height - 4)), paint.Caret, clip);
            completed = true;
        }
        finally { EndTouchMagnifierSample(capture, parent, lens, completed); }
    }
}
