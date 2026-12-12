namespace Duxel.Core;

/// <summary>A horizontal item viewport with controlled selection, drag, keyboard, and scroll actions.</summary>
public abstract class UiPagingViewport : UiMultiChildWidget
{
    private readonly string _label;
    private readonly UiBinding<int> _selection;
    private readonly float _width, _height;
    private readonly bool _snap, _scrollEnabled, _reducedMotion;
    private UiFloatTransition _motion;
    private int _boundItem = -1;
    private float _position, _target, _maximum, _anchor, _stride, _lastX, _velocity;
    private float _layoutStride;
    private float? _rawPage;
    private UiVector2 _origin;
    private double _lastMove;
    private string? _yieldingChild;
    private bool _pressed, _dragging, _routesDrag;

    protected UiPagingViewport(string label, UiBinding<int> selection, UiWidget[] items, float width, float height,
        bool snap, bool scrollEnabled, bool reducedMotion) : base(Validate(label, selection, items, width, height))
    {
        _label = label;
        _selection = selection;
        _width = width;
        _height = height;
        _snap = snap;
        _scrollEnabled = scrollEnabled;
        _reducedMotion = reducedMotion;
    }

    private static UiWidget[] Validate(string label, UiBinding<int> selection, UiWidget[] items, float width, float height)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(items);
        if (!float.IsFinite(width) || width < 0 || !float.IsFinite(height) || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "A viewport requires a finite width and positive height.");
        return items;
    }

    protected sealed override UiVector2 MeasureContent(UiControlContext context)
    {
        var available = context.LayoutConstraints.MaxWidth;
        var width = _width > 0 ? _width : float.IsFinite(available) ? available : 480;
        return context.ConstrainToLayout(new(width, _height));
    }

    protected abstract float PageStride(float viewportWidth);
    protected virtual int PageCount => Children.Length;
    protected virtual float MaximumPage(float viewportWidth, float stride) => Math.Max(0, PageCount - 1);
    protected abstract void RenderPages(UiImmediateContext ui, UiRect viewport, float page, bool rightToLeft);
    protected virtual float DragPage(float anchor, float distance, float stride, float maximum)
        => Math.Clamp(anchor + distance / stride, 0, maximum);
    protected virtual float DragScrollOffset(float page, float stride) => page * stride;
    protected virtual void ResetPageMotion(UiImmediateContext ui, float page, float target, float velocity)
        => _motion.Reset(page);
    protected virtual float AnimatePage(UiImmediateContext ui, float target, bool reduceMotion)
        => ui.AnimateFloat(ref _motion, target, new(.24, UiAnimationEasing.OutCubic, reduceMotion));
    protected virtual bool StopPageMotionOnPress() => false;
    protected virtual float InitialPageOffsetFraction => 0;
    protected virtual float PreparePositionAnimation(float page, float target) => page;
    protected float DisplayedPage => _position;
    protected virtual bool TryReadPositionRequest(out int item, out bool animate)
    {
        item = 0;
        animate = false;
        return false;
    }
    protected virtual void ObservePage(float page, bool scrolling) { }

    /// <summary>Schedules a logical pixel delta from the displayed position without snapping.</summary>
    protected float QueueRawScroll(float delta, bool replacePending)
    {
        if (_layoutStride <= 0 || _maximum <= 0 || delta == 0)
            return 0;
        var from = replacePending ? _position : _rawPage ?? _position;
        var to = Math.Clamp(DragPage(from, delta, _layoutStride, _maximum), 0, _maximum);
        var consumed = DragScrollOffset(to, _layoutStride) - DragScrollOffset(from, _layoutStride);
        if (consumed != 0)
            _rawPage = to;
        return consumed;
    }

    protected virtual float ReleasePage(UiImmediateContext ui, float page, float anchor, float velocity,
        float stride, float maximum, bool reduceMotion)
    {
        if (!_snap)
            return Math.Clamp(page + Math.Clamp(velocity * .16f, -3, 3), 0, maximum);
        var start = MathF.Round(anchor);
        var projected = MathF.Round(page + Math.Clamp(velocity * .12f, -.45f, .45f));
        return Math.Clamp(projected, MathF.Max(0, start - 1), MathF.Min(maximum, start + 1));
    }

    protected virtual float ReleasePage(UiImmediateContext ui, float page, float anchor, float distance,
        float velocity, float stride, float maximum, bool reduceMotion)
        => ReleasePage(ui, page, anchor, velocity, stride, maximum, reduceMotion);

    /// <summary>Places content at its focal size and clips its paint and hit area to the visible slot.</summary>
    protected void RenderPage(UiImmediateContext ui, int index, UiRect content, UiRect mask, float radius)
        => RenderPage(ui, Children[index], content, mask, radius);

    protected void RenderPage(UiImmediateContext ui, UiWidget child, UiRect content, UiRect mask, float radius)
        => ui.RenderMaskedLayoutChild(child, content, mask, new UiRoundedSurfaceStyle(default, default, radius,
            default, default, RoundBottomCorners: true));

    internal void RenderPage(UiImmediateContext ui, int index, UiRect content, UiRect mask, UiRoundedSurfaceStyle style)
        => ui.RenderMaskedLayoutChild(Children[index], content, mask, style);

    protected sealed override void RenderControl(UiImmediateContext ui)
    {
        var context = new UiControlContext(ui);
        var size = MeasureContent(context);
        var origin = ui.AllocateLayoutBox(size);
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var count = PageCount;
        if (bounds is { Width: > 0, Height: > 0 })
        {
            var id = PrimaryInputId(_label);
            var dragId = ui.ResolveViewportId(id);
            var stride = _layoutStride = MathF.Max(1, PageStride(bounds.Width));
            var maximum = MaximumPage(bounds.Width, stride);
            var itemRequested = TryReadPositionRequest(out var item, out var animate);
            var rawPage = _rawPage;
            _rawPage = null;
            if (!itemRequested && rawPage is { } raw)
            {
                item = (int)MathF.Round(raw, MidpointRounding.AwayFromZero);
                animate = false;
            }
            var requested = itemRequested || rawPage.HasValue;
            var selected = Math.Clamp(requested ? item : _selection.Value, 0, Math.Max(0, count - 1));
            if (requested || selected != _boundItem || maximum != _maximum)
            {
                _target = !itemRequested && rawPage is { } pendingPage ? Math.Clamp(pendingPage, 0, maximum)
                    : MathF.Min(selected, maximum);
                if (requested)
                {
                    StopPageMotionOnPress();
                    _selection.Value = selected;
                    if (!animate || _boundItem < 0)
                        _position = _target;
                    else
                        _position = PreparePositionAnimation(MathF.Min(_position, maximum), _target);
                    ResetPageMotion(ui, MathF.Min(_position, maximum), _target, 0);
                }
                else if (_boundItem < 0)
                {
                    var offset = InitialPageOffsetFraction;
                    if (offset != 0)
                        _target = Math.Clamp(DragPage(selected, offset * stride, stride, maximum), 0, maximum);
                    ResetPageMotion(ui, _target, _target, 0);
                }
                _boundItem = selected;
                _maximum = maximum;
                ui.ReleaseViewportDrag(dragId);
                _pressed = _dragging = false;
            }

            _target = Math.Clamp(_target, 0, maximum);
            var previousTarget = _target;
            var rtl = context.RightToLeft;
            var enabled = _scrollEnabled && maximum > 0 && ui.CanContinueViewportDrag;
            using var clip = context.Clip(bounds);
            if (!enabled)
            {
                ui.ReleaseViewportDrag(dragId);
                _pressed = _dragging = false;
            }
            if (_pressed)
                TrackPointer(ui, dragId, rtl, maximum);
            _target = ui.ReadPagingViewportScroll(id, bounds, _target, stride, maximum, rtl, enabled && !_pressed, _snap);
            var reduceMotion = _reducedMotion || ui.HostPrefersReducedMotion || (requested && !animate);
            _position = _dragging ? MathF.Min(_position, maximum) : Math.Clamp(AnimatePage(ui, _target, reduceMotion), 0, maximum);

            var parent = ui.BeginPagingViewportAccessibility(id, _label, bounds, _position, stride, maximum, rtl, enabled, ViewportFocusable);
            var clickRevision = ui.ViewportClickRevision;
            try { RenderPages(ui, bounds, _position, rtl); }
            finally { ui.EndPagingViewportAccessibility(parent); }

            // Keep a descendant's pending click until the swipe crosses the axis threshold.
            var press = enabled && ui.DragPointer.LeftMousePressed && ui.IsControlHovering(bounds);
            var input = ui.FocusPagingViewport(dragId, bounds, enabled && ViewportFocusable, press);
            if (input.FocusVisible)
                context.FocusOutline(bounds, 8);
            var drawnTarget = _target;
            if (enabled && input.Focused && !_pressed)
                _target = ui.ReadPagingViewportKeys(_target, maximum, rtl);
            var interruptedMotion = false;
            if (press && !_pressed && ui.CanStartViewportDrag(clickRevision, out _yieldingChild))
            {
                interruptedMotion = StopPageMotionOnPress();
                if (interruptedMotion)
                {
                    _target = _position;
                    ResetPageMotion(ui, _position, _target, 0);
                }
                _pressed = true;
                _routesDrag = ui.CanRouteHorizontalDrag;
                _origin = ui.GetMousePos();
                _anchor = _position;
                _stride = stride;
                _lastX = _origin.X;
                _lastMove = ui.PagingInputTime;
                _velocity = 0;
            }
            if ((!_pressed || interruptedMotion) && _target != previousTarget)
            {
                var next = (int)MathF.Round(_target, MidpointRounding.AwayFromZero);
                if (next != _boundItem)
                {
                    _selection.Value = next;
                    _boundItem = Math.Clamp(_selection.Value, 0, count - 1);
                    if (_boundItem != next)
                        _target = MathF.Min(_boundItem, maximum);
                }
                if (_target != drawnTarget)
                    ui.RequestFrameAt(ui.GetTime());
            }
            ObservePage(_position, _dragging || _position != _target);
        }
        else
            _layoutStride = 0;
        ui.FinishLayoutBox(origin, size);
    }

    protected virtual bool ViewportFocusable => true;

    private void TrackPointer(UiImmediateContext ui, string id, bool rtl, float maximum)
    {
        var input = ui.DragPointer;
        var pointer = input.MousePosition;
        var dx = pointer.X - _origin.X;
        var dy = pointer.Y - _origin.Y;
        if (!_dragging)
        {
            if (!input.LeftMouseDown)
                _pressed = false;
            else if (MathF.Max(MathF.Abs(dx), MathF.Abs(dy)) >= 6)
            {
                _dragging = MathF.Abs(dx) > MathF.Abs(dy) && ui.TryClaimViewportDrag(id, _yieldingChild, coalesce: true);
                _pressed = _dragging;
            }
            if (!_dragging)
                return;
        }

        var releaseVelocity = 0f;
        if (!ui.MaintainViewportDrag(id, coalesce: true))
        {
            ResetPageMotion(ui, _position, _target, 0);
            _pressed = _dragging = false;
            return;
        }
        if (input.LeftMouseDown || input.LeftMouseReleased)
        {
            var sign = rtl ? 1 : -1;
            var time = ui.PagingInputTime;
            var distance = sign * dx;
            var movement = sign * (pointer.X - _lastX);
            if (_routesDrag)
            {
                movement = ApplyRoutedDrag(ui, movement, sign, maximum);
                distance = DragScrollOffset(_position, _stride) - DragScrollOffset(_anchor, _stride);
            }
            else
                _position = DragPage(_anchor, distance, _stride, maximum);
            if (pointer.X != _lastX && time > _lastMove)
            {
                _velocity = movement / _stride / (float)(time - _lastMove);
                _lastX = pointer.X;
                _lastMove = time;
            }
            else if (_routesDrag && pointer.X != _lastX)
            {
                _lastX = pointer.X;
                if (movement == 0)
                    _velocity = 0;
            }
            if (input.LeftMouseReleased)
            {
                releaseVelocity = time - _lastMove <= .12 ? _velocity : 0;
                _target = ReleasePage(ui, _position, _anchor, distance, releaseVelocity, _stride, maximum,
                    _reducedMotion || ui.HostPrefersReducedMotion);
            }
        }
        if (!input.LeftMouseDown || input.LeftMouseReleased)
        {
            ui.ReleaseViewportDrag(id);
            ResetPageMotion(ui, _position, _target, releaseVelocity);
            _pressed = _dragging = false;
        }
    }

    private float ApplyRoutedDrag(UiImmediateContext ui, float delta, int sign, float maximum)
    {
        if (delta == 0)
            return 0;
        delta = (float)(-sign * ui.BeforeHorizontalDrag(-sign * delta));
        var previous = DragScrollOffset(_position, _stride);
        _position = DragPage(_position, delta, _stride, maximum);
        var next = DragScrollOffset(_position, _stride);
        var consumed = Math.Clamp(next - previous, MathF.Min(0, delta), MathF.Max(0, delta));
        var remaining = delta - consumed;
        var atEdge = delta < 0 ? next == 0 : next == DragScrollOffset(maximum, _stride);
        ui.RouteHorizontalDrag(-sign * consumed, atEdge && MathF.Abs(remaining) > .001f ? -sign * remaining : 0);
        return consumed;
    }
}

