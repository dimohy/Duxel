using System.Numerics;

namespace Duxel.Core;

/// <summary>A visual pose relative to the widget's layout slot. Rotation and scale use the slot center.</summary>
public readonly record struct UiWidgetPose(float X = 0, float Y = 0, float Scale = 1,
    float RotationDegrees = 0, float Opacity = 1)
{
    public UiWidgetPose() : this(0, 0, 1, 0, 1) { }

    internal UiWidgetPose Validate()
    {
        if (!float.IsFinite(X) || !float.IsFinite(Y) || !float.IsFinite(RotationDegrees)
            || !float.IsFinite(Scale) || Scale <= 0 || !float.IsFinite(Opacity) || Opacity is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(UiWidgetPose));
        return this;
    }

    internal UiWidgetPose Interpolate(UiWidgetPose to, float progress)
    {
        if (progress <= 0) return this;
        if (progress >= 1) return to;
        return new(Blend(X, to.X, progress), Blend(Y, to.Y, progress), Blend(Scale, to.Scale, progress),
            Blend(RotationDegrees, to.RotationDegrees, progress), Blend(Opacity, to.Opacity, progress));

        static float Blend(float a, float b, float amount) => (float)(a + ((double)b - a) * amount);
    }
}

public static partial class Dux
{
    /// <summary>Animates a retained child between two visual poses when the active state changes.</summary>
    public static UiWidget Animate(UiWidget child, UiState<bool> active, UiWidgetPose to,
        UiWidgetPose? from = null, UiTransitionOptions? transition = null)
        => Animate(child, active, to, from, transition, clipToBounds: false);

    /// <summary>Animates a retained child, optionally clipping paint and pointer input to the unanimated layout slot.</summary>
    public static UiWidget Animate(UiWidget child, UiState<bool> active, UiWidgetPose to,
        UiWidgetPose? from, UiTransitionOptions? transition, bool clipToBounds)
        => new UiAnimatedWidget(child, active, from ?? new UiWidgetPose(), to, transition ?? new UiTransitionOptions(), clipToBounds);
}

internal sealed class UiAnimatedWidget : UiWidget
{
    private readonly UiState<bool> _active;
    private readonly Func<UiWidget> _createChild;
    private readonly UiWidgetPose _from, _to;
    private readonly UiTransitionOptions _transition;
    private readonly bool _clipToBounds;
    private UiFloatTransition _progress;

    internal UiAnimatedWidget(UiWidget child, UiState<bool> active, UiWidgetPose from, UiWidgetPose to,
        UiTransitionOptions transition, bool clipToBounds)
    {
        ArgumentNullException.ThrowIfNull(child);
        ArgumentNullException.ThrowIfNull(active);
        _from = from.Validate();
        _to = to.Validate();
        _transition = transition.Validate();
        _clipToBounds = clipToBounds;
        _active = active;
        _createChild = () => child;
        OwnChild("content", child);
    }

    internal override bool AllowsVisualOverflow => !_clipToBounds;

    protected override IUiView Build(UiBuildContext context)
    {
        context.Watch(_active);
        return context.Child("content", _createChild);
    }

    protected override void RenderContent(UiImmediateContext ui)
    {
        var child = (UiWidget)PrepareBuiltContent();
        var progress = ui.AnimateFloat(ref _progress, _active.Value ? 1 : 0,
            _transition with { ReducedMotion = _transition.ReducedMotion || ui.HostPrefersReducedMotion });
        var pose = _from.Interpolate(_to, progress);
        if (pose == new UiWidgetPose() && !_clipToBounds)
            child.Render(ui);
        else
            ui.RenderAnimatedWidget(child, pose, _clipToBounds);
    }
}

internal readonly record struct UiWidgetFadePaint(UiPaintGroup? Group, float PaintOutset, bool Interactive);

public sealed partial class UiImmediateContext
{
    internal void RenderAnimatedWidget(UiWidget child, UiWidgetPose pose, bool clipToBounds)
        => RenderAnimatedWidget(child, pose, clipToBounds, UiAlignment.Center, null);

    internal void RenderAnimatedWidget(UiWidget child, UiWidgetPose pose, UiAlignment alignment, UiWidgetFadePaint fade)
        => RenderAnimatedWidget(child, pose, false, alignment, fade);

    private void RenderAnimatedWidget(UiWidget child, UiWidgetPose pose, bool clipToBounds, UiAlignment alignment, UiWidgetFadePaint? fade)
    {
        var constraints = _layoutChildConstraints && _inputSlotBoundsTier == _popupTierDepth
            ? CurrentLayoutConstraints : UiBoxConstraints.Loose(GetWidgetMeasureAvailable());
        var size = child.MeasureConstrained(this, constraints);
        var position = AdvanceCursor(size);
        FinishLayoutBox(position, size);
        if (fade.HasValue && (pose.Opacity <= 0 || pose.Scale <= 0 || size.X <= 0 || size.Y <= 0))
            return;
        var bounds = new UiRect(position.X, position.Y, size.X, size.Y);
        if (!fade.HasValue && pose == new UiWidgetPose()) // The clipped identity path needs only a regular layout clip.
        {
            RenderAllocatedChild(_builder, child, bounds, bounds, constrainLayout: true);
            return;
        }
        var (sin, cos) = UiWidgetAffineLayout.RotationSinCos(pose.RotationDegrees);
        var pivot = new Vector2(size.X * (1 + alignment.X) * .5f, size.Y * (1 + alignment.Y) * .5f);
        var matrix = new Matrix3x2(cos * pose.Scale, sin * pose.Scale, -sin * pose.Scale, cos * pose.Scale, 0, 0);
        matrix.Translation = new Vector2(position.X + pose.X, position.Y + pose.Y) + pivot - Vector2.Transform(pivot, matrix);
        UiRect? layoutClip = clipToBounds ? bounds : null;
        RenderWidgetInAffineSpace(child, size, matrix, pose.Scale, renderContentOnly: false, pose.Opacity, layoutClip, fade);
    }
}
