namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private readonly record struct AxisSliderGesture(string Slider, string Owner, UiVector2 Origin, float PressOffset,
        bool Lower, bool NearBoth, bool Dragging);

    private readonly record struct AxisSliderInput(bool Lower, UiInteraction Interaction, float? TrackOffset, bool Completed);

    private readonly record struct RangeThumbs(string LowerId, string UpperId, float LowerOffset, float UpperOffset);

    private AxisSliderGesture? _axisSliderPointer;

    internal UiSliderInteraction ProcessAxisSlider(string id, UiRect bounds, UiSliderLayout layout, UiSliderOptions options, float value)
    {
        var pointer = ReadAxisSliderPointer(id, bounds, layout.Track, options.Vertical, options.IsReversedInLayout(RightToLeft));
        return ProcessSlider(id, bounds, layout, options, value, pointer: SliderPointerForThumb(id, bounds, pointer));
    }

    private UiSliderPointerInput SliderPointerForThumb(string id, UiRect hit, AxisSliderInput? pointer, bool isLower = false)
    {
        var targeted = pointer is { } group && group.Lower == isLower;
        var gesture = targeted ? pointer!.Value : default;
        var hovered = _leftMousePressed && pointer.HasValue ? targeted : ItemHoverable(ResolveId(id), hit);
        return new(new(false, hovered, gesture.Interaction != UiInteraction.None), gesture.Interaction,
            gesture.TrackOffset, gesture.Completed);
    }

    private AxisSliderInput? ReadAxisSliderPointer(string id, UiRect bounds, UiRect track, bool vertical, bool reversed,
        RangeThumbs? range = null)
    {
        const float threshold = UiAxisDragTracker.StartThreshold;
        var slider = ResolveId(id);
        var movementLength = vertical ? track.Height : track.Width;
        var enabled = CanContinueViewportDrag && IsHostWindowActive && !DirectContactCancelled && movementLength > 0;
        var offset = SliderTrackOffset(bounds, track, vertical, reversed);
        if (enabled && _leftMousePressed)
        {
            var grip = ProcessControlPointer(id, bounds, UiButtonActivation.Release);
            if (grip.Held || grip.Activated && _leftMouseReleased)
            {
                var lower = false;
                var nearBoth = false;
                if (range is { } thumbs)
                {
                    var lowerDistance = MathF.Abs(offset - thumbs.LowerOffset);
                    var upperDistance = MathF.Abs(offset - thumbs.UpperOffset);
                    lower = lowerDistance < upperDistance || lowerDistance == upperDistance && offset < thumbs.LowerOffset;
                    nearBoth = lowerDistance < threshold && upperDistance < threshold;
                }
                if (!_leftMouseDown)
                    return new(lower, UiInteraction.None, offset, Completed: true);
                _axisSliderPointer = new(slider, slider, ScreenDragPointer, offset, lower, nearBoth, Dragging: false);
                return new(lower, UiInteraction.Press, null, Completed: false);
            }
        }

        if (_axisSliderPointer is not { } gesture || gesture.Slider != slider)
            return null;
        if (!enabled || !MaintainViewportDrag(gesture.Owner, coalesce: false))
            return Finish(gesture, null, IsControlEnabled && gesture.Dragging);

        if (!gesture.Dragging)
        {
            var x = ScreenDragPointer.X - gesture.Origin.X;
            var y = ScreenDragPointer.Y - gesture.Origin.Y;
            if (x * x + y * y >= threshold * threshold)
            {
                var axis = vertical ? y : x;
                var cross = vertical ? x : y;
                if (MathF.Abs(axis) <= MathF.Abs(cross))
                    return Finish(gesture, null, completed: false);

                var lower = gesture.NearBoth ? (reversed ? axis > 0 : axis < 0) : gesture.Lower;
                // A viewport can take a pending press. A committed drag gets its own capture so it cannot be taken over.
                var owner = range is { } thumbs ? ResolveId(lower ? thumbs.LowerId : thumbs.UpperId)
                    : ResolveCachedIdentifier(slider, "##drag", false);
                _state.ActiveId = owner;
                MaintainViewportDrag(owner, coalesce: false);
                if (range is { } endpoints && lower != gesture.Lower &&
                    _state.FocusedId == ResolveId(gesture.Lower ? endpoints.LowerId : endpoints.UpperId))
                    FocusGroupControl(owner, keyboard: false);
                _axisSliderPointer = gesture = gesture with { Owner = owner, Lower = lower, Dragging = true };
            }
        }

        if (_leftMouseReleased)
        {
            if (!gesture.Dragging && range is null && !IsHovering(bounds))
                return Finish(gesture, null, completed: false);
            return Finish(gesture, gesture.Dragging ? offset : gesture.PressOffset, completed: true);
        }
        if (!_leftMouseDown)
            return Finish(gesture, null, gesture.Dragging);
        return gesture.Dragging ? new(gesture.Lower, UiInteraction.Drag, offset, Completed: false)
            : new(gesture.Lower, UiInteraction.Press, null, Completed: false);

        AxisSliderInput? Finish(AxisSliderGesture pointer, float? valueOffset, bool completed)
        {
            ReleaseViewportDrag(pointer.Owner);
            _axisSliderPointer = null;
            return completed ? new(pointer.Lower, UiInteraction.None, valueOffset, Completed: true) : null;
        }
    }
}