public sealed partial class UiImmediateContext
{
    internal double PagingInputTime => _state.InputTimeSeconds;

    internal float ReadPagingViewportScroll(string id, UiRect bounds, float page, float stride, float maximum, bool rtl,
        bool enabled, bool snap)
    {
        if (!enabled)
            return page;
        if (IsControlHovering(bounds))
        {
            var translated = (_state.Modifiers & KeyModifiers.Shift) != 0;
            var wheel = _mouseWheelHorizontal != 0 ? _mouseWheelHorizontal : translated ? -_mouseWheel : 0;
            if (wheel != 0)
            {
                var next = Math.Clamp(page + (rtl ? -1 : 1) * (snap ? MathF.Sign(wheel) : wheel * 48 / stride), 0, maximum);
                if (next != page)
                {
                    if (_mouseWheelHorizontal != 0) _mouseWheelHorizontal = 0;
                    else _mouseWheel = 0;
                    page = next;
                }
            }
        }
        if (_accessibility is { } tree)
        {
            var range = PagingScrollInfo(bounds, page, stride, maximum, rtl);
            var request = TakeAccessibilityScrollRequest(tree, ResolveId(id), IntersectRect(CurrentClipRect, bounds), range, enabled);
            if (request is { Scroll: { } command })
            {
                page = (float)(command.ApplyVirtualHorizontal(range, stride) / stride);
                if (snap) page = MathF.Round(page);
                request.Result = UiAccessibilityResult.Success;
            }
        }
        return page;
    }

