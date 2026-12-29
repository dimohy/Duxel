namespace Duxel.Core;

public readonly partial struct UiControlContext
{
    internal float ScrollViewScrollbarThickness => _ui.ScrollViewScrollbarThickness;
    internal UiScrollLayout MeasureScrollView(UiWidget child, UiScrollOptions options) => _ui.MeasureScrollView(this, child, options);
}

public sealed partial class UiImmediateContext
{
    private UiVector2 _displayFramebufferScale = new(1, 1);
    private UiVerticalScrollRoute? _verticalWheelRoute;
    private bool _verticalWheelRouted;
    private VerticalScrollAncestor _verticalScrollAncestor;
    internal void SetDisplayFramebufferScale(UiVector2 scale)
    {
        if (!float.IsFinite(scale.X) || !float.IsFinite(scale.Y) || scale.X <= 0 || scale.Y <= 0)
            throw new ArgumentOutOfRangeException(nameof(scale));
        _displayFramebufferScale = scale;
    }
    /// <summary>Space reserved for a visible ScrollView scrollbar in the current style, in layout units.</summary>
    public float ScrollViewScrollbarThickness => ScrollbarSize;
    internal UiScrollLayout MeasureScrollView(UiControlContext context, UiWidget child, UiScrollOptions options)
    {
        options.Validate();
        var constraints = context.LayoutConstraints.Validate();
        var width = options.Width is { } w ? Math.Clamp(w, constraints.MinWidth, constraints.MaxWidth) : constraints.MaxWidth;
        var height = options.Height is { } h ? Math.Clamp(h, constraints.MinHeight, constraints.MaxHeight) : constraints.MaxHeight;
        if (!float.IsFinite(width) || !float.IsFinite(height))
            throw new InvalidOperationException("ScrollView needs a finite viewport on both axes from its parent or explicit Width/Height.");
        var size = constraints.Constrain(new(width, height));
        var scrollbarThickness = options.HideScrollbars ? 0 : ScrollbarSize;
        // A responsive child can be taller at full width than with the vertical gutter
        // reserved. A stable gutter gives it the same constraints before and after overflow.
        var vertical = options.StableScrollbarGutter && options.Vertical;
        var horizontal = options.StableScrollbarGutter && options.Horizontal;
        for (var pass = 0; pass < 3; pass++)
        {
            var viewport = new UiVector2(
                MathF.Max(0, size.X - (vertical ? scrollbarThickness : 0)),
                MathF.Max(0, size.Y - (horizontal ? scrollbarThickness : 0)));
            var childConstraints = new UiBoxConstraints(
                options.Horizontal ? 0 : viewport.X, options.Horizontal ? float.PositiveInfinity : viewport.X,
                options.Vertical ? 0 : viewport.Y, options.Vertical ? float.PositiveInfinity : viewport.Y);
            var content = context.MeasureConstrained(child, childConstraints);
            var nextVertical = options.Vertical && content.Y > viewport.Y;
            var nextHorizontal = options.Horizontal && content.X > viewport.X;
            if (scrollbarThickness == 0 || options.StableScrollbarGutter || nextVertical == vertical && nextHorizontal == horizontal)
                return new(size, content, viewport, scrollbarThickness);
            vertical = nextVertical;
            horizontal = nextHorizontal;
        }
        throw new InvalidOperationException("ScrollView content did not settle after reserving both scrollbar axes.");
    }

