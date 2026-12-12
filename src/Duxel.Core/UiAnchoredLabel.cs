namespace Duxel.Core;

/// <summary>A passive widget anchored to content, outside its layout and input capture.</summary>
public sealed class UiAnchoredLabel : UiMultiChildWidget
{
    internal static readonly UiPopupPositioning DefaultPositioning = new() { Position = UiPopupPosition.Above, Gap = 4 };
    private readonly UiWidget _anchor, _label;
    private readonly bool _persistent;
    private readonly string? _accessibleText;
    private readonly UiInteractionSource? _interactionSource;
    private bool _pressed;
    internal UiPaintGroup? NativePaint;
    public bool IsOpen { get; internal set; }
    internal UiPopupPositioning Positioning { get; }
    internal UiPopupPositionProvider? PositionProvider { get; }
    internal Action<UiControlContext, UiPopupLayout>? PaintCaret { get; }
    internal UiAnnouncementPriority? AnnouncementPriority { get; }
    internal bool UseDesktopPlacement { get; }

    public UiAnchoredLabel(UiWidget anchor, UiWidget label, bool persistent = false, string? accessibleText = null)
        : this(anchor, label, null, persistent, accessibleText) { }

    public UiAnchoredLabel(UiWidget anchor, UiWidget label, UiInteractionSource? interactionSource,
        bool persistent = false, string? accessibleText = null)
        : this(anchor, label, interactionSource, persistent, accessibleText, DefaultPositioning, null, null) { }

    internal UiAnchoredLabel(UiWidget anchor, UiWidget label, UiInteractionSource? interactionSource,
        bool persistent, string? accessibleText, UiPopupPositioning positioning, UiPopupPositionProvider? positionProvider,
        Action<UiControlContext, UiPopupLayout>? paintCaret, UiAnnouncementPriority? announcementPriority = null,
        bool useDesktopPlacement = false, bool inferAccessibleText = false) : base([anchor, label])
    {
        _anchor = anchor;
        _label = label;
        _persistent = persistent;
        _accessibleText = accessibleText;
        _interactionSource = interactionSource;
        Positioning = positioning;
        PositionProvider = positionProvider;
        PaintCaret = paintCaret;
        AnnouncementPriority = announcementPriority;
        UseDesktopPlacement = useDesktopPlacement;
        InferAccessibleText = inferAccessibleText;
        if (interactionSource is not null && !persistent)
            interactionSource.VisibilityChanged += RequestFrame;
    }

    internal bool InferAccessibleText { get; }

    protected override UiVector2 MeasureContent(UiControlContext context)
        => context.MeasureConstrained(_anchor, context.LayoutConstraints);

    protected override void RenderControl(UiImmediateContext ui)
    {
        var size = MeasureContent(new(ui));
        var origin = ui.AllocateLayoutBox(size);
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        ui.RenderParentDataChild(_anchor, null, bounds, bounds);
        IsOpen = false;
        if (_persistent || (_interactionSource is { } source
            ? (source.Active & UiInteractionSource.PointerInteractions) != 0 : ObservePointer(ui, bounds)))
            ui.QueueAnchoredLabel(this, _label, PrimaryInputId("Anchored label"), bounds, _accessibleText);
        else
            ReleaseNativePaint();
        ui.FinishLayoutBox(origin, size);
    }

    private bool ObservePointer(UiImmediateContext ui, UiRect bounds)
    {
        var pointer = ui.DragPointer;
        var hover = ui.IsControlHovering(bounds);
        if (!pointer.LeftMouseDown)
            _pressed = false;
        else if (pointer.LeftMousePressed)
            _pressed = hover;
        return hover || _pressed;
    }

    protected override void OnDispose()
    {
        if (_interactionSource is not null && !_persistent)
            _interactionSource.VisibilityChanged -= RequestFrame;
        ReleaseNativePaint();
        base.OnDispose();
    }

    internal void ReleaseNativePaint()
    {
        NativePaint?.Dispose();
        NativePaint = null;
    }
}

public sealed partial class UiImmediateContext
{
    private readonly record struct AnchoredLabelDraw(UiWidget Owner, UiWidget Content, string Id, UiRect Anchor, UiRect VisibleAnchor,
        int Tier, UiControlEnvironment Environment, string? AccessibleText, string Parent);
    private List<AnchoredLabelDraw>? _anchoredLabels;

    internal void QueueAnchoredLabel(UiWidget owner, UiWidget content, string id, UiRect anchor, string? accessibleText)
    {
        if (_tooltipHostVisibility.IsHidden ||
            IntersectRect(CurrentClipRect, anchor) is not { Width: > 0, Height: > 0 } visible)
        {
            (owner as UiAnchoredLabel)?.ReleaseNativePaint();
            return;
        }
        var screenAnchor = WidgetScreenBounds(anchor);
        var screenVisible = visible == anchor ? screenAnchor : WidgetScreenBounds(visible);
        (_anchoredLabels ??= []).Add(new(owner, content, ResolveId(id), screenAnchor, screenVisible, _popupTierDepth,
            ControlEnvironment, accessibleText, _accessibilityParent));
    }

