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
        var options = widget.Options;
        var metrics = TPresentation.Metrics;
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
        input.MotionEnabled = options.MotionEnabled;
        var enabled = IsControlEnabled && _drawingOverlay is not { Open: false };
        if (!input.MotionEnabled)
        {
            if (enabled && controlled != true && pending != true && FindOverlayExit(input) is { OnCompleted: not null } exit)
                exit.FinishImmediately = true;
            else
                CancelOverlayExit(input);
            input.SurfacePaint?.Dispose();
            input.SurfacePaint = null;
        }
        if (!enabled)
        {
            CancelOverlayExit(input);
            if (input.Open) CancelOverlay(input, false, true, true);
            return;
        }
        if (controlled == false && input.Open)
            CancelOverlay(input, widget.RestoreFocusOnControlledClose && OverlayContains(input, _state.FocusedId), false, true);
        if (pending == false && input.Open) RequestOverlayChange(input, false, true);
        if (!inline && !input.Open && controlled != true && pending != true) return;
        if (inline && !input.Open && controlled != true && pending != true
            && input.InlineMotion.Sample(false, options.MotionEnabled, _state.TimeSeconds) <= 0)
        {
            input.InlineMotion.Update(false, options.MotionEnabled, _state.TimeSeconds);
            input.SurfacePaint?.Dispose();
            input.SurfacePaint = null;
            return;
        }
        var context = new UiControlContext(this);
        var bottom = options.Position == UiDrawerPosition.Bottom;
        var rightToLeft = options.RightToLeft || context.RightToLeft;
        var left = options.Position == UiDrawerPosition.Start != rightToLeft;
        var viewport = GetOverlayViewport();
        bool CanReadBack() => IsHostWindowActive && input.Tier >= _blockingKeyboardTier &&
            FindMenuInOverlay(_activeMenu, input) is null;
        var backMotion = inline || !options.Modal ? null : widget.PredictiveBackMotion;
        var layoutBack = backMotion is { ArrangeLayout: true };
        var back = default((bool ConsumesPointer, bool Commit));
        var backPreview = default(UiDrawerBackPreview);
        if (layoutBack && backMotion is { } layoutProfile)
        {
            back = input.BackGesture.Read(this, viewport,
                input.Open && string.IsNullOrEmpty(_imeHandler?.GetCompositionText()) && CanReadBack(),
                layoutProfile.WithMouse, waitForHorizontalMotion: true);
            backPreview = input.BackGesture.SamplePreview(this, layoutProfile.AnimateLayout &&
                !HostPrefersReducedMotion && !context.Theme.ForcedColors.HasValue);
        }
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
            var extent = options.ResolveExtent(bottom ? viewport.Height : viewport.Width);
            natural = bottom ? new(viewport.X, viewport.Y + viewport.Height - extent, viewport.Width, extent)
                : new(left ? viewport.X : viewport.X + viewport.Width - extent, viewport.Y, extent, viewport.Height);
            natural = Arrange(natural);
        }
        var surfaceStyle = widget.GetSurfaceStyle(context, natural);
        input.ClosedOffset = widget.OverlayClosedOffset(viewport, natural,
            bottom ? new(0, natural.Height) : new(left ? -natural.Width : natural.Width, 0));
        input.OverlayMotion = inline ? null : widget.GetOverlayMotion(context);
        var wasOpen = input.Open;
        if (controlled == true && !input.Open || pending == true && !input.Open)
        {
            if (origin is { } activation)
            {
                if (!ReferenceEquals(activation.ContextToken, _controlActivationToken))
                    throw new InvalidOperationException("A Drawer cannot use an activation origin from another UI context.");
                input.Trigger = activation.Id;
                input.TriggerTier = activation.Tier;
                input.TriggerSeenFrame = activation.Frame;
            }
            else { input.Trigger = _state.FocusedId; input.TriggerTier = _popupTierDepth; }
            RequestOverlayChange(input, true, false);
        }
        var inlineFrame = inline ? input.InlineMotion.Update(input.Open, options.MotionEnabled, _state.TimeSeconds) : default;
        var inlineDrag = inline && input.InlineMotion.Dragging;
        if (inlineFrame.NextFrameTimeSeconds is { } nextInlineFrame) RequestFrameAt(nextInlineFrame);
        if (!input.Open && (!inline || inlineFrame.Value <= 0))
        {
            if (inline) { input.SurfacePaint?.Dispose(); input.SurfacePaint = null; }
            return;
        }
        var opened = !wasOpen;
        var canDismiss = !inline && !opened && string.IsNullOrEmpty(_imeHandler?.GetCompositionText());
        if (!layoutBack && backMotion is { } profile)
            back = input.BackGesture.Read(this, viewport, canDismiss && CanReadBack(), profile.WithMouse);
        var close = back.Commit ? widget.ShouldCloseOnBack()
            : canDismiss && OverlayOwnsEscape(input, includeTrigger: false) && HasDrawerDismissKey(widget);
        if (close && RequestOverlayChange(input, false, true)) return;
        if (!inline && !opened && widget.SurfaceActions is { } actions &&
            TakeSurfaceAction(surface, IntersectRect(viewport, natural), input.Tier >= _blockingKeyboardTier, actions) is { } surfaceRequest)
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
            natural = natural with { X = at.X, Y = at.Y };
            if (bottom) natural = natural with { Y = at.Y + size.Y - natural.Height };
            else if (widget.SlideInlineFromOutside == left)
                natural = natural with { X = at.X + size.X - natural.Width };
            if (!input.Open && !inlineDrag)
            {
                PushClipRect(inlineAllocation, true);
                try
                {
                    if (input.SurfacePaint is { } paint && paint.For(this) is { Content: not null } binding)
                        CompositeInteractivePaintGroup(binding, natural, 1);
                }
                finally { PopClipRect(); }
                FinishLayoutBox(at, size);
                return;
            }
        }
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
        var insets = widget.GetBodyInsets(context);
        if (insets != default)
            bodyBounds = new(bodyBounds.X + MathF.Min(bodyBounds.Width, insets.Left),
                bodyBounds.Y + MathF.Min(bodyBounds.Height, insets.Top),
                MathF.Max(0, bodyBounds.Width - (insets.Left + insets.Right)),
                MathF.Max(0, bodyBounds.Height - (insets.Top + insets.Bottom)));
        var shortScreen = options.ScrollBody && (natural.Height <= 359 || !options.StickyHeaderFooter);
        widget.Body.Configure(false, shortScreen, options.ShowCloseButton, options.CloseLabel,
            bodyBounds.Height, !shortScreen, rightToLeft, actionsStart : true, scrollBody : options.ScrollBody, autoStackActions : true,
            navigationOutset : sideOutset);
        widget.Body.ScrollSeparator = !shortScreen && options.ScrollBody ? TPresentation.ScrollSeparator(context) : null;
        using var text = TPresentation.BeginBodyText(context);
        context.MeasureParentDataChild(widget.SurfaceViewport, null, UiBoxConstraints.Tight(new(bodyBounds.Width, bodyBounds.Height)));
        if (!inline && opened && input.MotionEnabled) input.EnterStartedAt = _state.TimeSeconds;
        var entryDuration = input.OverlayMotion?.EntryDuration ?? UiDrawerMotion.DurationSeconds;
        var elapsed = input.EnterStartedAt is { } start ? _state.TimeSeconds - start : entryDuration;
        var active = !inline && input.MotionEnabled && elapsed < entryDuration;
        var motion = active
            ? input.OverlayMotion?.Enter(elapsed, input.EntryFrom) ?? UiDrawerMotion.Sample(elapsed, input.EntryFrom)
            : new UiOverlayMotionSample(1, 1, 1);
        var predictive = !layoutBack && backMotion is { } backProfile
            ? input.BackGesture.Sample(this, backProfile, viewport, natural, bottom, left,
                input.MotionEnabled && !HostPrefersReducedMotion)
            : (Surface: Matrix3x2.Identity, Body: Matrix3x2.Identity);
        input.BackTransform = predictive.Surface;
        var matrix = predictive.Surface * Matrix3x2.CreateTranslation(motion.Translation.X, motion.Translation.Y);
        var surfaceScaleY = inline ? 1 : widget.OverlaySurfaceScaleY(viewport, natural, motion.Translation);
        var surfaceBounds = UiRoundedSurfaceStyle.ScaleVertical(natural, natural.Y, surfaceScaleY);
        input.Bounds = inline ? WidgetScreenBounds(natural) : UiWidgetAffineLayout.MapBounds(surfaceBounds, matrix);
        input.NaturalBounds = natural;
        input.LastMotion = motion;
        input.MotionNextAt = active ? Math.Min(input.EnterStartedAt!.Value + entryDuration, _state.TimeSeconds + 1d / 60) : null;
        if (!active) input.ResetMotion();
        var exclusive = !inline && options.Modal;
        var focusOnActivation = !inline && (opened || input.AutoFocusPending || exclusive && !input.WasExclusive && !OverlayContains(input, _state.FocusedId));
        input.AdditionalBlockingBounds = exclusive ? viewport : null;
        if (!inline && !opened && options.LightDismiss)
        {
            var inside = OverlayPointerInside(input);
            if (_leftMousePressed) input.BackdropPressed = !back.ConsumesPointer && !inside && IsHovering(viewport);
            var dismiss = !back.ConsumesPointer && _leftMouseReleased && input.BackdropPressed && !inside;
            if (back.ConsumesPointer || !_leftMouseDown || _leftMouseReleased) input.BackdropPressed = false;
            if (dismiss && RequestOverlayChange(input, false, exclusive)) return;
        }
        var parentTier = _popupTierDepth;
        if (!inline)
        {
            _state.ReleasePreviousPopupKeyboard(surface);
            _blockingKeyboardTier = Math.Max(_state.PreviousPopupKeyboardTier, _state.CurrentPopupKeyboardTier);
            _popupTierDepth = ResolveOverlayTier(input, parentTier, opened) - 1;
            PushPopup();
            PushClipRect(viewport, false);
        }
        else PushClipRect(inlineAllocation, true);
        var parent = _accessibilityParent;
        var ownerWidget = _accessibilityWidget;
        var drawing = _drawingOverlay;
        var accessibility = _accessibility;
        var keyboardTier = _blockingKeyboardTier;
        var previewOnly = inlineDrag && !input.Open;
        var tabStart = _currentTabStops.Count;
        InteractivePaintCapture? capture = null;
        WidgetAffineSpaceScope? coordinates = null;
        var painted = false;
        try
        {
            input.Tier = _popupTierDepth;
            var previousFocus = _state.FocusedId;
            input.WasExclusive = exclusive;
            if (!inline)
            {
                _state.AddPopupBlockingRect(input.Bounds, input.Tier, exclusive ? UiPopupInputMode.Exclusive : UiPopupInputMode.NonModal, surface);
                if (input.AdditionalBlockingBounds is { } backdrop) _state.AddPopupBlockingRect(backdrop, input.Tier, UiPopupInputMode.NonModal, surface);
                input.RegisteredFrame = GetFrameCount();
                _blockingKeyboardTier = Math.Max(_blockingKeyboardTier, _state.CurrentPopupKeyboardTier);
            }
            input.BackdropColor = exclusive ? surfaceStyle?.Backdrop ?? TPresentation.Backdrop(context) : default;
            if (exclusive)
            {
                var color = input.BackdropColor;
                color = new((color.Rgba & 0x00ffffff) | ((uint)MathF.Round((color.Rgba >> 24) * motion.BackdropOpacity) << 24));
                AddRectFilled(viewport, color, _whiteTexture);
            }
            if (inline && input.MotionEnabled && natural.Width > 0 && natural.Height > 0)
                capture = BeginInteractivePaintGroup(input.SurfacePaint ??= new(), natural);
            if (!inline)
            {
                var (shadowBounds, shadowStyle) = widget.ArrangeOverlayShadow(natural, surfaceStyle);
                var shadowOptions = shadowStyle?.Shadow ?? TPresentation.Shadow(context);
                var shadowShape = shadowStyle?.ExtendedShape(shadowBounds) ?? shadowBounds;
                if (input.MotionEnabled)
                {
                    var captureBounds = surfaceBounds;
                    if (shadowOptions != default)
                    {
                        var shadowPaint = UiRoundedSurfaceStyle.ScaleVertical(shadowOptions.PaintBounds(shadowShape), natural.Y, surfaceScaleY);
                        var x = MathF.Min(captureBounds.X, shadowPaint.X);
                        var y = MathF.Min(captureBounds.Y, shadowPaint.Y);
                        var right = MathF.Max(captureBounds.X + captureBounds.Width, shadowPaint.X + shadowPaint.Width);
                        var bottomEdge = MathF.Max(captureBounds.Y + captureBounds.Height, shadowPaint.Y + shadowPaint.Height);
                        captureBounds = new(x, y, right - x, bottomEdge - y);
                    }
                    capture = BeginInteractivePaintGroup(input.SurfacePaint ??= new(), captureBounds);
                }
                if (active || !predictive.Surface.IsIdentity)
                    coordinates = BeginWidgetAffineSpace(matrix, 1, viewport, rasterScale: 1);
                if (shadowOptions != default)
                {
                    var shadow = input.Shadow ??= new(shadowOptions);
                    shadow.Options = shadowOptions;
                    if (shadowStyle is { } styledShadow)
                        styledShadow.PaintShadow(context, shadowBounds, shadow, surfaceScaleY);
                    else
                        context.BoxShadow(shadow, shadowBounds, metrics.CornerRadius);
                }
            }
            if (surfaceStyle is { } style)
                style.Paint(context, natural, surfaceScaleY);
            else
                context.Frame(natural, TPresentation.Background(context), context.Theme.ForcedColors?.CanvasText ?? default,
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
            ExposeAccessibility(surface, parent, inline ? UiAccessibilityRole.Group : UiAccessibilityRole.Dialog,
                widget.AccessibleName ?? widget.Title, surfaceBounds, focusable : false, valuePattern : false, literalLabel : true);
            if (!inline)
            {
                _accessibility?.SetModal(surface, exclusive);
                _accessibility?.SetDialogDescription(surface, options.Description);
                if (widget.SurfaceActions is { } surfaceActions)
                    _accessibility?.SetSurfaceActions(surface, surfaceActions);
            }
            PushStyleColor(UiStyleColor.Text, surfaceStyle?.Foreground ?? TPresentation.Foreground(context));
            if (surfaceStyle is { } colors)
                PushStyleColor(UiStyleColor.PopupBg, colors.Background);
            try
            {
                using var clip = surfaceStyle is { } shape ? shape.ClipContents(context, natural, surfaceScaleY) : default;
                using var pointer = new LayoutPointerBlockScope(this, back.ConsumesPointer || inlineDrag);
                if (predictive.Body.IsIdentity || bodyBounds.Width <= 0 || bodyBounds.Height <= 0)
                    RenderParentDataChild(widget.SurfaceViewport, null, bodyBounds, bodyBounds);
                else
                    RenderPredictiveDrawerBody(input, widget.SurfaceViewport, bodyBounds, predictive.Body);
            }
            finally { PopStyleColor(surfaceStyle.HasValue ? 2 : 1); }
            if (surfaceScaleY == 1)
                surfaceStyle?.PaintBorder(context, natural);
            if (!previewOnly)
                CompleteOverlayFocus(input, surface, natural, tabStart, focusOnActivation, !inline, exclusive, previousFocus);
            input.AutoFocusPending = !inline && active && input.Members.Count == 0;
            painted = true;
        }
        finally
        {
            try
            {
                coordinates?.Dispose();
                if (capture is { } captured) EndInteractivePaintGroup(captured, painted && (input.Open || inlineDrag), motion.Opacity,
                    UiWidgetAffineLayout.MapBounds(captured.Bounds, matrix));
                if (painted && input.Open && IsPresentationPass && predictive.Body.IsIdentity)
                    input.ReleaseBackBodyPaint();
            }
            finally
            {
                _accessibilityParent = parent;
                _accessibilityWidget = ownerWidget;
                _drawingOverlay = drawing;
                if (previewOnly)
                {
                    _accessibility = accessibility;
                    _blockingKeyboardTier = keyboardTier;
                }
                PopClipRect();
                if (!inline) PopPopup();
                _popupTierDepth = parentTier;
            }
        }
        if (inline) FinishLayoutBox(new(inlineAllocation.X, inlineAllocation.Y), new(inlineAllocation.Width, inlineAllocation.Height));
    }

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

    private bool HasDrawerDismissKey<TCloseBehavior, TPresentation>(UiDrawer<TCloseBehavior, TPresentation> widget)
        where TCloseBehavior : IUiPointerActivationBehavior
        where TPresentation : IUiDrawerPresentation
    {
        var escape = false;
        for (var i = 0; i < _keyEvents.Count; i++)
        {
            var key = _keyEvents[i];
            if (key.IsDown && key.Key == UiKey.Escape && key.Modifiers == KeyModifiers.None)
                escape = true;
            else if (widget.IsAdditionalDismissKey(key))
                return widget.ShouldCloseOnBack();
        }
        return escape && widget.ShouldCloseOnEscape();
    }
}
