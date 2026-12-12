using Duxel.Core;

namespace Duxel.Material3;

internal readonly record struct ChipIconPresence(float Width, float Opacity)
{
    internal static ChipIconPresence Immediate(bool visible) => visible ? new(1, 1) : default;
}

internal struct ChipIconMotion
{
    private MaterialEffectsSpring _width, _opacity;
    internal bool Settled => _width.Settled && _opacity.Settled;

    internal ChipIconPresence Update(double time, bool visible, bool snap, bool expressiveShape, in UiTheme theme)
    {
        var fastSpatial = visible || expressiveShape;
        var width = _width.Advance(time, visible ? 1 : 0, snap,
            Material3Theme.Spring(theme, fastSpatial ? Material3SpringRole.FastSpatial : Material3SpringRole.DefaultEffects), .002, .02);
        var opacity = _opacity.Advance(time, visible ? 1 : 0, snap, Material3Theme.Spring(theme,
            expressiveShape ? Material3SpringRole.DefaultEffects : visible ? Material3SpringRole.SlowEffects : Material3SpringRole.FastEffects), .002, .02);
        return new(Math.Clamp(width, 0, 1), Math.Clamp(opacity, 0, 1));
    }
}
