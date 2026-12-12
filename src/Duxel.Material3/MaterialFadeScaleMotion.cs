using Duxel.Core;

namespace Duxel.Material3;

internal sealed class MaterialFadeScaleMotion(UiTheme theme, bool initiallyOpen) : IUiMenuPopupMotion
{
    private const float ClosedScale = .8f;
    private Material3MotionScheme _scheme = Material3Theme.MotionScheme(theme);
    private UiFloatSpringAnimation _scale, _alpha;
    private bool _initialized;

    internal bool IsOpacityAnimating => _alpha.IsRunning;

    public void UpdateTheme(in UiTheme theme) => _scheme = Material3Theme.MotionScheme(theme);

    public UiMenuMotionSample Advance(double time, bool open) => Advance(time, open, snap: false);

    internal UiMenuMotionSample Advance(double time, bool open, bool snap)
    {
        if (!_initialized)
        {
            _scale.Reset(initiallyOpen ? 1 : ClosedScale, time);
            _alpha.Reset(initiallyOpen ? 1 : 0, time);
            _initialized = true;
        }
        var scale = _scale.Advance(time, open ? 1 : ClosedScale, snap, _scheme.FastSpatial!.Value);
        var alpha = _alpha.Advance(time, open ? 1 : 0, snap, _scheme.FastEffects!.Value);
        return new(scale, Math.Clamp(alpha, 0, 1), _scale.IsRunning || _alpha.IsRunning);
    }
}
