using System.Numerics;

namespace Duxel.Core;

public enum UiDragPhase { Started, Moved, Released, Cancelled }

/// <summary>Pointer movement in logical units along the viewport's selected axis.</summary>
public readonly record struct UiAxisDrag(UiDragPhase Phase, float Total, float Delta, float Velocity);

/// <summary>Hosts a measured child layout whose axis drag can take precedence over a descendant's pending click.</summary>
public abstract class UiDragViewport : UiMultiChildWidget
{
    private readonly string _label;
    private readonly bool _horizontal, _coalesce;
    private UiAxisDragTracker _drag;

    protected UiDragViewport(string label, UiWidget[] children, bool horizontal, bool coalesceMoves = false)
        : base(ValidateLabel(label, children))
    {
        _label = label;
        _horizontal = horizontal;
        _coalesce = coalesceMoves;
    }

    private static UiWidget[] ValidateLabel(string label, UiWidget[] children)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        return children;
    }

    protected abstract bool DragEnabled { get; }
    protected virtual bool KeyboardEnabled => DragEnabled;
    protected virtual bool Busy => false;
    protected virtual string? KeyHint => null;
    protected virtual string? AccessibilityInvokeLabel => null;
    protected virtual void OnAccessibilityInvoke() { }
    protected virtual bool UpdateWhenClipped => false;
    protected virtual bool RenderOffscreenAccessibility => false;
    /// <summary>Keeps the viewport's bounds as its drag target while allowing child paint to reach the parent clip.</summary>
    protected virtual bool ClipPaintToViewport => true;
    protected bool HasActiveDrag => _drag.IsActive;
    protected virtual bool AcceptsPointerPress(bool touchContact) => true;
    protected virtual bool StartDragOnPress => false;
    protected virtual bool CanStartDrag(float displacement, bool rightToLeft) => true;
    protected virtual void OnDragPointerPressed() { }
    protected abstract void OnDrag(UiAxisDrag drag, UiRect bounds, bool rightToLeft);
    protected virtual void OnKeyboard(UiImmediateContext ui, UiRect bounds, bool rightToLeft) { }
    protected abstract void RenderViewport(UiImmediateContext ui, UiControlContext context, UiRect bounds);

    protected void RenderChild(UiImmediateContext ui, int index, UiRect bounds, UiRect clip, bool blockPointer = false)
        => ui.RenderParentDataChild(Children[index], null, bounds, clip, blockPointer);

    protected sealed override void RenderControl(UiImmediateContext ui)
    {
        var context = new UiControlContext(ui);
        var size = MeasureContent(context);
        var origin = ui.AllocateLayoutBox(size);
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        using (ClipPaintToViewport ? context.Clip(bounds) : default)
        {
            var id = ui.ResolveViewportId(PrimaryInputId(_label));
            var enabled = DragEnabled && ui.CanContinueViewportDrag;
            var rtl = context.RightToLeft;
            var io = ui.DragPointer;
            if (_drag.Update(ui, id, enabled, _horizontal, _coalesce) is { } movement)
                OnDrag(movement, bounds, rtl);

            if (AccessibilityInvokeLabel is { } invokeLabel)
                ui.ProcessAccessibilityDismiss(id, bounds, new(null, false, false, invokeLabel), OnAccessibilityInvoke);
            var parent = ui.BeginAccessibilityGroup(id, _label, bounds, KeyboardEnabled, Busy, KeyHint);
            var paint = ui.VisibleDragViewport(bounds);
            var clickRevision = ui.ViewportClickRevision;
            try
            {
                if (paint || UpdateWhenClipped || RenderOffscreenAccessibility && ui.AccessibilityTree is not null)
                    RenderViewport(ui, context, bounds);
                if (AccessibilityInvokeLabel is { } currentLabel)
                    ui.AccessibilityTree?.SetSurfaceActions(id, new(null, false, false, currentLabel));
            }
            finally { ui.EndAccessibilityGroup(parent); }

            var hover = paint && ui.IsControlHovering(bounds);
            var focus = ui.FocusDragViewport(id, bounds, KeyboardEnabled, io.LeftMousePressed && hover);
            if (focus.FocusVisible)
                context.FocusOutline(bounds, 8);
            if (focus.Focused)
                OnKeyboard(ui, bounds, rtl);

            if (_drag.Capture(ui, clickRevision, enabled && io.LeftMouseDown && hover && AcceptsPointerPress(ui.IsTouchContact)))
            {
                OnDragPointerPressed();
                if (StartDragOnPress)
                    StartDrag(0);
            }
            if (_drag.StartDisplacement(ui, enabled, _horizontal) is { } displacement && CanStartDrag(displacement, rtl))
                StartDrag(displacement);

            void StartDrag(float displacement)
            {
                if (_drag.TryStart(ui, id, displacement, _coalesce) is { } started)
                {
                    OnDrag(started, bounds, rtl);
                    ui.RequestFrameAt(ui.GetTime());
                }
            }
        }
        ui.FinishLayoutBox(origin, size);
    }
}

