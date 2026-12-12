using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Overrides FAB motion with a timed easing curve or keyframes.</summary>
[UiDslOptions]
public sealed record Material3FabMotionTiming(float DurationSeconds, UiAnimationEasing Easing = UiAnimationEasing.OutCubic)
{
    /// <summary>Optional timing curve that overrides the named easing.</summary>
    [UiDslOptions] public UiCubicBezier? Curve { get; init; }

    /// <summary>Optional intermediate progress values and segment easings. Choose this or <see cref="Curve"/>.</summary>
    [UiDslOptions] public UiAnimationKeyframe[]? Keyframes { get; init; }
    [UiDslOptions] public UiKeyframeInterpolation KeyframeInterpolation { get; init; }
    /// <summary>Absolute keyframes specify actual expansion, scale progress, or opacity in either direction.</summary>
    [UiDslOptions] public UiKeyframeValues KeyframeValues { get; init; }
    /// <summary>Optionally matches spline endpoint velocities using a bias from zero to one.</summary>
    [UiDslOptions] public float? SplinePeriodicBias { get; init; }

    /// <summary>Waits this long before each play of the animation.</summary>
    [UiDslOptions] public float DelaySeconds { get; init; }
    /// <summary>Optionally repeats the timing with restart or alternating direction.</summary>
    [UiDslOptions] public UiAnimationRepeat? Repeat { get; init; }

    internal UiTransitionOptions ToTransition()
    {
        if (Keyframes is null && (KeyframeInterpolation != UiKeyframeInterpolation.Eased ||
            KeyframeValues != UiKeyframeValues.Relative || SplinePeriodicBias.HasValue))
            throw new ArgumentException("Specify keyframes before configuring their interpolation or values.", nameof(Keyframes));
        return new UiTransitionOptions(DurationSeconds, Easing)
        {
            Curve = Curve,
            Keyframes = Keyframes is { } frames ? new(frames, KeyframeInterpolation, SplinePeriodicBias, KeyframeValues) : null,
            DelaySeconds = DelaySeconds,
            Repeat = Repeat,
        }.Validate();
    }
}

/// <summary>Configures the scale origin, hidden scale and optional visibility timing of a FAB.</summary>
[UiDslOptions]
public sealed record Material3FabVisibilityOptions(UiAlignment? Alignment = null, float TargetScale = .2f,
    Material3FabMotionTiming? ScaleTiming = null, Material3FabMotionTiming? AlphaTiming = null, bool ReducedMotion = false);

public static partial class Material
{
    /// <summary>Shows and hides a FAB with Material scale and fade motion. The wrapper owns the child.</summary>
    public static UiWidget AnimateFloatingActionButton(UiWidget child, UiBinding<bool> visible, Material3FabVisibilityOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(child);
        ArgumentNullException.ThrowIfNull(visible);
        var alignment = (options?.Alignment ?? UiAlignment.Center).Validate();
        var target = options?.TargetScale ?? .2f;
        if (!float.IsFinite(target) || target is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(options), "The hidden FAB scale must be between zero and one.");
        return new FabVisibilityWidget(child, visible, alignment, target, options?.ScaleTiming?.ToTransition(),
            options?.AlphaTiming?.ToTransition(), options?.ReducedMotion == true);
    }

    private sealed class FabVisibilityWidget : UiControlWidget
    {
        private readonly UiWidget _child;
        private readonly UiBinding<bool> _visible;
        private readonly UiAlignment _alignment;
        private readonly float _targetScale;
        private readonly float _paintOutset;
        private readonly bool _reducedMotion;
        private readonly UiTransitionOptions? _scaleTiming, _alphaTiming;
        private MotionChannel _scale, _alpha;
        private UiPaintGroup? _fade;
        private bool _initialized;

        internal FabVisibilityWidget(UiWidget child, UiBinding<bool> visible, UiAlignment alignment, float targetScale,
            UiTransitionOptions? scale, UiTransitionOptions? alpha, bool reducedMotion)
        {
            OwnChild("fab", child);
            (_child, _visible, _alignment, _targetScale, _reducedMotion) = (child, visible, alignment, targetScale, reducedMotion);
            _paintOutset = child is FabActionButton fab ? fab.VisibilityPaintOutset : 32;
            (_scaleTiming, _alphaTiming) = (scale, alpha);
        }

