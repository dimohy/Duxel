using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Positive damping ratio and stiffness in the range of Material's single-precision spring parameters.</summary>
[UiDslOptions]
public readonly record struct Material3SpringSpec(double DampingRatio, double Stiffness)
{
    internal void Validate()
    {
        if (!float.IsFinite((float)DampingRatio) || (float)DampingRatio <= 0)
            throw new ArgumentOutOfRangeException(nameof(DampingRatio));
        if (!float.IsFinite((float)Stiffness) || (float)Stiffness <= 0)
            throw new ArgumentOutOfRangeException(nameof(Stiffness));
    }

    internal UiSpringCurve Curve => new(DampingRatio, Stiffness);
}

internal readonly struct MaterialTimedSpring(Material3SpringSpec spring)
{
    private readonly UiSpringCurve _curve = new((float)spring.DampingRatio, (float)spring.Stiffness);

    internal double Duration(float from, float to, float velocity = 0) =>
        UiSpringDuration.ComposeSeconds((float)spring.Stiffness, (float)spring.DampingRatio, from - to, velocity, .01f);

    internal float Position(double elapsed, float from, float to, float velocity, double duration)
    {
        if (elapsed >= duration)
            return to;
        return _curve.SampleCompose(from, to, velocity, elapsed).Position;
    }
}

internal static class MaterialFloatSpringAnimation
{
    internal static float Advance(this ref UiFloatSpringAnimation animation, double time, float target, bool snap, Material3SpringSpec spring)
        => animation.Advance(time, target, snap, (float)spring.DampingRatio, (float)spring.Stiffness);
}

/// <summary>Spring choices for the six Material motion roles. Unspecified roles inherit the surrounding scheme.</summary>
[UiDslOptions]
public sealed record Material3MotionScheme(Material3SpringSpec? DefaultSpatial = null, Material3SpringSpec? FastSpatial = null,
    Material3SpringSpec? SlowSpatial = null, Material3SpringSpec? DefaultEffects = null, Material3SpringSpec? FastEffects = null,
    Material3SpringSpec? SlowEffects = null)
{
    public static Material3MotionScheme Standard { get; } = new(new Material3SpringSpec(.9, 700), new Material3SpringSpec(.9, 1400),
        new Material3SpringSpec(.9, 300), new Material3SpringSpec(1, 1600), new Material3SpringSpec(1, 3800), new Material3SpringSpec(1, 800));

    public static Material3MotionScheme Expressive { get; } = Standard with
    {
        DefaultSpatial = new Material3SpringSpec(.8, 380), FastSpatial = new Material3SpringSpec(.6, 800),
        SlowSpatial = new Material3SpringSpec(.8, 200)
    };

    internal void Validate()
    {
        DefaultSpatial?.Validate();
        FastSpatial?.Validate();
        SlowSpatial?.Validate();
        DefaultEffects?.Validate();
        FastEffects?.Validate();
        SlowEffects?.Validate();
    }

    internal Material3MotionScheme Resolve(Material3MotionScheme inherited) => new(
        DefaultSpatial ?? inherited.DefaultSpatial, FastSpatial ?? inherited.FastSpatial,
        SlowSpatial ?? inherited.SlowSpatial, DefaultEffects ?? inherited.DefaultEffects,
        FastEffects ?? inherited.FastEffects, SlowEffects ?? inherited.SlowEffects);
}

internal enum Material3SpringRole { DefaultSpatial, FastSpatial, SlowSpatial, DefaultEffects, FastEffects, SlowEffects }

public static partial class Material3Theme
{
    /// <summary>Gets the resolved motion scheme for the current Material theme scope.</summary>
    public static Material3MotionScheme MotionScheme(in UiTheme theme)
        => (theme.DesignPalette as Palette)?.SpringScheme ?? Material3MotionScheme.Standard;

    internal static MaterialModalSheetMotion ModalSheetMotion(in UiTheme theme)
        => (theme.DesignPalette as Palette)?.ModalSheetMotion ?? MaterialModalSheetMotion.Standard;

    internal static MaterialNavigationDrawerMotion DrawerMotion(in UiTheme theme)
        => (theme.DesignPalette as Palette)?.DrawerMotion ?? MaterialNavigationDrawerMotion.Standard;

    internal static MaterialTooltipMotion TooltipMotion(in UiTheme theme)
        => (theme.DesignPalette as Palette)?.TooltipMotion ?? MaterialTooltipMotion.Standard;

    internal static Material3SpringSpec Spring(in UiTheme theme, Material3SpringRole role)
    {
        var scheme = MotionScheme(theme);
        return role switch
        {
            Material3SpringRole.DefaultSpatial => scheme.DefaultSpatial!.Value,
            Material3SpringRole.FastSpatial => scheme.FastSpatial!.Value,
            Material3SpringRole.SlowSpatial => scheme.SlowSpatial!.Value,
            Material3SpringRole.DefaultEffects => scheme.DefaultEffects!.Value,
            Material3SpringRole.FastEffects => scheme.FastEffects!.Value,
            Material3SpringRole.SlowEffects => scheme.SlowEffects!.Value,
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };
    }
}