public sealed partial class UiImmediateContext
{
    internal bool IsTouchContact { get; set; }
    internal bool DirectContactCancelled { get; set; }
    private string? _viewportYieldingClick;
    internal uint ViewportClickRevision { get; private set; }
    internal double DragInputTime => _state.InputTimeSeconds;
    internal (UiVector2 MousePosition, bool LeftMouseDown, bool LeftMousePressed, bool LeftMouseReleased) DragPointer
        => (_mousePosition, _leftMouseDown, _leftMousePressed, _leftMouseReleased);
    internal UiVector2 ScreenDragPointer { get; private set; }
    /// <summary>A movement on the screen in the units and directions of the current widget.</summary>
    internal UiVector2 FromScreenMovement(UiVector2 movement)
    {
        var local = Vector2.TransformNormal(new(movement.X, movement.Y), _widgetFromScreen);
        return new(local.X, local.Y);
    }
    internal bool CanContinueViewportDrag => IsControlEnabled && _popupTierDepth >= _blockingKeyboardTier;
    internal bool CanTrackViewportDrag => CanContinueViewportDrag && !_layoutPointerBlocked;
    internal string ResolveViewportId(string id) => ResolveId(id);
    internal bool VisibleDragViewport(UiRect bounds) => IntersectRect(CurrentClipRect, bounds) is { Width: > 0, Height: > 0 };

    internal bool TakeUnclaimedTap(string id, UiRect bounds, ref UiVector2? press)
    {
        var available = CanTrackViewportDrag && !DirectContactCancelled;
        if (_leftMousePressed)
            press = available && _state.ActiveId is null && ItemHoverable(ResolveId(id), bounds, setHovered: false)
                ? ScreenDragPointer : null;
        if (press is not { } origin)
            return false;
        var pointer = ScreenDragPointer;
        if (!available || MathF.Max(MathF.Abs(pointer.X - origin.X), MathF.Abs(pointer.Y - origin.Y)) >= UiAxisDragTracker.StartThreshold)
        {
            press = null;
            return false;
        }
        if (_leftMouseDown && !_leftMouseReleased)
            return false;
        press = null;
        return _leftMouseReleased && ItemHoverable(ResolveId(id), bounds, setHovered: false);
    }

    internal bool CanStartViewportDrag(uint priorClickRevision, out string? child)
    {
        child = _state.ActiveId;
        return child is null || priorClickRevision != ViewportClickRevision && _viewportYieldingClick == child;
    }

    internal bool TryClaimViewportDrag(string id, string? yieldingChild, bool coalesce)
    {
        if (_dragDropActive || (_state.ActiveId is { } current && current != yieldingChild))
            return false;
        _state.ActiveId = id;
        return MaintainViewportDrag(id, coalesce);
    }

    internal bool MaintainViewportDrag(string id, bool coalesce)
    {
        if (_state.ActiveId != id)
            return false;
        _ownedPointerControl = id;
        _ownedPointerControlSeen = true;
        if (coalesce && _leftMouseDown)
        {
            _state.PointerMoveCoalescing = (id, null);
            _state.AbsolutePointerMoveOwner = id;
        }
        return true;
    }

    internal void ReleaseViewportDrag(string id)
    {
        if (_state.ActiveId == id)
            _state.ActiveId = null;
    }

    internal UiButtonInteraction FocusDragViewport(string id, UiRect bounds, bool focusable, bool mousePress)
        => focusable ? ProcessControlKeyboard<RangeControlKeys>(id, bounds,
            new(false, mousePress && _state.ActiveId is null, false)) : default;

}
