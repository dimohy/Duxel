using Duxel.Core;

namespace Duxel.Material3;

internal sealed class MaterialTooltipMotion(Material3MotionScheme scheme) : IUiOverlayMotion
{
    internal static readonly MaterialTooltipMotion Standard = new(Material3MotionScheme.Standard);
    private readonly MaterialTimedSpring _spatial = new(scheme.FastSpatial!.Value);
    private readonly MaterialTimedSpring _opacity = new(scheme.FastEffects!.Value);

    public UiOverlayMotionTiming EntryTiming(UiOverlayMotionSample initial, UiVector2 closedOffset) => Timing(initial, 1, 1);
    public UiOverlayMotionTiming ExitTiming(UiOverlayMotionSample initial, UiVector2 closedOffset) => Timing(initial, .8f, 0);

    private UiOverlayMotionTiming Timing(UiOverlayMotionSample initial, float scale, float opacity)
        => new(_spatial.Duration(initial.Scale, scale), _opacity.Duration(initial.Opacity, opacity));

    public UiOverlayMotionSample Enter(double elapsed, UiOverlayMotionSample initial, UiVector2 closedOffset, UiOverlayMotionTiming timing)
        => Sample(elapsed, initial, 1, 1, timing);

    public UiOverlayMotionSample Exit(double elapsed, UiOverlayMotionSample initial, UiVector2 closedOffset, UiOverlayMotionTiming timing)
        => Sample(elapsed, initial, .8f, 0, timing);

    private UiOverlayMotionSample Sample(double elapsed, UiOverlayMotionSample initial, float scale, float opacity, UiOverlayMotionTiming timing)
        => new(_spatial.Position(elapsed, initial.Scale, scale, 0, timing.Primary),
            Math.Clamp(_opacity.Position(elapsed, initial.Opacity, opacity, 0, timing.Secondary), 0, 1), 0);
}
