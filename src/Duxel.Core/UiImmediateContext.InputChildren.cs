namespace Duxel.Core;

internal sealed class UiLayoutSlotNavigation
{
    internal UiWidget? Widget;
    internal readonly List<string> Members = [];
    internal string? PointerOwner;
    internal bool RestoreFocus;
}

internal readonly record struct UiLayoutSlotPaint(UiPaintGroup Group, float Opacity, UiRect Destination);

public sealed partial class UiImmediateContext
{
    private (UiRect Bounds, bool RightToLeft)? _decorationPlacement;

    internal (UiRect Bounds, bool RightToLeft)? DecorationPlacement =>
        _decorationPlacement is { } placement
            ? (UiWidgetAffineLayout.MapBounds(placement.Bounds, _widgetFromScreen), placement.RightToLeft)
            : null;

    internal DecorationPlacementScope BeginDecorationPlacement(UiRect bounds, bool rightToLeft) =>
        new(this, WidgetScreenBounds(bounds), rightToLeft);

    internal readonly struct DecorationPlacementScope : IDisposable
    {
        private readonly UiImmediateContext _ui;
        private readonly (UiRect Bounds, bool RightToLeft)? _previous;

        internal DecorationPlacementScope(UiImmediateContext ui, UiRect bounds, bool rightToLeft)
        {
            _ui = ui;
            _previous = ui._decorationPlacement;
            ui._decorationPlacement = (bounds, rightToLeft);
        }

        public void Dispose() => _ui._decorationPlacement = _previous;
    }

    internal bool ClipsDecorationOverflow { get; private set; }

    internal UiVector2 MeasureClippedLayoutDecoration(UiWidget widget, UiBoxConstraints constraints)
    {
        var previous = ClipsDecorationOverflow;
        ClipsDecorationOverflow = true;
        try { return widget.MeasureConstrained(this, constraints); }
        finally { ClipsDecorationOverflow = previous; }
    }

    internal UiVector2 MeasureClippedLayoutDecoration(UiWidget widget, UiBoxConstraints constraints, out UiTextBaselines baselines)
    {
        var previous = ClipsDecorationOverflow;
        ClipsDecorationOverflow = true;
        try { return widget.MeasureConstrained(this, constraints, out baselines); }
        finally { ClipsDecorationOverflow = previous; }
    }

    internal void RenderClippedLayoutChild(UiWidget widget, UiRect bounds, UiRect clip)
    {
        var previous = ClipsDecorationOverflow;
        ClipsDecorationOverflow = true;
        try { RenderParentDataChild(widget, null, bounds, clip); }
        finally { ClipsDecorationOverflow = previous; }
    }

    internal void RenderMaskedLayoutChild(UiWidget widget, UiRect bounds, UiRect mask, UiRoundedSurfaceStyle style)
    {
        var context = new UiControlContext(this);
        using (style.ClipContents(context, mask))
        using (new LayoutPointerBlockScope(this, !style.ContainsPointer(mask, _mousePosition)))
            RenderClippedLayoutChild(widget, bounds, mask);
        style.PaintBorder(context, mask);
    }

    internal void RenderLayoutDecoration(UiWidget widget, UiRect bounds, bool clipOverflow = false, UiRect? paintClip = null)
    {
        var accessibility = _accessibility;
        var keys = _keyEvents;
        var blocking = _blockingKeyboardTier;
        var previous = ClipsDecorationOverflow;
        _accessibility = null;
        _keyEvents = Array.Empty<UiKeyEvent>();
        _blockingKeyboardTier = int.MaxValue;
        ClipsDecorationOverflow |= clipOverflow;
        try
        {
            using var clip = clipOverflow ? BeginControlClip(IntersectRect(ResolveItemClipRect(), bounds)) : default;
            RenderParentDataChild(widget, null, bounds, paintClip ?? bounds, blockPointer: true,
                clipToAllocation: !paintClip.HasValue);
        }
        finally
        {
            ClipsDecorationOverflow = previous;
            _accessibility = accessibility;
            _keyEvents = keys;
            _blockingKeyboardTier = blocking;
        }
    }

    private System.Text.StringBuilder? _decorationName;
    private System.Text.StringBuilder? _decorationNameScratch;

    private string RenderNamedDecoration(UiWidget widget, UiRect bounds)
    {
        var old = _decorationName;
        var name = old is null ? (_decorationNameScratch ??= new()) : new System.Text.StringBuilder();
        _decorationName = name;
        try
        {
            RenderLayoutDecoration(widget, bounds);
            return name.ToString();
        }
        finally
        {
            name.Clear();
            _decorationName = old;
        }
    }

