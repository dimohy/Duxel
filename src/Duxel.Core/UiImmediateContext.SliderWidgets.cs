namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private string? _editedSliderId;
    private (string Id, float Origin, float Value)? _relativeSliderDrag;
    private (string Id, float Origin, bool Dragged)? _sliderPointerGesture;
    internal UiRect ControlClipRect=>CurrentClipRect;
    public bool Slider<TBehavior,TPresentation>(string id,ref float value,UiSliderOptions options,UiVector2 size=default)
        where TBehavior:IUiSliderBehavior where TPresentation:IUiSliderPresentation
        =>Slider<TBehavior,TPresentation>(id,ref value,options,size,false);
    public bool Slider<TBehavior,TPresentation>(string id,ref float value,UiSliderOptions options,UiVector2 size,bool constrainLayout)
        where TBehavior:IUiSliderBehavior where TPresentation:IUiSliderPresentation
        => Slider<TBehavior, TPresentation>(id, id, ref value, options, size, constrainLayout, null, null, null, out _, out _);
    internal bool Slider<TBehavior, TPresentation>(string id, string label, ref float value, UiSliderOptions options,
        UiVector2 size, bool constrainLayout, UiSliderDecoration? decoration, UiControlInteraction? interactionSource,
        Action<UiSliderLayout>? onLayout, out int completedChanges, out bool pointerHeld, UiControlWidget? paintOwner = null)
        where TBehavior : IUiSliderBehavior where TPresentation : IUiSliderPresentation
    {
        options.Validate();options.Clamp(value);
        var context=new UiControlContext(this) { PaintOwner = paintOwner };
        var layout=MeasureSliderLocal<TPresentation>(context,options,size,constrainLayout,decoration);
        onLayout?.Invoke(layout);
        var cursor=AdvanceCursor(layout.Size);var bounds=new UiRect(cursor.X,cursor.Y,layout.Size.X,layout.Size.Y);
        var result=TBehavior.Process(context,id,bounds,layout,options,value);
        var resolvedId = ResolveId(id);
        ClaimAccessibilityField(resolvedId);
        var next = result.Value;
        if (ApplyAccessibilityRangeValue(resolvedId, bounds, options, ref next))
        {
            result = result with { Value = next, Changed = true, CompletedChanges = result.CompletedChanges + 1 };
            _lastItemEdited = true;
            _requestFrame?.Invoke();
        }
        if(result.Changed)value=result.Value;
        var thumbHovered = decoration?.ThumbHover?.Invoke(this, bounds, layout, options, result,
            layout.PrimaryThumbSize, result.Control.Hovered);
        result = result.Publish(this, interactionSource, thumbHovered, decoration?.ReadDisabledThumbInteractions == true);
        var clip=IntersectRect(CurrentClipRect,bounds);
        if (clip.Width > 0 && clip.Height > 0)
        {
            if (decoration?.PaintDefault != false)
                TPresentation.Paint(context, bounds, layout, options, result);
            decoration?.Draw(this, bounds, layout, options, result, null);
        }
        ExposeAccessibility(resolvedId, _accessibilityParent, UiAccessibilityRole.Slider, label, bounds, valuePattern : false,
            range : new UiAccessibilityRangeInfo(result.Value, options.Minimum, options.Maximum, options.SmallChange,
                options.KeyboardPageChange) { Vertical = options.Vertical });
        completedChanges = result.CompletedChanges;
        pointerHeld = _leftMouseDown && result.Control.Held;
        return result.Changed;
    }
    internal UiSliderInteraction ProcessSlider(string id, UiRect bounds, UiSliderLayout layout, UiSliderOptions options,
        float value, UiRect? hitBounds = null, (float Minimum, float Maximum)? limits = null,
        UiSliderPointerInput? pointer = null)
    {
        var hit = hitBounds ?? bounds;
        var control = pointer is { } input
            ? ProcessControlKeyboard<RangeControlKeys>(_lastItemId = ResolveId(id), hit, input.Control)
            : ProcessButton<RangeControlKeys>(id, hit, UiButtonActivation.Press);
        _lastItemEdited=false;
        var next=options.Clamp(value);
        var (completedChanges, pointerInteraction) = pointer is { } gesture
            ? (gesture.Completed ? 1 : 0, gesture.Interaction)
            : ReadSliderPointer(control, options.Vertical);
        if (!IsControlEnabled)
            return new(next, false, control);
        var (minimum, maximum) = limits ?? (options.Minimum, options.Maximum);
        var reversed = options.IsReversedInLayout(RightToLeft);
        if (pointer is { TrackOffset: { } offset })
            next = ValueAtTrackOffset(offset, layout, options);
        else if (pointer is null && control.Held && _leftMouseDown && _lastItemId is { } captureId)
        {
            var track=layout.Track;
            if (options.PointerUnitsPerPixel is { } units)
            {
                var position = options.Vertical ? -_mousePosition.Y : _mousePosition.X;
                if (_leftMousePressed || _relativeSliderDrag is not { } drag || drag.Id != captureId)
                    _relativeSliderDrag = drag = (captureId, position, next);
                var delta = (double)position - drag.Origin;
                next = delta == 0 ? drag.Value : options.Snap(drag.Value + delta * (reversed ? -units : units));
            }
            else if ((options.Vertical ? track.Height : track.Width) > 0)
                next = ValueAtTrackOffset(SliderTrackOffset(bounds, track, options.Vertical, reversed), layout, options);
            if (options.CoalescePointerMoves && (options.PointerUnitsPerPixel.HasValue ||
                (options.Vertical ? track.Height : track.Width) > 0))
            {
                _state.PointerMoveCoalescing = (captureId, null);
                _state.AbsolutePointerMoveOwner = captureId;
            }
        }
        else if (_relativeSliderDrag is { } drag && drag.Id == _lastItemId)
            _relativeSliderDrag = null;
        next = Math.Clamp(next, minimum, maximum);
        if (control.Focused && IsHostWindowActive)
        {
            foreach (var key in _keyEvents)
            {
                if ((key.Modifiers & (KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Super)) != 0 ||
                    options.ValueForKey(key.Key, next, reversed, minimum, maximum) is not { } amount)
                    continue;
                if (key.IsDown)
                    next = amount;
                else
                    completedChanges++;
            }
        }
        var changed=next!=options.Clamp(value);
        if(changed){_lastItemEdited=true;if(control.Held)_editedSliderId=_lastItemId;_requestFrame?.Invoke();}
        if(!control.Held&&_editedSliderId==_lastItemId&&_state.PreviousActiveId==_lastItemId)_lastItemEdited=true;
        return new(next, changed, control) { CompletedChanges = completedChanges, PointerInteraction = pointerInteraction };
    }

    private float SliderTrackOffset(UiRect bounds, UiRect track, bool vertical, bool reversed)
    {
        var offset = vertical ? _mousePosition.Y - bounds.Y - track.Y : _mousePosition.X - bounds.X - track.X;
        return vertical ^ reversed ? (vertical ? track.Height : track.Width) - offset : offset;
    }

    private static float ValueAtTrackOffset(float offset, UiSliderLayout layout, UiSliderOptions options) =>
        options.Snap(options.Minimum + layout.TrackFraction(offset, options) * (options.Maximum - options.Minimum));

    private (int CompletedChanges, UiInteraction Interaction) ReadSliderPointer(UiButtonInteraction control, bool vertical)
    {
        if (!IsControlEnabled || _lastItemId is not { } id)
        {
            if (_sliderPointerGesture?.Id == _lastItemId)
                _sliderPointerGesture = null;
            return default;
        }
        var ownsGesture = _sliderPointerGesture is { } gesture && gesture.Id == id;
        if (control.Held && _leftMouseDown && !DirectContactCancelled && IsHostWindowActive)
        {
            var position = vertical ? _mousePosition.Y : _mousePosition.X;
            if (!ownsGesture)
                _sliderPointerGesture = (id, position, false);
            else if (_sliderPointerGesture is { Dragged: false } current && current.Origin != position)
                _sliderPointerGesture = (id, current.Origin, true);
            return (0, _sliderPointerGesture!.Value.Dragged ? UiInteraction.Drag : UiInteraction.Press);
        }
        if (!ownsGesture)
            return default;
        var completed = _sliderPointerGesture!.Value.Dragged ||
            _leftMouseReleased && !DirectContactCancelled && IsHostWindowActive;
        _sliderPointerGesture = null;
        return (completed ? 1 : 0, UiInteraction.None);
    }
}

internal readonly record struct UiSliderPointerInput(UiButtonInteraction Control, UiInteraction Interaction,
    float? TrackOffset, bool Completed);
