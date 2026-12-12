using Duxel.Core;

namespace Duxel.Material3;

internal sealed class MaterialModalSheetMotion(Material3MotionScheme scheme, Material3ExpressiveMotion? custom = null) : IUiOverlayMotion
{
    internal static readonly MaterialModalSheetMotion Standard = new(Material3MotionScheme.Standard);
    private readonly MaterialTimedSpring _spatial = new(scheme.DefaultSpatial!.Value);
    private readonly MaterialTimedSpring _hide = new(scheme.FastEffects!.Value);
    private readonly MaterialTimedSpring _scrim = new(scheme.DefaultEffects!.Value);

    public UiOverlayMotionTiming EntryTiming(UiOverlayMotionSample initial, UiVector2 closedOffset) => custom is { } motion
        ? new(Duration(motion.Spatial), Duration(motion.Effects))
        : new(_spatial.Duration(initial.Translation.Y, 0, initial.TranslationVelocity.Y), _scrim.Duration(initial.BackdropOpacity, 1));

    public UiOverlayMotionTiming ExitTiming(UiOverlayMotionSample initial, UiVector2 closedOffset) => custom is { } motion
        ? new(Duration(initial.SettlingGesture ? motion.Spatial : motion.Effects), Duration(motion.Effects))
        : new((initial.SettlingGesture ? _spatial : _hide).Duration(initial.Translation.Y, closedOffset.Y, initial.TranslationVelocity.Y),
            _scrim.Duration(initial.BackdropOpacity, 0));

    public UiOverlayMotionSample Enter(double elapsed, UiOverlayMotionSample initial, UiVector2 closedOffset, UiOverlayMotionTiming timing)
    {
        var position = custom is { } motion ? initial.Translation.Y * (1 - TweenProgress(motion.Spatial, elapsed, allowOvershoot: true))
            : _spatial.Position(elapsed, initial.Translation.Y, 0, initial.TranslationVelocity.Y, timing.Primary);
        var scrim = custom is { } effects ? initial.BackdropOpacity + (1 - initial.BackdropOpacity) * TweenProgress(effects.Effects, elapsed)
            : Math.Clamp(_scrim.Position(elapsed, initial.BackdropOpacity, 1, 0, timing.Secondary), 0, 1);
        return new(1, 1, scrim, new(0, position));
    }

    public UiOverlayMotionSample Exit(double elapsed, UiOverlayMotionSample initial, UiVector2 closedOffset, UiOverlayMotionTiming timing)
    {
        var from = initial.Translation.Y;
        var to = closedOffset.Y;
        var position = custom is { } motion
            ? from + (to - from) * TweenProgress(initial.SettlingGesture ? motion.Spatial : motion.Effects, elapsed, allowOvershoot: initial.SettlingGesture)
            : (initial.SettlingGesture ? _spatial : _hide).Position(elapsed, from, to, initial.TranslationVelocity.Y, timing.Primary);
        var scrim = custom is { } effects ? initial.BackdropOpacity * (1 - TweenProgress(effects.Effects, elapsed))
            : Math.Clamp(_scrim.Position(elapsed, initial.BackdropOpacity, 0, 0, timing.Secondary), 0, 1);
        return new(1, 1, scrim, new(0, position));
    }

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
