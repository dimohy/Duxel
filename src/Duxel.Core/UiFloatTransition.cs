namespace Duxel.Core;

public enum UiAnimationRepeatMode
{
    Restart,
    Reverse
}

/// <summary>Repeats a timed animation for a finite number of iterations.</summary>
/// <param name="Iterations">The total number of plays, including the first one.</param>
/// <param name="Mode">Whether to restart or alternate direction.</param>
/// <param name="StartOffsetSeconds">A positive value starts partway through playback. A negative value delays the first play.</param>
[UiDslOptions]
public readonly record struct UiAnimationRepeat(int Iterations, UiAnimationRepeatMode Mode = UiAnimationRepeatMode.Restart,
    float StartOffsetSeconds = 0);

[UiDslOptions]
public readonly record struct UiTransitionOptions(double DurationSeconds = .16,
    UiAnimationEasing Easing = UiAnimationEasing.OutCubic, bool ReducedMotion = false,
    double FrameIntervalSeconds = UiTransitionOptions.DefaultFrameIntervalSeconds)
{
    internal const double DefaultFrameIntervalSeconds = 1d / 60;

    /// <summary>An explicit timing curve overrides Easing without changing duration, retargeting or scheduling.</summary>
    public UiCubicBezier? Curve
    {
        get; init;
    }
    /// <summary>Defines intermediate progress and segment easing for the transition.</summary>
    public UiAnimationKeyframes? Keyframes { get; init; }
    /// <summary>Waits before each forward play. Reverse playback also reverses this interval.</summary>
    public double DelaySeconds { get; init; }
    public UiAnimationRepeat? Repeat { get; init; }
    internal bool KeepFirstVisibleStep { get; init; }
    internal Func<double, double>? CustomProgress { get; init; }
    internal double TotalDurationSeconds =>
        Math.Max(0, (DelaySeconds + DurationSeconds) * (Repeat?.Iterations ?? 1) - (Repeat?.StartOffsetSeconds ?? 0));

    public UiTransitionOptions() : this(.16, UiAnimationEasing.OutCubic, false, DefaultFrameIntervalSeconds) { }
    public UiTransitionOptions Validate()
    {
        if (!double.IsFinite(DurationSeconds) || DurationSeconds < 0
            || !double.IsFinite(FrameIntervalSeconds) || FrameIntervalSeconds <= 0 || !Enum.IsDefined(Easing))
            throw new ArgumentOutOfRangeException(nameof(UiTransitionOptions));
        if (!double.IsFinite(DelaySeconds) || DelaySeconds < 0 || !double.IsFinite(TotalDurationSeconds))
            throw new ArgumentOutOfRangeException(nameof(DelaySeconds), "The timed animation must fit the finite UI clock.");
        if (Repeat is { } repeat && (repeat.Iterations < 1 || !Enum.IsDefined(repeat.Mode) || !float.IsFinite(repeat.StartOffsetSeconds)))
            throw new ArgumentOutOfRangeException(nameof(Repeat));
        if (Keyframes is not null && (Curve.HasValue || CustomProgress is not null))
            throw new ArgumentException("Use keyframes or a custom timing curve for a transition.", nameof(Keyframes));
        Curve?.Validate();
        return this;
    }

    internal double PlayTime(double elapsed)
    {
        if (Repeat is not { } repeat)
            return elapsed;
        var elapsedWithOffset = elapsed + repeat.StartOffsetSeconds;
        var cycle = DelaySeconds + DurationSeconds;
        if (elapsedWithOffset <= 0 || cycle == 0)
            return elapsedWithOffset;
        var iteration = (long)Math.Min(Math.Floor(elapsedWithOffset / cycle), repeat.Iterations - 1);
        var withinCycle = Math.Clamp(elapsedWithOffset - iteration * cycle, 0, cycle);
        return repeat.Mode == UiAnimationRepeatMode.Reverse && (iteration & 1) != 0 ? cycle - withinCycle : withinCycle;
    }
}
public readonly record struct UiTransitionFrame(float Value, bool Running, double? NextFrameTimeSeconds);

/// <summary>An owned scalar timeline. Retargeting starts at its sampled value; a settled timeline requests no frames.</summary>
public struct UiFloatTransition
{
    private float _from, _target;
    private double _started, _lastTime;
    private UiTransitionOptions _options;
    private double[]? _keyframeTangents;
    private bool _initialized, _configured;

    public UiFloatTransition(float initialValue)
    {
        if (!float.IsFinite(initialValue))
            throw new ArgumentOutOfRangeException(nameof(initialValue));
        this = default;
        _from = _target = initialValue;
        _initialized = true;
    }
    public void Reset(float value) => this = new(value);
    public UiTransitionFrame Update(float target, double timeSeconds, UiTransitionOptions? options = null) =>
        Update(target, timeSeconds, options, previousFrameDelayed : false);

