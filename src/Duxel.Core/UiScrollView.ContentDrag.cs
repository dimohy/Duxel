namespace Duxel.Core;

public partial class UiScrollView
{
    private UiVerticalContentScroll? _verticalContent;

    internal UiVerticalContentScroll? GetVerticalContentScroll(UiImmediateContext ui, bool press)
        => _options.Vertical ? UiVerticalContentScroll.Get(ref _verticalContent, this, _owner, ui, press) : null;
}

internal sealed class UiVerticalContentScroll(IUiVerticalScrollNode view, UiScrollOwner owner, bool screenSpace)
{
    private readonly UiVerticalScrollRoute _route = new(view);
    private UiAxisDragTracker _drag = new(screenSpace);
    private uint _bindingRevision;
    internal UiVerticalScrollFling Fling;
    internal bool IsDragging => _drag.IsActive;
    internal bool IsTracking => _drag.IsTracking || Fling.IsActive;

    internal static UiVerticalContentScroll? Get(ref UiVerticalContentScroll? current,
        IUiVerticalScrollNode view, UiScrollOwner owner, UiImmediateContext ui, bool press, bool screenSpace = false)
    {
        if (ui.VerticalScrollRoute is { AllowsIndependentDrag: false })
            return null;
        return press ? current ??= new(view, owner, screenSpace) : current;
    }

    internal void Advance(UiImmediateContext ui, bool interruptFling, bool reducedMotion = false)
    {
        if (_bindingRevision != owner.BindingRevision)
        {
            _route.Clear();
            _bindingRevision = owner.BindingRevision;
            _drag = new(screenSpace);
            Fling = default;
        }
        reducedMotion |= ui.HostPrefersReducedMotion;
        if (interruptFling || !ui.CanContinueViewportDrag)
            Fling = default;

        if (_drag.Update(ui, owner.VerticalContentDragId, ui.CanContinueViewportDrag,
            horizontal: false, coalesce: true) is { } movement)
        {
            if (movement.Delta != 0)
                _route.Scroll(-movement.Delta);
            if (movement.Phase is UiDragPhase.Released or UiDragPhase.Cancelled)
                Fling = _route.FinishDrag(movement.Phase, -movement.Velocity, reducedMotion);
        }
        if (Fling.IsActive)
            Fling.Advance(ui, _route, reducedMotion, out _);
    }

    internal UiVerticalScrollRoute.Tracking Track(UiImmediateContext ui, UiRect viewport, bool press)
        => press || IsTracking ? _route.Track(ui, viewport, press) : default;

    internal void Capture(UiImmediateContext ui, uint clickRevision, bool press, bool stopAndHold = false)
    {
        if (_drag.Capture(ui, clickRevision, press) && stopAndHold)
            _drag.TryStart(ui, owner.VerticalContentDragId, 0, coalesce: true);
    }

    internal void Start(UiImmediateContext ui)
    {
        if (_drag.StartDisplacement(ui, ui.CanContinueViewportDrag, horizontal: false) is { } displacement &&
            _route.HasScrollableContent() &&
            _drag.TryStart(ui, owner.VerticalContentDragId, displacement, coalesce: true) is { } started)
        {
            _route.Scroll(-started.Delta);
            ui.RequestFrameAt(ui.GetTime());
        }
        if (!IsTracking)
            _route.Clear();
    }

    internal void End(UiImmediateContext ui, uint clickRevision, bool press)
    {
        Capture(ui, clickRevision, press);
        Start(ui);
    }

    internal void Cancel() => _route.Clear();
}