    internal UiVector2 RenderScrollView(UiScrollView view, string id, UiWidget child, UiScrollLayout layout, UiVector2 requested,
        UiScrollOwner owner, bool rightToLeft, IUiVerticalScrollConnection? verticalConnection = null)
    {
        EnsureNotMeasuring();
        var maximum = layout.MaximumOffset;
        var offset = new UiVector2(Math.Clamp(requested.X, 0, maximum.X), Math.Clamp(requested.Y, 0, maximum.Y));
        offset = offset with
        {
            X = ReverseHorizontalScroll(offset.X, maximum.X, rightToLeft),
            Y = view.MapVerticalOffset(offset.Y)
        };
        var initialHorizontalOffset = offset.X;
        var origin = AdvanceCursor(layout.Size);
        var root = new UiRect(origin.X, origin.Y, layout.Size.X, layout.Size.Y);
        var gutter = layout.Size.X - layout.Viewport.X;
        var viewport = new UiRect(origin.X + (rightToLeft ? gutter : 0), origin.Y, layout.Viewport.X, layout.Viewport.Y);
        var enclosingClip = CurrentClipRect;
        using var clip = BeginControlClip(root);
        var resolvedId = ResolveId(id);
        owner.Bind(this, resolvedId);
        var contentPress = IsVerticalContentPress(viewport, view.Options.AllowMouseContentDrag);
        var contentDrag = view.GetVerticalContentScroll(this, contentPress);
        if (contentDrag is not null)
        {
            contentDrag.Advance(this, InterruptVerticalMotion(root));
            offset = offset with { Y = Math.Clamp(view.PhysicalVerticalOffset, 0, maximum.Y) };
        }
        var verticalTrack = new UiRect(rightToLeft ? origin.X : origin.X + layout.Viewport.X, origin.Y, gutter, layout.Viewport.Y);
        var horizontalTrack = new UiRect(viewport.X, origin.Y + layout.Viewport.Y, layout.Viewport.X, layout.Size.Y - layout.Viewport.Y);
        // A single owner knows the new position before painting. Keep the
        // content, accessibility viewport and thumb on the same input sample.
        // A nested child or a scroll connection still gets first refusal.
        bool direct = view.Options.OwnsWheelInput && _verticalScrollAncestor.Node is null
            && view.NestedScrollConnection is null && CanContinueViewportDrag && !_layoutPointerBlocked;
        UiVector2? paintedWheelOffset = null;
        if (direct)
        {
            offset = new(
                (float)GetCapturedScrollbarOffset(owner, horizontalTrack, offset.X, maximum.X, layout.Content.X, true, false),
                (float)GetCapturedScrollbarOffset(owner, verticalTrack, offset.Y, maximum.Y, layout.Content.Y, false, false));
            if (IsScrollHoverable(root, CurrentClipRect))
            {
                var step = GetFrameHeight() * 3f;
                var singleAxis = _mouseWheel == 0 || _mouseWheelHorizontal == 0;
                var beforeWheel = offset;
                var standalone = _currentWindowId is null && !HasCurrentChild && CurrentScrollContentViewport is null;
                offset = new(
                    (float)ApplyOwnedWheel(offset.X, maximum.X, step, true, singleAxis, standalone),
                    (float)ApplyOwnedWheel(offset.Y, maximum.Y, step, false, singleAxis, standalone));
                if (offset != beforeWheel)
                    paintedWheelOffset = offset;
            }
        }
        var previousParent = _accessibilityParent;
        if (_accessibility is { } tree)
        {
            var enabled = IsControlEnabled && _popupTierDepth >= _blockingKeyboardTier;
            if (enabled)
                offset = tree.ApplyScrollIntoView(resolvedId, offset, maximum);
            var scroll = ApplyAccessibilityScrollRequest(tree, resolvedId, layout.Viewport,
                IntersectRect(CurrentClipRect, viewport), layout.Content, GetFrameHeight() * 3f,
                enabled, rightToLeft, ref offset);
            ExposeAccessibility(resolvedId, previousParent, UiAccessibilityRole.Pane, "Scroll view", root,
                focusable: false, valuePattern: false, scroll: scroll);
            tree.CaptureScrollViewport(resolvedId, viewport, enclosingClip, scroll ?? new(layout.Viewport, layout.Content, offset));
        }
        if (_accessibility is not null)
        {
            _accessibilityParent = resolvedId;
        }
        var revealVersion = _scrollRevealVersion;
        var dragScrollRevision = _textDragScrollRevision;
        var clickRevision = ViewportClickRevision;
        var beforeNestedDrag = view.PhysicalVerticalOffset;
        var trackVertical = view.Options.Vertical && CanContinueViewportDrag;
        var vertical = BeginVerticalNesting(view, viewport, contentDrag, contentPress, trackVertical);
        _scrollRevealDepth++;
        try
        {
            // The viewport owns clipping. The translated full-content box is only a
            // layout allocation; intersecting it again loses its near edge at large offsets.
            using var scrollContent = BeginScrollContentViewport(root, viewport, view.Options.Axis, owner, offset.X,
                maximum.X, rightToLeft: false, interruptedFling: offset.X != initialHorizontalOffset);
            scrollContent.AdvanceHorizontalFling();
            var y = origin.Y - offset.Y;
            if (view.Options.ReverseVertical)
                y += MathF.Max(0, layout.Viewport.Y - layout.Content.Y);
            var bounds = new UiRect(viewport.X - (float)scrollContent.HorizontalOffsetOr(offset.X), y,
                layout.Content.X, layout.Content.Y);
            if (!ScrollCoordinatesRepresentable(viewport, bounds))
            {
                owner.Release();
                throw new NotSupportedException($"Scroll content exceeds physical-pixel coordinate precision: viewport = {viewport}, content = {bounds}, scale = {_displayFramebufferScale}.");
            }
            RenderAllocatedChild(_builder, child, bounds, viewport, constrainLayout: true, clipToAllocation: false);
            offset = offset with { X = (float)scrollContent.HorizontalOffsetOr(offset.X) };
        }
        finally
        {
            vertical.Dispose();
            _scrollRevealDepth--;
            _accessibilityParent = previousParent;
        }
        contentDrag?.End(this, clickRevision, contentPress);
        if (view.PhysicalVerticalOffset != beforeNestedDrag)
            offset = offset with { Y = Math.Clamp(view.PhysicalVerticalOffset, 0, maximum.Y) };
        offset = ApplyControlScrollReveal(revealVersion, viewport, enclosingClip, offset, maximum);
        offset = ConsumeTextDragScroll(dragScrollRevision, offset, maximum);
        if (!direct && IsScrollHoverable(root, CurrentClipRect))
        {
            var step = GetFrameHeight() * 3f;
            offset = new(
                ApplyScrollWheel(offset.X, maximum.X, step, ref _mouseWheelHorizontal),
                trackVertical && !_layoutPointerBlocked ? (float)ApplyRoutedVerticalWheel(view, vertical.Parent, offset.Y, step) : offset.Y);
        }
        offset = new(
            (float)RenderOwnedScrollbar(owner, horizontalTrack, offset.X, maximum.X, layout.Content.X,
                horizontal: true, reverse: false, reveal: false, coalesceMoves: direct),
            (float)RenderOwnedScrollbar(owner, verticalTrack, offset.Y, maximum.Y, layout.Content.Y,
                horizontal: false, reverse: false, reveal: false, coalesceMoves: direct));
        FinishLayoutBox(origin, layout.Size);
        // Rows and thumb already used this physical wheel offset. A reveal,
        // deferred child scroll or track press can still require a follow-up.
        bool wheelPresented = paintedWheelOffset == offset;
        offset = offset with
        {
            X = ReverseHorizontalScroll(offset.X, maximum.X, rightToLeft),
            Y = view.MapVerticalOffset(offset.Y)
        };
        verticalConnection?.ContentOffsetChanged(view.Options.ReverseVertical
            ? offset.Y : vertical.Route?.ContentOffset(view, offset.Y) ?? offset.Y);
        if (offset != requested && !wheelPresented)
            _requestFrame?.Invoke();
        return offset;
    }

