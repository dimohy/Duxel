using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Overrides a FAB visibility spring with a timed easing curve.</summary>
[UiDslOptions]
public sealed record Material3FabMotionTiming(float DurationSeconds, UiAnimationEasing Easing = UiAnimationEasing.OutCubic)
{
    /// <summary>Optional C# timing curve. YAML uses the named easing.</summary>
    public UiCubicBezier? Curve { get; init; }

    internal UiTransitionOptions ToTransition() => new UiTransitionOptions(DurationSeconds, Easing) { Curve = Curve }.Validate();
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
        private VisibilityChannel _scale, _alpha;
        private UiPaintGroup? _fade;
        private bool _initialized;

        internal FabVisibilityWidget(UiWidget child, UiBinding<bool> visible, UiAlignment alignment, float targetScale,
            UiTransitionOptions? scale, UiTransitionOptions? alpha, bool reducedMotion)
        {
            OwnChild("fab", child);
            (_child, _visible, _alignment, _targetScale, _reducedMotion) = (child, visible, alignment, targetScale, reducedMotion);
            _paintOutset = child is FabActionButton fab ? fab.VisibilityPaintOutset : 32;
            _scale = new(scale);
            _alpha = new(alpha);
        }

        internal override bool AllowsVisualOverflow => true;

        protected override UiVector2 MeasureContent(UiControlContext context)
        {
            var ui = context.Immediate;
            if (!_visible.Value && (!_initialized || Reduced(ui) || _alpha.Sample(ui.GetTime()) <= 0))
                return default;
            return context.MeasureConstrained(_child, context.LayoutConstraints);
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            var visible = _visible.Value;
            var target = visible ? 1f : 0f;
            var reduced = Reduced(ui);
            var wasAllocated = !visible && _initialized && !reduced && _alpha.Sample(ui.GetTime()) > 0;
            var expressive = Material3Theme.IsExpressive(ui.ButtonTheme);
            var scale = _scale.Advance(ui, target, reduced, expressive ? .6 : .9, expressive ? 800 : 1400);
            var alpha = _alpha.Advance(ui, target, reduced, 1, 3800);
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

    private struct VisibilityChannel(UiTransitionOptions? timing)
    {
        private MaterialEffectsSpring _spring;
        private UiFloatTransition _tween;

        internal float Sample(double time) => Math.Clamp(timing.HasValue ? _tween.Sample(time) : _spring.SamplePosition(time), 0, 1);

        internal float Advance(UiImmediateContext ui, float target, bool snap, double damping, double stiffness)
        {
            if (timing is { } transition)
                return Math.Clamp(ui.AnimateFloat(ref _tween, target, transition with { ReducedMotion = snap }), 0, 1);
            var now = ui.GetTime();
            var progress = _spring.Advance(now, target, snap, damping, stiffness, .001, .02);
            if (!_spring.Settled)
                ui.RequestFrameAt(now + UiTransitionOptions.DefaultFrameIntervalSeconds);
            return Math.Clamp(progress, 0, 1);
        }
    }
}
