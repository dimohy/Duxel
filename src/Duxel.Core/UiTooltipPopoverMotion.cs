using System.Numerics;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal void PrepareTooltipOpening(UiPopoverInputState input)
    {
        if (input.TooltipMotion is not null)
            input.TooltipEntryFrom = ResolveOverlayEntry(input, new(.8f, 0, 0));
    }

    internal void PrepareTooltipClosing(UiPopoverInputState input)
    {
        if (input.TooltipMotion is not { } profile || input.TooltipSurfacePaint is not { } paint)
            return;
        if (input.TooltipLastMotion.Opacity <= 0 || paint.For(this).Content is null)
            return;
        input.TooltipSurfacePaint = null;
        CancelOverlayExit(input);
        (_overlayExits ??= []).Add(new(input, paint, input.TooltipNaturalBounds, default, input.Tier,
            input.TooltipLastMotion, profile.ExitDuration, .8f, default, default, motionProfile: profile));
    }

    private void CancelOtherTooltipExits(UiPopoverInputState input)
    {
        if (input.TooltipGroup is not { } group || _overlayExits is not { } exits)
            return;
        for (var i = exits.Count - 1; i >= 0; i--)
        {
            var exit = exits[i];
            if (exit.Owner is not UiPopoverInputState tooltip || !ReferenceEquals(group, tooltip.TooltipGroup))
                continue;
            exit.Dispose();
            exits.RemoveAt(i);
        }
    }

    private Matrix3x2 SampleTooltipEntry(UiPopoverInputState input, IUiOverlayMotion profile, UiRect bounds,
        bool opened, out float opacity)
    {
        var now = _state.TimeSeconds;
        if (opened)
            input.EnterStartedAt = now;
        else if (InitialAnimationFrameDelayed && input.EnterStartedAt is { } initial && input.TooltipLastMotion == input.TooltipEntryFrom)
            input.EnterStartedAt = UiAnimationCurve.RebaseDelayedStart(initial, now, UiTransitionOptions.DefaultFrameIntervalSeconds);
        UiOverlayMotionSample motion;
        if (input.EnterStartedAt is { } start && now < start + profile.EntryDuration)
        {
            motion = profile.Enter(now - start, input.TooltipEntryFrom);
            input.MotionNextAt = Math.Min(start + profile.EntryDuration, now + UiTransitionOptions.DefaultFrameIntervalSeconds);
        }
        else
        {
            motion = new(1, 1, 0);
            input.ResetMotion();
        }
        input.TooltipNaturalBounds = bounds;
        input.TooltipLastMotion = motion;
        opacity = motion.Opacity;
        return Matrix3x2.CreateScale(motion.Scale, new Vector2(bounds.X + bounds.Width * .5f, bounds.Y + bounds.Height * .5f));
    }
}
