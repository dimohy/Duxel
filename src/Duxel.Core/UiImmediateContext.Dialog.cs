using System.Numerics;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    // Keep the captured text on the framebuffer grid when an animated surface
    // settles. The input and the transform still use the unrounded dialog bounds.
    private UiRect DialogCaptureBounds(UiRect bounds)
    {
        var scale = ContentScale;
        float x = MathF.Floor(bounds.X * scale), y = MathF.Floor(bounds.Y * scale);
        static float Extent(float pixels, float scale)
        {
            float size = Math.Max(1, pixels) / scale;
            // Paint groups round fractional extents up to a full pixel.
            return (double)size * scale > Math.Max(1, pixels) ? MathF.BitDecrement(size) : size;
        }
        return new(x / scale, y / scale,
            Extent(MathF.Ceiling((bounds.X + bounds.Width) * scale) - x, scale),
            Extent(MathF.Ceiling((bounds.Y + bounds.Height) * scale) - y, scale));
    }

    internal void ReplayDialogContent(UiDialogContentLayer layer)
    {
        if (!IsPresentationPass || layer.Opacity <= 0)
            return;
        var binding = layer.Paint.For(this);
        if (binding.Content is not { } content)
            return;
        var r = content.Bounds;
        var scaled = layer.Resolve(r);
        CompositeInteractivePaintGroup(binding, UiWidgetAffineLayout.MapBounds(r, scaled), layer.Opacity);
    }

    internal void RenderDialog<TCloseBehavior, TPresentation>(UiDialog<TCloseBehavior, TPresentation> widget, string id, bool? controlled, bool? pending,
        UiControlActivationOrigin? origin)
        where TCloseBehavior : IUiPointerActivationBehavior
        where TPresentation : IUiDialogPresentation
    {
        var input = widget.Input;
        var options = widget.Options;
        var metrics = TPresentation.Metrics;
        if (!float.IsFinite(metrics.Padding) || metrics.Padding < 0 || !float.IsFinite(metrics.BorderWidth) || metrics.BorderWidth < 0
            || !float.IsFinite(metrics.Gap) || metrics.Gap < 0 || !float.IsFinite(metrics.CornerRadius) || metrics.CornerRadius < 0
            || !float.IsFinite(metrics.MinimumContentHeight) || metrics.MinimumContentHeight < 0)
            throw new InvalidOperationException("Dialog presentation metrics must be finite and nonnegative.");
        var root = ResolveId(id);
        var surfaceId = ResolveCachedIdentifier(root, "##surface", false);
        input.Surface = surfaceId;
        input.SeenFrame = GetFrameCount();
        input.Parent = _drawingOverlay;
        input.PaintCapturePolicy = ActiveOwnedSurfacePolicy;
        input.MenuParent = _drawingMenu;
        input.MotionEnabled = options.MotionEnabled;
        if (!options.MotionEnabled)
        {
            CancelOverlayExit(input);
            input.SurfacePaint?.Dispose();
            input.SurfacePaint = null;
        }
        if (!IsControlEnabled || _drawingOverlay is { Open: false })
        {
            CancelOverlayExit(input);
            if (input.Open)
                CancelOverlay(input, false, true, true);
            return;
        }
        if (controlled == false && input.Open)
            CancelOverlay(input, OverlayContains(input, _state.FocusedId), false, true);
        var wasOpen = input.Open;
        if (controlled == true && !input.Open || pending == true && !input.Open)
        {
            if (origin is { } invoking)
            {
                if (!ReferenceEquals(invoking.ContextToken, _controlActivationToken))
                    throw new InvalidOperationException("A Dialog cannot use an activation origin from another UI context.");
                input.Trigger = invoking.Id;
                input.TriggerTier = invoking.Tier;
                input.TriggerSeenFrame = invoking.Frame;
            }
            else
            {
                input.Trigger = _state.FocusedId;
                input.TriggerTier = _popupTierDepth;
            }
            RequestOverlayChange(input, true, false);
        }
        if (pending == false && input.Open)
            RequestOverlayChange(input, false, true);
        if (!input.Open)
            return;
        RenderOpenDialog(widget, surfaceId, metrics, options, opened: !wasOpen);
    }

    private void RenderOpenDialog<TCloseBehavior, TPresentation>(UiDialog<TCloseBehavior, TPresentation> widget,
        string surfaceId, UiDialogMetrics metrics, UiDialogOptions options, bool opened)
        where TCloseBehavior : IUiPointerActivationBehavior
        where TPresentation : IUiDialogPresentation
    {
        var input = widget.Input;
        using var screen = BeginWidgetScreenSpace();
        var effect = widget.SurfaceEffect;
        bool Dismiss(UiDialogDismissReason reason)
        {
            if (effect is not null && !effect.Dismiss(reason)) return false;
            if (widget.DismissRequested is { } callback)
            {
                callback();
                if (widget.Open?.Value == true)
                    return false;
            }
            return RequestOverlayChange(input, false, true);
        }
        if (!opened && (!options.SuppressEscapeDismissal || widget.DismissOnBack) && OverlayOwnsEscape(input, includeTrigger: false)
            && string.IsNullOrEmpty(_imeHandler?.GetCompositionText())
            && _keyEvents.Any(key => !options.SuppressEscapeDismissal && key.IsDown &&
                (key.Key == UiKey.Escape && key.Modifiers == 0 || effect is { AcceptCommandPeriod: true }
                    && key.Key == UiKey.Period && (key.Modifiers & KeyModifiers.Super) != 0)
                || widget.DismissOnBack && UiDrawerBackGesture.IsBackKey(key))
            && Dismiss(UiDialogDismissReason.Escape))
            return;
        if (!opened && effect is { DismissOnBlur: true } && input.HadFocusWithin &&
            !OverlayContains(input, _state.FocusedId) && _state.FocusedId is not null && !_leftMouseDown &&
            Dismiss(UiDialogDismissReason.FocusLeft)) return;
        var screenRect = GetOverlayViewport();
        var viewport = effect?.Viewport(screenRect) ?? screenRect;
        float margin = MathF.Min(effect?.WindowMargin ?? 0,
            .5f * MathF.Max(0, MathF.Min(viewport.Width, viewport.Height) - 1));
        var width = MathF.Min(options.Width, MathF.Max(0, viewport.Width - margin * 2));
        var maximumHeight = MathF.Min(options.MaximumHeight ?? viewport.Height, MathF.Max(0, viewport.Height - margin * 2));
        var padding = metrics.Padding + metrics.BorderWidth;
        var innerWidth = MathF.Max(0, width - 2 * padding);
        var innerMaximumHeight = MathF.Max(0, maximumHeight - 2 * padding);
        var context = new UiControlContext(this);
        using var text = TPresentation.BeginBodyText(context);
        UiVector2 natural;
        if (widget.Body is { } body)
        {
            body.Configure(viewport.Width <= 480, viewport.Height <= 359, options.HasCloseButton, options.CloseLabel, innerMaximumHeight);
            natural = context.MeasureParentDataChild(body, null, new(innerWidth, innerWidth, 0, float.PositiveInfinity));
        }
        else
        {
            widget.ConfigureBodyHeight?.Invoke(innerMaximumHeight);
            var minimumBodyWidth = MathF.Min(widget.MinimumBodyWidth, innerWidth);
            natural = context.MeasureParentDataChild(widget.Content, null, new(minimumBodyWidth, innerWidth, 0, float.PositiveInfinity));
            innerWidth = natural.X;
            width = innerWidth + 2 * padding;
        }
        var bodyHeight = MathF.Min(innerMaximumHeight, natural.Y);
        var height = MathF.Min(maximumHeight, bodyHeight + 2 * padding);
        var bounds = new UiRect(viewport.X + (viewport.Width - width) / 2, viewport.Y + (viewport.Height - height) / 2, width, height);
        if (effect is not null) bounds = effect.Arrange(bounds, viewport);
        var bodyBounds = new UiRect(bounds.X + padding, bounds.Y + padding, innerWidth, bodyHeight);
        context.MeasureParentDataChild(widget.Viewport, null, UiBoxConstraints.Tight(new(bodyBounds.Width, bodyBounds.Height)));
        if (opened && options.MotionEnabled && input.EntryFrom != new UiOverlayMotionSample(1, 1, 1))
            input.EnterStartedAt = _state.TimeSeconds;
        else if (InitialAnimationFrameDelayed && input.EnterStartedAt is { } entryStart && input.LastMotion == input.EntryFrom)
            input.EnterStartedAt = UiAnimationCurve.RebaseDelayedStart(entryStart, _state.TimeSeconds, UiTransitionOptions.DefaultFrameIntervalSeconds);
        var motionActive = options.MotionEnabled && input.EnterStartedAt is { } started
            && _state.TimeSeconds - started < UiDialogMotion.DurationSeconds;
        var motion = motionActive ? UiDialogMotion.SampleEntry(_state.TimeSeconds - input.EnterStartedAt!.Value, input.EntryFrom) : new UiOverlayMotionSample(1, 1, 1);
        var matrix = Matrix3x2.CreateScale(motion.Scale, new Vector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2));
        input.Bounds = UiWidgetAffineLayout.MapBounds(bounds, matrix);
        input.NaturalBounds = bounds;
        input.LastMotion = motion;
        input.MotionNextAt = motionActive ? Math.Min(input.EnterStartedAt!.Value + UiDialogMotion.DurationSeconds, _state.TimeSeconds + 1d / 60) : null;
        if (!motionActive)
            input.ResetMotion();
        var exclusive = options.Type != UiDialogType.NonModal;
        var focusOnActivation = opened || exclusive && !input.WasExclusive && !OverlayContains(input, _state.FocusedId);
        input.AdditionalBlockingBounds = exclusive ? viewport : null;
        if (!opened && options.LightDismiss && (options.Type == UiDialogType.Modal
            || options.Type == UiDialogType.NonModal && effect is not null
            || options.Type == UiDialogType.Alert && widget.AllowAlertLightDismiss))
        {
            var inside = OverlayPointerInside(input);
            if (_leftMousePressed)
                input.BackdropPressed = !inside && IsHovering(viewport);
            var dismiss = _leftMouseReleased && input.BackdropPressed && !inside;
            if (!_leftMouseDown || _leftMouseReleased)
                input.BackdropPressed = false;
            if (dismiss && Dismiss(UiDialogDismissReason.OutsidePress))
                return;
        }
        _state.ReleasePreviousPopupKeyboard(surfaceId);
        _blockingKeyboardTier = Math.Max(_state.PreviousPopupKeyboardTier, _state.CurrentPopupKeyboardTier);
        var parentTier = _popupTierDepth;
        _popupTierDepth = ResolveOverlayTier(input, parentTier, opened) - 1;
        PushPopup();
        PushClipRect(viewport, false);
        var parent = _accessibilityParent;
        var parentWidget = _accessibilityWidget;
        var drawing = _drawingOverlay;
        var start = _currentTabStops.Count;
        InteractivePaintCapture? motionCapture = null;
        WidgetAffineSpaceScope? motionCoordinates = null;
        var paintCompleted = false;
        try
        {
            input.Tier = _popupTierDepth;
            if (input.WasExclusive != exclusive)
                _requestFrame?.Invoke();
            input.WasExclusive = exclusive;
            _state.AddPopupBlockingRect(input.Bounds, input.Tier, exclusive ? UiPopupInputMode.Exclusive : UiPopupInputMode.NonModal, surfaceId);
            if (input.AdditionalBlockingBounds is { } backdrop)
                _state.AddPopupBlockingRect(backdrop, input.Tier, UiPopupInputMode.NonModal, surfaceId);
            input.RegisteredFrame = GetFrameCount();
            _blockingKeyboardTier = Math.Max(_blockingKeyboardTier, _state.CurrentPopupKeyboardTier);
            input.BackdropColor = exclusive && effect is null ? TPresentation.Backdrop(context) : default;
            if (exclusive && effect is null)
            {
                var color = input.BackdropColor;
                color = new((color.Rgba & 0x00ffffff) | ((uint)MathF.Round((color.Rgba >> 24) * motion.BackdropOpacity) << 24));
                AddRectFilled(viewport, color, _whiteTexture);
            }
            var style = widget.ResolveSurfaceStyle?.Invoke(context, bounds);
            var shadowOptions = style?.Shadow ?? TPresentation.Shadow(context);
            var shadow = input.Shadow ??= new(shadowOptions);
            shadow.Options = shadowOptions;
            if (options.MotionEnabled)
                motionCapture = BeginInteractivePaintGroup(input.SurfacePaint ??= new(), DialogCaptureBounds(shadow.Options.PaintBounds(bounds)));
            if (motionActive)
                motionCoordinates = BeginWidgetAffineSpace(matrix, motion.Scale, viewport, rasterScale: 1);
            if (effect is not null)
            {
                effect.Paint(context, bounds, viewport);
                if (effect.ContentLayer is { } layer && bounds.Width > 0 && bounds.Height > 0)
                {
                    if (options.MotionEnabled)
                        throw new InvalidOperationException("A dialog cannot combine surface and content motion.");
                    motionCapture = BeginInteractivePaintGroup(layer.Paint, DialogCaptureBounds(bounds));
                    motion = new(layer.Scale, layer.Opacity, 1);
                    matrix = layer.Resolve(bounds);
                    if (!matrix.IsIdentity)
                        motionCoordinates = BeginWidgetAffineSpace(matrix, layer.Scale, viewport, rasterScale: 1);
                }
            }
            else if (style is { } surface)
            {
                surface.PaintShadow(context, bounds, shadow);
                surface.Paint(context, bounds);
                surface.PaintBorder(context, bounds);
            }
            else
            {
                context.BoxShadow(shadow, bounds, metrics.CornerRadius);
                context.Frame(bounds, TPresentation.Background(context), default, metrics.CornerRadius, 0);
            }
            _accessibilityWidget = null;
            _accessibilityParent = surfaceId;
            _drawingOverlay = input;
            ExposeAccessibility(surfaceId, parent, options.Type == UiDialogType.Alert ? UiAccessibilityRole.AlertDialog : UiAccessibilityRole.Dialog,
                widget.AccessibleName ?? widget.Title, bounds, focusable: false, valuePattern: false, literalLabel: true);
            _accessibility?.SetModal(surfaceId, exclusive);
            _accessibility?.SetDialogDescription(surfaceId, options.Description);
            var previousFocus = _state.FocusedId;
            PushStyleColor(UiStyleColor.Text, style?.Foreground ?? TPresentation.Foreground(context));
            try
            {
                using var shapeClip = style?.ClipContents(context, bounds) ?? default;
                RenderParentDataChild(widget.Viewport, null, bodyBounds, bodyBounds);
            }
            finally { PopStyleColor(); }
            CompleteOverlayFocus(input, surfaceId, bounds, start, focusOnActivation, true,
                exclusive || effect is { TrapFocus: true }, previousFocus, initialFocus: effect?.InitialFocus ?? 0);
            paintCompleted = true;
        }
        finally
        {
            try
            {
                motionCoordinates?.Dispose();
                if (motionCapture is { } capture)
                    EndInteractivePaintGroup(capture, paintCompleted && input.Open, motion.Opacity,
                        UiWidgetAffineLayout.MapBounds(capture.Bounds, matrix));
            }
            finally
            {
                _drawingOverlay = drawing;
                _accessibilityParent = parent;
                _accessibilityWidget = parentWidget;
                PopClipRect();
                PopPopup();
                _popupTierDepth = parentTier;
            }
        }
    }

    internal void RenderSurfaceBody<TPresentation>(UiSurfaceBody<TPresentation> body) where TPresentation : IUiSurfacePresentation
    {
        var context = new UiControlContext(this);
        var layout = body.Layout(context);
        var origin = AllocateLayoutBox(layout.Size);
        var clip = new UiRect(origin.X, origin.Y, layout.Size.X, layout.Size.Y);
        var gap = body.Metrics.Gap;
        if (body.HeaderNavigation is { } navigation)
        {
            var bounds = new UiRect(origin.X, origin.Y, layout.Size.X, layout.NavigationHeight);
            var parent = _accessibilityParent;
            if (_accessibility is not null)
            {
                var id = GetID("##drawer-header-navigation");
                ExposeAccessibility(id, parent, UiAccessibilityRole.Navigation, navigation.AccessibleName ?? "Drawer navigation",
                    bounds, focusable : false, valuePattern : false, literalLabel : true);
                _accessibilityParent = id;
            }
            try { RenderParentDataChild(navigation, null, bounds, clip); }
            finally { _accessibilityParent = parent; }
        }
        var contentX = origin.X + body.NavigationOutset;
        var titleY = origin.Y + layout.NavigationHeight;
        var titleWidth = MathF.Max(0, layout.ContentWidth - (body.HasClose ? 24 + gap : 0));
        var titleBounds = new UiRect(contentX + (body.HasClose && body.RightToLeft ? 24 + gap : 0), titleY, titleWidth, layout.Title.Y);
        if (titleBounds.Width > 0 && titleBounds.Height > 0)
            RenderParentDataChild(body.Title, null, titleBounds, clip);
        if (body.HasClose)
            RenderParentDataChild(body.Close, null, new(body.RightToLeft ? contentX : contentX + layout.ContentWidth - 24, titleY, 24, 24), clip);
        if (body.HeaderActions is { } headerActions)
            RenderParentDataChild(headerActions, null, new(contentX + (body.RightToLeft ? layout.ContentWidth - layout.HeaderActions.X : 0),
                origin.Y + layout.HeaderHeight - layout.HeaderActions.Y, layout.HeaderActions.X, layout.HeaderActions.Y), clip);
        var contentY = origin.Y + layout.HeaderHeight + gap;
        RenderParentDataChild(body.Content, null, new(contentX, contentY, layout.ContentWidth, layout.ContentHeight), clip);
        if (body.ScrollSeparator is { } separator && layout.ContentHeight > 0)
        {
            var scroll = body.Content.Scroll;
            if (scroll.Offset.Y > 0)
                AddRectFilled(new(contentX, contentY - 1, layout.ContentWidth, 1), separator, _whiteTexture);
            if (body.Actions.Children.Length > 0 && scroll.Offset.Y < scroll.VerticalScrollRange)
                AddRectFilled(new(contentX, contentY + layout.ContentHeight, layout.ContentWidth, 1), separator, _whiteTexture);
        }
        if (body.Actions.Children.Length > 0)
            RenderParentDataChild(body.Actions, null, new(contentX + (body.ActionsStart != body.RightToLeft ? 0 : layout.ContentWidth - layout.Actions.X),
                contentY + layout.ContentHeight + gap, layout.Actions.X, layout.Actions.Y), clip);
        FinishLayoutBox(origin, layout.Size);
    }

    internal void RenderSurfaceActions(UiSurfaceActionBar actions, UiVector2[] sizes)
    {
        var size = actions.Layout(new(this));
        var origin = AllocateLayoutBox(size);
        var clip = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var offset = 0f;
        for (var i = 0; i < actions.Children.Length; i++)
        {
            var child = sizes[i];
            RenderParentDataChild(actions.Children[i], null, new(origin.X + (actions.IsStacked ? 0 : actions.RightToLeft ? size.X - offset - child.X : offset),
                origin.Y + (actions.IsStacked ? offset : 0), actions.IsStacked ? size.X : child.X, child.Y), clip);
            offset += (actions.IsStacked ? child.Y : child.X) + actions.Gap;
        }
        FinishLayoutBox(origin, size);
    }

    internal void RenderSurfaceClose<TPresentation>(string id, string label, Action close, UiButtonActivation activation)
        where TPresentation : IUiSurfacePresentation
    {
        var size = new UiVector2(24, 24);
        var origin = AllocateLayoutBox(size);
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var interaction = ProcessButton(id, bounds, activation);
        var resolved = ResolveId(id);
        interaction = ApplyAccessibilityInvoke(resolved, bounds, interaction);
        ExposeAccessibility(resolved, _accessibilityParent, UiAccessibilityRole.Button, label, bounds, valuePattern: false, literalLabel: true);
        TPresentation.PaintClose(new(this), bounds, interaction);
        if (interaction.Activated)
            close();
        FinishLayoutBox(origin, size);
    }
}