    internal System.Text.StringBuilder? CaptureDecorationName(UiWidget widget)
    {
        if (_decorationName is not { } collector || string.IsNullOrWhiteSpace(widget.AccessibleName))
            return null;
        AppendDecorationText(widget.AccessibleName);
        // An explicit widget name replaces that widget's descendants in the label name.
        _decorationName = null;
        return collector;
    }

    internal void RestoreDecorationName(System.Text.StringBuilder? collector)
    {
        if (collector is not null)
            _decorationName = collector;
    }

    private void AppendDecorationText(string? text)
    {
        if (_decorationName is not { } name || text is null)
            return;
        var separated = name.Length != 0;
        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character) || char.IsControl(character))
            {
                separated = name.Length != 0;
                continue;
            }
            if (separated)
                name.Append(' ');
            name.Append(character);
            separated = false;
        }
    }

    internal void RenderCompositedLayoutDecoration(UiWidget widget, UiRect bounds, UiPaintGroup group,
        float opacity, UiRect destination)
    {
        if (!IsPresentationPass)
            return;
        var visible = IntersectRect(ResolveItemClipRect(), destination);
        if (visible.Width <= 0 || visible.Height <= 0)
            return;
        var capture = BeginInteractivePaintGroup(group, bounds);
        var completed = false;
        try
        {
            RenderLayoutDecoration(widget, bounds, clipOverflow: true);
            completed = true;
        }
        finally
        {
            EndInteractivePaintGroup(capture, completed, opacity, destination);
        }
    }

    internal void RenderInteractiveLayoutSlot(UiWidget widget, UiRect bounds, string parent, bool enabled)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return;
        var previousParent = _accessibilityParent;
        var previousClip = ClipsDecorationOverflow;
        _accessibilityParent = parent;
        ClipsDecorationOverflow = true;
        if (!enabled)
            PushItemFlag(UiItemFlags.Disabled, true);
        try
        {
            using var clip = BeginControlClip(IntersectRect(ResolveItemClipRect(), bounds));
            RenderParentDataChild(widget, null, bounds, bounds);
        }
        finally
        {
            if (!enabled)
                PopItemFlag();
            ClipsDecorationOverflow = previousClip;
            _accessibilityParent = previousParent;
        }
    }

    internal void PrepareStatefulLayoutSlot(UiWidget? widget, UiRect bounds, bool enabled, UiLayoutSlotNavigation navigation)
    {
        var current = enabled && bounds.Width > 0 && bounds.Height > 0 ? widget : null;
        if (ReferenceEquals(navigation.Widget, current))
            return;
        if (_state.FocusedId is { } focus && navigation.Members.Contains(focus))
        {
            navigation.RestoreFocus = true;
            _state.FocusedId = _ownedControlFocus = null;
            _state.PendingTextInputFocusId = null;
        }
        if (_state.ActiveId is { } active && (active == navigation.PointerOwner || navigation.Members.Contains(active)))
        {
            _state.ActiveId = null;
            if (_state.HasTextInputStorage(active))
                _imeHandler?.SetCompositionOwner(null);
        }
        if (_spacePressOwner is { } pressed && navigation.Members.Contains(pressed))
        {
            CancelControlSpace();
            // A release in this input step must not cancel the next physical press.
            if (!_state.IsKeyDown(UiKey.Space))
                _spaceCanceled = false;
        }
        navigation.Widget = current;
        navigation.Members.Clear();
        navigation.PointerOwner = null;
    }

    internal bool RenderStatefulLayoutSlot(UiWidget? widget, UiRect bounds, string parent, bool enabled,
        UiLayoutSlotNavigation navigation, string? fallbackFocus, UiLayoutSlotPaint? paint = null)
    {
        PrepareStatefulLayoutSlot(widget, bounds, enabled, navigation);
        var first = _currentTabStops.Count;
        var previousPointer = _state.ActiveId;
        if (widget is not null && bounds.Width > 0 && bounds.Height > 0)
        {
            if (paint is { } frame && IsPresentationPass && frame.Opacity > 0)
            {
                var capture = BeginInteractivePaintGroup(frame.Group, bounds);
                var completed = false;
                try
                {
                    RenderInteractiveLayoutSlot(widget, bounds, parent, enabled);
                    completed = true;
                }
                finally { EndInteractivePaintGroup(capture, completed, frame.Opacity, frame.Destination); }
            }
            else if (paint is { Opacity: <= 0 } && IsPresentationPass)
            {
                // Publish the live target on the first animation frame without emitting opaque geometry.
                var deferred = BeginInputSlotCapture();
                var original = _builder;
                try
                {
                    _builder = deferred;
                    RenderInteractiveLayoutSlot(widget, bounds, parent, enabled);
                }
                finally
                {
                    _builder = original;
                    EndInputSlotCapture(deferred, completed: false);
                }
            }
            else
                RenderInteractiveLayoutSlot(widget, bounds, parent, enabled);
        }

        navigation.Members.Clear();
        if (navigation.Widget is not null)
            for (var index = first; index < _currentTabStops.Count; index++)
                navigation.Members.Add(_currentTabStops[index].Id);
        var pointer = _state.ActiveId;
        if (navigation.Widget is not null && pointer is not null && (pointer != previousPointer || navigation.Members.Contains(pointer)))
            navigation.PointerOwner = pointer;
        else if (pointer != navigation.PointerOwner)
            navigation.PointerOwner = null;

        var restoreFocus = navigation.RestoreFocus;
        navigation.RestoreFocus = false;
        if (!restoreFocus || _state.FocusedId is not null)
            return false;
        var target = navigation.Members.Count != 0 ? navigation.Members[0] : fallbackFocus;
        if (target is null)
        {
            _state.FocusedId = _ownedControlFocus = null;
            _state.PendingTextInputFocusId = null;
            _requestFrame?.Invoke();
            return false;
        }
        FocusGroupControl(target, keyboard: true, preserveFocusIndicator: true, preservePointerCapture: true);
        _focusedControlSeen = true;
        _focusedControlTier = _popupTierDepth;
        if (target == fallbackFocus && fallbackFocus != parent)
            (_accessibilityFocusOwner, _accessibilityFocusTarget) = (fallbackFocus, parent);
        return target == fallbackFocus;
    }

    internal void RenderStatefulLayoutSlot(UiWidget widget, UiRect bounds, UiLayoutSlotNavigation navigation,
        UiLayoutSlotPaint? paint)
        => RenderStatefulLayoutSlot(widget, bounds, _accessibilityParent, IsControlEnabled, navigation, fallbackFocus: null, paint);

    private const int RetainedInputSlotDepth = 8;
    private UiDrawListBuilder?[]? _inputSlotBuilders;
    private int _inputSlotDepth;
    private UiRect? _inputSlotBounds;
    private int _inputSlotBoundsTier;
    private bool _layoutChildConstraints;
    internal (int Builders, int Depth) InputSlotCaptureStorage => (_inputSlotBuilders?.Count(static b => b is not null) ?? 0, _inputSlotDepth);

    internal DeferredLayoutPaint DeferLayoutPaint() => new(this);

    internal UiDrawListBuilder? SiblingPaint(bool raised, ref DeferredLayoutPaint? deferred)
    {
        if (!raised)
            return null;
        deferred ??= DeferLayoutPaint();
        return deferred.Value.Builder;
    }

    internal static void AppendSiblingPaint(ref DeferredLayoutPaint? deferred)
    {
        if (deferred is not { } paint)
            return;
        paint.Append();
        deferred = paint;
    }

    internal struct DeferredLayoutPaint : IDisposable
    {
        private readonly UiImmediateContext _owner;
        internal UiDrawListBuilder Builder { get; }
        private bool _appended;

        internal DeferredLayoutPaint(UiImmediateContext owner)
        {
            _owner = owner;
            Builder = owner.BeginInputSlotCapture();
        }

        // Defer only inline paint. Nested popups still use their own presentation layers.
        internal readonly CaptureScope Capture() => new(_owner, Builder);

        internal readonly ref struct CaptureScope
        {
            private readonly UiImmediateContext _ui;
            private readonly UiDrawListBuilder _parent;

            internal CaptureScope(UiImmediateContext ui, UiDrawListBuilder builder)
            {
                _ui = ui;
                _parent = ui._builder;
                ui._builder = builder;
            }

            public void Dispose() => _ui._builder = _parent;
        }

        internal void Append(UiVector2 offset, float opacity)
        {
            if (opacity <= 0)
                return;
            if (offset == default && opacity == 1)
            {
                Append();
                return;
            }
            Append(System.Numerics.Matrix3x2.CreateTranslation(offset.X, offset.Y), opacity);
        }

        internal void Append(System.Numerics.Matrix3x2 matrix, float opacity = 1)
        {
            _owner._builder.AppendTransformedWidget(Builder, matrix, _owner._displaySize, _owner.ResolveItemClipRect(), opacity);
            _appended = true;
        }

        internal void Append()
        {
            _owner._builder.AppendDeferredFrom(Builder);
            _appended = true;
        }

        public void Dispose() => _owner.EndInputSlotCapture(Builder, _appended);
    }

    private UiDrawListBuilder BeginInputSlotCapture()
    {
        var depth = _inputSlotDepth++;
        UiDrawListBuilder capture;
        if (depth < RetainedInputSlotDepth)
        {
            _inputSlotBuilders ??= new UiDrawListBuilder?[RetainedInputSlotDepth];
            capture = _inputSlotBuilders[depth] ??= new(CurrentClipRect, false);
        }
        else
            capture = new(CurrentClipRect, false);
        capture._SetClipRect(CurrentClipRect);
        capture._ResetForNewFrame();
        capture.SetLayerScene3D(_builder.LayerScene3D);
        capture._SetDrawListSharedData(GetDrawListSharedData());
        capture.PushTexture(_whiteTexture);
        return capture;
    }
    private void EndInputSlotCapture(UiDrawListBuilder capture, bool completed)
    {
        try
        {
            if (!completed)
                capture.DiscardDeferred();
        }
        finally
        {
            if (--_inputSlotDepth >= RetainedInputSlotDepth)
                capture._ClearFreeMemory();
        }
    }
    private bool RenderAllocatedChild(UiDrawListBuilder capture, UiWidget child, UiRect bounds, UiRect root, bool constrainLayout = false,
        bool clipToAllocation = true, bool renderContentOnly = false, UiRect? directContactCell = null)
    {
        var previous = _builder;
        var previousBounds = _inputSlotBounds;
        var previousTier = _inputSlotBoundsTier;
        var previousConstraints = _layoutChildConstraints;
        var routing = (_columnsActive, _tableActive);
        var item = (_lastItemPos, _lastItemSize, _lastItemId, _lastItemFlags, _lastItemEdited, _lastItemToggledOpen, _lastItemToggledSelection, _lastItemSelectionUserData, _hasLastItemSelectionUserData);
        var contentItem = item;
        var next = (_nextItemWidth, _nextItemVerticalAlign, _hasNextItemVerticalAlign);
        var layoutDepth = _layouts.Count;
        var tabStart = _currentTabStops.Count;
        _builder = capture;
        _inputSlotBounds = bounds;
        _inputSlotBoundsTier = _popupTierDepth;
        _layoutChildConstraints = constrainLayout;
        _layouts.Push(new(new(bounds.X, bounds.Y), false, 0, bounds.X));
        var completed = false;
        try
        {
            var inheritedClip = ResolveItemClipRect();
            // These bounds already include parent placement; legacy routing must not move them again.
            _columnsActive = false;
            _tableActive = false;
            var clipAllocation = clipToAllocation && !child.AllowsVisualOverflow;
            using var clip = BeginControlClip(IntersectRect(inheritedClip, clipAllocation ? IntersectRect(root, bounds) : root));
            using var directContact = PlaceDirectContactTarget(bounds, root, inheritedClip, directContactCell);
            if (renderContentOnly)
                child.RenderUnpresentedContent(this);
            else
                child.Render(this);
            if (renderContentOnly)
                contentItem = (_lastItemPos, _lastItemSize, _lastItemId, _lastItemFlags, _lastItemEdited, _lastItemToggledOpen, _lastItemToggledSelection, _lastItemSelectionUserData, _hasLastItemSelectionUserData);
            completed = true;
            for (var i = tabStart; i < _currentTabStops.Count; i++)
            {
                if (_currentTabStops[i].Id == _state.FocusedId)
                    return true;
            }
            return false;
        }
        finally
        {
            var balanced = _layouts.Count == layoutDepth + 1;
            while (_layouts.Count > layoutDepth)
                _layouts.Pop();
            _builder = previous;
            _inputSlotBounds = previousBounds;
            _inputSlotBoundsTier = previousTier;
            _layoutChildConstraints = previousConstraints;
            (_columnsActive, _tableActive) = routing;
            (_lastItemPos, _lastItemSize, _lastItemId, _lastItemFlags, _lastItemEdited, _lastItemToggledOpen, _lastItemToggledSelection, _lastItemSelectionUserData, _hasLastItemSelectionUserData) = item;
            if (completed && renderContentOnly)
            {
                (_lastItemPos, _lastItemSize, _lastItemId, _lastItemFlags, _lastItemEdited, _lastItemToggledOpen, _lastItemToggledSelection, _lastItemSelectionUserData, _hasLastItemSelectionUserData) = contentItem;
                _lastItemPos = item.Item1;
                _lastItemSize = item.Item2;
            }
            (_nextItemWidth, _nextItemVerticalAlign, _hasNextItemVerticalAlign) = next;
            if (completed && !balanced)
                throw new InvalidOperationException("Child left an unbalanced layout scope.");
        }
    }
    private void ReleaseInputSlotResources()
    {
        _widgetImeHandlers.Clear();
        if (_inputSlotBuilders is null)
            return;
        foreach (var builder in _inputSlotBuilders)
            builder?._ClearFreeMemory();
        _inputSlotBuilders = null;
        _inputSlotBounds = null;
        _inputSlotDepth = 0;
    }
}