        internal override bool AllowsVisualOverflow => true;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var ui = context.Immediate;
            var alphaTiming = _alphaTiming ?? Material3Theme.CustomMotion(ui.ButtonTheme)?.Effects;
            if (!_visible.Value && (!_initialized || Reduced(ui) || alphaTiming is { ReducedMotion: true } or { TotalDurationSeconds: 0 }
                || _alpha.Sample(ui.GetTime()) <= 0))
                return default;
            return context.MeasureConstrained(_child, context.LayoutConstraints);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var visible = _visible.Value;
            var target = visible ? 1f : 0f;
            var reduced = Reduced(ui);
            var wasAllocated = !visible && _initialized && !reduced && _alpha.Sample(ui.GetTime()) > 0;
            var theme = ui.ButtonTheme;
            var spatial = Material3Theme.Spring(theme, Material3SpringRole.FastSpatial);
            var effects = Material3Theme.Spring(theme, Material3SpringRole.FastEffects);
            var motion = Material3Theme.CustomMotion(theme);
            var scale = Math.Clamp(_scale.Advance(ui, target, reduced, spatial.DampingRatio, spatial.Stiffness,
                _scaleTiming ?? motion?.Spatial), 0, 1);
            var alpha = Math.Clamp(_alpha.Advance(ui, target, reduced, effects.DampingRatio, effects.Stiffness,
                _alphaTiming ?? motion?.Effects), 0, 1);
            _initialized = true;

            if (alpha is <= 0 or >= 1)
            {
                _fade?.Dispose();
                _fade = null;
            }
            if (!visible && alpha <= 0)
            {
                if (wasAllocated)
                    ui.RequestFrameAt(ui.GetTime() + UiTransitionOptions.DefaultFrameIntervalSeconds);
                return;
            }
            if (visible && alpha >= 1 && scale == 1)
            {
                _child.Render(ui);
                return;
            }

            var alignment = new UiControlContext(ui).RightToLeft ? _alignment with { X = -_alignment.X } : _alignment;
            var group = alpha is > 0 and < 1 && ui.IsPresentationPass ? _fade ??= new() : null;
            var pose = new UiWidgetPose(Scale: float.Lerp(_targetScale, 1, scale), Opacity: alpha);
            ui.RenderAnimatedWidget(_child, pose, alignment, new UiWidgetFadePaint(group, _paintOutset, visible));
        }

        private bool Reduced(UiImmediateContext ui) => _reducedMotion || ui.HostPrefersReducedMotion || ui.ButtonTheme.ForcedColors.HasValue;
        protected override void OnDispose() => _fade?.Dispose();
    }

    private struct MotionChannel
    {
        private MaterialEffectsSpring _spring;
        private UiFloatTransition _tween;
        private bool _initialized, _usesTiming;

        internal float Sample(double time) => _usesTiming ? _tween.Sample(time) : _spring.SamplePosition(time);

        internal float Advance(UiImmediateContext ui, float target, bool snap, double damping, double stiffness,
            UiTransitionOptions? timing, double positionTolerance = .001, double velocityTolerance = .02)
        {
            var now = ui.GetTime();
            if (_initialized && _usesTiming != timing.HasValue)
            {
                var current = Sample(now);
                if (timing.HasValue)
                    _tween.Reset(current);
                else
                    _spring.Reset(current, now, damping, stiffness);
            }
            _initialized = true;
            _usesTiming = timing.HasValue;
            if (timing is { } transition)
                return ui.AnimateFloat(ref _tween, target, transition with { ReducedMotion = snap || transition.ReducedMotion });
            var progress = _spring.Advance(now, target, snap, damping, stiffness, positionTolerance, velocityTolerance);
            if (!_spring.Settled)
                ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
            return progress;
        }
    }
}