    internal double ApplyRoutedVerticalWheel(IUiVerticalScrollNode view, IUiVerticalScrollNode? parent, double offset, float step)
    {
        if (_verticalWheelRouted || MathF.Abs(_mouseWheel) <= .001f)
            return offset;

        var delta = Math.Clamp(-(double)_mouseWheel * step, -float.MaxValue, float.MaxValue);
        var route = _verticalWheelRoute ??= new();
        route.Capture(view, parent);
        _verticalWheelRouted = true;
        try
        {
            view.ScrollOffset = offset;
            if (route.Scroll(delta, UiNestedScrollSource.Wheel) != delta)
            {
                _mouseWheel = 0;
                _requestFrame?.Invoke();
            }
            return view.ScrollOffset;
        }
        finally
        {
            route.Clear();
        }
    }

    internal bool IsVerticalContentPress(UiRect bounds, bool allowMouse)
        => DragPointer.LeftMousePressed && (IsTouchContact || allowMouse) && CanTrackViewportDrag && IsControlHovering(bounds);

    internal bool InterruptVerticalMotion(UiRect bounds)
        => (DragPointer.LeftMousePressed || _mouseWheel != 0) && IsControlHovering(bounds);

    internal VerticalNestingScope BeginVerticalNesting(IUiVerticalScrollNode view, UiRect bounds,
        UiVerticalContentScroll? drag, bool press, bool enabled)
    {
        var tracking = drag?.Track(this, bounds, press) ?? default;
        if (!enabled)
            return new(this, null, null, null, default, tracking);

        var route = VerticalScrollRoute;
        var previous = _verticalScrollAncestor;
        var parent = previous.PopupTier == _popupTierDepth && previous.TransformDepth == _widgetTransformDepth
            ? previous.Node : null;
        view.ScrollParent = parent;
        route?.Enter(view, IsControlHovering(bounds));
        _verticalScrollAncestor = new(view, _popupTierDepth, _widgetTransformDepth);
        return new(this, view, parent, route, previous, tracking);
    }

