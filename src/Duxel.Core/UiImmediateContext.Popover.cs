using System.Numerics;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private readonly record struct PopoverMeasurement(UiWidget Content, UiEdgeInsets Padding, float PreferredWidth, float MinimumHeight)
        : IUiPopupMeasurement<PopoverMeasurement>
    {
        internal static float PaddedHeight(float content, float padding)
        {
            // Subtracting the padding must not take a fraction of a pixel away
            // from the child. A false scrollbar can wrap an entire extra line.
            var height = content + padding;
            return height - padding < content ? MathF.BitIncrement(height) : height;
        }

        public static UiPopupContentMeasure Measure(UiControlContext context, PopoverMeasurement content, UiPopupMeasureRequest request)
        {
            var width = MathF.Max(1, MathF.Min(request.Width ?? content.PreferredWidth, request.MaxWidth ?? float.PositiveInfinity));
            var padding = content.Padding;
            var innerWidth = MathF.Max(0, width - padding.Left - padding.Right);
            var natural = context.MeasureParentDataChild(content.Content, null, new(innerWidth, innerWidth, 0, float.PositiveInfinity));
            var height = MathF.Max(content.MinimumHeight, PaddedHeight(natural.Y, padding.Top + padding.Bottom));
            height = MathF.Max(1, MathF.Min(request.Height ?? height, request.MaxHeight ?? float.PositiveInfinity));
            return new(new(width, height));
        }
    }

    private bool RequestPopoverDismiss(UiPopoverInputState input, UiBinding<bool>? open, Action? callback, bool restoreFocus)
    {
        if (callback is null)
            return RequestOverlayChange(input, false, restoreFocus);
        callback();
        if (!input.Open)
            return true;
        if (open?.Value != false)
            return false;
        CancelOverlay(input, restoreFocus, releaseResources: false, notify: true);
        return true;
    }

    internal void RenderPopover<TPresentation>(string id, string label, UiScrollView viewport, UiPopoverInputState input,
        UiPopoverOptions options, UiBinding<bool>? open, bool? pending, UiButtonActivation clickActivation,
        UiWidget? anchor, UiWidget owner, ref UiRetainedLayout<UiVector2>? anchorMeasurement)
        where TPresentation : IUiPopoverPresentation
    {
        var context = new UiControlContext(this);
        var controlledOpen = open?.Value;
        if (RightToLeft)
            options = options with { Positioning = options.Positioning with { RightToLeft = true } };
        using var typography = anchor is null ? TPresentation.BeginTriggerText(context) : default;
        var size = anchor is null ? context.ConstrainToLayout(TPresentation.MeasureTrigger(context, label))
            : UiWidget.MeasureOwnedChild(owner, anchor, context, context.LayoutConstraints, ref anchorMeasurement, true);
        var origin = AllocateLayoutBox(size);
        var trigger = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var root = ResolveId(id);
        var surfaceId = ResolveCachedIdentifier(root, "##surface", false);
        if (anchor is null)
            input.Trigger = root;
        input.Surface = surfaceId;
        input.TriggerTier = _popupTierDepth;
        input.SeenFrame = GetFrameCount();
        input.Parent = _drawingOverlay;
        input.PaintCapturePolicy = ActiveOwnedSurfacePolicy;
        input.MenuParent = _drawingMenu;
        var tooltipBehavior = options.TooltipBehavior;
        input.TransfersTabToAction = tooltipBehavior is { HasAction: true, EnableUserInput: true };
        var focusableTooltip = tooltipBehavior.HasValue && (options.TrapFocus || input.AutomaticFocus);
        input.TooltipMotion = options.MotionEnabled && !HostPrefersReducedMotion ? options.TooltipMotion?.Invoke(context) : null;
        if (options.TooltipMotion is not null && input.TooltipMotion is null)
        {
            CancelOverlayExit(input);
            if (!input.NativeTooltip.HasValue)
            {
                input.TooltipSurfacePaint?.Dispose();
                input.TooltipSurfacePaint = null;
            }
            input.ResetMotion();
        }
        input.UsesTriangleArrow = tooltipBehavior.HasValue;
        if (input.TriggerMode != options.TriggerMode)
        {
            input.TriggerMode = options.TriggerMode;
            input.HoverInside = input.ContextPress = false;
            input.HoverCloseAt = null;
            input.ContextPoint = null;
        }
        var clip = IntersectRect(CurrentClipRect, trigger);
        var ownGate = !focusableTooltip && input.Open && input.WasExclusive && input.Tier == _blockingKeyboardTier;
        var available = IsControlEnabled && clip.Width > 0 && clip.Height > 0
            && (_drawingOverlay is null || _drawingOverlay.Open);
        try
        {
            if (!available && input.Open)
                CancelOverlay(input, false, true, true);
            if (available && controlledOpen == false && input.Open)
            {
                var restoreFocus = OverlayContains(input, _state.FocusedId);
                CancelOverlay(input, restoreFocus, false, true);
                if (tooltipBehavior.HasValue && restoreFocus && input.Trigger is not null)
                    input.AnchorKeyboardFocused = true;
            }
            var oldGate = _blockingKeyboardTier;
            if (ownGate)
                _blockingKeyboardTier = _popupTierDepth;
            UiButtonInteraction button;
            var anchorFocused = false;
            var clickRevision = ViewportClickRevision;
            var contactOpened = false;
            string? tooltipTarget = null;
            try
            {
                if (tooltipBehavior is { } contactBehavior)
                {
                    contactOpened = AdvanceTooltipContact(input, contactBehavior, root, trigger, available);
                    controlledOpen = open?.Value;
                }
                if (anchor is null)
                {
                    ClaimAccessibilityField(root);
                    var activation = options.TriggerMode == UiPopoverTriggerMode.Click ? clickActivation : UiButtonActivation.Release;
                    button = ProcessButton(id, trigger, activation);
                    button = ApplyAccessibilityInvoke(root, trigger, options.TriggerMode == UiPopoverTriggerMode.Context ? button with
                    {
                        Activated = false
                    } : button);
                    ExposeAccessibility(root, _accessibilityParent, UiAccessibilityRole.Button, label, trigger, valuePattern: false, literalLabel: true);
                }
                else
                {
                    var firstStop = _currentTabStops.Count;
                    var captureDescription = options.TooltipAnchorDescription is { } description
                        ? BeginTooltipAccessibility(new UiAccessibilityTooltip(surfaceId, description, UiTooltipRelationship.Description))
                        : options.TooltipShowActionLabel is not null && BeginTooltipAccessibility(null);
                    try { anchorFocused = RenderAllocatedChild(_builder, anchor, trigger, trigger, constrainLayout: true); }
                    finally { tooltipTarget = EndTooltipAccessibility(captureDescription)?.Target; }
                    if (anchorFocused || firstStop < _currentTabStops.Count)
                        input.Trigger = anchorFocused ? _state.FocusedId : _currentTabStops[firstStop].Id;
                    else if (!focusableTooltip || !input.Open)
                        input.Trigger = null;
                    button = new(false, ItemHoverable(root, trigger, setHovered: false), false);
                }
            }
            finally
            {
                if (tooltipBehavior.HasValue && (!_leftMouseDown || !IsHostWindowActive || !available))
                    ReleaseViewportDrag(root);
                _blockingKeyboardTier = oldGate;
            }
            var opened = contactOpened;
            var blockOpeningPointer = false;
            if (available)
            {
                if (controlledOpen == true && input.Open && tooltipBehavior is { Persistent: false }
                    && input.TooltipPriority == UiTooltipOpenPriority.Programmatic
                    && input.TooltipRequestOrder?.Invoke() is { } newerRequest && newerRequest > input.TooltipOrder)
                {
                    input.TooltipOrder = newerRequest;
                    input.ProgrammaticCloseAt = _state.TimeSeconds + 1.5;
                }
                if (controlledOpen == true && !input.Open)
                {
                    if (tooltipBehavior is { } requestedTooltip)
                    {
                        if (RequestTooltipOpen(input, UiTooltipOpenPriority.Programmatic))
                        {
                            if (!requestedTooltip.Persistent)
                                input.ProgrammaticCloseAt = _state.TimeSeconds + 1.5;
                            opened = true;
                        }
                        else
                            input.CanChangeOpen?.Invoke(false);
                    }
                    else
                    {
                        if (options.TriggerMode == UiPopoverTriggerMode.Context)
                            input.ContextPoint ??= WidgetScreenPoint(new(trigger.X + trigger.Width / 2, trigger.Y + trigger.Height / 2));
                        opened = RequestOverlayChange(input, true, restoreFocus: false);
                    }
                }
                if (pending is { } wanted)
                {
                    var wasOpen = input.Open;
                    if (wanted && options.TriggerMode == UiPopoverTriggerMode.Context)
                        OpenPopoverAt(input, new(trigger.X + trigger.Width / 2, trigger.Y + trigger.Height / 2));
                    else
                        RequestOverlayChange(input, wanted, !wanted);
                    opened |= !wasOpen && input.Open;
                }
                var expansion = _accessibility?.Take(root, UiAccessibilityAction.Expand) ?? _accessibility?.Take(root, UiAccessibilityAction.Collapse);
                if (expansion is { } request)
                {
                    var wasOpen = input.Open;
                    var accepted = request.Action == UiAccessibilityAction.Expand && options.TriggerMode == UiPopoverTriggerMode.Context
                        ? OpenPopoverAt(input, new(trigger.X + trigger.Width / 2, trigger.Y + trigger.Height / 2))
                        : RequestOverlayChange(input, request.Action == UiAccessibilityAction.Expand, request.Action == UiAccessibilityAction.Collapse);
                    request.Result = accepted ? UiAccessibilityResult.Success : UiAccessibilityResult.InvalidOperation;
                    opened |= !wasOpen && input.Open;
                }
                else if (button.Activated)
                {
                    var wasOpen = input.Open;
                    if (options.TriggerMode == UiPopoverTriggerMode.Context)
                        OpenPopoverAt(input, new(trigger.X + trigger.Width / 2, trigger.Y + trigger.Height / 2));
                    else
                        RequestOverlayChange(input, !input.Open, input.Open);
                    opened |= !wasOpen && input.Open;
                    blockOpeningPointer = !wasOpen && input.Open && options.TriggerMode == UiPopoverTriggerMode.Click
                        && clickActivation == UiButtonActivation.Press && button.Hovered && _leftMousePressed;
                }
            }
            var beforeTriggerEvents = input.Open;
            if (tooltipBehavior is { } behavior)
            {
                if (available && behavior.EnableUserInput && options.TooltipShowActionLabel is { } actionLabel)
                    ProcessTooltipAccessibilityAction(input, tooltipTarget, surfaceId, actionLabel, behavior.Persistent);
                if (available && behavior.EnableUserInput && IsHostWindowActive && IsTouchContact && _leftMousePressed
                    && !_leftMouseReleased && button.Hovered && CanStartViewportDrag(clickRevision, out var child))
                {
                    input.TooltipContact = (ScreenDragPointer, _state.InputTimeSeconds + DirectContactLongPress, child);
                    RequestFrameAt(_state.TimeSeconds + DirectContactLongPress);
                }
                ProcessTooltipPopoverTrigger(input, behavior, options.MouseLeaveDelaySeconds, trigger, button.Hovered,
                    anchorFocused, available, focusableTooltip);
            }
            else
                ProcessPopoverPointerTrigger(input, options, trigger, button.Hovered, available);
            opened |= !beforeTriggerEvents && input.Open;
            if (anchor is null)
                TPresentation.PaintTrigger(context, label, trigger, button with { Expanded = input.Open });
            if (!input.Open)
                return;
            if (tooltipBehavior is { HasAction: true } && (HostScreenReaderEnabled ||
                (anchorFocused && _accessibilityFocus is { } requestedFocus && requestedFocus == input.Trigger)))
            {
                input.AutomaticFocus = true;
                focusableTooltip = true;
            }
            var exclusive = options.TrapFocus || focusableTooltip;
            trigger = WidgetScreenBounds(trigger);
            using var screenSpace = BeginWidgetScreenSpace();
            UiRect? dismissTrigger = focusableTooltip ? null : trigger;
            var outsidePress = !opened && (_leftMousePressed || _rightMousePressed) && !OverlayPointerInside(input, dismissTrigger);
            if (outsidePress && RequestPopoverDismiss(input, open, options.OnDismissRequest, restoreFocus: focusableTooltip))
            {
                if (focusableTooltip)
                    input.AnchorKeyboardFocused = input.Trigger is not null;
                return;
            }
            if (!opened && (options.CloseOnScroll || options.TriggerMode == UiPopoverTriggerMode.Context) && (_mouseWheel != 0 || _mouseWheelHorizontal != 0) && !OverlayPointerInside(input, trigger))
            {
                if (RequestOverlayChange(input, false, false))
                    return;
            }
            var ownFocus = OverlayOwnsEscape(input)
                || tooltipBehavior.HasValue && _activeMenu is null && OverlayPointerInside(input, dismissTrigger);
            if (!opened && ownFocus && string.IsNullOrEmpty(_imeHandler?.GetCompositionText())
                && (!outsidePress || options.OnDismissRequest is null)
                && _keyEvents.Any(key => key.IsDown && key.Key == UiKey.Escape && key.Modifiers == 0
                    && (!key.IsRepeat || options.OnDismissRequest is null)))
            {
                if (RequestPopoverDismiss(input, open, options.OnDismissRequest, restoreFocus: true))
                {
                    // Returning focus to the anchor must not count as a new keyboard entry.
                    input.AnchorKeyboardFocused = tooltipBehavior.HasValue && input.Trigger is not null;
                    return;
                }
            }
            var within = OverlayContains(input, _state.FocusedId);
            var inFocusRegion = within || anchorFocused || _state.FocusedId == root;
            if (options.CloseOnFocusLeave && (!outsidePress || options.OnDismissRequest is null) && input.HadFocusInRegion && !inFocusRegion
                && _state.FocusedId is not null && !opened)
            {
                input.HadFocusInRegion = false;
                if (RequestOverlayChange(input, false, false))
                    return;
            }
            // Pointer down clears the old focus before the child (including a menu
            // in a higher popup tier) processes the press. It hasn't left the trap.
            var transferringFocus = _state.FocusedId is null && !outsidePress && (_leftMousePressed || _rightMousePressed);
            if (options.TrapFocus && !focusableTooltip && input.HadFocusWithin && !within && _state.FocusedId != root &&
                !opened && !transferringFocus)
            {
                if (RequestOverlayChange(input, false, false))
                    return;
            }
            using var tonal = options.SurfaceOverrides is { TonalElevation: > 0 } surfaceStyle
                ? BeginSurfaceTonalScope(SurfaceTonalState with { Elevation = SurfaceTonalState.Elevation + surfaceStyle.TonalElevation })
                : (SurfaceTonalScope?)null;
            using var body = options.TooltipContentOwnsSurface ? default : TPresentation.BeginBodyText(context);
            var padding = options.ContentPadding ?? new UiEdgeInsets(TPresentation.Padding(options));
            var horizontalPadding = padding.Left + padding.Right;
            var verticalPadding = padding.Top + padding.Bottom;
            if (!float.IsFinite(horizontalPadding) || !float.IsFinite(verticalPadding)
                || padding.Left < 0 || padding.Top < 0 || padding.Right < 0 || padding.Bottom < 0)
                throw new InvalidOperationException("Popover padding must be finite and nonnegative.");
            var display = new UiRect(0, 0, _displaySize.X, _displaySize.Y);
            var desktopPlacement = options.Viewport != UiPopoverViewport.Window && (options.TooltipContentOwnsSurface
                ? HostSupportsBitmapPopups : HostSupportsOwnedMenuPopups);
            var window = tooltipBehavior.HasValue ? display : GetOverlayViewport();
            if (window.Height <= 0) window = display;
            var desktop = desktopPlacement ? ResolveDesktopPopupBoundary(window) : window;
            var preferDesktop = options.Viewport == UiPopoverViewport.WorkArea ||
                (options.Width > window.Width && desktop.Width > window.Width && !options.Positioning.MatchTargetWidth);
            var boundary = preferDesktop ? desktop : window;
            var width = MathF.Min(options.Width, boundary.Width);
            var maximumHeight = MathF.Min(options.MaximumHeight ?? boundary.Height, boundary.Height);
            var contentWidth = MathF.Max(0, width - horizontalPadding);
            if (tooltipBehavior is { FitContent: true })
            {
                var natural = context.MeasureParentDataChild(viewport.Child, null, new(0, contentWidth, 0, float.PositiveInfinity));
                var minimum = options.TooltipContentOwnsSurface ? 1 : 40;
                width = MathF.Min(width, MathF.Max(minimum, natural.X + horizontalPadding));
                contentWidth = MathF.Max(0, width - horizontalPadding);
            }
            var positioning = options.Positioning;
            if (options.WithArrow && !positioning.CoverTarget)
            {
                var arrowHeight = tooltipBehavior.HasValue ? positioning.ArrowHeight : options.Size == UiPopoverSize.Small ? 6 : 8;
                positioning = positioning with
                {
                    ArrowHeight = arrowHeight,
                    ArrowWidth = tooltipBehavior.HasValue ? positioning.ArrowWidth : arrowHeight * 1.414f,
                    ArrowPadding = positioning.ArrowPadding ?? 8
                };
            }
            else
                positioning = positioning with
                {
                    ArrowHeight = 0
                };
            var target = input.ContextPoint is { } point ? new UiRect(point.X, point.Y, 0, 0) : trigger;
            var minimumHeight = tooltipBehavior.HasValue && !options.TooltipContentOwnsSurface ? 24 : 0;
            UiPopupLayout layout;
            if (options.PositionProvider is null && (positioning.MatchTargetWidth || positioning.AutoSize != UiPopupAutoSize.None))
            {
                var measure = new PopoverMeasurement(viewport.Child, padding, width, minimumHeight);
                var match = positioning.MatchTargetWidth && target.Width > 0;
                layout = UiPopupPlacement.ArrangeMeasured<PopoverMeasurement, PopoverMeasurement>(context, measure, target,
                    boundary, positioning with { MatchTargetWidth = match },
                    new(Width: match ? target.Width : width, MaxWidth: boundary.Width, MaxHeight: maximumHeight));
            }
            else
            {
                var contentSize = context.MeasureParentDataChild(viewport.Child, null, new(contentWidth, contentWidth, 0, float.PositiveInfinity));
                var naturalHeight = MathF.Max(1, MathF.Max(minimumHeight, PopoverMeasurement.PaddedHeight(contentSize.Y, verticalPadding)));
                var height = MathF.Min(maximumHeight, naturalHeight);
                layout = UiPopupPlacement.ArrangeProvided(target, new(width, height), boundary, positioning, options.PositionProvider);
                if (options.PositionProvider is null && !tooltipBehavior.HasValue)
                {
                    // The window pass already tried all permitted directions. Reuse the
                    // measured content when only the placement boundary changes.
                    if (boundary != desktop && (!ContainsPopup(window, layout.Bounds) ||
                        height < MathF.Min(naturalHeight, options.MaximumHeight ?? float.PositiveInfinity)))
                    {
                        boundary = desktop;
                        height = MathF.Min(naturalHeight, MathF.Min(options.MaximumHeight ?? desktop.Height, desktop.Height));
                        layout = UiPopupPlacement.Arrange(target, new(width, height), boundary, positioning);
                    }
                    if (!positioning.Pinned && !ContainsPopup(boundary, layout.Bounds))
                    {
                        var room = UiPopupPlacement.AvailableSize(layout.Bounds, layout.Position,
                            positioning.OverflowBoundary ?? boundary, positioning);
                        if (room.Y > 0 && room.Y < height)
                            layout = UiPopupPlacement.Arrange(target, new(width, room.Y), boundary, positioning);
                    }
                }
            }
            contentWidth = MathF.Max(0, layout.Bounds.Width - horizontalPadding);
            var contentHeight = MathF.Max(0, layout.Bounds.Height - verticalPadding);
            context.MeasureParentDataChild(viewport, null, UiBoxConstraints.Tight(new(contentWidth, contentHeight)));
            UiCornerRadii? corners = null;
            UiPolygon? bodyPolygon = null, joinedPolygon = null;
            if (options.SurfaceOverrides is { } style)
            {
                var bodySize = new UiVector2(layout.Bounds.Width, layout.Bounds.Height);
                var outline = style.ResolveOutline?.Invoke(context, bodySize, positioning.RightToLeft) ?? default;
                bodyPolygon = outline.Polygon;
                corners = bodyPolygon is null ? outline.Corners : null;
                if (tooltipBehavior.HasValue && layout.Arrow is { } caret)
                {
                    var radius = style.CornerRadius;
                    var edgeRadii = outline.Corners ?? (bodyPolygon is not null ? default
                        : new UiCornerRadii(radius, radius, radius, radius).Fit(bodySize));
                    layout = layout with { Arrow = caret.FitToEdge(layout.Bounds, edgeRadii) };
                    if (layout.Arrow.HasValue && bodyPolygon is null)
                        corners = edgeRadii;
                    if (layout.Arrow is { } fitted && outline.CombineCaret is { } combine)
                    {
                        joinedPolygon = input.Paint.CaretOutline(layout.Bounds, edgeRadii, fitted, combine);
                        if (joinedPolygon is null)
                            layout = layout with { Arrow = null };
                    }
                }
                if (corners.HasValue || bodyPolygon is not null || joinedPolygon is not null)
                    options = options with
                    {
                        SurfaceOverrides = style with { CornerRadius = 0, Corners = corners, Polygon = bodyPolygon, JoinedPolygon = joinedPolygon }
                    };
            }
            var rasterLayout = layout;
            var nativeLayout = desktopPlacement
                ? ResolveNativePopover(input, layout, options.SurfaceOverrides, window, surfaceId,
                    context.Theme.ForcedColors.HasValue, options.TooltipContentOwnsSurface)
                : null;
            input.NativeTooltip = nativeLayout;
            input.NativePresentation = nativeLayout is { Animated: true } ? input.NativePresentation ?? new() : null;
            if (nativeLayout.HasValue && !HostSupportsOwnedMenuPopupMotion)
                input.TooltipMotion = null;
            var legacyMotion = options.TooltipMotion is null && options.MotionEnabled && !HostPrefersReducedMotion
                && (!nativeLayout.HasValue || HostSupportsOwnedMenuPopupMotion);
            if (opened && legacyMotion)
                input.EnterStartedAt = _state.TimeSeconds;
            var motionActive = legacyMotion && input.EnterStartedAt is { } started
                && _state.TimeSeconds - started < UiPopoverMotion.DurationSeconds;
            var opacity = 1f;
            var matrix = Matrix3x2.Identity;
            input.MotionNextAt = null;
            if (input.TooltipMotion is { } profile)
                matrix = SampleTooltipEntry(input, profile, layout.Bounds, opened, out opacity);
            else if (motionActive)
            {
                var motion = UiPopoverMotion.Sample(_state.TimeSeconds - input.EnterStartedAt!.Value, layout.Position, positioning.RightToLeft);
                opacity = motion.Opacity;
                var offset = motion.Offset;
                if (nativeLayout is { } moving)
                {
                    // Move the owned window with its contents. Keep its pixel extent
                    // and raster phase stable throughout the entry transition.
                    var x = (int)MathF.Round(offset.X * ContentScale);
                    var y = (int)MathF.Round(offset.Y * ContentScale);
                    offset = new(x / ContentScale, y / ContentScale);
                    nativeLayout = moving with
                    {
                        Menu = moving.Menu with { X = moving.Menu.X + offset.X, Y = moving.Menu.Y + offset.Y },
                        Bounds = moving.Bounds with { X = moving.Bounds.X + x, Y = moving.Bounds.Y + y }
                    };
                }
                layout = UiPopoverMotion.Translate(layout, offset);
                input.MotionNextAt = Math.Min(input.EnterStartedAt.Value + UiPopoverMotion.DurationSeconds, _state.TimeSeconds + 1d / 60);
            }
            else
                input.ResetMotion();
            UiOwnedMenuPopup? nativePopup = null;
            if (nativeLayout is { } native)
            {
                var nativeScale = UiOwnedMenuPopupLayout.BoundScale(matrix.M11);
                var center = TooltipScaleOrigin(layout.Bounds);
                matrix = Matrix3x2.CreateScale(nativeScale, center);
                nativePopup = native.Frame(new(nativeScale, opacity, input.MotionNextAt.HasValue), center, input.NativePresentation);
                if (options.SurfaceOverrides is { } nativeStyle)
                    options = options with { SurfaceOverrides = nativeStyle with { Shadow = default } };
            }
            input.Bounds = matrix == Matrix3x2.Identity ? layout.Bounds : UiWidgetAffineLayout.MapBounds(layout.Bounds, matrix);
            var scale = matrix.M11;
            input.Corners = corners is { } radii && scale != 1
                ? new(radii.TopLeft * scale, radii.TopRight * scale, radii.BottomRight * scale, radii.BottomLeft * scale) : corners;
            input.Polygon = bodyPolygon;
            input.JoinedPolygon = joinedPolygon;
            input.Arrow = layout.Arrow is { } arrow && matrix != Matrix3x2.Identity
                ? new(UiWidgetAffineLayout.MapPoint(arrow.Tip, matrix),
                    UiWidgetAffineLayout.MapPoint(arrow.BaseStart, matrix), UiWidgetAffineLayout.MapPoint(arrow.BaseEnd, matrix))
                : layout.Arrow;
            input.AdditionalBlockingBounds = null;
            if (focusableTooltip)
                input.AdditionalBlockingBounds = new(0, 0, _displaySize.X, _displaySize.Y);
            else if (input.Arrow is { } joinedArrow && joinedPolygon is not null)
                input.AdditionalBlockingBounds = UiPopupCaretOutline.IncludeTip(input.Bounds, joinedArrow.Tip);
            else if (input.Arrow is { } blockingArrow && tooltipBehavior.HasValue)
                input.AdditionalBlockingBounds = blockingArrow.Bounds;
            else if (layout.Arrow is { } blockingArrowLegacy)
            {
                var (center, direction, extent) = blockingArrowLegacy.FluentGeometry(default);
                input.AdditionalBlockingBounds = direction < 2
                    ? new(center.X - extent, MathF.Min(center.Y, blockingArrowLegacy.Tip.Y), extent * 2, extent)
                    : new(MathF.Min(center.X, blockingArrowLegacy.Tip.X), center.Y - extent, extent, extent * 2);
            }
            _state.ReleasePreviousPopupKeyboard(surfaceId);
            _blockingKeyboardTier = Math.Max(_state.PreviousPopupKeyboardTier, _state.CurrentPopupKeyboardTier);
            var parentTier = _popupTierDepth;
            var layer = ResolveOverlayTier(input, parentTier, opened);
            _popupTierDepth = layer - 1;
            PushPopup();
            var tooltipBuilder = input.TooltipGroup is not null && _builder.IsPresentationPass ? _builder : null;
            var tooltipDrawStart = tooltipBuilder?.BeginSurfaceDrawRange() ?? 0;
            var viewportBounds = nativeLayout?.Viewport ?? window;
            PushClipRect(viewportBounds, false);
            var parent = _accessibilityParent;
            var widget = _accessibilityWidget;
            var drawing = _drawingOverlay;
            var start = _currentTabStops.Count;
            InteractivePaintCapture? motionCapture = null;
            WidgetAffineSpaceScope? motionCoordinates = null;
            var paintCompleted = false;
            try
            {
                input.Tier = _popupTierDepth;
                input.WasExclusive = exclusive;
                _state.AddPopupBlockingRect(input.Bounds, input.Tier, exclusive ? UiPopupInputMode.Exclusive : UiPopupInputMode.NonModal,
                    surfaceId, corners: input.Corners, polygon: input.Polygon);
                if (input.AdditionalBlockingBounds is { } additionalBlocking)
                    _state.AddPopupBlockingRect(additionalBlocking, input.Tier, UiPopupInputMode.NonModal, surfaceId,
                        triangle: !focusableTooltip && input.UsesTriangleArrow && joinedPolygon is null ? input.Arrow : null,
                        polygon: focusableTooltip ? null : joinedPolygon);
                input.RegisteredFrame = GetFrameCount();
                _blockingKeyboardTier = Math.Max(_blockingKeyboardTier, _state.CurrentPopupKeyboardTier);
                if (nativeLayout.HasValue)
                {
                    if (IsPresentationPass)
                        motionCapture = BeginInteractivePaintGroup(input.TooltipSurfacePaint ??= new(), viewportBounds);
                    if (matrix != Matrix3x2.Identity)
                        motionCoordinates = BeginWidgetAffineSpace(matrix, matrix.M11, viewportBounds, rasterScale: 1);
                }
                else if (motionActive || input.TooltipMotion is not null)
                {
                    var paintBounds = options.TooltipContentOwnsSurface ? layout.Bounds : TPresentation.PaintBounds(context, layout, options);
                    UiPopupPlacement.ValidateRect(paintBounds);
                    var visibleBody = IntersectRect(layout.Bounds, viewportBounds);
                    if (visibleBody.Width > 0 && visibleBody.Height > 0 &&
                        (paintBounds.X > visibleBody.X || paintBounds.Y > visibleBody.Y
                        || paintBounds.X + paintBounds.Width < visibleBody.X + visibleBody.Width
                        || paintBounds.Y + paintBounds.Height < visibleBody.Y + visibleBody.Height))
                        throw new InvalidOperationException("Popover paint bounds must contain the visible surface.");
                    var captureBounds = IntersectRect(paintBounds, viewportBounds);
                    if (captureBounds.Width > 0 && captureBounds.Height > 0)
                    {
                        if (input.TooltipMotion is not null)
                        {
                            motionCapture = BeginInteractivePaintGroup(input.TooltipSurfacePaint ??= new(), captureBounds);
                            if (matrix != Matrix3x2.Identity)
                                motionCoordinates = BeginWidgetAffineSpace(matrix, input.TooltipLastMotion.Scale, viewportBounds, rasterScale: 1);
                        }
                        else
                            motionCapture = BeginInteractivePaintGroup(input.MotionPaint ??= new(), captureBounds);
                    }
                    if (motionActive)
                        input.Paint.MotionRasterLayout = rasterLayout;
                }
                try
                {
                    if (!options.TooltipContentOwnsSurface)
                        TPresentation.PaintSurface(context, input.Paint, layout, options);
                }
                finally { input.Paint.MotionRasterLayout = null; }
                _accessibilityWidget = null;
                _accessibilityParent = surfaceId;
                _drawingOverlay = input;
                var surfaceParent = tooltipTarget is not null && _accessibility?.TryGetStaged(tooltipTarget, out var ownerNode) == true
                    && (ownerNode.Tooltip?.SourceId == surfaceId || options.TooltipShowActionLabel is not null)
                    ? tooltipTarget : parent;
                ExposeAccessibility(surfaceId, surfaceParent, options.TrapFocus && !focusableTooltip ? UiAccessibilityRole.Dialog : options.SurfaceRole,
                    label, layout.Bounds, focusable: false, valuePattern: false, literalLabel: true);
                _accessibility?.SetModal(surfaceId, exclusive);
                var contentBounds = new UiRect(layout.Bounds.X + padding.Left, layout.Bounds.Y + padding.Top, contentWidth, contentHeight);
                _accessibility?.CaptureScrollViewport(surfaceId, contentBounds, contentBounds,
                    new(new(contentBounds.Width, contentBounds.Height), new(contentBounds.Width, contentBounds.Height), default), independentRoot: true);
                if (!options.TooltipContentOwnsSurface)
                    PushStyleColor(UiStyleColor.Text, TPresentation.Foreground(context, options));
                try
                {
                    // The trigger owns the opening press even when the surface covers it.
                    using var bodyClip = bodyPolygon is { } shape ? context.PolygonClip(layout.Bounds, shape)
                        : corners is { } outline ? context.RoundedClip(layout.Bounds, outline) : default;
                    var inside = bodyPolygon is { } painted ? painted.Contains(layout.Bounds, _mousePosition)
                        : corners is not { } clipCorners || clipCorners.Contains(layout.Bounds, _mousePosition);
                    RenderParentDataChild(viewport, null, contentBounds, contentBounds, blockPointer: blockOpeningPointer || !inside);
                }
                finally
                {
                    if (!options.TooltipContentOwnsSurface)
                        PopStyleColor();
                }
                CompleteOverlayFocus(input, surfaceId, layout.Bounds, start, opened, focusableTooltip || !options.DisableAutoFocus,
                    retainFocus: focusableTooltip,
                    allowSurfaceFocus: focusableTooltip || !tooltipBehavior.HasValue || !options.DisableAutoFocus);
                paintCompleted = true;
            }
            finally
            {
                try
                {
                    motionCoordinates?.Dispose();
                    if (motionCapture is { } capture)
                        EndInteractivePaintGroup(capture, paintCompleted && input.Open, opacity,
                            matrix == Matrix3x2.Identity ? null : UiWidgetAffineLayout.MapBounds(capture.Bounds, matrix), nativePopup);
                }
                finally
                {
                    _drawingOverlay = drawing;
                    _accessibilityParent = parent;
                    _accessibilityWidget = widget;
                    PopClipRect();
                    if (tooltipBuilder is not null && paintCompleted && input.Open)
                        input.TooltipPaint = (tooltipBuilder, GetFrameCount(), tooltipDrawStart,
                            tooltipBuilder.BeginSurfaceDrawRange() - tooltipDrawStart);
                    PopPopup();
                    _popupTierDepth = parentTier;
                }
            }
        }
        finally
        {
            if (anchor is null)
            {
                _accessibility?.SetExpansion(root, input.Open ? UiAccessibilityExpansionState.Expanded : UiAccessibilityExpansionState.Collapsed);
                if (input.Open)
                    _accessibility?.SetControlledElement(root, surfaceId);
            }
            FinishLayoutBox(origin, size);
        }
    }
}
