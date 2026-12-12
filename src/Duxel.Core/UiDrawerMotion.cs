namespace Duxel.Core;

internal readonly record struct UiOverlayMotionTiming(double Primary, double Secondary = 0)
{
    internal double Duration => Math.Max(Primary, Secondary);
}

internal interface IUiOverlayMotion
{
    UiOverlayMotionTiming EntryTiming(UiOverlayMotionSample initial, UiVector2 closedOffset);
    UiOverlayMotionTiming ExitTiming(UiOverlayMotionSample initial, UiVector2 closedOffset);
    UiOverlayMotionSample Enter(double elapsed, UiOverlayMotionSample initial, UiVector2 closedOffset, UiOverlayMotionTiming timing);
    UiOverlayMotionSample Exit(double elapsed, UiOverlayMotionSample initial, UiVector2 closedOffset, UiOverlayMotionTiming timing);
}

internal interface IUiDrawerAnchorMotion
{
    double Duration(float from, float to, float velocity, bool opening, bool settlingGesture);
    float Position(double elapsed, float from, float to, float velocity, bool opening, bool settlingGesture);
}

internal static class UiDrawerMotion
{
    internal const double DurationSeconds = .25;
    internal static readonly UiCubicBezier Entry = new(0, 0, 0, 1);
    internal static UiOverlayMotionSample Sample(double elapsed, UiOverlayMotionSample from)
    {
        var progress = Math.Clamp(elapsed / DurationSeconds, 0, 1);
        var surface = (float)Entry.Evaluate(progress);
        return new(1, from.Opacity + (1 - from.Opacity) * surface,
            from.BackdropOpacity + (1 - from.BackdropOpacity) * (float)UiDialogMotion.Backdrop.Evaluate(progress),
            new(from.Translation.X * (1 - surface), from.Translation.Y * (1 - surface)));
    }
}
public sealed partial class UiImmediateContext
{
    internal void PrepareDrawerOpening(UiDrawerInputState input)
    {
        input.EntryFrom = ResolveOverlayEntry(input, new(1, 1, 0, input.ClosedOffset));
    }
    internal void PrepareDrawerClosing(UiDrawerInputState input)
    {
        if (!input.MotionEnabled || input.Inline || input.SurfacePaint is not { } paint) return;
        input.SurfacePaint = null;
        if (input.LastMotion.Opacity <= 0 || paint.For(this).Content is null) { paint.Dispose(); return; }
        CancelOverlayExit(input);
        var profile = input.OverlayMotion;
        var timing = profile?.ExitTiming(input.LastMotion, input.ClosedOffset) ?? default;
        // The frozen surface may still sample the counter-scaled body until the exit is retired.
        var bodyPaint = input.BackBodyPaint;
        input.BackBodyPaint = null;
        var exit = new UiOverlayExitPaint(input, paint, input.NaturalBounds, input.BackdropColor, input.Tier,
            input.LastMotion, profile is null ? UiDrawerMotion.DurationSeconds : timing.Duration, 1, UiDialogMotion.Exit,
            UiDialogMotion.Backdrop, input.ClosedOffset, profile, input.BackTransform, bodyPaint, timing)
        {
            ReplayViewport = input.OwnedSurfacePaint?.For(this).Content?.Bounds,
            RetainModalInput = input.RetainModalInputDuringExit && input.WasExclusive
        };
        (_overlayExits ??= []).Add(exit);
        RegisterOverlayExitInput(exit);
    }
}
