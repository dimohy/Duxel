namespace Duxel.Core;

internal enum UiTouchTextPhase { Idle, Pending, Pan, Word, Cursor, Anchor, Extent }

internal struct UiTouchTextSelection
{
    internal string? Owner;
    internal string? Text;
    internal UiTouchTextPhase Phase;
    internal bool Shown;
    internal double Deadline, TapTime;
    internal UiVector2 Press, Last, DragOffset, TapPoint;
    internal int PressCaret, WordStart, WordEnd;
    internal UiRect FirstHit, SecondHit;
    internal UiVector2 FirstAnchor, SecondAnchor;
    internal bool ToolbarRequested;
    internal UiTouchTextToolbar? Toolbar;
}

public sealed partial class UiImmediateContext
{
    private const float DirectContactSlop = 8;
    private const double DirectContactLongPress = .5;

    private bool BeginTouchTextPress(string id, bool available, string text, int caret, UiTextSelection selection)
    {
        ref var touch = ref _state.TouchTextSelection;
        if (!IsTouchContact || !available)
        {
            ClearTouchTextSelection(id);
            return false;
        }
        var sameText = touch.Owner == id && ReferenceEquals(touch.Text, text);
        if (sameText && touch.Shown)
        {
            var first = ContainsTouchTarget(touch.FirstHit, _mousePosition);
            var second = ContainsTouchTarget(touch.SecondHit, _mousePosition);
            if (first && second)
            {
                first = DistanceSquared(touch.FirstAnchor, _mousePosition) <= DistanceSquared(touch.SecondAnchor, _mousePosition);
                second = !first;
            }
            if (first || second)
            {
                touch.Press = _mousePosition;
                touch.Phase = selection.HasSelection
                    ? first ? UiTouchTextPhase.Anchor : UiTouchTextPhase.Extent
                    : UiTouchTextPhase.Cursor;
                var anchor = first ? touch.FirstAnchor : touch.SecondAnchor;
                touch.DragOffset = new(anchor.X - _mousePosition.X, anchor.Y - _mousePosition.Y);
                _state.BeginTextDrag(id);
                return true;
            }
        }

        touch = new()
        {
            Owner = id,
            Text = text,
            Phase = UiTouchTextPhase.Pending,
            Press = _mousePosition,
            Last = _mousePosition,
            PressCaret = caret,
            Deadline = _state.InputTimeSeconds + DirectContactLongPress,
            TapTime = sameText ? touch.TapTime : double.NegativeInfinity,
            TapPoint = touch.TapPoint,
        };
        return true;
    }

    private bool UpdateTouchTextPress(string id, bool available, string text, bool editable,
        ref int caret, ref UiTextSelection selection, out UiVector2 pan, UiTextEditBuffer? secureEditor = null)
    {
        pan = default;
        ref var touch = ref _state.TouchTextSelection;
        if (touch.Owner != id)
            return false;
        if (!available || !IsHostWindowActive || !ReferenceEquals(touch.Text, text)
            || touch.Phase != UiTouchTextPhase.Idle && !_leftMouseDown && (!_leftMouseReleased || !IsTouchContact))
        {
            ClearTouchTextSelection(id);
            return false;
        }

        if (touch.Phase == UiTouchTextPhase.Pending)
        {
            var doubleTap = _leftMousePressed && _state.InputTimeSeconds - touch.TapTime <= .3
                && DistanceSquared(touch.TapPoint, touch.Press) <= DirectContactSlop * DirectContactSlop;
            if (DistanceSquared(touch.Press, _mousePosition) > DirectContactSlop * DirectContactSlop)
                touch.Phase = UiTouchTextPhase.Pan;
            else if ((doubleTap || _state.InputTimeSeconds >= touch.Deadline) && (editable || text.Length != 0))
            {
                caret = Math.Min(touch.PressCaret, text.Length);
                SelectWordAt(secureEditor?.VisualText(text, this) ?? text, ref caret, ref selection);
                touch.Shown = selection.HasSelection;
                touch.ToolbarRequested = !_leftMouseDown || !selection.HasSelection;
                touch.Toolbar = null;
                touch.TapTime = double.NegativeInfinity;
                if (_leftMouseDown && selection.HasSelection)
                {
                    touch.Phase = UiTouchTextPhase.Word;
                    (touch.WordStart, touch.WordEnd) = GetSelectionRange(selection);
                    _state.BeginTextDrag(id);
                }
                else
                    touch.Phase = UiTouchTextPhase.Idle;
                return true;
            }
            else if (!_leftMouseDown)
            {
                caret = Math.Min(touch.PressCaret, text.Length);
                selection = new(caret, caret);
                touch.TapTime = _state.InputTimeSeconds;
                touch.TapPoint = touch.Press;
                touch.Shown = text.Length != 0 && editable;
                touch.Phase = UiTouchTextPhase.Idle;
                return true;
            }
            else if (editable || text.Length != 0)
                RequestFrameAt(_state.TimeSeconds + Math.Max(0, touch.Deadline - _state.InputTimeSeconds));
        }

        if (touch.Phase == UiTouchTextPhase.Pan && _leftMouseDown)
        {
            pan = new(touch.Last.X - _mousePosition.X, touch.Last.Y - _mousePosition.Y);
            touch.Last = _mousePosition;
        }
        if (!_leftMouseDown)
        {
            if (touch.Phase is UiTouchTextPhase.Word or UiTouchTextPhase.Anchor or UiTouchTextPhase.Extent)
                touch.ToolbarRequested = selection.HasSelection;
            else if (touch.Phase == UiTouchTextPhase.Cursor)
            {
                touch.ToolbarRequested = !touch.ToolbarRequested
                    && DistanceSquared(touch.Press, _mousePosition) <= DirectContactSlop * DirectContactSlop;
                if (!touch.ToolbarRequested)
                    touch.Toolbar = null;
            }
            touch.Phase = UiTouchTextPhase.Idle;
        }
        return false;
    }

