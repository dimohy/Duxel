namespace Duxel.Core;

public enum UiPopoverSize
{
    Medium, Small, Large
}
public enum UiPopoverTriggerMode
{
    Click, Hover, Context
}
public enum UiPopoverAppearance
{
    Neutral, Inverted, Brand
}
public enum UiPopoverViewport
{
    /// <summary>Try the window first. Use the monitor work area when the popup would be clipped.</summary>
    Auto,
    /// <summary>Keep automatic positioning inside the window's content area.</summary>
    Window,
    /// <summary>Position against the monitor work area, falling back to the window on unsupported hosts.</summary>
    WorkArea
}
internal readonly record struct UiTooltipPopoverBehavior(bool Persistent, bool EnableUserInput, double HoverDelaySeconds,
    bool FitContent = true, bool HasAction = false, bool DismissOnTouchRelease = false);
internal enum UiTooltipOpenPriority { Programmatic, Hover, DirectInput }
internal readonly record struct UiPopoverOutline(UiCornerRadii? Corners, UiPolygon? Polygon = null,
    Func<UiVector2, UiCornerRadii, UiPopupArrow, UiRect, UiPolygon?>? CombineCaret = null);

internal readonly record struct UiPopoverSurfaceOverrides(UiColor? Background, UiColor? Foreground, float CornerRadius,
    UiBoxShadowOptions Shadow, float TonalElevation = 0)
{
    internal Func<UiControlContext, UiVector2, bool, UiPopoverOutline>? ResolveOutline { get; init; }
    internal UiCornerRadii? Corners { get; init; }
    internal UiPolygon? Polygon { get; init; }
    internal UiPolygon? JoinedPolygon { get; init; }
}

