using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Optional logical corners for a connected button's resting, pressed and checked shapes.</summary>
[UiDslOptions]
public sealed record Material3ConnectedButtonShapes(Material3SurfaceCorners? Rest = null,
    Material3SurfaceCorners? Pressed = null, Material3SurfaceCorners? Checked = null);

public static partial class Material
{
    private sealed class ConnectedButtonFace(Material3ConnectedButtonShapes? shapes, bool reducedMotion)
    {
        private MaterialEffectsSpring _topLeft, _topRight, _bottomRight, _bottomLeft;
        internal bool AtStart { get; set; }
        internal bool AtEnd { get; set; }

        internal UiCornerRadii Sample(UiControlContext context, UiRect bounds, bool pressed, bool selected)
        {
            var inset = MathF.Min(4, bounds.Height * .5f);
            var size = new UiVector2(bounds.Width, bounds.Height - inset * 2);
            var full = MathF.Min(size.X, size.Y) * .5f;
            var custom = pressed ? shapes?.Pressed : selected ? shapes?.Checked : shapes?.Rest;
            var rtl = context.RightToLeft;
            var inner = pressed ? 4 : selected ? full : 8;
            var left = (rtl ? AtEnd : AtStart) ? full : inner;
            var right = (rtl ? AtStart : AtEnd) ? full : inner;
            var target = custom?.Resolve(size, rtl) ?? new UiCornerRadii(left, right, right, left).Fit(size);
            var ui = context.Immediate;
            var now = ui.GetTime();
            var snap = reducedMotion || context.ReducedToggleMotion || ui.HostPrefersReducedMotion || context.Theme.ForcedColors.HasValue;
            var expressive = Material3Theme.IsExpressive(context.Theme);
            var damping = expressive ? .6 : .9;
            var stiffness = expressive ? 800 : 1400;
            var result = new UiCornerRadii(Advance(ref _topLeft, target.TopLeft), Advance(ref _topRight, target.TopRight),
                Advance(ref _bottomRight, target.BottomRight), Advance(ref _bottomLeft, target.BottomLeft));
            if (!_topLeft.Settled || !_topRight.Settled || !_bottomRight.Settled || !_bottomLeft.Settled)
                ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
            return result.Fit(size);

            float Advance(ref MaterialEffectsSpring spring, float radius)
                => MathF.Max(0, spring.Advance(now, radius, snap, damping, stiffness, .02, .1));
        }
    }
}