    private bool IsTouchTextDrag(string id) => _state.TouchTextSelection.Owner == id
        && _state.TouchTextSelection.Phase >= UiTouchTextPhase.Word;

    private bool KeepTouchTextViewport(string id) => _state.TouchTextSelection.Owner == id
        && _state.TouchTextSelection.Phase is UiTouchTextPhase.Pending or UiTouchTextPhase.Pan;

    private UiVector2 TextDragPoint(string id)
    {
        ref var touch = ref _state.TouchTextSelection;
        return IsTouchTextDrag(id) ? new(_mousePosition.X + touch.DragOffset.X, _mousePosition.Y + touch.DragOffset.Y) : _mousePosition;
    }

    private void MoveTouchTextSelection(string id, string text, int hit, ref int caret, ref UiTextSelection selection,
        UiTextEditBuffer? secureEditor = null)
    {
        if (!IsTouchTextDrag(id))
        {
            caret = hit;
            selection = selection with { End = hit };
            return;
        }

        ref var touch = ref _state.TouchTextSelection;
        switch (touch.Phase)
        {
            case UiTouchTextPhase.Cursor:
                selection = new(hit, hit);
                break;
            case UiTouchTextPhase.Anchor:
                if (hit != selection.End)
                    selection = selection with { Start = hit };
                break;
            case UiTouchTextPhase.Extent:
                if (hit != selection.Start)
                    selection = selection with { End = hit };
                break;
            case UiTouchTextPhase.Word:
                if (hit < touch.WordStart || hit > touch.WordEnd)
                {
                    UiTextSelection word = default;
                    SelectWordAt(secureEditor?.VisualText(text, this) ?? text, ref hit, ref word);
                    var (first, last) = GetSelectionRange(word);
                    selection = first < touch.WordStart ? new(touch.WordEnd, first) : new(touch.WordStart, last);
                }
                else
                    selection = new(touch.WordStart, touch.WordEnd);
                break;
        }
        caret = selection.End;
    }

    private bool ShowsTouchTextHandles(string id) => _state.TouchTextSelection.Owner == id && _state.TouchTextSelection.Shown;

    private void ClearTouchTextSelection(string id)
    {
        if (_state.TouchTextSelection.Owner != id)
            return;
        _state.TouchTextSelection = default;
        _state.ReleaseTextDrag(id);
    }

    private void PaintTouchTextHandles(string id, UiVector2 first, UiVector2? second, UiRect field,
        UiRect textClip, UiColor color, bool rightToLeft, bool reversed)
    {
        ref var touch = ref _state.TouchTextSelection;
        var clip = IntersectRect(CurrentClipRect, field);
        var firstSide = second.HasValue ? (rightToLeft ^ reversed ? 1 : -1) : 0;
        (touch.FirstHit, touch.FirstAnchor) = PaintGrip(first, firstSide);
        touch.SecondHit = default;
        if (second is { } last)
            (touch.SecondHit, touch.SecondAnchor) = PaintGrip(last, -firstSide);

        (UiRect, UiVector2) PaintGrip(UiVector2 tip, int side)
        {
            // Tips lie at line bottoms. Keep an offscreen endpoint from leaving a detached grip.
            if (tip.X < textClip.X - .5f || tip.X > textClip.X + textClip.Width + .5f
                || tip.Y <= textClip.Y || tip.Y > textClip.Y + textClip.Height + .5f)
                return default;
            const float radius = 5;
            var center = new UiVector2(tip.X + side * 4, tip.Y + radius);
            _builder.AddCircleFilled(center, radius, color, _whiteTexture, clip, 16);
            _builder.AddTriangleFilled(tip, new(center.X - radius * .72f, center.Y),
                new(center.X + radius * .72f, center.Y), color, _whiteTexture, clip);
            // The finger moves the line insertion point, not the decorative center of the grip.
            var anchor = new UiVector2(tip.X, tip.Y - 2);
            return (IntersectRect(clip, new(center.X - 12, tip.Y - 3, 24, 22)), anchor);
        }
    }

    private static bool ContainsTouchTarget(UiRect box, UiVector2 p) => box.Width > 0 && box.Height > 0
        && p.X >= box.X && p.X < box.X + box.Width && p.Y >= box.Y && p.Y < box.Y + box.Height;

    private static float DistanceSquared(UiVector2 a, UiVector2 b)
    {
        var x = a.X - b.X;
        var y = a.Y - b.Y;
        return x * x + y * y;
    }
}
