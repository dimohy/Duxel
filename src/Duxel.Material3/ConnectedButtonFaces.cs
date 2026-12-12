using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Optional logical corners for a connected button's resting, pressed and checked shapes.</summary>
[UiDslOptions]
public sealed record Material3ConnectedButtonShapes(Material3SurfaceCorners? Rest = null,
    Material3SurfaceCorners? Pressed = null, Material3SurfaceCorners? Checked = null);

public static partial class Material
{
    private sealed class GroupButtonFace(Material3ConnectedButtonShapes? shapes, bool connected, bool reducedMotion)
    {
        private MaterialEffectsSpring _topStart, _topEnd, _bottomEnd, _bottomStart;
        internal bool AtStart { get; set; }
        internal bool AtEnd { get; set; }

        internal UiCornerRadii Sample(UiControlContext context, UiRect bounds, bool pressed, bool? selection)
        {
            var inset = MathF.Min(4, bounds.Height * .5f);
            var size = new UiVector2(bounds.Width, bounds.Height - inset * 2);
            var full = MathF.Min(size.X, size.Y) * .5f;
            var selected = selection == true;
            var custom = pressed ? shapes?.Pressed : selected ? shapes?.Checked : shapes?.Rest;
            var rtl = context.RightToLeft;
            var inner = connected ? pressed ? 4 : selected ? full : 8
                : selection.HasValue ? pressed ? 8 : selected ? 12 : full : full;
            var start = connected && AtStart ? full : inner;
            var end = connected && AtEnd ? full : inner;
            var target = custom?.Resolve(size, rightToLeft: false) ?? new UiCornerRadii(start, end, end, start).Fit(size);
            var ui = context.Immediate;
            var now = ui.GetTime();
            var snap = reducedMotion || context.ReducedToggleMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
            var (damping, stiffness) = Material3Theme.Spring(context.Theme, Material3SpringRole.FastSpatial);
            var result = new UiCornerRadii(Advance(ref _topStart, target.TopLeft), Advance(ref _topEnd, target.TopRight),
                Advance(ref _bottomEnd, target.BottomRight), Advance(ref _bottomStart, target.BottomLeft));
            if (!_topStart.Settled || !_topEnd.Settled || !_bottomEnd.Settled || !_bottomStart.Settled)
                ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
            if (rtl && custom?.MirrorInRightToLeft != false)
                result = new(result.TopRight, result.TopLeft, result.BottomLeft, result.BottomRight);
            return result.Fit(size);

            float Advance(ref MaterialEffectsSpring spring, float radius)
                => MathF.Max(0, spring.Advance(now, radius, snap, damping, stiffness, .02, .1));
        }
    }
}
