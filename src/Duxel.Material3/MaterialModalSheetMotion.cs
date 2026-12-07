using Duxel.Core;

namespace Duxel.Material3;

internal sealed class MaterialModalSheetMotion(bool expressive, Material3ExpressiveMotion? custom = null) : IUiOverlayMotion
{
    internal static readonly MaterialModalSheetMotion Standard = new(false);
    internal static readonly MaterialModalSheetMotion Expressive = new(true);
    private static readonly MaterialSpringCurve FastEffects = new(1, MaterialSheetMotion.FastEffectsStiffness);
    private static readonly MaterialSpringCurve DefaultEffects = new(1, 1600);
    private const double FastEffectsEnd = .24;
    private const double DefaultEffectsEnd = .36;
    private readonly MaterialSpringCurve _spatial = expressive
        ? new(MaterialSheetMotion.ExpressiveDamping, MaterialSheetMotion.ExpressiveStiffness)
        : new(MaterialSheetMotion.StandardDamping, MaterialSheetMotion.StandardStiffness);
    private readonly double _spatialEnd = expressive ? .85 : .6;

    public double EntryDuration => custom is { } motion
        ? Math.Max(Duration(motion.Spatial), Duration(motion.Effects)) : _spatialEnd;
    public double ExitDuration => custom is { } motion ? Duration(motion.Effects) : DefaultEffectsEnd;

    public UiOverlayMotionSample Enter(double elapsed, UiOverlayMotionSample initial)
    {
        var travel = custom is { } motion ? TweenProgress(motion.Spatial, elapsed, allowOvershoot: true)
            : Progress(_spatial, _spatialEnd, elapsed, allowOvershoot: true);
        var scrim = custom is { } effects ? TweenProgress(effects.Effects, elapsed)
            : Progress(DefaultEffects, DefaultEffectsEnd, elapsed);
        return new(1, 1, initial.BackdropOpacity + (1 - initial.BackdropOpacity) * scrim,
            new(0, initial.Translation.Y * (1 - travel)));
    }

    public UiOverlayMotionSample Exit(double elapsed, UiOverlayMotionSample initial, UiVector2 closedOffset)
    {
        var travel = custom is { } motion ? TweenProgress(motion.Effects, elapsed)
            : Progress(FastEffects, FastEffectsEnd, elapsed);
        var scrim = custom.HasValue ? travel : Progress(DefaultEffects, DefaultEffectsEnd, elapsed);
        return new(1, 1, initial.BackdropOpacity * (1 - scrim),
            new(0, initial.Translation.Y + (closedOffset.Y - initial.Translation.Y) * travel));
    }

    private static float Progress(MaterialSpringCurve curve, double duration, double elapsed, bool allowOvershoot = false)
        => elapsed >= duration ? 1 : Math.Clamp(1 + (float)curve.Sample(-1, 0, elapsed).Position, 0,
            allowOvershoot ? float.PositiveInfinity : 1);

    private static double Duration(UiTransitionOptions options) => options.ReducedMotion ? 0 : options.DurationSeconds;

    private static float TweenProgress(UiTransitionOptions options, double elapsed, bool allowOvershoot = false)
    {
        var duration = Duration(options);
        if (elapsed >= duration)
            return 1;
        var fraction = (float)(elapsed / duration);
        return (float)Math.Clamp(options.Curve?.Evaluate(fraction) ?? UiAnimationCurve.Evaluate(fraction, options.Easing), 0,
            allowOvershoot ? float.MaxValue : 1);
    }
}