public readonly record struct UiPopoverOptions(float Width = 280, UiPopoverSize Size = UiPopoverSize.Medium,
    bool TrapFocus = false, bool DisableAutoFocus = false, bool CloseOnScroll = false,
    UiPopoverAppearance Appearance = UiPopoverAppearance.Neutral, float? MaximumHeight = null,
    UiPopupPositioning Positioning = default, bool WithArrow = false,
    UiPopoverTriggerMode TriggerMode = UiPopoverTriggerMode.Click, double MouseLeaveDelaySeconds = .5, bool MotionEnabled = true)
{
    /// <summary>Dismisses after focus leaves the trigger and owned content; preserves the new focus target.</summary>
    public bool CloseOnFocusLeave
    {
        get; init;
    }
    public UiAccessibilityRole SurfaceRole { get; init; } = UiAccessibilityRole.Group;
    public UiPopupPositionProvider? PositionProvider { get; init; }

    /// <summary>Handles an outside press or Escape. Close the popup from the handler to accept the request.</summary>
    public Action? OnDismissRequest { get; init; }
    internal UiEdgeInsets? ContentPadding { get; init; }
    internal UiTooltipPopoverBehavior? TooltipBehavior { get; init; }
    internal string? TooltipAnchorDescription { get; init; }
    internal string? TooltipShowActionLabel { get; init; }
    /// <summary>Chooses the space available for placement. A separate window is used only for overflow.</summary>
    public UiPopoverViewport Viewport { get; init; }
    internal bool TooltipContentOwnsSurface { get; init; }
    internal Func<UiControlContext, IUiOverlayMotion>? TooltipMotion { get; init; }
    internal UiPopoverSurfaceOverrides? SurfaceOverrides { get; init; }

    public UiPopoverOptions() : this(280, UiPopoverSize.Medium, false, false, false, UiPopoverAppearance.Neutral, null, default, false, UiPopoverTriggerMode.Click, .5, true) { }
    internal void Validate()
    {
        if (!float.IsFinite(Width) || Width <= 0 || (uint)Size > 2 || (uint)Appearance > 2
            || (uint)Viewport > (uint)UiPopoverViewport.WorkArea
            || (uint)TriggerMode > 2 || !double.IsFinite(MouseLeaveDelaySeconds) || MouseLeaveDelaySeconds < 0
            || SurfaceRole is not (UiAccessibilityRole.Group or UiAccessibilityRole.Note or UiAccessibilityRole.Tooltip)
            || TooltipBehavior is { HoverDelaySeconds: var delay } && (!double.IsFinite(delay) || delay < 0)
            || MaximumHeight is { } h && (!float.IsFinite(h) || h <= 0))
            throw new ArgumentOutOfRangeException(nameof(UiPopoverOptions));
        Positioning.Validate();
    }
}
public interface IUiPopoverPresentation
{
    static abstract UiControlTypographyScope BeginTriggerText(UiControlContext context);
    static abstract UiControlTypographyScope BeginBodyText(UiControlContext context);
    static abstract UiVector2 MeasureTrigger(UiControlContext context, string label);
    static abstract void PaintTrigger(UiControlContext context, string label, UiRect bounds, UiButtonInteraction interaction);
    static abstract float Padding(UiPopoverOptions options);
    static abstract UiColor Foreground(UiControlContext context, UiPopoverOptions options);
    /// <summary>Pure screen-space paint extent for entry compositing. Include the visible body and all decoration; defaults to the current viewport.</summary>
    static virtual UiRect PaintBounds(UiControlContext context, UiPopupLayout layout, UiPopoverOptions options) => context.ClipRect;
    static abstract void PaintSurface(UiControlContext context, UiPopupSurface surface, UiPopupLayout layout, UiPopoverOptions options);
}
internal sealed class UiPopoverInputState : UiOverlayInputState
{
    internal object? TooltipGroup;
    internal Func<long>? TooltipRequestOrder;
    internal Action? BeginTooltipShowRequest;
    internal UiTooltipOpenPriority TooltipPriority;
    internal long TooltipOrder;
    internal (UiDrawListBuilder Builder, int Frame, int Start, int Count)? TooltipPaint;
    internal IUiOverlayMotion? TooltipMotion;
    internal UiPaintGroup? TooltipSurfacePaint;
    internal UiOwnedMenuPopupLayout? NativeTooltip;
    internal UiOwnedPopupPresentationState? NativePresentation;
    internal UiRect TooltipNaturalBounds;
    internal UiOverlayMotionSample TooltipEntryFrom, TooltipLastMotion;
    internal override void PrepareOpening() => Context?.PrepareTooltipOpening(this);
    internal override void PrepareClosing() => Context?.PrepareTooltipClosing(this);
    internal (UiVector2 Origin, double Deadline, string? YieldingChild)? TooltipContact;
    internal UiVector2? TooltipHeldAt;
    internal UiVector2? LastTooltipContact;
    internal bool HoverInside, ContextPress;
    internal UiPopoverTriggerMode TriggerMode;
    internal double? HoverCloseAt;
    internal double? HoverOpenAt, ProgrammaticCloseAt;
    internal bool AnchorKeyboardFocused, UsesTriangleArrow;
    internal bool TransfersTabToAction, AutomaticFocus;
    internal UiVector2? ContextPoint;
    internal UiPopupArrow? Arrow;
    internal UiCornerRadii? Corners;
    internal UiPolygon? Polygon, JoinedPolygon;
    internal override double? InteractionDeadline => ProgrammaticCloseAt is { } close && HoverCloseAt is { } leave
        ? Math.Min(close, leave) : ProgrammaticCloseAt ?? HoverCloseAt;
    internal override bool ContainsScreenPoint(UiVector2 point)
    {
        if (JoinedPolygon is { } joined && Arrow is { } joinedArrow)
            return joined.Contains(UiPopupCaretOutline.IncludeTip(Bounds, joinedArrow.Tip), point);
        if (point.X >= Bounds.X && point.X < Bounds.X + Bounds.Width
            && point.Y >= Bounds.Y && point.Y < Bounds.Y + Bounds.Height
            && (Corners is not { } corners || corners.Contains(Bounds, point))
            && (Polygon is not { } polygon || polygon.Contains(Bounds, point)))
            return true;
        if (Arrow is not { } arrow)
            return false;
        if (UsesTriangleArrow)
            return arrow.Contains(point);
        var (center, direction, height) = arrow.FluentGeometry(Bounds);
        var key = new UiImmediateContext.FluentPopupSurfaceKey(Bounds.Width, Bounds.Height, 0, 0, 1, center,
            direction, false, false, height);
        return UiImmediateContext.FluentPopupArrowContains(point.X - Bounds.X, point.Y - Bounds.Y, key);
    }
    internal override void CancelPendingDismissal() => HoverCloseAt = HoverOpenAt = ProgrammaticCloseAt = null;
    internal override void ResetInteraction(bool releaseResources)
    {
        TooltipHeldAt = null;
        HoverCloseAt = HoverOpenAt = ProgrammaticCloseAt = null;
        AutomaticFocus = false;
        ContextPress = false;
        ContextPoint = null;
        TooltipPaint = null;
        NativeTooltip = null;
        NativePresentation = null;
        TooltipSurfacePaint?.Dispose();
        TooltipSurfacePaint = null;
        if (releaseResources)
            HoverInside = AnchorKeyboardFocused = false;
    }
}