    internal string BeginPagingViewportAccessibility(string id, string label, UiRect bounds, float page, float stride,
        float maximum, bool rtl, bool enabled, bool focusable)
    {
        var parent = _accessibilityParent;
        if (_accessibility is null)
            return parent;
        var resolved = ResolveId(id);
        ExposeAccessibility(resolved, parent, UiAccessibilityRole.Group, label, bounds, focusable: enabled && focusable, valuePattern: false,
            literalLabel: true, scroll: enabled ? PagingScrollInfo(bounds, page, stride, maximum, rtl) : null);
        _accessibilityParent = resolved;
        return parent;
    }

    internal void EndPagingViewportAccessibility(string parent) => _accessibilityParent = parent;

    private static UiAccessibilityScrollInfo PagingScrollInfo(UiRect bounds, float page, float stride, float maximum, bool rtl)
        => UiAccessibilityScrollInfo.VirtualList(new(bounds.Width, bounds.Height), bounds.Width + (double)maximum * stride,
            (double)page * stride, horizontal: true, rtl);

    internal UiButtonInteraction FocusPagingViewport(string id, UiRect bounds, bool enabled, bool mousePress)
    {
        if (!enabled)
            return default;
        ApplyAccessibilityFocus(id, bounds);
        return FocusDragViewport(id, bounds, enabled, mousePress);
    }

    internal float ReadPagingViewportKeys(float page, float maximum, bool rtl)
    {
        foreach (var key in _keyEvents)
        {
            if (!key.IsDown || key.Modifiers != KeyModifiers.None)
                continue;
            page = key.Key switch
            {
                UiKey.LeftArrow => Math.Clamp(MathF.Round(page) + (rtl ? 1 : -1), 0, maximum),
                UiKey.RightArrow => Math.Clamp(MathF.Round(page) + (rtl ? -1 : 1), 0, maximum),
                UiKey.Home => 0,
                UiKey.End => maximum,
                _ => page
            };
        }
        return page;
    }
}
