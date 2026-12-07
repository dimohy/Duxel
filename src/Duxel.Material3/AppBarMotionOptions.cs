using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Overrides release animation independently for the top and bottom app bars.</summary>
[UiDslOptions]
public sealed record Material3AppBarAnimations(Material3AppBarAnimation? Top = null, Material3AppBarAnimation? Bottom = null)
{
    internal void Validate()
    {
        Top?.Validate();
        Bottom?.Validate();
    }
}

[UiDslOptions]
public sealed record Material3AppBarAnimation(Material3AppBarMotion Mode = Material3AppBarMotion.FlingAndSnap,
    Material3AppBarFlingOptions? Fling = null, Material3AppBarSnapOptions? Snap = null)
{
    internal void Validate()
    {
        if (!Enum.IsDefined(Mode))
            throw new ArgumentOutOfRangeException(nameof(Mode));
        Fling?.Validate();
        Snap?.Validate();
    }
}

public enum Material3AppBarDecay { Spline, Exponential }
public enum Material3AppBarSnap { Spring, Tween }

/// <summary>A custom decay samples signed displacement in logical units at elapsed seconds.</summary>
public readonly record struct Material3AppBarDecayTimeline(double DurationSeconds, Func<double, double> Displacement);

[UiDslOptions]
public sealed record Material3AppBarFlingOptions(Material3AppBarDecay Decay = Material3AppBarDecay.Spline,
    float FrictionMultiplier = 1)
{
    /// <summary>Optional C# decay factory. Its input is signed logical units per second.</summary>
    public Func<float, Material3AppBarDecayTimeline>? CreateTimeline { get; init; }

    internal void Validate()
    {
        if (!Enum.IsDefined(Decay))
            throw new ArgumentOutOfRangeException(nameof(Decay));
        if (!float.IsFinite(FrictionMultiplier) || FrictionMultiplier <= 0)
            throw new ArgumentOutOfRangeException(nameof(FrictionMultiplier));
    }
}

[UiDslOptions]
public sealed record Material3AppBarSnapOptions(Material3AppBarSnap Kind = Material3AppBarSnap.Spring,
    float? DurationSeconds = null, UiAnimationEasing Easing = UiAnimationEasing.OutCubic,
    float? Stiffness = null, float? DampingRatio = null)
{
    /// <summary>Optional C# tween progress function. The input is normalized elapsed time.</summary>
    public Func<double, double>? Progress { get; init; }

    internal void Validate()
    {
        if (!Enum.IsDefined(Kind) || !Enum.IsDefined(Easing))
            throw new ArgumentOutOfRangeException(nameof(Material3AppBarSnapOptions));
        if (Stiffness is { } strength && (!float.IsFinite(strength) || strength <= 0))
            throw new ArgumentOutOfRangeException(nameof(Stiffness));
        if (DampingRatio is { } damping && (!float.IsFinite(damping) || damping <= 0))
            throw new ArgumentOutOfRangeException(nameof(DampingRatio));
        if (DurationSeconds is { } duration && (!float.IsFinite(duration) || duration < 0))
            throw new ArgumentOutOfRangeException(nameof(DurationSeconds));
        if (Kind == Material3AppBarSnap.Spring && (DurationSeconds.HasValue || Progress is not null) ||
            Kind == Material3AppBarSnap.Tween && (Stiffness.HasValue || DampingRatio.HasValue))
            throw new ArgumentException("Choose tween timing or spring parameters to match the snap kind.");
    }
}

internal readonly struct MaterialAppBarFling
{
    private readonly UiSplineFling _spline;
    private readonly Material3AppBarDecayTimeline _custom;
    private readonly double _rate, _distanceScale;

    internal MaterialAppBarFling(float velocity, Material3AppBarFlingOptions? options)
    {
        if (!float.IsFinite(velocity) || MathF.Abs(velocity) <= 1)
            return;
        if (options?.CreateTimeline is { } create)
        {
            _custom = create(velocity);
            if (!double.IsFinite(_custom.DurationSeconds) || _custom.DurationSeconds < 0 ||
                _custom.DurationSeconds > 0 && _custom.Displacement is null)
                throw new InvalidOperationException("A custom app bar decay requires a finite duration and a displacement function.");
            Duration = _custom.DurationSeconds;
        }
        else if (options is { Decay: Material3AppBarDecay.Exponential })
        {
            _rate = 4.2f * Math.Max(.0001, options.FrictionMultiplier);
            _distanceScale = velocity / _rate;
            Duration = Math.Log(Math.Abs(velocity) / .1) / _rate;
        }
        else
        {
            _spline = new(velocity, options?.FrictionMultiplier ?? 1);
            Duration = _spline.Duration;
        }
    }

    internal double Duration { get; }

    internal double Displacement(double elapsed)
    {
        if (elapsed <= 0)
            return 0;
        if (_custom.Displacement is { } sample)
        {
            var value = sample(Math.Min(elapsed, Duration));
            if (!double.IsFinite(value) || Math.Abs(value) > float.MaxValue)
                throw new InvalidOperationException("A custom app bar decay must return a finite, representable distance.");
            return value;
        }
        if (_rate == 0)
            return _spline.Displacement(elapsed);

        var time = Math.Floor(Math.Min(elapsed, Duration) * 1000) / 1000;
        return -_distanceScale * double.ExpM1(-_rate * time);
    }
}
