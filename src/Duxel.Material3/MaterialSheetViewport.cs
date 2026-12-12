using Duxel.Core;

namespace Duxel.Material3;

internal interface IMaterialSheetDrag
{
    float CurrentHeight { get; }
    float ExpandedHeight { get; }
    bool MotionReduced(UiImmediateContext ui);
    float MoveSheet(float delta);
    void EndDrag(bool released, float velocity);
}

internal sealed class MaterialSheetViewport(IMaterialSheetDrag sheet, UiScrollView scroll, bool swipeEnabled)
    : UiDragViewport("Sheet content", [scroll], horizontal: false)
{
    private readonly UiVerticalScrollRoute _route = new(scroll);
    private UiVerticalScrollFling _fling;
    private bool _motionReduced;

    protected override bool DragEnabled => true;
    protected override bool KeyboardEnabled => false;
    protected override bool RenderOffscreenAccessibility => true;
    protected override bool CanRetainMeasurement => ChildrenRetainMeasurement;

    protected override UiVector2 MeasureContent(UiControlContext context)
        => context.MeasureConstrained(scroll, context.LayoutConstraints);

    protected override void OnDragPointerPressed()
    {
        _fling = default;
        sheet.EndDrag(released: false, 0);
    }

    protected override void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft)
    {
        if (drag.Phase == UiDragPhase.Cancelled)
        {
            _route.FinishDrag(drag.Phase, 0, reducedMotion: true);
            sheet.EndDrag(released: false, 0);
            return;
        }

        var delta = -drag.Delta;
        if (swipeEnabled && delta > 0)
            delta = sheet.MoveSheet(delta);
        var remaining = _route.Scroll(delta);
        if (swipeEnabled && remaining < 0)
            sheet.MoveSheet((float)remaining);

        if (drag.Phase != UiDragPhase.Released)
            return;
        var velocity = -drag.Velocity;
        if (swipeEnabled && velocity > 0 && sheet.CurrentHeight < sheet.ExpandedHeight)
        {
            _route.FinishDrag(drag.Phase, 0, reducedMotion: true);
            sheet.EndDrag(released: true, velocity);
            return;
        }
        _fling = _route.FinishDrag(drag.Phase, velocity, _motionReduced);
        if (!swipeEnabled)
            return;
        var atStart = velocity < 0 && !_route.CanScrollBackward();
        if (_fling.IsActive)
        {
            if (atStart)
                sheet.EndDrag(released: true, _fling.TransferAtStart(_route));
        }
        else
            sheet.EndDrag(released: true, velocity < 0 && !atStart ? 0 : velocity);
    }

    protected override void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds)
    {
        _motionReduced = sheet.MotionReduced(ui);
        if (_fling.IsActive && _fling.Advance(ui, _route, _motionReduced, out var edgeVelocity) && swipeEnabled)
            sheet.EndDrag(released: true, edgeVelocity);
        using var route = _route.Track(ui, bounds, acceptsPress: true);
        RenderChild(ui, 0, bounds, bounds);
    }
}