    internal readonly record struct VerticalScrollAncestor(IUiVerticalScrollNode? Node, int PopupTier, int TransformDepth);

    internal readonly struct VerticalNestingScope(UiImmediateContext ui, IUiVerticalScrollNode? view, IUiVerticalScrollNode? parent,
        UiVerticalScrollRoute? route, VerticalScrollAncestor previous, UiVerticalScrollRoute.Tracking tracking) : IDisposable
    {
        internal IUiVerticalScrollNode? Parent => parent;
        internal UiVerticalScrollRoute? Route => route;

        public void Dispose()
        {
            try
            {
                if (view is not null)
                {
                    ui._verticalScrollAncestor = previous;
                    view.ScrollParent = null;
                }
            }
            finally { tracking.Dispose(); }
        }
    }

    internal void ReleaseOwnedScrollbar(string id) => _state.ReleaseScrollbar(id);

    private bool ScrollCoordinatesRepresentable(UiRect viewport, UiRect bounds)
    {
        static bool Axis(float start, float extent, float viewportExtent, float pixelScale)
        {
            var end = start + extent;
            if (!float.IsFinite(start) || !float.IsFinite(end)) return false;
            if (viewportExtent == 0) return true;
            var magnitude = MathF.Max(MathF.Abs(start), MathF.Abs(start + viewportExtent));
            var step = MathF.BitIncrement(magnitude) - magnitude;
            // A full-content layout must still distinguish individual device pixels.
            // Larger documents need virtualization instead of a rounded viewport clip.
            return (double)step * pixelScale < 1;
        }
        return Axis(bounds.X, bounds.Width, viewport.Width, _displayFramebufferScale.X * WidgetRasterScale)
            && Axis(bounds.Y, bounds.Height, viewport.Height, _displayFramebufferScale.Y * WidgetRasterScale);
    }

}

public sealed partial class UiState
{
    internal UiPreciseScrollbarDrag? PreciseScrollbarDrag;

    internal void ReleasePreciseScrollbarDrag(string id)
    {
        if (PreciseScrollbarDrag is { } drag && drag.Id == id)
            PreciseScrollbarDrag = null;
    }

    internal (int X, int Y) ScrollStorage => (_scrollX.Count, _scrollY.Count);

    internal void ReleaseScrollbar(string id)
    {
        ReleasePreciseScrollbarDrag(id);
        _scrollbarMotions?.Remove(id);
        void Remove(string key)
        {
            _scrollX.Remove(key);
            _scrollY.Remove(key);
        }
        Remove(id);
        Remove(id + "##prev");
        Remove(id + "##flash");
        Remove(id + "##ofs");
        if (_activeId == id)
            _activeId = null;
    }
}

internal readonly record struct UiPreciseScrollbarDrag(string Id, float Pointer, float GrabOffset, double Scroll)
{
    internal UiDocumentThumbTrack? DocumentTrack { get; init; }
    internal bool CoalesceMoves { get; init; }
}

internal readonly record struct UiDocumentThumbTrack(UiRect Viewport, float Start, double Travel, double Maximum);
