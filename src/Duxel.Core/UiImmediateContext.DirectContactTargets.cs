namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal readonly record struct DirectContactTarget(UiRect Clip, UiRect PaintClip, float MinimumSize,
        int PopupTier, int TransformDepth, bool AtSlotRoot);

    private DirectContactTarget? _directContactTarget;
    private DirectContactTarget? CurrentDirectContactTarget => _directContactTarget is { } target
        && target.PopupTier == _popupTierDepth && target.TransformDepth == _widgetTransformDepth ? target : null;

    internal UiRect? DirectContactTargetClip => CurrentDirectContactTarget?.Clip;

    internal double DirectContactDistance(UiRect bounds)
    {
        var expanded = DirectContactPointerBounds(bounds);
        var clip = expanded?.Clip ?? CurrentClipRect;
        if (!IsHovering(IntersectRect(clip, expanded?.Bounds ?? bounds)))
            return double.PositiveInfinity;
        if (IsHovering(bounds))
            return -1;
        var dx = Math.Max(0, Math.Max((double)bounds.X - _mousePosition.X, _mousePosition.X - (double)bounds.X - bounds.Width));
        var dy = Math.Max(0, Math.Max((double)bounds.Y - _mousePosition.Y, _mousePosition.Y - (double)bounds.Y - bounds.Height));
        return dx * dx + dy * dy;
    }

    internal DirectContactTargetScope BeginDirectContactTargets(UiRect? cell, float minimumSize)
        => IsTouchContact && cell is { } bounds
            ? new(this, new(IntersectRect(CurrentClipRect, bounds), CurrentClipRect, minimumSize,
                _popupTierDepth, _widgetTransformDepth, AtSlotRoot: true))
            : default;

    private DirectContactTargetScope PlaceDirectContactTarget(UiRect allocation, UiRect root, UiRect inheritedClip, UiRect? cell)
    {
        if (CurrentDirectContactTarget is not { } target)
            return default;
        var clip = target.Clip;
        if (inheritedClip != target.PaintClip)
            clip = IntersectRect(clip, inheritedClip);
        if (cell is { } partition)
            clip = IntersectRect(clip, partition);
        else if (!target.AtSlotRoot && allocation != root)
            clip = IntersectRect(clip, allocation);
        return new(this, target with { Clip = clip, PaintClip = CurrentClipRect, AtSlotRoot = false });
    }

    private (UiRect Bounds, UiRect Clip)? DirectContactPointerBounds(UiRect bounds)
    {
        if (CurrentDirectContactTarget is not { } target || bounds.Width <= 0 || bounds.Height <= 0 ||
            bounds.Width >= target.MinimumSize && bounds.Height >= target.MinimumSize)
            return null;
        var width = MathF.Max(bounds.Width, target.MinimumSize);
        var height = MathF.Max(bounds.Height, target.MinimumSize);
        var expanded = new UiRect(bounds.X - (width - bounds.Width) * .5f, bounds.Y - (height - bounds.Height) * .5f, width, height);
        var clip = target.PaintClip == CurrentClipRect ? target.Clip : IntersectRect(target.Clip, CurrentClipRect);
        return (expanded, clip);
    }

    internal readonly struct DirectContactTargetScope : IDisposable
    {
        private readonly UiImmediateContext? _owner;
        private readonly DirectContactTarget? _previous;

        internal DirectContactTargetScope(UiImmediateContext owner, DirectContactTarget target)
        {
            _owner = owner;
            _previous = owner._directContactTarget;
            owner._directContactTarget = target;
        }

        public void Dispose()
        {
            if (_owner is not null)
                _owner._directContactTarget = _previous;
        }
    }
}
