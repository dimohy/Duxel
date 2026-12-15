namespace Duxel.Core;

/// <summary>Semantic touch feedback that the application can send to its haptic device.</summary>
public enum UiHapticFeedbackKind
{
    LongPress,
    TextHandleMove
}

internal enum UiTouchTextPhase { Idle, Pending, Pan, Word, Cursor, Anchor, Extent }

internal struct UiTouchTextSelection
{
    internal string? Owner;
    internal string? Text;
    internal UiTouchTextPhase Phase;
    internal bool Shown;
    internal double Deadline, TapTime;
    internal UiVector2 Press, DragOffset, TapPoint;
    internal UiTouchTextPan Pan;
    internal int PressCaret, WordStart, WordEnd;
    internal bool PressOnText;
    internal UiRect FirstHit, SecondHit;
    internal UiVector2 FirstAnchor, SecondAnchor;
    internal int HandleTier;
    internal bool ToolbarRequested;
    internal bool MaySuggestSelection;
    internal UiTouchTextToolbar? Toolbar;
    internal UiTouchTextMagnifierMotion Magnifier;
}

public sealed partial class UiImmediateContext
{
    internal const float DirectContactSlop = 8;
    private const double DirectContactLongPress = .5;
    private const float TextHandleSize = 25;
    private static readonly UiVector2[] TextHandleOutline = CreateTextHandleOutline();

    private static UiVector2[] CreateTextHandleOutline()
    {
        // A circle with one quadrant squared off gives the selection handle its anchor.
        var outline = new UiVector2[29];
        for (var i = 1; i < outline.Length; i++)
        {
            var angle = -MathF.PI / 2 + (i - 1) * (3 * MathF.PI / 2 / (outline.Length - 2));
            var (sin, cos) = MathF.SinCos(angle);
            outline[i] = new(1 + cos, 1 + sin);
        }
        return outline;
    }

    private bool BeginTouchTextPress(string id, bool available, string text, int caret, bool onText)
    {
        ref var touch = ref _state.TouchTextSelection;
        if (!IsTouchContact || !available)
        {
            ClearTouchTextSelection(id);
            return false;
        }
        var sameText = touch.Owner == id && ReferenceEquals(touch.Text, text);
        touch = new()
        {
            Owner = id,
            Text = text,
            Phase = UiTouchTextPhase.Pending,
            Press = _mousePosition,
            Pan = new(_mousePosition, _state.InputTimeSeconds),
            PressCaret = caret,
            PressOnText = onText,
            Deadline = _state.InputTimeSeconds + DirectContactLongPress,
            TapTime = sameText ? touch.TapTime : double.NegativeInfinity,
            TapPoint = touch.TapPoint,
        };
        return true;
    }

    private bool PointerTargetsFocusedTouchHandle()
    {
        ref var touch = ref _state.TouchTextSelection;
        var point = WidgetScreenPoint(_mousePosition);
        return IsTouchContact && IsHostWindowActive && touch.Owner is { } owner && owner == _state.ActiveId
            && owner == _state.FocusedId && touch.Shown && touch.Phase == UiTouchTextPhase.Idle
            && (ContainsTouchTarget(touch.FirstHit, point) || ContainsTouchTarget(touch.SecondHit, point))
            && _blockingKeyboardTier <= touch.HandleTier && !IsMouseOverHigherTierPopup(touch.HandleTier);
    }

    private bool TouchTextHandleOwnsPointer(string id, string text)
    {
        ref var touch = ref _state.TouchTextSelection;
        return touch.Owner == id && ReferenceEquals(touch.Text, text)
            && (touch.Phase is UiTouchTextPhase.Cursor or UiTouchTextPhase.Anchor or UiTouchTextPhase.Extent
                || _leftMousePressed && PointerTargetsFocusedTouchHandle());
    }

