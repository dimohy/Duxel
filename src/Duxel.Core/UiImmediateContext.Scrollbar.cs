namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private static float ReverseHorizontalScroll(float offset, float maximum, bool rightToLeft) =>
        rightToLeft ? maximum - offset : offset;

    private bool IsScrollHoverable(UiRect rect, UiRect clip)
    {
        var visible = IntersectRect(rect, clip);
        return visible.Width > 0f && visible.Height > 0f && IsHovering(visible)
            && !IsMouseOverHigherTierPopup(_popupTierDepth)
            && (_popupTierDepth > 0 || _currentWindowId is null || IsWindowTopmostAtMouse(_currentWindowId, _windowRect));
    }

    private float ApplyScrollWheel(float offset, float maximum, float step, ref float wheel)
    {
        if (maximum <= 0f || MathF.Abs(wheel) <= 0.001f)
            return offset;

        var next = Math.Clamp(offset - wheel * step, 0f, maximum);
        // An immovable inner viewport leaves the event for its enclosing viewport.
        if (next != offset)
            wheel = 0f;
        return next;
    }

    private double RenderOwnedScrollbar(UiScrollOwner owner, UiRect track, double offset, double maximum, double contentExtent,
        bool horizontal, bool reverse, bool reveal, bool coalesceMoves = true)
    {
        var (length, thickness) = horizontal ? (track.Width, track.Height) : (track.Height, track.Width);
        if (maximum <= 0 || thickness <= 4 || length <= 0)
        {
            owner.ReleaseAxis(horizontal);
            return offset;
        }
        owner.UseAxis(horizontal);
        var trackId = horizontal ? owner.HorizontalId : owner.VerticalId;
        if (reveal)
            MarkScrollbarInteraction(trackId);
        return RenderPreciseScrollbar(trackId, track, offset, maximum, contentExtent, CurrentClipRect, horizontal,
            reverse : reverse, coalesceMoves : coalesceMoves);
    }

    private double GetCapturedScrollbarOffset(UiScrollOwner owner, UiRect track, double offset, double maximum,
        double contentExtent, bool horizontal, bool reverse)
    {
        var length = horizontal ? track.Width : track.Height;
        var thickness = horizontal ? track.Height : track.Width;
        if (!_leftMouseDown || maximum <= 0 || length <= 0 || thickness <= 4
            || _state.PreciseScrollbarDrag is not { } drag || _state.ActiveId != drag.Id
            || drag.Id != (horizontal ? owner.HorizontalId : owner.VerticalId))
            return offset;
        var travel = (double)length - PreciseThumbExtent(length, contentExtent, horizontal);
        return travel <= 0 ? offset : GetPreciseThumbOffset(drag, horizontal ? _mousePosition.X : _mousePosition.Y,
            horizontal ? track.X : track.Y, travel, maximum, reverse ? -1 : 1);
    }

    private double ApplyOwnedWheel(double offset, double maximum, float step, bool horizontal, bool singleAxis,
        bool consumeAtEdge = false)
    {
        ref var axis = ref (horizontal ? ref _mouseWheelHorizontal : ref _mouseWheel);
        var wheel = axis;
        var next = ApplyScrollWheel(offset, maximum, step, ref axis, consumeAtEdge);
        // A standalone pane has nowhere to hand off an outward wheel. Clamp
        // the whole run once. A reversal still starts a separate input step.
        if (wheel != 0 && axis == 0 && singleAxis && !_leftMouseDown && _state.ActiveId is null
            && _state.PreviousPopupBlockingRects.Count == 0 && float.IsFinite(wheel))
        {
            var room = consumeAtEdge ? double.PositiveInfinity : wheel * step < 0 ? maximum - next : next;
            if (room > 0)
                _state.WheelCoalescing = (wheel, room / Math.Abs(step), horizontal);
        }
        return next;
    }

    private double ApplyScrollWheel(double offset, double maximum, float step, ref float wheel, bool consumeAtEdge = false)
    {
        if (maximum <= 0 || MathF.Abs(wheel) <= 0.001f)
            return offset;
        var next = Math.Clamp(offset - (double)wheel * step, 0, maximum);
        if (next != offset || consumeAtEdge)
            wheel = 0;
        return next;
    }

    /// <summary>
    /// Applies an alpha multiplier to a color's alpha channel.
    /// </summary>
    private static uint ApplyAlpha(uint color, float alphaFactor)
    {
        var a = (byte)((color >> 24) * alphaFactor);
        return (color & 0x00FFFFFF) | ((uint)a << 24);
    }

    /// <summary>
    /// Renders a vertical scrollbar and handles drag/track-click interactions.
    /// Visibility is sampled by the common finite scrollbar motion policy.
    /// Returns the updated scrollY value.
    /// </summary>
    internal float RenderScrollbarV(string scrollId, UiRect trackRect, float scrollY, float maxScroll, float contentHeight, UiRect clipRect,
        bool interactive = true, UiRect? documentViewport = null)
        => (float)RenderScrollbarVDouble(scrollId, trackRect, scrollY, maxScroll, contentHeight, clipRect,
            interactive: interactive, documentViewport: documentViewport);

    internal double RenderScrollbarVDouble(string scrollId, UiRect trackRect, double scrollY, double maxScroll, double contentHeight, UiRect clipRect,
        bool interactive = true, UiRect? documentViewport = null)
        => RenderPreciseScrollbar(scrollId, trackRect, scrollY, maxScroll, contentHeight, clipRect, horizontal: false,
            interactive, documentViewport: documentViewport);

    internal double RenderPreciseScrollbar(string scrollId, UiRect trackRect, double offset, double maxScroll,
        double contentExtent, UiRect clipRect, bool horizontal, bool interactive = true, bool reverse = false,
        UiRect? documentViewport = null, bool coalesceMoves = false)
    {
        var visible = IntersectRect(trackRect, clipRect);
        if (maxScroll <= 0)
        {
            _state.ReleasePreciseScrollbarDrag(scrollId);
            _state.ReleaseScrollbarMotion(scrollId);
            if (_state.ActiveId == scrollId)
                _state.ActiveId = null;
            return offset;
        }

        // Determine visibility state
        if (!interactive && _state.ActiveId == scrollId)
            _state.ActiveId = null;
        var scrollActive = interactive && _state.ActiveId == scrollId;
        var trackHovered = interactive && IsScrollHoverable(trackRect, clipRect);

        // Handle size: proportional to visible/content ratio, with minimum
        var trackExtent = horizontal ? trackRect.Width : trackRect.Height;
        var trackStart = horizontal ? trackRect.X : trackRect.Y;
        var pointerPosition = horizontal ? _mousePosition.X : _mousePosition.Y;
        var handleExtent = PreciseThumbExtent(trackExtent, contentExtent, horizontal);
        var direction = reverse ? -1 : 1;
        var initialOffset = offset;
        var handleRect = HandleRect(initialOffset);
        var handleStart = horizontal ? handleRect.X : handleRect.Y;

        var handleHover = trackHovered && IsHovering(handleRect);
        var trackClickArea = trackHovered && !handleHover;

        // Keyboard focus can leave a text field active between pointer gestures.
        // A press on a scrollbar starts a new pointer gesture without stealing an existing drag.
        if (_leftMousePressed && trackHovered && _state.ActiveId is { } editor
            && editor != scrollId && _state.HasTextInputStorage(editor) && !_state.OwnsTextDrag(editor))
        {
            _state.ActiveId = null;
            _state.PendingTextInputFocusId = null;
            _imeHandler?.SetCompositionOwner(null);
        }

        // Handle drag (only capture if no other interaction owns ActiveId)
        if (_leftMousePressed && handleHover && (_state.ActiveId is null || _state.ActiveId == scrollId))
        {
            _state.ActiveId = scrollId;
            scrollActive = true;
            _state.PreciseScrollbarDrag = new(scrollId, pointerPosition, pointerPosition - handleStart, offset)
            {
                CoalesceMoves = coalesceMoves || documentViewport is not null
            };
        }

        if (!_leftMouseDown && scrollActive)
        {
            _state.ActiveId = null;
            scrollActive = false;
        }

        if (!scrollActive)
            _state.ReleasePreciseScrollbarDrag(scrollId);
        else if (_leftMouseDown && trackExtent > handleExtent
            && _state.PreciseScrollbarDrag is { } drag && drag.Id == scrollId)
        {
            var travel = (double)trackExtent - handleExtent;
            if (documentViewport is { } document)
            {
                _state.PreciseScrollbarDrag = drag with { DocumentTrack = new(document, trackStart, travel, maxScroll) };
            }
            if (drag.CoalesceMoves && _state.PreviousPopupBlockingRects.Count == 0)
                _state.PointerMoveCoalescing = (scrollId, null);
            offset = GetPreciseThumbOffset(drag, pointerPosition, trackStart, travel, maxScroll, direction);
        }

        // Track click → page scroll
        if (_leftMousePressed && trackClickArea && _state.ActiveId is null)
        {
            if (_controlSkins.Scrollbar.TrackClick == UiScrollbarTrackClick.Jump && trackExtent > handleExtent)
            {
                var clicked = Math.Clamp((pointerPosition - trackStart - handleExtent / 2) / (trackExtent - handleExtent), 0, 1);
                offset = (reverse ? 1 - clicked : clicked) * maxScroll;
            }
            else
            {
                var page = pointerPosition < handleStart ? -trackExtent : trackExtent;
                offset = Math.Clamp(offset + direction * page, 0, maxScroll);
            }
        }

        if (visible.Width > 0 && visible.Height > 0)
        {
            // The next pointer event must hit the thumb position this frame presents.
            if (offset != initialOffset)
            {
                handleRect = HandleRect(offset);
                handleHover = trackHovered && IsHovering(handleRect);
            }
            var opacity = SampleScrollbarMotion(scrollId, offset, scrollActive, trackHovered);
            PaintScrollbarVisual(trackRect, handleRect, clipRect, opacity, scrollActive, handleHover);
        }
        else
            _state.ReleaseScrollbarMotion(scrollId);

        return offset;

        UiRect HandleRect(double scrollOffset)
        {
            var progress = (float)(scrollOffset / maxScroll);
            var start = trackStart + (reverse ? 1 - progress : progress) * (trackExtent - handleExtent);
            return horizontal
                ? new(start, trackRect.Y + 2f, handleExtent, trackRect.Height - 4f)
                : new(trackRect.X + 2f, start, trackRect.Width - 4f, handleExtent);
        }
    }

    private static float PreciseThumbExtent(float length, double content, bool horizontal) =>
        MathF.Min(length, MathF.Max(horizontal ? 24f : 16f, length * (float)(length / content)));

    private static double GetPreciseThumbOffset(UiPreciseScrollbarDrag drag, double pointer, float start,
        double travel, double maximum, int direction)
    {
        // A rounded thumb coordinate cannot recover an exact large content offset.
        if (pointer == drag.Pointer)
            return Math.Clamp(drag.Scroll, 0, maximum);
        var thumbPosition = pointer - drag.GrabOffset - start;
        if (thumbPosition <= 0)
            return direction < 0 ? maximum : 0;
        if (thumbPosition >= travel)
            return direction < 0 ? 0 : maximum;
        return Math.Clamp(drag.Scroll + direction * (pointer - drag.Pointer) / travel * maximum, 0, maximum);
    }

    private void MarkScrollbarInteraction(string scrollId)
        => _state.RequestScrollbarReveal(scrollId);

    /// <summary>
    /// Renders a horizontal scrollbar and handles drag/track-click interactions.
    /// Visibility is sampled by the common finite scrollbar motion policy.
    /// Returns the updated scrollX value.
    /// </summary>
    internal float RenderScrollbarH(string scrollId, UiRect trackRect, float scrollX, float maxScrollX, float contentWidth, UiRect clipRect,
        bool interactive = true)
        => (float)RenderPreciseScrollbar(scrollId, trackRect, scrollX, maxScrollX, contentWidth, clipRect,
            horizontal: true, interactive);
}
