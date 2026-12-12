namespace Duxel.Core;

internal sealed class UiWheelPaging<T>(UiWheelPicker<T> wheel) where T : struct
{
    private UiAxisDragTracker _drag;
    private T? _value;
    private int _lastFrame = -1;
    private float _offset;
    private Snap? _snap;
    private (T Value, bool Animate)? _positionRequest;

    private sealed record Snap(float From, float Target, float Velocity, double Started, bool AfterDrag)
    {
        internal float Applied { get; set; } = From;
    }

    internal float Offset => _offset;
    internal bool IsDragging => _drag.IsActive;
    internal bool IsScrolling => IsDragging || _snap is not null;

    internal T TargetValue(float stride)
    {
        var value = wheel.Value.Value;
        return _snap is { } snap
            ? wheel.OffsetValue(value, (int)MathF.Round((_offset + snap.Target - snap.Applied) / stride))
            : value;
    }

    internal void RequestPosition(T value, bool animate) => _positionRequest = (value, animate);

    internal void Reset()
    {
        _drag = default;
        _offset = 0;
        _snap = null;
    }

    internal void Update(UiImmediateContext ui, string dragId, IUiWheelPresentation presentation, float stride,
        bool enabled, bool press, uint clickRevision)
    {
        var frame = ui.GetFrameCount();
        if (!enabled || _lastFrame < frame - 1 || _lastFrame > frame || _value != null
            && !EqualityComparer<T>.Default.Equals(_value.Value, wheel.Value.Value))
        {
            ui.ReleaseViewportDrag(dragId);
            Reset();
        }
        _lastFrame = frame;
        _value = wheel.Value.Value;
        if (_positionRequest is { } requested)
        {
            _positionRequest = null;
            Seek(ui, dragId, requested.Value, stride, requested.Animate && enabled);
        }
        if (!enabled)
            return;

        Advance(ui, presentation, stride);
        if (press && _drag.Capture(ui, clickRevision, eligible: true))
        {
            // Pressing during motion takes over the pixels already on screen.
            if (_snap is not null)
                _drag.TryStart(ui, dragId, 0, coalesce: true);
            _snap = null;
        }
        var movement = _drag.Update(ui, dragId, enabled, horizontal: false, coalesce: true);
        if (movement is null && _drag.StartDisplacement(ui, enabled, horizontal: false) is { } delta)
            movement = _drag.TryStart(ui, dragId, delta, coalesce: true);
        if (movement is not { } drag)
            return;
        ScrollBy(-drag.Delta, stride);
        if (drag.Phase is UiDragPhase.Released or UiDragPhase.Cancelled)
        {
            var velocity = drag.Phase == UiDragPhase.Released ? -drag.Velocity : 0;
            var target = presentation.SettleTarget(_offset, velocity, stride);
            Start(ui, wheel.AvailableOffset((int)(target / stride)) * stride, velocity, stride, afterDrag: true);
        }
    }

    internal void Step(UiImmediateContext ui, int steps, float stride)
    {
        if (IsDragging)
            return;
        var pending = _snap is { } previous
            ? (int)MathF.Round((_offset + previous.Target - previous.Applied) / stride) : 0;
        Start(ui, wheel.AvailableOffset(pending + steps) * stride, 0, stride, afterDrag: false);
    }

    internal bool Seek(UiImmediateContext ui, string dragId, T value, float stride, bool animate)
    {
        if (wheel.NumericSequence is not { } sequence)
            return false;
        ui.ReleaseViewportDrag(dragId);
        _drag = default;
        if (!animate || ui.HostPrefersReducedMotion)
        {
            Reset();
            var accepted = wheel.MoveTo(value);
            _value = wheel.Value.Value;
            return accepted;
        }

        var destination = sequence.Number(value);
        var distance = (long)destination - sequence.Number(wheel.Value.Value);
        // A far Pager request skips unobserved pages before animating the last viewport.
        if (Math.Abs(distance) >= 3)
        {
            var finalSteps = 2 * Math.Sign(distance);
            if (!wheel.MoveTo(sequence.FromNumber(destination - finalSteps)))
                return false;
            _value = wheel.Value.Value;
            _offset = 0;
            distance = finalSteps;
        }
        Start(ui, distance * stride, 0, stride, afterDrag: false);
        return true;
    }

    internal void Jump(int steps)
    {
        if (IsDragging)
            return;
        _snap = null;
        _offset = 0;
        var available = wheel.AvailableOffset(steps);
        if (available != 0)
            wheel.Move(available);
        _value = wheel.Value.Value;
    }

    private void Start(UiImmediateContext ui, float target, float velocity, float stride, bool afterDrag)
    {
        _snap = null;
        if (ui.HostPrefersReducedMotion || MathF.Abs(target - _offset) < .01f)
        {
            ScrollBy(target - _offset, stride);
            return;
        }
        _snap = new(_offset, target, velocity, ui.GetTime(), afterDrag);
        ui.RequestFrameAt(ui.GetTime() + UiTransitionOptions.DefaultFrameIntervalSeconds);
    }

    private void Advance(UiImmediateContext ui, IUiWheelPresentation presentation, float stride)
    {
        if (_snap is not { } snap)
            return;
        var now = ui.GetTime();
        var difference = snap.From - snap.Target;
        var (position, velocity) = presentation.SampleSpring(difference, snap.Velocity, now - snap.Started, snap.AfterDrag);
        var done = ui.HostPrefersReducedMotion || position * difference <= 0
            || Math.Abs(position) < .5 && Math.Abs(velocity) < 12;
        var next = done ? snap.Target : snap.Target + (float)position;
        ScrollBy(next - snap.Applied, stride);
        snap.Applied = next;
        if (done)
            _snap = null;
        else
            ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
    }

    private void ScrollBy(float distance, float stride)
    {
        if (distance == 0)
            return;
        var offset = _offset + distance;
        var requested = (int)Math.Clamp(Math.Floor((offset + stride * .5) / stride), int.MinValue, int.MaxValue);
        var steps = wheel.AvailableOffset(requested);
        if (steps != 0)
        {
            if (!wheel.Move(steps))
            {
                _offset = 0;
                return;
            }
            _value = wheel.Value.Value;
        }
        _offset = offset - steps * stride;
        if (_offset != 0 && wheel.AvailableOffset(Math.Sign(_offset)) == 0)
            _offset = 0;
    }
}