    private void PaintAnchoredLabels()
    {
        if (_anchoredLabels is not { Count: > 0 } labels)
            return;
        try
        {
            var popups = _state.CurrentPopupBlockingRects;
            var exclusiveTier = _state.CurrentPopupKeyboardTier;
            var count = labels.Count;
            for (var i = 0; i < count; i++)
            {
                var entry = labels[i];
                if (entry.Tier >= exclusiveTier && !entry.Owner.IsDisposed &&
                    !LabelAreaCovered(entry.VisibleAnchor, entry.Tier, popups))
                    PaintAnchoredLabel(entry, popups);
                else
                    (entry.Owner as UiAnchoredLabel)?.ReleaseNativePaint();
            }
        }
        finally { labels.Clear(); }
    }

    private static bool LabelAreaCovered(UiRect area, int tier, IReadOnlyList<(UiRect Rect, int Tier)> popups)
    {
        for (var i = 0; i < popups.Count; i++)
        {
            var popup = popups[i];
            if (popup.Tier > tier && IntersectRect(area, popup.Rect) is { Width: > 0, Height: > 0 })
                return true;
        }
        return false;
    }

    private void PaintAnchoredLabel(AnchoredLabelDraw entry, IReadOnlyList<(UiRect Rect, int Tier)> popups)
    {
        using var scope = new UiControlThemeScope(this);
        RestoreControlEnvironment(entry.Environment);
        var previousTier = _popupTierDepth;
        _popupTierDepth = entry.Tier;
        PushPopup();
        var label = entry.Owner as UiAnchoredLabel;
        var display = _clipRect;
        var useDesktop = label is { UseDesktopPlacement: true } && HostSupportsBitmapPopups;
        var boundary = useDesktop ? ResolveDesktopPopupBoundary(display) : display;
        PushClipRect(display, false);
        InteractivePaintCapture? capture = null;
        UiOwnedMenuPopup? native = null;
        var painted = false;
        try
        {
            var context = new UiControlContext(this);
            var size = context.MeasureConstrained(entry.Content, new(0, boundary.Width, 0, float.PositiveInfinity));
            if (size is not { X: > 0, Y: > 0 })
                return;
            var positioning = (label?.Positioning ?? UiAnchoredLabel.DefaultPositioning) with { RightToLeft = RightToLeft };
            var layout = UiPopupPlacement.ArrangeProvided(entry.Anchor, size, boundary, positioning, label?.PositionProvider);
            var bounds = layout.Bounds;
            if (popups.Count != 0 && (LabelAreaCovered(bounds, entry.Tier, popups) ||
                layout.Arrow is { } arrow && LabelAreaCovered(arrow.Bounds, entry.Tier, popups)))
                return;
            var extent = layout.Arrow is { } caret ? UiPopupCaretOutline.IncludeTip(bounds, caret.Tip) : bounds;
            if (useDesktop && IntersectRect(extent, display) != extent)
            {
                var pixels = OwnedMenuPopupBounds(extent, ContentScale);
                var nativeClip = new UiRect(pixels.X / ContentScale, pixels.Y / ContentScale,
                    pixels.Width / ContentScale, pixels.Height / ContentScale);
                PopClipRect();
                PushClipRect(nativeClip, false);
                if (IsPresentationPass)
                {
                    native = new(entry.Id, pixels, null, null, InputEnabled: false, BitmapPresentation: true);
                    capture = BeginInteractivePaintGroup(label!.NativePaint ??= new(), nativeClip);
                }
            }
            if (layout.Arrow.HasValue)
                label?.PaintCaret?.Invoke(context, layout);
            var text = entry.AccessibleText;
            if (text is null && label is { InferAccessibleText: true } && _accessibility is not null)
                text = RenderNamedDecoration(entry.Content, bounds);
            else
                RenderLayoutDecoration(entry.Content, bounds);
            if (text is { Length: > 0 })
            {
                ExposeAccessibility(entry.Id, entry.Parent, UiAccessibilityRole.Label, text, bounds,
                    focusable: false, valuePattern: false, literalLabel: true);
                if (label?.AnnouncementPriority is { } priority && _accessibility is { } tree &&
                    tree.TryGetStaged(entry.Id, out var accessible) && !accessible.Offscreen &&
                    tree.PrepareAutomaticAnnouncement(entry.Id, priority))
                    tree.QueueAnnouncement(new(text, entry.Id, priority));
            }
            painted = true;
            if (label is not null)
                label.IsOpen = true;
        }
        finally
        {
            try
            {
                if (capture is { } paint)
                    EndInteractivePaintGroup(paint, painted, 1, ownedPopup: native);
            }
            finally
            {
                if (native is null && IsPresentationPass)
                    label?.ReleaseNativePaint();
                PopClipRect();
                PopPopup();
                _popupTierDepth = previousTier;
            }
        }
    }
}
