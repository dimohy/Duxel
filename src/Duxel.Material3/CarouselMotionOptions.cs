using Duxel.Core;

namespace Duxel.Material3;

public enum Material3CarouselSnap { Spring, Tween }
public enum Material3CarouselDecay { Spline, Exponential }

/// <summary>Overrides how a carousel decelerates and settles after a release.</summary>
[UiDslOptions]
public sealed record Material3CarouselMotionOptions(Material3CarouselSnapOptions? Snap = null, Material3CarouselDecayOptions? Decay = null)
{
    internal void Validate()
    {
        Snap?.Validate();
        Decay?.Validate();
    }
}

/// <summary>Spring parameters or timing for settling at the selected card.</summary>
[UiDslOptions]
public sealed record Material3CarouselSnapOptions(Material3CarouselSnap Kind = Material3CarouselSnap.Spring,
    float? DurationSeconds = null, UiAnimationEasing Easing = UiAnimationEasing.OutCubic,
    float? Stiffness = null, float? DampingRatio = null)
{
    /// <summary>Optional C# tween progress. Its input is normalized elapsed time.</summary>
    public Func<double, double>? Progress { get; init; }

    internal UiTransitionOptions ToTween(bool reducedMotion) => new(DurationSeconds ?? .24f, Easing, reducedMotion)
    {
        CustomProgress = Progress
    };

    internal void Validate()
    {
        if (!Enum.IsDefined(Kind) || !Enum.IsDefined(Easing))
            throw new ArgumentOutOfRangeException(nameof(Material3CarouselSnapOptions));
        if (DurationSeconds is { } duration && (!float.IsFinite(duration) || duration < 0))
            throw new ArgumentOutOfRangeException(nameof(DurationSeconds));
        if (Stiffness is { } stiffness && (!float.IsFinite(stiffness) || stiffness <= 0))
            throw new ArgumentOutOfRangeException(nameof(Stiffness));
        if (DampingRatio is { } damping && (!float.IsFinite(damping) || damping <= 0))
            throw new ArgumentOutOfRangeException(nameof(DampingRatio));
        if (Kind == Material3CarouselSnap.Spring && (DurationSeconds.HasValue || Progress is not null) ||
            Kind == Material3CarouselSnap.Tween && (Stiffness.HasValue || DampingRatio.HasValue))
            throw new ArgumentException("Choose tween timing or spring parameters to match the snap kind.");
    }
}

/// <summary>A pure, monotonic decay timeline expressed in signed logical pixels.</summary>
public readonly record struct Material3CarouselDecayTimeline(double DurationSeconds, Func<double, double> Displacement);

/// <summary>Configures inertia before a snap or during free scroll.</summary>
[UiDslOptions]
public sealed record Material3CarouselDecayOptions(Material3CarouselDecay Kind = Material3CarouselDecay.Spline, float FrictionMultiplier = 1)
{
    /// <summary>Optional C# factory that receives signed logical pixels per second.</summary>
    public Func<float, Material3CarouselDecayTimeline>? CreateTimeline { get; init; }

    internal void Validate()
    {
        if (!Enum.IsDefined(Kind))
            throw new ArgumentOutOfRangeException(nameof(Kind));
        if (!float.IsFinite(FrictionMultiplier) || FrictionMultiplier <= 0)
            throw new ArgumentOutOfRangeException(nameof(FrictionMultiplier));
    }

    internal MaterialScrollDecay Create(float velocity)
    {
        if (!MaterialScrollDecay.AcceptsVelocity(velocity))
            return default;
        if (CreateTimeline is not { } create)
            return new(velocity, FrictionMultiplier, Kind == Material3CarouselDecay.Exponential);
        var timeline = create(velocity);
        var decay = new MaterialScrollDecay(timeline.DurationSeconds, timeline.Displacement);
        if (decay.Distance * velocity < 0)
            throw new InvalidOperationException("A custom carousel decay must follow the release direction.");
        return decay;
    }
}
