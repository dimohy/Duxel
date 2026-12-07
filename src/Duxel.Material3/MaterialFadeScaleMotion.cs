using Duxel.Core;

namespace Duxel.Material3;

internal sealed class MaterialFadeScaleMotion(bool expressive, bool initiallyOpen) : IUiMenuPopupMotion
{
    private const float ClosedScale = .8f;
    private MaterialEffectsSpring _scale, _alpha;
    private bool _initialized;

    public UiMenuMotionSample Advance(double time, bool open) => Advance(time, open, snap: false);

    internal UiMenuMotionSample Advance(double time, bool open, bool snap)
    {
        var damping = expressive ? .6 : .9;
        var stiffness = expressive ? 800 : 1400;
        if (!_initialized)
        {
            _scale.Reset(initiallyOpen ? 1 : ClosedScale, time, damping, stiffness);
            _alpha.Reset(initiallyOpen ? 1 : 0, time, 1, MaterialSheetMotion.FastEffectsStiffness);
            _initialized = true;
        }
        var scale = _scale.Advance(time, open ? 1 : ClosedScale, snap, damping, stiffness, .001, .02);
        var alpha = _alpha.Advance(time, open ? 1 : 0, snap, 1, MaterialSheetMotion.FastEffectsStiffness, .001, .02);
        return new(scale, Math.Clamp(alpha, 0, 1), !_scale.Settled || !_alpha.Settled);
    }
}
