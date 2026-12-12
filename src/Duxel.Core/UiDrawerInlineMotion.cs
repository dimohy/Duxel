namespace Duxel.Core;

/// <summary>Pure measurement samples the same owned timeline that rendering retargets and schedules.</summary>
internal struct UiDrawerInlineMotion
{
    private UiFloatTransition _progress;
    private IUiDrawerAnchorMotion? _anchorMotion;
    private float _from, _target, _velocity, _releaseVelocity;
    private double _started, _duration;
    private bool _settlingGesture, _released;
    private bool _initialized;
    internal bool Dragging { get; private set; }

    internal void Reset() => this = default;
    internal float Sample(bool open, bool enabled, double time)
        => Dragging || _initialized && enabled ? SampleActive(time) : open ? 1 : 0;

    internal void DragTo(float reveal)
    {
        _progress.Reset(reveal);
        _anchorMotion = null;
        _initialized = Dragging = true;
    }

    internal void FinishDrag(float velocity)
    {
        Dragging = false;
        _released = true;
        _releaseVelocity = velocity;
    }

    internal UiTransitionFrame Update(bool open, bool enabled, double time, IUiDrawerAnchorMotion? motion)
    {
        if (Dragging)
            return new(_progress.Sample(time), false, null);
        if (!_initialized)
        {
            _progress.Reset(open ? 1 : 0);
            _initialized = true;
        }
        if (motion is not null)
        {
            var target = open ? 1f : 0f;
            if (_released || _target != target || !Equals(_anchorMotion, motion))
            {
                _from = SampleActive(time);
                _target = target;
                _started = time;
                _anchorMotion = motion;
                _settlingGesture = _released;
                _velocity = _released ? _releaseVelocity : 0;
                _duration = motion.Duration(_from, _target, _velocity, open, _settlingGesture);
                _released = false;
            }
            if (!enabled || _from == target && _velocity == 0)
                _duration = 0;
            var end = _started + _duration;
            var running = time < end;
            return new(SampleActive(time), running, running ? Math.Min(end, time + 1d / 60) : null);
        }
        _released = false;
        return _progress.Update(open ? 1 : 0, time, new(UiDrawerMotion.DurationSeconds, ReducedMotion : !enabled)
        {
            Curve = open ? UiDrawerMotion.Entry : UiDialogMotion.Exit
        });
    }

    private readonly float SampleActive(double time)
    {
        if (_anchorMotion is null)
            return _progress.Sample(time);
        var elapsed = time - _started;
        return elapsed >= _duration ? _target
            : MathF.Max(0, _anchorMotion.Position(elapsed, _from, _target, _velocity, _target > 0, _settlingGesture));
    }
    internal static UiVector2 Allocation(UiVector2 natural, float progress, bool bottom)
        => progress <= 0 ? default : bottom ? new(natural.X, natural.Y * progress) : new(natural.X * progress, natural.Y);
}
