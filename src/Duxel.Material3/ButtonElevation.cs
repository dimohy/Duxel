using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static readonly Material3ButtonElevation RaisedButtonElevation = new(1, 1, 1, 3);
    private static readonly Material3ButtonElevation FlatButtonElevation = new(Hovered: 1);

    private static bool ValidButtonElevation(Material3ButtonElevation? elevation)
        => elevation is null || ValidSurfaceDimension(elevation.Resting) && ValidSurfaceDimension(elevation.Pressed) &&
            ValidSurfaceDimension(elevation.Focused) && ValidSurfaceDimension(elevation.Hovered) &&
            ValidSurfaceDimension(elevation.Disabled);

    private struct ButtonElevationMotion
    {
        private static readonly UiInteraction[] Kinds = [UiInteraction.Hover, UiInteraction.Focus, UiInteraction.Press];
        private static readonly UiInteraction[] DragKinds = [UiInteraction.Hover, UiInteraction.Focus, UiInteraction.Press, UiInteraction.Drag];
        private SurfaceElevationTransition _elevation;
        private MaterialInteractionOrder _order;
        private UiBoxShadow? _outlineShadow;

        internal void Paint(UiControlContext context, UiRect surface, UiRoundedSurfaceStyle shape,
            Material3ButtonElevation? levels, UiButtonInteraction interaction, UiInteraction external, bool reducedMotion,
            float? draggedElevation = null)
        {
            if (levels is null)
                return;
            var ui = context.Immediate;
            var forced = context.Theme.ForcedColors.HasValue;
            var flags = (interaction.Held ? UiInteraction.Press : UiInteraction.None)
                | (interaction.Hovered && !ui.IsTouchContact ? UiInteraction.Hover : UiInteraction.None)
                | (interaction.Focused ? UiInteraction.Focus : UiInteraction.None);
            var previous = _order.Current;
            var supported = UiInteraction.Hover | UiInteraction.Focus | UiInteraction.Press;
            if (draggedElevation.HasValue)
                supported |= UiInteraction.Drag;
            var current = _order.Update(context.IsEnabled && !forced && ui.IsHostWindowActive
                ? (flags | external) & supported : UiInteraction.None, draggedElevation.HasValue ? DragKinds : Kinds);
            var target = forced ? 0 : !context.IsEnabled ? levels.Disabled : current switch
            {
                UiInteraction.Press => levels.Pressed,
                UiInteraction.Focus => levels.Focused,
                UiInteraction.Hover => levels.Hovered,
                UiInteraction.Drag => draggedElevation.GetValueOrDefault(),
                _ => levels.Resting
            };
            var snap = reducedMotion || ui.HostPrefersReducedMotion || !context.IsEnabled || forced;
            var elevation = _elevation.Sample(ui, previous, current, target, snap);
            if (elevation <= 0 || !context.IsPresentationPass)
                return;

            var shadow = MaterialSurfaceShadow(elevation);
            if (shape.Polygon is null)
                context.SoftBoxShadow(shadow, surface, shape.FitRadius(surface), shape.Corners, shape.CutCorners);
            else
            {
                (_outlineShadow ??= new(shadow)).Options = shadow;
                shape.PaintShadow(context, surface, _outlineShadow);
            }
        }

        internal void Dispose() => _outlineShadow?.Dispose();
    }

    private struct SurfaceElevationTransition
    {
        private static readonly UiTransitionOptions Enter = new(.12) { Curve = new(.4, 0, .2, 1) };
        private static readonly UiTransitionOptions Exit = new(.15) { Curve = new(.4, 0, .6, 1) };
        private UiFloatTransition _elevation;
        private UiTransitionOptions? _timing;

        internal float Sample(UiImmediateContext ui, UiInteraction previous, UiInteraction current, float target, bool snap)
        {
            if (previous != current)
                _timing = current != UiInteraction.None ? Enter : previous == UiInteraction.Hover ? Exit with { DurationSeconds = .12 } : Exit;
            return ui.AnimateFloat(ref _elevation, target, (_timing ?? Enter) with { ReducedMotion = snap });
        }
    }
}