    private bool BeginTouchTextHandleDrag(string id, UiTextSelection selection)
    {
        ref var touch = ref _state.TouchTextSelection;
        var point = WidgetScreenPoint(_mousePosition);
        var first = ContainsTouchTarget(touch.FirstHit, point);
        var second = ContainsTouchTarget(touch.SecondHit, point);
        if (!first && !second)
            return false;
        if (first && second)
            first = DistanceSquared(WidgetScreenPoint(touch.FirstAnchor), point)
                <= DistanceSquared(WidgetScreenPoint(touch.SecondAnchor), point);
        touch.Press = _mousePosition;
        touch.Phase = selection.HasSelection
            ? first ? UiTouchTextPhase.Anchor : UiTouchTextPhase.Extent
            : UiTouchTextPhase.Cursor;
        var anchor = first ? touch.FirstAnchor : touch.SecondAnchor;
        touch.DragOffset = new(anchor.X - _mousePosition.X, anchor.Y - _mousePosition.Y);
        _state.BeginTextDrag(id);
        return true;
    }

    private bool UpdateTouchTextPress(string id, bool available, string text, bool editable,
        ref int caret, ref UiTextSelection selection, out UiVector2 pan, out bool suggestSelection, UiTextEditBuffer? secureEditor = null)
    {
        pan = default;
        suggestSelection = false;
        ref var touch = ref _state.TouchTextSelection;
        if (touch.Owner != id)
            return false;
        if (!available || !IsHostWindowActive || !ReferenceEquals(touch.Text, text)
            || touch.Phase != UiTouchTextPhase.Idle && !_leftMouseDown && (!_leftMouseReleased || !IsTouchContact))
        {
            ClearTouchTextSelection(id);
            return false;
        }

        if (touch.Pan.IsCoasting)
        {
            if (_leftMousePressed || _rightMousePressed || _keyEvents.Count != 0 || HostPrefersReducedMotion)
                touch.Pan = default;
            else
                pan = touch.Pan.Advance(this);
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
                if (touch.PressOnText)
                    SelectInputWordAt(text, ref caret, ref selection, secureEditor);
                else
                    selection = new(caret, caret);
                if (!touch.PressOnText || selection.HasSelection)
                    _state.HapticFeedback?.Invoke(UiHapticFeedbackKind.LongPress);
                touch.Shown = selection.HasSelection || editable && text.Length != 0;
                touch.ToolbarRequested = !_leftMouseDown || !selection.HasSelection;
                touch.Toolbar = null;
                touch.TapTime = double.NegativeInfinity;
                if (_leftMouseDown && selection.HasSelection)
                {
                    touch.Phase = UiTouchTextPhase.Word;
                    touch.MaySuggestSelection = true;
                    (touch.WordStart, touch.WordEnd) = GetSelectionRange(selection);
                    _state.BeginTextDrag(id);
                }
                else
                {
                    touch.Phase = UiTouchTextPhase.Idle;
                    suggestSelection = selection.HasSelection;
                }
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

        if (touch.Phase == UiTouchTextPhase.Pan)
        {
            pan = touch.Pan.Track(_mousePosition, _state.InputTimeSeconds);
            if (_leftMouseReleased)
                touch.Pan.Release(this);
        }
        if (!_leftMouseDown)
        {
            suggestSelection = touch.Phase == UiTouchTextPhase.Word && touch.MaySuggestSelection && selection.HasSelection
                && DistanceSquared(touch.Press, _mousePosition) <= DirectContactSlop * DirectContactSlop;
            touch.MaySuggestSelection = false;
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
        && (_state.TouchTextSelection.Phase is UiTouchTextPhase.Pending or UiTouchTextPhase.Pan
            || _state.TouchTextSelection.Pan.IsCoasting);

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
        var previousSelection = selection;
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
                if (DistanceSquared(touch.Press, _mousePosition) > DirectContactSlop * DirectContactSlop)
                    touch.MaySuggestSelection = false;
                if (hit < touch.WordStart || hit > touch.WordEnd)
                {
                    UiTextSelection word = default;
                    SelectInputWordAt(text, ref hit, ref word, secureEditor);
                    var (first, last) = GetSelectionRange(word);
                    selection = first < touch.WordStart ? new(touch.WordEnd, first) : new(touch.WordStart, last);
                }
                else
                    selection = new(touch.WordStart, touch.WordEnd);
                break;
        }
        caret = selection.End;
        if (IsTouchContact && GetSelectionRange(selection) != GetSelectionRange(previousSelection))
            _state.HapticFeedback?.Invoke(UiHapticFeedbackKind.TextHandleMove);
    }

    private bool ShowsTouchTextHandles(string id) => _state.TouchTextSelection.Owner == id && _state.TouchTextSelection.Shown
        && _state.TouchTextSelection.Phase != UiTouchTextPhase.Word;

    private void ClearTouchTextSelection(string id)
        => _state.ClearTouchTextSelection(id);

    private void PaintTouchTextHandles(string id, UiVector2 first, UiVector2? second,
        UiRect textClip, UiColor color, bool firstRightToLeft, bool secondRightToLeft, bool reversed)
    {
        ref var touch = ref _state.TouchTextSelection;
        var firstDragging = touch.Phase is UiTouchTextPhase.Cursor or UiTouchTextPhase.Anchor;
        var firstGrip = Locate(first, second.HasValue ? (firstRightToLeft ^ reversed ? 1 : -1) : 0, firstDragging);
        var secondGrip = second is { } last
            ? Locate(last, secondRightToLeft ^ reversed ? -1 : 1, touch.Phase == UiTouchTextPhase.Extent) : default;
        touch.FirstHit = touch.SecondHit = default;
        if (!firstGrip.Visible && !secondGrip.Visible)
            return;
        var viewport = new UiRect(0, 0, _displaySize.X, _displaySize.Y);
        PushPopup();
        PushClipRect(viewport, false);
        try
        {
            touch.HandleTier = _popupTierDepth;
            touch.FirstHit = PaintGrip(firstGrip);
            touch.SecondHit = PaintGrip(secondGrip);
            touch.FirstAnchor = firstGrip.Anchor;
            touch.SecondAnchor = secondGrip.Anchor;
        }
        finally
        {
            PopClipRect();
            PopPopup();
        }

        (bool Visible, UiVector2 Tip, UiVector2 Anchor, int Side) Locate(UiVector2 tip, int side, bool dragging)
        {
            if (textClip.Width <= 0 || textClip.Height <= 0)
                return default;
            if (dragging)
                tip = new(Math.Clamp(tip.X, textClip.X, textClip.X + textClip.Width),
                    Math.Clamp(tip.Y, textClip.Y, textClip.Y + textClip.Height));
            else if (tip.X < textClip.X - .5f || tip.X > textClip.X + textClip.Width + .5f
                || tip.Y <= textClip.Y || tip.Y > textClip.Y + textClip.Height + .5f)
                return default;
            return (true, WidgetScreenPoint(tip), new(tip.X, tip.Y - 2), side);
        }

        UiRect PaintGrip((bool Visible, UiVector2 Tip, UiVector2 Anchor, int Side) grip)
        {
            if (!grip.Visible)
                return default;
            const float size = TextHandleSize;
            const float target = 40;
            const float diagonal = 0.70710678f;
            var cursor = grip.Side == 0;
            var radius = cursor ? size / (1 + 2 * diagonal) : size / 2;
            // Rotate the sharp corner to the top for the cursor handle.
            Span<UiVector2> outline = stackalloc UiVector2[TextHandleOutline.Length];
            for (var i = 0; i < outline.Length; i++)
            {
                var x = radius * TextHandleOutline[i].X;
                var y = radius * TextHandleOutline[i].Y;
                outline[i] = cursor ? new(grip.Tip.X + (x - y) * diagonal, grip.Tip.Y + (x + y) * diagonal)
                    : new(grip.Tip.X + grip.Side * x, grip.Tip.Y + y);
            }
            _builder.AddConvexPolyFilled(outline, color, _whiteTexture, viewport);
            var hit = IntersectRect(viewport, new(grip.Tip.X - (cursor ? target / 2 : grip.Side < 0 ? target : 0),
                grip.Tip.Y, target, target));
            if (hit.Width > 0 && hit.Height > 0)
                _state.AddPopupBlockingRect(hit, _popupTierDepth, UiPopupInputMode.NonModal, id);
            return hit;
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
