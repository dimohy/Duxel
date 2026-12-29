using System.Numerics;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal void RenderDrawer<TCloseBehavior, TPresentation>(UiDrawer<TCloseBehavior, TPresentation> widget, string id, bool? controlled, bool? pending,
        UiControlActivationOrigin? origin)
        where TCloseBehavior : IUiPointerActivationBehavior
        where TPresentation : IUiDrawerPresentation
    {
        var input = widget.Input;
        var restoreTriggerFocus = widget.RestoreTriggerFocusOnClose;
        if (WindowInsets.Ime == default)
            input.KeyboardBackRequestedFor = null;
        var options = widget.Options;
        input.RetainModalInputDuringExit = widget.RetainModalInputDuringExit && options.Modal;
        var metrics = widget.GetDrawerMetrics();
        if (!float.IsFinite(metrics.Padding) || metrics.Padding < 0 || !float.IsFinite(metrics.Gap) || metrics.Gap < 0
            || !float.IsFinite(metrics.CornerRadius) || metrics.CornerRadius < 0 || !float.IsFinite(metrics.BorderWidth) || metrics.BorderWidth < 0
            || !float.IsFinite(metrics.MinimumContentHeight) || metrics.MinimumContentHeight < 0)
            throw new InvalidOperationException("Drawer presentation metrics must be finite and nonnegative.");
        var root = ResolveId(id);
        var surface = ResolveCachedIdentifier(root, "##surface", false);
        if (input.Surface is not null && input.Surface != surface) CancelOverlay(input, false, true, false);
        input.Surface = surface;
        input.SeenFrame = GetFrameCount();
        input.Parent = _drawingOverlay;
        input.MenuParent = _drawingMenu;
        var inline = input.Inline = options.Type == UiDrawerType.Inline;
        var pointerOnly = input.PointerOnly = !inline && widget.PointerOnlyOverlay;
        var host = inline ? null : widget.HostViewport;
        input.ViewportClip = host?.Clip;
        var context = new UiControlContext(this);
        input.MotionEnabled = widget.IsMotionEnabled(context);
        var enabled = IsControlEnabled && _drawingOverlay is not { Open: false };
        if (!input.MotionEnabled)
        {
            if (enabled && controlled != true && pending != true && FindOverlayExit(input) is { OnCompleted: not null } exit)
                exit.FinishImmediately = true;
            else
                CancelOverlayExit(input);
            input.ReleaseSurfacePaint();
        }
        if (!enabled)
        {
            input.OverlaySwipe = new(screenSpace: true);
            input.OverlaySwipeReveal = null;
            CancelOverlayExit(input);
            if (input.Open) CancelOverlay(input, false, true, true);
            return;
        }
        if (host is { Clip: not { Width: > 0, Height: > 0 } })
        {
            CancelOverlayExit(input);
            if (input.Open) CancelOverlay(input, false, false, false, animateClose: false);
            return;
        }
        if (controlled == false && input.Open)
            CancelOverlay(input, restoreTriggerFocus && OverlayContains(input, _state.FocusedId), false, true);
        if (pending == false && input.Open) RequestOverlayChange(input, false, restoreTriggerFocus);
        var swipeArea = widget.OverlaySwipeArea;
        var canSwipe = !inline && (swipeArea == UiDrawerSwipeArea.Viewport ||
            swipeArea == UiDrawerSwipeArea.Surface && input.Open);
        if (!inline && !canSwipe && !input.Open && controlled != true && pending != true) return;
        var inlineMotion = inline ? widget.GetInlineMotion(context) : null;
        if (inline && !input.Open && controlled != true && pending != true
            && input.InlineMotion.Sample(false, input.MotionEnabled, _state.TimeSeconds) <= 0)
        {
            input.InlineMotion.Update(false, input.MotionEnabled, _state.TimeSeconds, inlineMotion);
            input.ReleaseSurfacePaint();
            return;
        }
        var bottom = options.Position == UiDrawerPosition.Bottom;
        var rightToLeft = options.RightToLeft || context.RightToLeft;
        var left = options.Position == UiDrawerPosition.Start != rightToLeft;
        var viewport = host?.Bounds ?? GetOverlayViewport();
        var viewportClip = inline ? viewport : widget.GetOverlayClip(this, host?.Clip ?? viewport);
        if (!inline && input.RequestedCapturePolicy != UiOwnedPopupCapturePolicy.Inherit &&
            viewportClip is not { Width: > 0, Height: > 0 })
            return;
        var inlineBackMotion = inline ? widget.PredictiveBackMotion : null;
        if (inlineBackMotion is { } inlineProfile && input.Open &&
            RegisterLayoutBack(widget, inlineProfile.WithMouse, out var exitProgress, keepOnCommit: false))
        {
            if (widget.ShouldCloseOnBack() && RequestOverlayChange(input, false, restoreTriggerFocus))
            {
                controlled = false;
                pending = null;
                if (input.MotionEnabled && exitProgress > 0)
                    input.InlineBackExit = (exitProgress, _layoutBackGesture.FromLeft, _state.TimeSeconds);
            }
            else RegisterLayoutBack(widget, inlineProfile.WithMouse, out _);
        }
        var backMotion = inline || !options.Modal ? null : widget.PredictiveBackMotion;
        input.FocusPreservingBackWithMouse = widget.KeyboardBackTakesPriority ? backMotion?.WithMouse : null;
        var keyboardEditor = input.FocusPreservingBackWithMouse.HasValue ? GetOverlayKeyboardBackEditor(input) : null;
        var layoutBack = backMotion is { ArrangeLayout: true };
        var back = default((bool ConsumesPointer, bool Commit));
        var backPreview = default(UiDrawerBackPreview);
        if (layoutBack && backMotion is { } layoutProfile)
        {
            back = input.BackGesture.Read(this, viewport,
                input.Open && string.IsNullOrEmpty(_imeHandler?.GetCompositionText()) && DrawerOwnsBack(input),
                layoutProfile.WithMouse, waitForHorizontalMotion: true, keyboardEditor: keyboardEditor);
            // Layout previews keep following the pointer until Back is resolved at release.
            backPreview = input.BackGesture.SamplePreview(this, layoutProfile.AnimateLayout &&
                !HostPrefersReducedMotion && !context.Theme.ForcedColors.HasValue);
        }
        var canReadPointer = IsHostWindowActive && !DirectContactCancelled && string.IsNullOrEmpty(_imeHandler?.GetCompositionText());
        if (!layoutBack && backMotion is { } profile && input.Open)
            back = input.BackGesture.Read(this, viewport, canReadPointer && DrawerOwnsBack(input), profile.WithMouse,
                keyboardEditor: keyboardEditor);
        UiRect Arrange(UiRect proposed) => layoutBack
            ? widget.ArrangeBackOverlay(this, viewport, proposed, backPreview)
            : widget.ArrangeOverlay(this, viewport, proposed);
        UiRect natural;
        if (inline)
        {
            var size = widget.InlineNaturalSize(context);
            natural = new(0, 0, size.X, size.Y);
        }
        else
        {
            var extent = widget.ResolveExtent(context, bottom ? viewport.Height : viewport.Width);
            natural = bottom ? new(viewport.X, viewport.Y + viewport.Height - extent, viewport.Width, extent)
                : new(left ? viewport.X : viewport.X + viewport.Width - extent, viewport.Y, extent, viewport.Height);
            natural = Arrange(natural);
        }
        var surfaceStyle = widget.GetSurfaceStyle(context, natural);
        input.BarAppearance = widget.WindowBars(surfaceStyle?.Foreground ?? TPresentation.Foreground(context));
        input.ClosedOffset = widget.OverlayClosedOffset(viewport, natural,
            bottom ? new(0, natural.Height) : new(left ? -natural.Width : natural.Width, 0));
        input.OverlayMotion = inline ? null : widget.GetOverlayMotion(context);
        var wasOpen = input.Open;
        var swipeId = canSwipe ? ResolveCachedIdentifier(root, "##horizontal-swipe", false) : null;
        var clickRevision = ViewportClickRevision;
        UiDrawerSwipeUpdate? swipe = null;
        if (swipeId is not null)
        {
            var eligibleForSwipe = canReadPointer && !back.ConsumesPointer && (input.Open ? DrawerOwnsBack(input) : CanContinueViewportDrag);
            var settledSample = input.Open ? input.LastMotion : FindOverlayExit(input)?.Sample(_state.TimeSeconds);
            var reveal = settledSample.HasValue && input.ClosedOffset.X != 0
                ? Math.Clamp(1 - settledSample.Value.Translation.X / input.ClosedOffset.X, 0, 1) : input.Open ? 1 : 0;
            swipe = input.OverlaySwipe.Update(this, swipeId, eligibleForSwipe, input.Open, rightToLeft, reveal);
            if (swipe is { } swipeUpdate)
            {
                input.OverlaySwipeReveal = swipeUpdate.Finished ? null : swipeUpdate.Reveal;
                if (!swipeUpdate.Finished) CancelOverlayExit(input);
                if (swipeUpdate.TargetOpen == false && input.Open)
                {
                    input.LastMotion = SwipeReleaseSample(input.ClosedOffset, swipeUpdate);
                    if (RequestOverlayChange(input, false, restoreTriggerFocus)) return;
                }
            }
        }
        if (!input.Open && (controlled == true || pending == true || swipe?.TargetOpen == true))
        {
            if (origin is { } activation)
            {
                if (!ReferenceEquals(activation.ContextToken, _controlActivationToken))
                    throw new InvalidOperationException("A Drawer cannot use an activation origin from another UI context.");
                input.Trigger = activation.Id;
                input.TriggerTier = activation.Tier;
                input.TriggerSeenFrame = activation.Frame;
            }
            else if (_state.FocusedId is not null || FindOverlayExit(input)?.FocusAfterExit is null)
            {
                input.Trigger = _state.FocusedId;
                input.TriggerTier = _popupTierDepth;
            }
            RequestOverlayChange(input, true, false);
        }
        if (swipe is { Finished: true } completedSwipe)
        {
            var swipeFrame = SwipeReleaseSample(input.ClosedOffset, completedSwipe);
            if (input.Open && input.MotionEnabled)
            {
                input.EntryFrom = swipeFrame;
                input.EnterStartedAt = _state.TimeSeconds;
            }
            else if (!input.Open)
            {
                input.LastMotion = swipeFrame;
                PrepareDrawerClosing(input);
            }
        }
        var opened = input.Open && !wasOpen;
        var canDismiss = input.Open && !opened && !pointerOnly
            && (!inline || widget.DismissOnEscapeRelease && input.Tier >= _blockingKeyboardTier)
            && string.IsNullOrEmpty(_imeHandler?.GetCompositionText());
        var gestureEditor = input.BackGesture.KeyboardEditor;
        var close = back.Commit ? (gestureEditor is null || gestureEditor == keyboardEditor) &&
                !widget.TryHandleBack(this) && widget.ShouldCloseOnBack()
            : canDismiss && OverlayOwnsEscape(input, includeTrigger: false) && HasDrawerDismissKey(widget);
        if (close && RequestOverlayChange(input, false, restoreTriggerFocus) && !inline) return;

        var inlineFrame = inline ? input.InlineMotion.Update(input.Open, input.MotionEnabled, _state.TimeSeconds, inlineMotion) : default;
        var inlineDrag = inline && input.InlineMotion.Dragging;
        if (inlineFrame.NextFrameTimeSeconds is { } nextInlineFrame) RequestFrameAt(nextInlineFrame);
        var overlayReveal = input.OverlaySwipeReveal;
        if (!input.Open && (inline ? inlineFrame.Value <= 0 : overlayReveal.GetValueOrDefault() <= 0))
        {
            if (inline)
            {
                input.InlineBackExit = null;
                input.ReleaseSurfacePaint();
            }
            return;
        }
        if (!inline && input.Open && !opened && widget.SurfaceActions is { } actions &&
            TakeSurfaceAction(surface, IntersectRect(viewportClip, natural), input.Tier >= _blockingKeyboardTier, actions) is { } surfaceRequest)
        {
            surfaceRequest.Result = widget.ApplySurfaceAction(surfaceRequest.Action);
            if (!input.Open)
                return;
            if (surfaceRequest.Result == UiAccessibilityResult.Success)
                natural = Arrange(natural);
        }
        UiRect inlineAllocation = default;
        if (inline)
        {
            var size = UiDrawerInlineMotion.Allocation(new(natural.Width, natural.Height), inlineFrame.Value, bottom);
            var at = AllocateLayoutBox(size);
            inlineAllocation = new(at.X, at.Y, size.X, size.Y);
            if (input.Open && !opened && widget.SurfaceActions is { } inlineActions &&
                TakeSurfaceAction(surface, IntersectRect(CurrentClipRect, inlineAllocation),
                    _popupTierDepth >= _blockingKeyboardTier, inlineActions) is { } inlineRequest)
            {
                inlineRequest.Result = widget.ApplySurfaceAction(inlineRequest.Action);
                if (!input.Open)
                {
                    // Retarget after the action at the same allocation, before either draw pass advances.
                    var exitFrame = input.InlineMotion.Update(false, input.MotionEnabled, _state.TimeSeconds, inlineMotion);
                    if (exitFrame.NextFrameTimeSeconds is { } nextExit) RequestFrameAt(nextExit);
                }
            }
            natural = natural with { X = at.X, Y = at.Y };
            if (bottom) natural = natural with { Y = at.Y + size.Y - natural.Height };
            else if (widget.SlideInlineFromOutside == left)
                natural = natural with { X = at.X + size.X - natural.Width };
            if (!input.Open && !inlineDrag)
            {
                var exitTransform = Matrix3x2.Identity;
                if (input.InlineBackExit is { } exit && inlineBackMotion is { } motionProfile)
                {
                    var remaining = Math.Clamp(1 - (_state.TimeSeconds - exit.StartedAt) / .2, 0, 1);
                    exitTransform = UiDrawerBackGesture.Transform(motionProfile, viewport, natural, bottom, left,
                        exit.FromLeft, exit.Progress * (float)remaining).Surface;
                }
                PushClipRect(UiWidgetAffineLayout.MapBounds(inlineAllocation, exitTransform), true);
                try
                {
                    if (input.SurfacePaint is { } paint && paint.For(this) is { Content: not null } binding)
                        CompositeInteractivePaintGroup(binding, UiWidgetAffineLayout.MapBounds(natural, exitTransform), 1);
                }
                finally { PopClipRect(); }
                FinishLayoutBox(at, size);
                return;
            }
        }
        if (!inline && opened && input.MotionEnabled) input.EnterStartedAt = _state.TimeSeconds;
        var entryTiming = input.EnterStartedAt.HasValue && input.OverlayMotion is { } entryMotion
            ? input.GetEntryTiming(entryMotion, input.EntryFrom, input.ClosedOffset) : new(UiDrawerMotion.DurationSeconds);
        var entryDuration = entryTiming.Duration;
        var elapsed = input.EnterStartedAt is { } start ? _state.TimeSeconds - start : entryDuration;
        var active = !inline && overlayReveal is null && input.MotionEnabled && elapsed < entryDuration;
        var motion = overlayReveal is { } revealForPaint ? SwipeSample(input.ClosedOffset, revealForPaint) : active
            ? input.OverlayMotion?.Enter(elapsed, input.EntryFrom, input.ClosedOffset, entryTiming) ?? UiDrawerMotion.Sample(elapsed, input.EntryFrom)
            : new UiOverlayMotionSample(1, 1, 1);

        using var screen = inline ? default : BeginWidgetScreenSpace();
        var padding = metrics.Padding + metrics.BorderWidth;
        var outset = widget.HeaderNavigation is null ? default : TPresentation.HeaderNavigationOutset;
        if (!float.IsFinite(outset.X) || !float.IsFinite(outset.Y) || outset.X < 0 || outset.Y < 0)
            throw new InvalidOperationException("Drawer header navigation outsets must be finite and nonnegative.");
        var sideOutset = MathF.Min(outset.X, metrics.Padding);
        var topOutset = MathF.Min(outset.Y, metrics.Padding);
        var sidePadding = padding - sideOutset;
        var bodyBounds = new UiRect(natural.X + sidePadding, natural.Y + padding - topOutset,
            MathF.Max(0, natural.Width - 2 * sidePadding), MathF.Max(0, natural.Height - 2 * padding + topOutset));
        var insets = inline ? widget.GetBodyInsets(context) : widget.GetOverlayBodyInsets(context, viewport, natural, motion.Translation.Y);
        if (insets != default)
            bodyBounds = new(bodyBounds.X + MathF.Min(bodyBounds.Width, insets.Left),
                bodyBounds.Y + MathF.Min(bodyBounds.Height, insets.Top),
                MathF.Max(0, bodyBounds.Width - (insets.Left + insets.Right)),
                MathF.Max(0, bodyBounds.Height - (insets.Top + insets.Bottom)));
        var shortScreen = options.ScrollBody && (natural.Height <= 359 || !options.StickyHeaderFooter);
        widget.Body.Configure(false, shortScreen, options.ShowCloseButton, options.CloseLabel,
            bodyBounds.Height, !shortScreen, rightToLeft, actionsStart : true, scrollBody : options.ScrollBody, autoStackActions : true,
            navigationOutset : sideOutset, metrics : metrics, showTitle : widget.ShowHeaderTitle);
        widget.Body.ScrollSeparator = !shortScreen && options.ScrollBody ? TPresentation.ScrollSeparator(context) : null;
        using var text = TPresentation.BeginBodyText(context);
        using var windowInsets = widget.ConsumedBodyWindowInsets is { } consumed
            ? BeginOverlayWindowInsets(consumed) : default;
        context.MeasureParentDataChild(widget.SurfaceViewport, null, UiBoxConstraints.Tight(new(bodyBounds.Width, bodyBounds.Height)));
        var predictive = inlineBackMotion is { } inlineBack
            ? SampleLayoutBack(widget, inlineBack, viewport, natural, input.MotionEnabled, bottom, left)
            : overlayReveal is null && !layoutBack && backMotion is { } backProfile
            ? input.BackGesture.Sample(this, backProfile, viewport, natural, bottom, left,
                input.MotionEnabled && !HostPrefersReducedMotion && gestureEditor is null)
            : (Surface: Matrix3x2.Identity, Body: Matrix3x2.Identity);
        input.BackTransform = predictive.Surface;
        var matrix = predictive.Surface * Matrix3x2.CreateTranslation(motion.Translation.X, motion.Translation.Y);
        var surfaceScaleY = inline ? 1 : widget.OverlaySurfaceScaleY(viewport, natural, motion.Translation);
        var fill = natural;
        if (widget.FillOpeningOvershoot && !bottom)
        {
            // Extend the outer contour at the start edge while the content keeps its measured width.
            var overshoot = inline ? inlineAllocation.Width - natural.Width : left ? motion.Translation.X : -motion.Translation.X;
            if (overshoot > 0)
                fill = natural with { X = left ? natural.X - overshoot : natural.X, Width = natural.Width + overshoot };
        }
        var surfaceBounds = UiRoundedSurfaceStyle.ScaleVertical(fill, natural.Y, surfaceScaleY);
        var transformedSurface = UiWidgetAffineLayout.MapBounds(surfaceBounds, matrix);
        var ownerClip = viewportClip;
        var desktopClip = inline || host is not null ? null : widget.GetOverlayOverflowClip(this, viewport);
        var desktopSurface = desktopClip.HasValue ? IntersectRect(desktopClip.Value, transformedSurface) : default;
        var useOverflowWindow = desktopSurface is { Width: > 0, Height: > 0 } && IntersectRect(ownerClip, desktopSurface) != desktopSurface;
        if (useOverflowWindow && desktopClip is { } overflowClip)
            viewportClip = overflowClip;
        input.Bounds = inline ? WidgetScreenBounds(transformedSurface) : transformedSurface;
        if (!inline) input.Bounds = IntersectRect(viewportClip, input.Bounds);
        input.Outline = !inline && widget.ShapeDefinesOverlayHitTarget && surfaceStyle is { } outlineStyle
            ? UiDrawerOutline.Create(fill, input.Bounds, outlineStyle, surfaceScaleY, matrix) : null;
        input.NaturalBounds = natural;
        input.LastMotion = motion;
        input.MotionNextAt = active ? Math.Min(input.EnterStartedAt!.Value + entryDuration, _state.TimeSeconds + 1d / 60) : null;
        if (!active) input.ResetMotion();
        var exclusive = !inline && options.Modal;
        var keyboardModal = exclusive && host is null && !pointerOnly;
        var focusOnActivation = (opened || input.AutoFocusPending ||
            keyboardModal && !input.WasExclusive && !OverlayContains(input, _state.FocusedId))
            && (!inline || widget.FocusInlineOnOpen && inlineAllocation is { Width: > 0, Height: > 0 });
        input.AdditionalBlockingBounds = exclusive ? ownerClip : null;
        var backdropLabel = widget.BackdropDismissLabel;
        var backdropId = exclusive && !pointerOnly && backdropLabel is not null && _accessibility is not null
            ? ResolveCachedIdentifier(root, "##backdrop", false) : null;
        var backdropPoint = backdropId is null ? null
            : DrawerBackdropPoint(ownerClip, input.Bounds) ?? input.Outline?.FindBackdropPoint(ownerClip);
        if (backdropId is not null && input.Open && !opened &&
            TakeSurfaceAction(backdropId, ownerClip, backdropPoint.HasValue && input.Tier >= _blockingKeyboardTier,
                new(null, false, false, backdropLabel)) is { } backdropRequest)
        {
            var dismissed = RequestOverlayChange(input, false, restoreTriggerFocus);
            backdropRequest.Result = dismissed ? UiAccessibilityResult.Success : UiAccessibilityResult.InvalidOperation;
            if (dismissed)
                return;
        }
        if (!inline && input.Open && !opened && options.LightDismiss)
        {
            var consumesPointer = back.ConsumesPointer || overlayReveal.HasValue || swipe.HasValue;
            var inside = OverlayPointerInside(input);
            if (_leftMousePressed)
            {
                var outsidePress = !consumesPointer && !inside && IsScreenHovering(ownerClip);
                var dismissOnPress = widget.DismissOnOutsidePointerDown;
                if (outsidePress && dismissOnPress && RequestOverlayChange(input, false, restoreTriggerFocus && exclusive && !pointerOnly))
                    return;
                input.BackdropPressed = outsidePress && !dismissOnPress;
            }
            var dismiss = !consumesPointer && _leftMouseReleased && input.BackdropPressed && !inside
                && IsScreenHovering(host is null ? ownerClip : viewportClip);
            if (consumesPointer || !_leftMouseDown || _leftMouseReleased) input.BackdropPressed = false;
            if (dismiss && RequestOverlayChange(input, false, restoreTriggerFocus && exclusive && !pointerOnly)) return;
        }
        // A dismiss request can leave a controlled drawer visible for its exit motion.
        // Read the input policy after dispatching that request, before rendering its children.
        var suspendContent = !inline && widget.SuspendOverlayContentInput;
        if (suspendContent)
            EndOverlayTextInput(input);
        var parentTier = _popupTierDepth;
        if (!inline)
        {
            _state.ReleasePreviousPopupKeyboard(surface);
            _blockingKeyboardTier = Math.Max(_state.PreviousPopupKeyboardTier, _state.CurrentPopupKeyboardTier);
            _popupTierDepth = ResolveOverlayTier(input, parentTier, opened) - 1;
            PushPopup();
            PushClipRect(viewportClip, false);
        }
        else PushClipRect(UiWidgetAffineLayout.MapBounds(inlineAllocation, matrix), true);
        var parent = _accessibilityParent;
        // A window-wide sheet must be discoverable outside the layout box that owns it.
        var surfaceParent = input.Outline.HasValue ? input.Parent?.Surface ?? string.Empty : parent;
        var ownerWidget = _accessibilityWidget;
        var drawing = _drawingOverlay;
        var accessibility = _accessibility;
        var keyboardTier = _blockingKeyboardTier;
        var previewOnly = !input.Open && (inlineDrag || overlayReveal.HasValue);
        var tabStart = _currentTabStops.Count;
        OwnedSurfaceCapture? ownedSurface = null;
        InteractivePaintCapture? capture = null;
        WidgetAffineSpaceScope? coordinates = null;
        var painted = false;
        try
        {
            input.Tier = _popupTierDepth;
            var previousFocus = _state.FocusedId;
            input.WasExclusive = keyboardModal;
            if (!inline && !previewOnly)
            {
                _state.AddPopupBlockingRect(input.Bounds, input.Tier, keyboardModal ? UiPopupInputMode.Exclusive : UiPopupInputMode.NonModal, surface);
                if (input.AdditionalBlockingBounds is { } backdropBounds) _state.AddPopupBlockingRect(backdropBounds, input.Tier, UiPopupInputMode.NonModal, surface);
                input.RegisteredFrame = GetFrameCount();
                _blockingKeyboardTier = Math.Max(_blockingKeyboardTier, _state.CurrentPopupKeyboardTier);
            }
            var requestedPolicy = inline ? UiOwnedPopupCapturePolicy.Inherit : input.RequestedCapturePolicy;
            var ownedPolicy = useOverflowWindow && requestedPolicy == UiOwnedPopupCapturePolicy.Inherit
                ? ActiveOwnedSurfacePolicy : requestedPolicy;
            input.BackdropColor = exclusive ? surfaceStyle?.Backdrop ?? TPresentation.Backdrop(context) : default;
            var backdrop = input.BackdropColor;
            if (backdrop.Rgba >> 24 != 0)
                backdrop = new((backdrop.Rgba & 0x00ffffff)
                    | ((uint)MathF.Round((backdrop.Rgba >> 24) * motion.BackdropOpacity) << 24));
            var captureBackdrop = requestedPolicy != UiOwnedPopupCapturePolicy.Inherit && widget.CaptureOverlayBackdropWithSurface;
            if (!captureBackdrop && backdrop.Rgba >> 24 != 0)
                AddRectFilled(useOverflowWindow ? ownerClip : viewport, backdrop, _whiteTexture);
            input.PaintCapturePolicy = ownedPolicy != UiOwnedPopupCapturePolicy.Inherit ? ownedPolicy : ActiveOwnedSurfacePolicy;
            if (inline && input.MotionEnabled && natural.Width > 0 && natural.Height > 0)
                capture = BeginInteractivePaintGroup(input.SurfacePaint ??= new(), fill);
            if (inline && !matrix.IsIdentity)
                coordinates = BeginWidgetAffineSpace(matrix, 1, CurrentClipRect, rasterScale: 1);
            if (!inline)
            {
                var (shadowBounds, shadowStyle) = widget.ArrangeOverlayShadow(fill, surfaceStyle);
                var shadowOptions = shadowStyle?.Shadow ?? TPresentation.Shadow(context);
                var shadowShape = shadowStyle?.ExtendedShape(shadowBounds) ?? shadowBounds;
                var independentSurface = useOverflowWindow || ownedPolicy != UiOwnedPopupCapturePolicy.Inherit;
                if (input.MotionEnabled || independentSurface)
                {
                    var captureBounds = surfaceBounds;
                    if (shadowOptions != default)
                    {
                        var shadowPaint = UiRoundedSurfaceStyle.ScaleVertical(shadowOptions.PaintBounds(shadowShape), natural.Y, surfaceScaleY);
                        captureBounds = UiDrawListBuilder.Union(captureBounds, shadowPaint);
                    }
                    if (independentSurface)
                    {
                        ownedSurface = BeginOwnedSurfaceCapture(input.OwnedSurfacePaint ??= new(), surface, viewportClip,
                            ownedPolicy, inputEnabled: !previewOnly && (!useOverflowWindow || !suspendContent),
                            preferredBounds: PadOwnedSurfaceBounds(captureBounds));
                        if (captureBackdrop && backdrop.Rgba >> 24 != 0)
                            AddRectFilled(ownerClip, backdrop, _whiteTexture);
                    }
                    if (input.MotionEnabled || !matrix.IsIdentity)
                        capture = BeginInteractivePaintGroup(input.SurfacePaint ??= new(), captureBounds);
                }
                if (active || overlayReveal.HasValue || !predictive.Surface.IsIdentity)
                    coordinates = BeginWidgetAffineSpace(matrix, 1, viewportClip, rasterScale: 1);
                if (shadowOptions != default)
                {
                    var shadow = input.Shadow ??= new(shadowOptions);
                    shadow.Options = shadowOptions;
                    if (shadowStyle is { } styledShadow)
                        styledShadow.PaintShadow(context, shadowBounds, shadow, surfaceScaleY);
                    else
                        context.BoxShadowFittingBudget(shadow, shadowBounds, metrics.CornerRadius);
                }
            }
            if (surfaceStyle is { } style)
                style.Paint(context, fill, surfaceScaleY);
            else
                context.Frame(fill, TPresentation.Background(context), context.Theme.ForcedColors?.CanvasText ?? default,
                    metrics.CornerRadius, context.Theme.ForcedColors is null ? 0 : metrics.BorderWidth);
            if (inline && options.Separator)
            {
                var edge = bottom ? new UiRect(natural.X, natural.Y, natural.Width, 1)
                    : new(left ? natural.X + natural.Width - 1 : natural.X, natural.Y, 1, natural.Height);
                context.Frame(edge, context.Theme.Separator, default, 0, 0);
            }
            _accessibilityWidget = null;
            _accessibilityParent = surface;
            if (previewOnly)
            {
                _accessibility = null;
                _blockingKeyboardTier = int.MaxValue;
            }
            else _drawingOverlay = input;
            ExposeAccessibility(surface, surfaceParent, inline ? UiAccessibilityRole.Group : UiAccessibilityRole.Dialog,
                widget.AccessibleName ?? widget.Title, surfaceBounds, focusable : false, valuePattern : false, literalLabel : true);
            if (!inline)
            {
                _accessibility?.SetModal(surface, keyboardModal);
                _accessibility?.SetDialogDescription(surface, options.Description);
                if (input.Outline is { } outline)
                {
                    _accessibility?.SetScreenPointGeometry(surface, outline);
                    _accessibility?.RaiseStagedPointOverlay(surface);
                }
            }
            if (widget.SurfaceActions is { } surfaceActions)
                _accessibility?.SetSurfaceActions(surface, surfaceActions);
            PushStyleColor(UiStyleColor.Text, surfaceStyle?.Foreground ?? TPresentation.Foreground(context));
            if (surfaceStyle is { } colors)
                PushStyleColor(UiStyleColor.PopupBg, colors.Background);
            try
            {
                using var clip = surfaceStyle is { } shape ? shape.ClipContents(context, fill, surfaceScaleY) : default;
                var outsideOutline = input.Outline is not null && !input.ContainsScreenPoint(WidgetScreenPoint(_mousePosition));
                using var pointer = new LayoutPointerBlockScope(this, suspendContent || back.ConsumesPointer
                    || inlineDrag || overlayReveal.HasValue || outsideOutline);
                using var keyboard = pointerOnly || suspendContent ? new PopupKeyboardScope(this) : default;
                var savedPointer = pointerOnly ? _state.ExchangePopupPointer(input.PointerState) : default;
                try
                {
                    if (predictive.Body.IsIdentity || bodyBounds.Width <= 0 || bodyBounds.Height <= 0)
                        RenderParentDataChild(widget.SurfaceViewport, null, bodyBounds, bodyBounds);
                    else
                        RenderPredictiveDrawerBody(input, widget.SurfaceViewport, bodyBounds, predictive.Body);
                }
                finally
                {
                    if (pointerOnly)
                    {
                        var pointerState = _state.ExchangePopupPointer(savedPointer);
                        input.PointerState = input.Open ? pointerState : default;
                    }
                }
            }
            finally { PopStyleColor(surfaceStyle.HasValue ? 2 : 1); }
            if (!suspendContent && !inline && widget.SuspendOverlayContentInput)
                EndOverlayTextInput(input);
            if (swipeId is not null && input.Open && !opened)
                input.OverlaySwipe.Capture(this, clickRevision,
                    canReadPointer && !back.ConsumesPointer && CanTrackViewportDrag &&
                    (IsTouchContact || widget.OverlaySwipeWithMouse) && IsScreenHovering(viewportClip) &&
                    (swipeArea == UiDrawerSwipeArea.Viewport || input.ContainsScreenPoint(ScreenDragPointer)), natural.Width);
            if (surfaceScaleY == 1)
                surfaceStyle?.PaintBorder(context, fill);
            if (suspendContent && OverlayContains(input, _state.FocusedId))
            {
                // Retain logical focus for the return to the trigger without editing the departing field.
                _focusedControlSeen = true;
                _focusedControlTier = input.Tier;
            }
            else if (!previewOnly && !pointerOnly && !suspendContent)
                CompleteOverlayFocus(input, surface, fill, tabStart, focusOnActivation, !inline || widget.FocusInlineOnOpen,
                    keyboardModal, previousFocus, allowSurfaceFocus: !inline || !inlineFrame.Running);
            input.AutoFocusPending = inline
                ? widget.FocusInlineOnOpen && (opened || input.AutoFocusPending) && inlineFrame.Running && input.Members.Count == 0
                : active && input.Members.Count == 0;
            if (input.Open && backdropId is not null && backdropPoint is { } point)
            {
                coordinates?.Dispose();
                coordinates = null;
                _accessibility?.Add(new(backdropId, surfaceParent, UiAccessibilityRole.Button, backdropLabel!, ownerClip,
                    _popupTierDepth >= _blockingKeyboardTier, false, false, Focusable: false, ValuePattern: false)
                {
                    ClickablePoint = point,
                    PointGeometry = new DrawerBackdropGeometry(ownerClip, input.Bounds, input.Outline)
                });
                _accessibility?.RaiseStagedPointOverlay(backdropId);
            }
            painted = true;
        }
        finally
        {
            try
            {
                if (previewOnly) _accessibility = accessibility;
                coordinates?.Dispose();
                if (capture is { } captured) EndInteractivePaintGroup(captured, painted && (input.Open || previewOnly), motion.Opacity,
                    UiWidgetAffineLayout.MapBounds(captured.Bounds, matrix));
                if (painted && input.Open && IsPresentationPass && predictive.Body.IsIdentity)
                    input.ReleaseBackBodyPaint();
            }
            finally
            {
                try
                {
                    if (ownedSurface is not null)
                        EndOwnedSurfaceCapture(ownedSurface, painted && (input.Open || previewOnly));
                }
                finally
                {
                    _accessibilityParent = parent;
                    _accessibilityWidget = ownerWidget;
                    _drawingOverlay = drawing;
                    if (previewOnly)
                        _blockingKeyboardTier = keyboardTier;
                    PopClipRect();
                    if (!inline) PopPopup();
                    _popupTierDepth = parentTier;
                }
            }
        }
        if (inline) FinishLayoutBox(new(inlineAllocation.X, inlineAllocation.Y), new(inlineAllocation.Width, inlineAllocation.Height));
    }

    private sealed record DrawerBackdropGeometry(UiRect Viewport, UiRect Sheet, UiDrawerOutline? Outline) : IUiAccessibilityPointGeometry
    {
        public bool ContainsPoint(float x, float y) => UiWidgetClipGeometry.Contains(Viewport, new(x, y))
            && !(Outline?.ContainsPoint(x, y) ?? UiWidgetClipGeometry.Contains(Sheet, new(x, y)));
    }

    private static UiVector2? DrawerBackdropPoint(UiRect viewport, UiRect sheet)
    {
        if (viewport.Width <= 0 || viewport.Height <= 0)
            return null;
        sheet = IntersectRect(viewport, sheet);
        var centerX = viewport.X + viewport.Width * .5f;
        var centerY = viewport.Y + viewport.Height * .5f;
        if (sheet.Width <= 0 || sheet.Height <= 0)
            return Candidate(centerX, centerY);
        var sheetRight = sheet.X + sheet.Width;
        var sheetBottom = sheet.Y + sheet.Height;
        var right = viewport.X + viewport.Width;
        var bottom = viewport.Y + viewport.Height;
        return Candidate(centerX, viewport.Y + (sheet.Y - viewport.Y) * .5f)
            ?? Candidate(viewport.X + (sheet.X - viewport.X) * .5f, centerY)
            ?? Candidate(sheetRight + (right - sheetRight) * .5f, centerY)
            ?? Candidate(centerX, sheetBottom + (bottom - sheetBottom) * .5f);

        // The midpoint of a subpixel strip can round onto the sheet or the excluded viewport edge.
        UiVector2? Candidate(float x, float y)
        {
            var point = new UiVector2(x, y);
            return UiWidgetClipGeometry.Contains(viewport, point) && !UiWidgetClipGeometry.Contains(sheet, point) ? point : null;
        }
    }

    internal void CaptureClosedDrawerSwipe<TPresentation>(UiDrawer<TPresentation> drawer, uint clickRevision)
        where TPresentation : IUiDrawerPresentation
    {
        if (drawer.OverlaySwipeArea != UiDrawerSwipeArea.Viewport || drawer.IsOpen || !_leftMousePressed)
            return;

        var viewport = drawer.HostViewport?.Clip ?? GetOverlayViewport();
        drawer.Input.OverlaySwipe.Capture(this, clickRevision,
            IsHostWindowActive && !DirectContactCancelled && CanTrackViewportDrag
            && viewport is { Width: > 0, Height: > 0 } && IsScreenHovering(viewport),
            MathF.Abs(drawer.Input.ClosedOffset.X));
    }

    internal UiDrawerViewport ResolveDrawerViewport(UiRect bounds)
    {
        var screen = GetOverlayViewport();
        var visible = WidgetScreenBounds(IntersectRect(CurrentClipRect, bounds));
        return new(WidgetScreenBounds(bounds), IntersectRect(visible, screen));
    }

    private static UiOverlayMotionSample SwipeSample(UiVector2 closedOffset, float reveal)
        => new(1, 1, reveal, new(closedOffset.X * (1 - reveal), closedOffset.Y * (1 - reveal)));

    private static UiOverlayMotionSample SwipeReleaseSample(UiVector2 closedOffset, UiDrawerSwipeUpdate swipe)
        => SwipeSample(closedOffset, swipe.Reveal) with
        {
            SettlingGesture = true,
            TranslationVelocity = new(-closedOffset.X * swipe.RevealVelocity, 0)
        };

    private void RenderPredictiveDrawerBody(UiDrawerInputState input, UiWidget child, UiRect bounds, Matrix3x2 matrix)
    {
        var clip = CurrentClipRect;
        if (!IsPresentationPass)
        {
            using var inputCoordinates = BeginWidgetAffineSpace(matrix, 1, clip, rasterScale: 1);
            RenderParentDataChild(child, null, bounds, bounds);
            return;
        }

        // Paint the body once in its own coordinates. Only its composite is scaled inside the drawer surface.
        var capture = BeginInteractivePaintGroup(input.BackBodyPaint ??= new(), bounds);
        var completed = false;
        try
        {
            using var coordinates = BeginWidgetAffineSpace(matrix, 1, clip, rasterScale: 1);
            RenderParentDataChild(child, null, bounds, bounds);
            completed = true;
        }
        finally { EndInteractivePaintGroup(capture, completed && input.Open, 1, UiWidgetAffineLayout.MapBounds(bounds, matrix)); }
    }

    private bool DrawerOwnsBack(UiDrawerInputState input) => IsHostWindowActive &&
        input.Tier >= _blockingKeyboardTier && FindMenuInOverlay(_activeMenu, input) is null;

    private bool PointerTargetsFocusPreservingBackGesture()
    {
        if (_overlays is null || _state.FocusedId is not { } focus || !IsHostWindowActive || DirectContactCancelled ||
            !string.IsNullOrEmpty(_imeHandler?.GetCompositionText()))
            return false;

        foreach (var overlay in _overlays)
        {
            if (overlay is UiDrawerInputState { Open: true, FocusPreservingBackWithMouse: { } withMouse } drawer &&
                UiDrawerBackGesture.IsEdgePress(this, drawer.ViewportClip ?? GetOverlayViewport(), withMouse, out _) &&
                DrawerOwnsBack(drawer) && OverlayContains(drawer, focus))
                return true;
        }
        return false;
    }

    private bool HasDrawerDismissKey<TCloseBehavior, TPresentation>(UiDrawer<TCloseBehavior, TPresentation> widget)
        where TCloseBehavior : IUiPointerActivationBehavior
        where TPresentation : IUiDrawerPresentation
    {
        var escape = false;
        for (var i = 0; i < _keyEvents.Count; i++)
        {
            var key = _keyEvents[i];
            if (key.IsDown != widget.DismissOnEscapeRelease && key.Key == UiKey.Escape && key.Modifiers == KeyModifiers.None)
                escape = true;
            else if (widget.IsAdditionalDismissKey(key))
                return !widget.TryHandleBack(this) && widget.ShouldCloseOnBack();
        }
        return escape && widget.ShouldCloseOnEscape();
    }
}
