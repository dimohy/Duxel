using Duxel.Core;

namespace Duxel.Material3;

internal sealed class MaterialTooltipMotion(MaterialSpringCurve spatial, double settleTime) : IUiOverlayMotion
{
    internal static readonly MaterialTooltipMotion Standard = new(new(.9, 1400), .24);
    internal static readonly MaterialTooltipMotion Expressive = new(new(.6, 800), .34);
    private static readonly MaterialSpringCurve FastEffects = new(1, 3800);
    private const double EffectsSettleTime = .18;

    public double EntryDuration => settleTime;
    public double ExitDuration => settleTime;

    public UiOverlayMotionSample Enter(double elapsed, UiOverlayMotionSample initial)
        => Sample(elapsed, initial, 1, 1);

    public UiOverlayMotionSample Exit(double elapsed, UiOverlayMotionSample initial, UiVector2 closedOffset)
        => Sample(elapsed, initial, .8f, 0);

    private UiOverlayMotionSample Sample(double elapsed, UiOverlayMotionSample initial, float scale, float opacity)
        => new(elapsed < settleTime ? scale + (float)spatial.Sample(initial.Scale - scale, 0, elapsed).Position : scale,
            elapsed < EffectsSettleTime ? Math.Clamp(opacity + (float)FastEffects.Sample(initial.Opacity - opacity, 0, elapsed).Position, 0, 1) : opacity, 0);
}
