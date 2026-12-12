using System.Numerics;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private static bool ContainsPopup(UiRect viewport, UiRect popup) =>
        popup.X >= viewport.X && popup.Y >= viewport.Y &&
        popup.X + popup.Width <= viewport.X + viewport.Width && popup.Y + popup.Height <= viewport.Y + viewport.Height;

    private UiOwnedMenuPopupLayout? ResolveNativePopover(UiPopoverInputState input, UiPopupLayout layout,
        UiPopoverSurfaceOverrides? surface, UiRect display, string id, bool forcedColors, bool bitmapPresentation)
    {
        var body = layout.Bounds;
        var extent = layout.Arrow is { } arrow ? UiPopupCaretOutline.IncludeTip(body, arrow.Tip) : body;
        if (extent is not { Width: > 0, Height: > 0 } || ContainsPopup(display, extent))
            return null;
        var animate = input.TooltipMotion is not null && HostSupportsOwnedMenuPopupMotion;
        if (bitmapPresentation)
            return UiOwnedMenuPopupLayout.Create(id, extent, null, ContentScale, animate, bitmapPresentation: true,
                capturePolicy: input.PaintCapturePolicy);

        surface ??= UiFluentPopoverPresentation.NativeSurface(ControlFluentColorScheme);
        var radius = surface.Value.CornerRadius;
        var corners = surface?.Corners;
        var outline = surface?.Polygon;
        if (layout.Arrow is { } caret)
        {
            var rounded = corners ?? new UiCornerRadii(radius, radius, radius, radius).Fit(new(body.Width, body.Height));
            outline = surface?.JoinedPolygon ?? input.Paint.CaretOutline(body, rounded, caret);
        }
        var style = new UiRoundedSurfaceStyle(default, default, radius,
            forcedColors ? default : surface?.Shadow ?? default, default,
            RoundBottomCorners: true, Corners: corners, Polygon: outline);
        return UiOwnedMenuPopupLayout.Create(id, extent, style, ContentScale, animate, capturePolicy: input.PaintCapturePolicy);
    }

    private static Vector2 TooltipScaleOrigin(UiRect body) => new(body.X + body.Width * .5f, body.Y + body.Height * .5f);

    internal void PrepareTooltipOpening(UiPopoverInputState input)
    {
        if (input.TooltipMotion is not null)
            input.TooltipEntryFrom = ResolveOverlayEntry(input, new(.8f, 0, 0));
    }

    internal void PrepareTooltipClosing(UiPopoverInputState input)
    {
        if (input.TooltipMotion is not { } profile || input.TooltipSurfacePaint is not { } paint
            || input.NativeTooltip.HasValue && (!HostSupportsOwnedMenuPopupMotion || input.NativePresentation is not { Submitted: true }))
            return;
        if (input.TooltipLastMotion.Opacity <= 0 || paint.For(this).Content is null)
            return;
        input.TooltipSurfacePaint = null;
        CancelOverlayExit(input);
        var timing = profile.ExitTiming(input.TooltipLastMotion, default);
        (_overlayExits ??= []).Add(new(input, paint, input.TooltipNaturalBounds, default, input.Tier,
            input.TooltipLastMotion, timing.Duration, .8f, default, default, motionProfile: profile, timing: timing)
        {
            NativePopup = input.NativeTooltip
        });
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
        if (opened || input.NativePresentation is { Submitted: false } && input.EnterStartedAt.HasValue)
            input.EnterStartedAt = now;
        else if (InitialAnimationFrameDelayed && input.EnterStartedAt is { } initial && input.TooltipLastMotion == input.TooltipEntryFrom)
            input.EnterStartedAt = UiAnimationCurve.RebaseDelayedStart(initial, now, UiTransitionOptions.DefaultFrameIntervalSeconds);
        UiOverlayMotionSample motion;
        var timing = input.EnterStartedAt.HasValue ? input.GetEntryTiming(profile, input.TooltipEntryFrom) : default;
        if (input.EnterStartedAt is { } start && now < start + timing.Duration)
        {
            motion = profile.Enter(now - start, input.TooltipEntryFrom, default, timing);
            input.MotionNextAt = Math.Min(start + timing.Duration, now + UiTransitionOptions.DefaultFrameIntervalSeconds);
        }
        else
        {
            motion = new(1, 1, 0);
            input.ResetMotion();
        }
        input.TooltipNaturalBounds = bounds;
        input.TooltipLastMotion = motion;
        opacity = motion.Opacity;
        return Matrix3x2.CreateScale(motion.Scale, TooltipScaleOrigin(bounds));
    }
}
