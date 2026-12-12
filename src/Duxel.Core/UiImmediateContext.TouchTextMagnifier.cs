using System.Numerics;

namespace Duxel.Core;

internal readonly record struct UiTouchTextMagnifierStyle(UiColor Surface, UiColor Outline, UiBoxShadowOptions Shadow, bool ReducedMotion);

internal struct UiTouchTextMagnifierMotion
{
    private static readonly UiSpringCurve Curve = new(1, 1500);
    private double _position, _velocity, _time;
    private float _target;
    private bool _visible;

    internal float Move(UiImmediateContext ui, float target, bool snap)
    {
        var now = ui.GetTime();
        if (!_visible || snap || now < _time)
        {
            _visible = true;
            _position = target;
            _velocity = 0;
        }
        else if (_position != _target || _velocity != 0)
        {
            var sample = Curve.Sample(_position - _target, _velocity, now - _time);
            _position = _target + sample.Position;
            _velocity = sample.Velocity;
        }
        _target = target;
        _time = now;
        if (Math.Abs(_position - target) < .1 && Math.Abs(_velocity) < 1)
        {
            _velocity = 0;
            return (float)(_position = target);
        }
        ui.RequestFrameAt(now + 1d / 60);
        return (float)_position;
    }
}

public sealed partial class UiImmediateContext
{
    private readonly record struct TouchTextMagnifierGeometry(
        UiRect SampleClip, UiRect Lens, Matrix3x2 Magnification, UiRect Viewport, UiTouchTextMagnifierStyle Style);

    private bool ShowsTouchTextMagnifier(string id, int textLength, string? composition, UiTouchTextMagnifierStyle? style)
    {
        var show = style.HasValue && textLength != 0 && string.IsNullOrEmpty(composition)
            && _leftMouseDown && IsHostWindowActive && IsTouchTextDrag(id);
        if (IsPresentationPass && !show && _state.TouchTextSelection.Owner == id)
            _state.TouchTextSelection.Magnifier = default;
        return IsPresentationPass && show;
    }

    private TouchTextMagnifierGeometry? ArrangeTouchTextMagnifier(string id, UiRect line, UiRect visible,
        UiTouchTextMagnifierStyle style)
    {
        // Defaults of the platform text magnifier on the Android 16 reference image.
        const float zoom = 1.25f;
        const float verticalOffset = 42;
        var viewport = new UiRect(0, 0, _displaySize.X, _displaySize.Y);
        var width = MathF.Min(100, viewport.Width);
        var height = MathF.Min(48, viewport.Height);
        ref var motion = ref _state.TouchTextSelection.Magnifier;
        if (width <= 8 || height <= 8 || visible.Width <= 0 || visible.Height <= 0 || line.Height <= 0
            || line.Y + line.Height <= visible.Y || line.Y >= visible.Y + visible.Height)
        {
            motion = default;
            return null;
        }

        var drag = TextDragPoint(id);
        var lineX = Math.Clamp(drag.X, line.X, line.X + line.Width);
        if (MathF.Abs(drag.X - lineX) > width / 2)
        {
            motion = default;
            return null;
        }
        var targetY = Math.Clamp(line.Y + line.Height / 2, visible.Y, visible.Y + visible.Height);
        var center = new UiVector2(Math.Clamp(lineX, visible.X, visible.X + visible.Width),
            Math.Clamp(motion.Move(this, targetY, style.ReducedMotion || HostPrefersReducedMotion),
                visible.Y, visible.Y + visible.Height));
        var sample = new UiRect(center.X - width / zoom / 2, center.Y - height / zoom / 2, width / zoom, height / zoom);
        var clip = IntersectRect(sample, visible);
        if (clip.Width <= 0 || clip.Height <= 0)
            return null;

        var screenCenter = WidgetScreenPoint(center);
        var lens = new UiRect(Math.Clamp(screenCenter.X - width / 2, 0, viewport.Width - width),
            Math.Clamp(screenCenter.Y - verticalOffset - height / 2, 0, viewport.Height - height), width, height);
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
                var style = geometry.Style;
                PaintSoftBoxShadow(style.Shadow, bounds, radius, corners: null);
                var stroke = (style.Outline.Rgba >> 24) != 0 ? 1 : 0;
                var inner = AddDesignedFrame(bounds, style.Surface, style.Outline, radius, stroke);
                using var mask = _builder.RoundedClip(inner, radius - stroke);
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
                PaintEditableRun(text, origin, paint.Text, clip, paint.Typography);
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
