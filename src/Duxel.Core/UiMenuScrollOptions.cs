namespace Duxel.Core;

/// <summary>Animated vertical scrolling and measurements for an anchored menu, in logical units.</summary>
/// <param name="AnimatedTarget">Two-way destination. The menu writes back its actual offset when the motion finishes or is interrupted.</param>
/// <param name="MaximumOffset">Receives the greatest reachable offset when the menu is laid out.</param>
/// <param name="ViewportHeight">Receives the height of the visible list when the menu is laid out.</param>
/// <param name="IsAnimating">Receives whether a destination is still being animated.</param>
[UiDslOptions]
public sealed record UiMenuScrollOptions(UiBinding<float>? AnimatedTarget = null, UiBinding<float>? MaximumOffset = null,
    UiBinding<float>? ViewportHeight = null, UiBinding<bool>? IsAnimating = null, float AnimationSeconds = .24f,
    UiAnimationEasing Easing = UiAnimationEasing.OutCubic);

internal sealed class UiMenuScrollAnimation
{
    private UiBinding<float>? _targetBinding;
    private UiBinding<bool>? _runningBinding;
    private float _requestedTarget;
    private bool _pending;
    private UiFloatTransition _transition;

    public UiTransitionFrame Sample(UiMenuScrollOptions options, float offset, float maximum, double now,
        bool reducedMotion, bool delayed, bool interrupted)
    {
        if (!ReferenceEquals(_runningBinding, options.IsAnimating))
        {
            Publish(_runningBinding, false);
            _runningBinding = options.IsAnimating;
        }

        if (!ReferenceEquals(_targetBinding, options.AnimatedTarget))
        {
            Cancel(offset);
            _targetBinding = options.AnimatedTarget;
            _requestedTarget = offset;
        }
        if (_targetBinding is not { } binding)
            return new(offset, false, null);

        var requested = binding.Value;
        if (!float.IsFinite(requested))
            throw new ArgumentOutOfRangeException(nameof(options.AnimatedTarget), "The menu scroll target must be finite.");
        if (requested != _requestedTarget)
        {
            if (!_pending)
                _transition.Reset(offset);
            _requestedTarget = requested;
            _pending = true;
        }
        if (!_pending || interrupted)
            return new(offset, false, null);

        var settings = new UiTransitionOptions(options.AnimationSeconds, options.Easing, reducedMotion || maximum == 0)
        {
            KeepFirstVisibleStep = true
        };
        var frame = _transition.Update(Math.Clamp(_requestedTarget, 0, maximum), now, settings, delayed);
        return frame with { Value = Math.Clamp(frame.Value, 0, maximum) };
    }

    public void PublishFrame(UiMenuScrollOptions options, float offset, float maximum, float viewportHeight, bool running)
    {
        if (!running)
        {
            SynchronizeTarget(offset);
            _pending = false;
        }
        Publish(options.MaximumOffset, maximum);
        Publish(options.ViewportHeight, viewportHeight);
        Publish(_runningBinding, running);
    }

    public void Cancel(float offset)
    {
        if (_pending)
            SynchronizeTarget(offset);
        _pending = false;
        Publish(_runningBinding, false);
    }

    private void SynchronizeTarget(float offset)
    {
        if (_targetBinding is { } binding && _requestedTarget != offset && binding.Value == _requestedTarget)
        {
            _requestedTarget = offset;
            binding.Value = offset;
        }
    }

    private static void Publish<T>(UiBinding<T>? binding, T value) where T : IEquatable<T>
    {
        if (binding is not null && !binding.Value.Equals(value))
            binding.Value = value;
    }
}