/// <summary>Owns arbitrary retained content and its scrolling viewport; visibility and focus belong to one context.</summary>
public class UiPopover<TBehavior, TPresentation> : UiControlWidget, IUiLabelTarget
    where TBehavior : IUiPointerActivationBehavior
    where TPresentation : IUiPopoverPresentation
{
    private UiPopoverOptions _options;
    private UiBinding<bool>? _open;
    private bool? _pending;
    private Action<bool>? _changed;
    internal Action? ResetOnClose { get; set; }
    private readonly UiPopoverInputState _input = new();
    private readonly UiScrollView _viewport;
    private readonly UiWidget? _anchor;
    private UiRetainedLayout<UiVector2>? _anchorMeasurement;
    private string _label;
    public string Label
    {
        get => _label;
        set
        {
            ThrowIfDisposed();
            ValidateLabel(value);
            if (_label == value)
                return;
            ThrowIfBuilding();
            _label = value;
            RequestRebuild();
        }
    }
    public UiWidget Content
    {
        get;
    }
    public bool IsOpen => _input.Open;
    public UiPopoverOptions Options
    {
        get => _options;
        set
        {
            ThrowIfDisposed();
            value.Validate();
            if (_options == value)
                return;
            ThrowIfBuilding();
            _options = value;
            RequestRebuild();
        }
    }
    public UiBinding<bool>? Open
    {
        get => _open;
        set
        {
            ThrowIfDisposed();
            if (ReferenceEquals(_open, value))
                return;
            ThrowIfBuilding();
            _open = value;
            RequestRebuild();
        }
    }
    public Action<bool>? OpenChanged
    {
        get => _changed; set
        {
            ThrowIfDisposed();
            _changed = value;
        }
    }
    public UiPopover(string label, UiWidget content, UiPopoverOptions? options = null, UiWidgetIdentity identity = UiWidgetIdentity.Instance) : base(identity)
    {
        ValidateLabel(label);
        ArgumentNullException.ThrowIfNull(content);
        _options = options ?? new();
        _options.Validate();
        _label = label;
        Content = content;
        _viewport = Dux.ScrollView(content);
        OwnChild("surface-content", _viewport);
        _input.CanChangeOpen = RequestChange;
        _input.Changed = value =>
        {
            if (!value) ResetOnClose?.Invoke();
            _changed?.Invoke(value);
        };
    }
    internal UiPopover(UiWidget anchor, string label, UiWidget content, UiPopoverOptions options)
        : this(label, content, options)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        OwnChild("anchor", anchor);
        _anchor = anchor;
    }
    internal void SetTooltipGroup(object group, Func<long> requestOrder, Action beginShowRequest)
    {
        _input.TooltipGroup = group;
        _input.TooltipRequestOrder = requestOrder;
        _input.BeginTooltipShowRequest = beginShowRequest;
    }
    private bool RequestChange(bool value)
    {
        var binding = _open;
        if (binding is null || binding.Value == value)
            return true;
        binding.Value = value;
        return binding.Value == value;
    }
    public void Show()
    {
        ThrowIfDisposed();
        _pending = true;
        RequestRebuild();
    }
    public bool Close()
    {
        ThrowIfDisposed();
        _pending = null;
        if (_input.Open && _input.Context is { } context)
            return context.RequestOverlayChange(_input, false, true);
        if (!RequestChange(false))
            return false;
        _pending = false;
        RequestRebuild();
        return true;
    }
    protected override bool CanRetainMeasurement => _anchor is null || CanRetainOwnedMeasurement(_anchor);
    internal override void InvalidateRetainedMeasurement() => _anchorMeasurement?.Invalidate();
    protected override UiVector2 MeasureContent(UiControlContext context) => MeasurePopover<TPresentation>(context);
    protected UiVector2 MeasurePopover<TStyle>(UiControlContext context) where TStyle : IUiPopoverPresentation
    {
        if (_anchor is not null)
            return MeasureOwnedChild(this, _anchor, context, context.LayoutConstraints, ref _anchorMeasurement, false);
        using var typography = TStyle.BeginTriggerText(context);
        return context.LayoutConstraints.Constrain(TStyle.MeasureTrigger(context, Label));
    }
    protected override void RenderControl(UiImmediateContext ui) => RenderPopover<TPresentation>(ui);
    protected void RenderPopover<TStyle>(UiImmediateContext ui) where TStyle : IUiPopoverPresentation
    {
        _input.Attach(ui);
        var pending = _pending;
        _pending = null;
        ui.RenderPopover<TStyle>(PrimaryInputId(Label), Label, _viewport, _input, _options, _open, pending,
            TBehavior.PointerActivation, _anchor, this, ref _anchorMeasurement);
    }
    private static void ValidateLabel(string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        if (UiAccessibilityTree.ContainsControl(label, false))
            throw new ArgumentException("Popover label must be single-line.", nameof(label));
    }
    private protected override void ReleaseOwnedResources()
    {
        _changed = null;
        ResetOnClose = null;
        _open = null;
        _anchorMeasurement = null;
        _pending = null;
        _input.Dispose();
        base.ReleaseOwnedResources();
    }
}

/// <summary>Popover whose click trigger activates on pointer release.</summary>
public class UiPopover<TPresentation> : UiPopover<UiReleaseButtonBehavior, TPresentation>
    where TPresentation : IUiPopoverPresentation
{
    public UiPopover(string label, UiWidget content, UiPopoverOptions? options = null, UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : base(label, content, options, identity) { }
    internal UiPopover(UiWidget anchor, string label, UiWidget content, UiPopoverOptions options)
        : base(anchor, label, content, options) { }
}
