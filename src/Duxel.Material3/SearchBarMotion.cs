using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Spring or timed animation for search.</summary>
[UiDslOptions]
public readonly record struct Material3SearchAnimation(
    Material3SpringSpec? Spring = null, double? DurationSeconds = null,
    UiAnimationEasing Easing = UiAnimationEasing.Linear, double DelaySeconds = 0, UiCubicBezier? Curve = null)
{
    public UiAnimationKeyframes? Keyframes { get; init; }

    internal void Validate()
    {
        if (Spring.HasValue == DurationSeconds.HasValue)
            throw new ArgumentException("Supply exactly one spring or animation duration.");
        if (Spring is { } spring)
        {
            if (DelaySeconds != 0 || Curve.HasValue || Keyframes is not null || Easing != UiAnimationEasing.Linear)
                throw new ArgumentException("Easing, delay and keyframes require a timed animation.");
            spring.Validate();
        }
        else
        {
            ToTransition(reducedMotion: false).Validate();
        }
    }

    internal UiTransitionOptions ToTransition(bool reducedMotion) =>
        new(DurationSeconds.GetValueOrDefault(), Easing, reducedMotion)
        {
            DelaySeconds = DelaySeconds,
            Curve = Curve,
            Keyframes = Keyframes
        };
}

/// <summary>Controls search layout and results animation.</summary>
[UiDslOptions]
public sealed record Material3SearchMotionOptions(Material3SearchAnimation? Expand = null, Material3SearchAnimation? Collapse = null,
    Material3SearchAnimation? ContentFadeIn = null, Material3SearchAnimation? ContentFadeOut = null)
{
    internal void Validate()
    {
        Expand?.Validate();
        Collapse?.Validate();
        ContentFadeIn?.Validate();
        ContentFadeOut?.Validate();
    }
}

public sealed partial class Material3SearchBarState
{
    /// <summary>Restores both values until the next expansion or collapse.</summary>
    public void Restore(Material3SearchBarSnapshot snapshot)
    {
        if (!(snapshot.Progress is >= 0 and <= 1 && snapshot.ContentProgress is >= 0 and <= 1))
            throw new ArgumentOutOfRangeException(nameof(snapshot));

        ContentOpacity = snapshot.ContentProgress;
        _content.Reset(ContentOpacity, 0);
        _holdContent = true;
        if (_snapped && Progress == snapshot.Progress)
            _requestFrame?.Invoke();
        else
            SnapTo(snapshot.Progress);
    }
}

internal struct MaterialSearchAnimation
{
    private UiFloatSpringAnimation _spring;
    private UiFloatTransition _timed;
    private (Material3SearchAnimation Animation, float Target)? _previous;

    internal bool IsRunning { get; private set; }

    internal void Reset(float position, double time)
    {
        _spring.Reset(position, time);
        _timed.Reset(position);
        _previous = null;
        IsRunning = false;
    }

    internal float Sample(double time) =>
        _previous?.Animation.Spring is null ? _timed.Sample(time) : _spring.Sample(time);

    internal float Advance(UiImmediateContext ui, float target, bool reducedMotion, Material3SearchAnimation animation)
    {
        var time = ui.GetTime();
        if (_previous is { } previous && previous.Animation.Spring.HasValue != animation.Spring.HasValue)
        {
            var position = previous.Animation.Spring is { } oldSpring
                ? _spring.Advance(time, previous.Target, reducedMotion, oldSpring)
                : _timed.Sample(time);
            Reset(position, time);
        }

        _previous = (animation, target);
        if (animation.Spring is { } spring)
        {
            var position = _spring.Advance(time, target, reducedMotion, spring);
            IsRunning = _spring.IsRunning;
            if (IsRunning)
                ui.RequestFrameAt(time + UiTransitionOptions.DefaultFrameIntervalSeconds);
            return position;
        }

        var frame = ui.AnimateFloatFrame(ref _timed, target, animation.ToTransition(reducedMotion));
        IsRunning = frame.Running;
        return frame.Value;
    }
}
