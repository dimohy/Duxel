using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Owns the position animation between a sheet's available heights.</summary>
internal struct MaterialSheetMotion
{
    internal const double StandardDamping = .9, StandardStiffness = 700;
    internal const double ExpressiveDamping = .8, ExpressiveStiffness = 380;
    internal const double FastEffectsStiffness = 3800;
    private MaterialEffectsSpring _spring;
    private UiFloatTransition _custom;
    private float _lastHeight;
    private float? _releaseHeight;
    private float _releaseVelocity;
    private bool _hasSample;
    private bool _usedCustom;
    private bool _effects;
    private Material3SheetValue _anchor;

    internal bool Settled { get; private set; }
    internal Material3SheetValue SettledAnchor { get; private set; }

    internal float SamplePosition(double time, float target, bool snap)
        => snap || !_hasSample ? target : _releaseHeight ??
            (_usedCustom ? _custom.Sample(time) : _spring.SamplePosition(time));

    internal void Release(float height, float velocity)
    {
        _releaseHeight = height;
        _releaseVelocity = velocity;
    }

    internal float Update(UiImmediateContext ui, float target, Material3SheetValue anchor, bool snap)
    {
        var theme = new UiControlContext(ui).Theme;
        var custom = Material3Theme.CustomSheetMotion(theme);
        var hasCustom = custom.HasValue;
        var release = _releaseHeight;
        // Programmatic partial expansion and hiding use FastEffects. Gesture settling uses DefaultSpatial.
        if (!_hasSample || anchor != _anchor || release.HasValue)
        {
            if (!_hasSample)
                SettledAnchor = anchor;
            _effects = !release.HasValue && (anchor == Material3SheetValue.Hidden ||
                anchor == Material3SheetValue.PartiallyExpanded && _anchor == Material3SheetValue.Expanded);
            _anchor = anchor;
        }

        var expressive = Material3Theme.IsExpressive(theme);
        var damping = _effects ? 1 : expressive ? ExpressiveDamping : StandardDamping;
        var stiffness = _effects ? FastEffectsStiffness : expressive ? ExpressiveStiffness : StandardStiffness;
        if (release.HasValue || _hasSample && hasCustom != _usedCustom)
        {
            var from = release ?? _lastHeight;
            if (hasCustom)
                _custom.Reset(from);
            else
                _spring.Reset(from, ui.GetTime(), damping, stiffness, release.HasValue ? _releaseVelocity : 0);
        }

        _releaseHeight = null;
        _hasSample = true;
        _usedCustom = hasCustom;
        if (custom is { } motion)
        {
            var timing = _effects ? motion.Effects : motion.Spatial;
            var frame = ui.AnimateFloatFrame(ref _custom, target, timing with { ReducedMotion = snap || timing.ReducedMotion });
            _lastHeight = frame.Value;
            Settled = !frame.Running;
        }
        else
        {
            _lastHeight = _spring.Update(ui, target, snap, damping, stiffness);
            Settled = _spring.Settled;
        }
        if (Settled)
            SettledAnchor = anchor;
        return _lastHeight;
    }
}
