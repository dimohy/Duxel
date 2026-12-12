using Duxel.Core;

namespace Duxel.Material3;

internal sealed class MaterialNavigationDrawerMotion(Material3MotionScheme scheme, Material3ExpressiveMotion? custom = null)
    : IUiOverlayMotion, IUiDrawerAnchorMotion
{
    internal static readonly MaterialNavigationDrawerMotion Standard = new(Material3MotionScheme.Standard);
    private readonly MaterialTimedSpring _spatial = new(scheme.DefaultSpatial!.Value);
    private readonly MaterialTimedSpring _hide = new(scheme.FastEffects!.Value);

    public UiOverlayMotionTiming EntryTiming(UiOverlayMotionSample initial, UiVector2 closedOffset) =>
        new(Duration(initial.Translation.X, 0, initial.TranslationVelocity.X, opening: true, initial.SettlingGesture));

    public UiOverlayMotionTiming ExitTiming(UiOverlayMotionSample initial, UiVector2 closedOffset) =>
        new(Duration(initial.Translation.X, closedOffset.X, initial.TranslationVelocity.X, opening: false, initial.SettlingGesture));

    public double Duration(float from, float to, float velocity, bool opening, bool settlingGesture)
    {
        if (custom is { } motion)
        {
            var timing = opening || settlingGesture ? motion.Spatial : motion.Effects;
            return timing.ReducedMotion ? 0 : timing.DurationSeconds;
        }
        return (opening || settlingGesture ? _spatial : _hide).Duration(from, to, velocity);
    }

    public float Position(double elapsed, float from, float to, float velocity, bool opening, bool settlingGesture)
    {
        if (custom is { } motion)
        {
            var timing = opening || settlingGesture ? motion.Spatial : motion.Effects;
            var duration = timing.ReducedMotion ? 0 : timing.DurationSeconds;
            if (elapsed >= duration)
                return to;
            var fraction = (float)(elapsed / duration);
            var progress = timing.Curve?.Evaluate(fraction) ?? UiAnimationCurve.Evaluate(fraction, timing.Easing);
            return (float)(from + (to - from) * progress);
        }
        return (opening || settlingGesture ? _spatial : _hide).Position(elapsed, from, to, velocity, double.PositiveInfinity);
    }

    public UiOverlayMotionSample Enter(double elapsed, UiOverlayMotionSample initial, UiVector2 closedOffset, UiOverlayMotionTiming timing) =>
        SampleOverlay(elapsed, initial, closedOffset.X, opening: true, timing);

    public UiOverlayMotionSample Exit(double elapsed, UiOverlayMotionSample initial, UiVector2 closedOffset, UiOverlayMotionTiming timing) =>
        SampleOverlay(elapsed, initial, closedOffset.X, opening: false, timing);

    private UiOverlayMotionSample SampleOverlay(double elapsed, UiOverlayMotionSample initial, float closedOffset, bool opening,
        UiOverlayMotionTiming timing)
    {
        var target = opening ? 0 : closedOffset;
        var position = elapsed >= timing.Primary ? target : Position(elapsed, initial.Translation.X, target,
            initial.TranslationVelocity.X, opening, initial.SettlingGesture);
        var scrim = closedOffset != 0 ? Math.Clamp(1 - position / closedOffset, 0, 1) : opening ? 1 : 0;
        return new(1, 1, scrim, new(position, 0));
    }
}