    internal UiTransitionFrame Update(float target, double timeSeconds, UiTransitionOptions? options, bool previousFrameDelayed)
    {
        if (!float.IsFinite(target) || !double.IsFinite(timeSeconds) || timeSeconds < 0 || _configured && timeSeconds < _lastTime)
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), "A transition requires finite values and a monotonic UI clock.");
        var settings = (options ?? new UiTransitionOptions()).Validate();
        var duration = settings.TotalDurationSeconds;
        if (!double.IsFinite(timeSeconds + duration))
            throw new ArgumentOutOfRangeException(nameof(options), "The transition end must fit the finite UI clock.");
        if (!_initialized)
        {
            _from = _target = target;
            _initialized = true;
        }
        if (previousFrameDelayed && _configured && _options.KeepFirstVisibleStep && _lastTime == _started && _from != _target)
            _started = UiAnimationCurve.RebaseDelayedStart(_started, timeSeconds, _options.FrameIntervalSeconds);
        var current = Sample(timeSeconds);
        if (!_configured || _target != target || _options != settings)
        {
            _from = current;
            _target = target;
            _started = timeSeconds;
            _options = settings;
            _keyframeTangents = current != target && !settings.ReducedMotion && duration > 0
                ? settings.Keyframes?.PrepareTangents(current, target) : null;
            _configured = true;
        }
        _lastTime = timeSeconds;
        if (settings.ReducedMotion || duration == 0)
            _from = _target;
        var value = Sample(timeSeconds);
        var end = _started + duration;
        var running = _from != _target && timeSeconds < end;
        var firstPlay = _started + (settings.DelaySeconds - (settings.Repeat?.StartOffsetSeconds ?? 0));
        var next = Math.Min(end, Math.Max(firstPlay, timeSeconds + settings.FrameIntervalSeconds));
        return new(value, running, running ? next : null);
    }
    internal float Sample(double time)
    {
        var elapsed = time - _started;
        if (!_configured || _from == _target || _options.ReducedMotion || time >= _started + _options.TotalDurationSeconds)
            return _target;
        var playTime = _options.PlayTime(elapsed) - _options.DelaySeconds;
        var progress = _options.DurationSeconds == 0 ? (playTime >= 0 ? 1f : 0f)
            : (float)Math.Clamp(playTime / _options.DurationSeconds, 0, 1);
        float value;
        if (_options.Keyframes is { } keyframes)
        {
            value = keyframes.SampleValue(progress, _options.Easing, _from, _target, _keyframeTangents);
        }
        else
        {
            var eased = _options.CustomProgress is { } sample && progress is > 0 and < 1 ? sample(progress)
                : _options.Curve is { } curve ? curve.Evaluate(progress) : UiAnimationCurve.Evaluate(progress, _options.Easing);
            value = (float)(_from + ((double)_target - _from) * eased);
        }
        if (!float.IsFinite(value))
            throw new InvalidOperationException("Transition interpolation must remain representable as a finite value.");
        return value;
    }
}

public static class UiAnimationCurve
{
    // A long first-frame build or swapchain change can consume the whole curve before presenting motion.
    // Preserve one nominal step after that initial stall. Later samples continue on the normal UI clock.
    internal static double RebaseDelayedStart(double start, double now, double frameInterval) =>
        now - start > 3 * frameInterval ? now - frameInterval : start;

    public static float Evaluate(float progress, UiAnimationEasing easing)
    {
        if (!float.IsFinite(progress))
            throw new ArgumentOutOfRangeException(nameof(progress));
        progress = Math.Clamp(progress, 0, 1);
        return easing switch
        {
            UiAnimationEasing.Linear => progress,
            UiAnimationEasing.InOutSine => .5f - MathF.Cos(MathF.PI * progress) * .5f,
            UiAnimationEasing.OutCubic => 1 - MathF.Pow(1 - progress, 3),
            _ => throw new ArgumentOutOfRangeException(nameof(easing))
        };
    }
}

public sealed partial class UiImmediateContext
{
    private bool InitialAnimationFrameDelayed => MathF.Max(_state.PreviousFrameWorkTimeMs, _state.SubmitTimeMs) > 50;

    /// <summary>Samples an owned transition and declares only its finite next deadline.</summary>
    public float AnimateFloat(ref UiFloatTransition transition, float target, UiTransitionOptions? options = null)
        => AnimateFloatFrame(ref transition, target, options).Value;

    internal UiTransitionFrame AnimateFloatFrame(ref UiFloatTransition transition, float target, UiTransitionOptions? options = null)
    {
        EnsureNotMeasuring();
        var frame = transition.Update(target, _state.TimeSeconds, options, InitialAnimationFrameDelayed);
        if (frame.NextFrameTimeSeconds is { } deadline)
            RequestFrameAt(deadline);
        return frame;
    }
}
