namespace Duxel.Core;

/// <summary>Horizontal drag scrolling with edge actions and a transient overlay thumb.</summary>
public readonly record struct UiTabListScrollOptions(string PreviousLabel = "Previous tabs", string NextLabel = "Next tabs")
{
    public float EdgePadding { get; init; }
    public float MinimumTabWidth { get; init; }
    public bool CenterSelectedTab { get; init; }
    public bool AnimateSelection { get; init; }
    internal bool AnimateInitialSelection { get; init; }
    /// <summary>Fill the available width even when all tabs fit without scrolling.</summary>
    public bool FillViewportWidth { get; init; }
    /// <summary>Show menus for tabs hidden beyond the start and end edges.</summary>
    public bool ShowEdgeActions { get; init; } = true;
    /// <summary>Show an overlay thumb while the tab row is scrolling.</summary>
    public bool ShowOverlayScrollbar { get; init; } = true;
    /// <summary>Continue a released touch swipe with its remaining velocity.</summary>
    public bool TouchFling { get; init; } = true;
    /// <summary>Two-way offset from the start of the row, in logical units.</summary>
    public UiBinding<float>? Offset { get; init; }
    /// <summary>A one-shot logical destination. The row clears the request after taking it.</summary>
    public UiBinding<float?>? AnimatedTarget { get; init; }
    public UiBinding<float>? MaximumOffset { get; init; }
    public UiBinding<float>? ViewportWidth { get; init; }
    public UiBinding<bool>? IsAnimating { get; init; }

    public UiScrollbarMotionOptions? Motion
    {
        get; init;
    }
    public UiTabListScrollOptions() : this("Previous tabs", "Next tabs") { }
    public UiTabListScrollOptions Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(PreviousLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(NextLabel);
        if (!float.IsFinite(EdgePadding) || EdgePadding < 0 || !float.IsFinite(MinimumTabWidth) || MinimumTabWidth < 0)
            throw new ArgumentOutOfRangeException(nameof(UiTabListScrollOptions));
        if (Offset is not null && (ReferenceEquals(Offset, MaximumOffset) || ReferenceEquals(Offset, ViewportWidth)) ||
            MaximumOffset is not null && ReferenceEquals(MaximumOffset, ViewportWidth))
            throw new ArgumentException("The tab scroll offset, maximum, and viewport width require separate bindings.");
        Motion?.Validate();
        return this;
    }
}

public partial class UiTabList<TBehavior, TPresentation> where TBehavior : IUiTabListBehavior where TPresentation : IUiTabListPresentation
{
    private readonly UiHorizontalScrollState _scroll = new();
    private UiHorizontalContentScroll? _touchScroll;
    private readonly UiMenuInputState _scrollPreviousMenu = new(), _scrollNextMenu = new();
    private UiMenuOption[] _scrollPreviousChoices = [], _scrollNextChoices = [];
    private int _scrollMenuFocus;
    private bool _scrollRightToLeft;
    private UiBinding<float>? _tabScrollOffsetBinding;
    private UiBinding<bool>? _tabScrollAnimatingBinding;
    private float _publishedTabOffset;
    private bool _hasTabScrollLayout;
    private float? _tabScrollTarget;
    private bool _resetTabScrollTransition;
    private UiFloatTransition _tabScrollTransition;

    public float ScrollOffset => _scroll.Offset;
    public float MaximumScrollOffset => _scroll.Maximum;
    public bool IsScrollBarVisible => Options.Scroll is { ShowOverlayScrollbar: true } && _scroll.Visible;
    public float ScrollBarOpacity => Options.Scroll is { ShowOverlayScrollbar: true } ? _scroll.OpacityValue : 0;

    private static UiVector2 TabScrollViewportSize(UiControlContext context, UiVector2 natural, UiTabListScrollOptions options) =>
        options.FillViewportWidth && float.IsFinite(context.LayoutConstraints.MaxWidth)
            ? natural with { X = context.LayoutConstraints.MaxWidth } : natural;

    private void RenderScrollingTabs(UiImmediateContext ui, UiTabListScrollOptions options)
    {
        var context = new UiControlContext(ui);
        var tabOptions = EffectiveOptions(context);
        var selected = Value.Value;
        var natural = MeasureTabs(context, selected);
        var size = context.LayoutConstraints.Constrain(context.ConstrainToLayout(TabScrollViewportSize(context, natural, options)));
        var origin = ui.AllocateLayoutBox(size);
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var id = PrimaryInputId(Label);
        ui.CancelMenuPopup(_overflowMenu, id);
        OverflowResult = null;
        _input.Visibility = null;
        _input.OverflowFocused = false;
        _input.DeferPublication = true;
        var logicalOffset = ToLogicalTabScroll(_scroll.Offset);
        _scroll.ContentWidth = natural.X;
        _scroll.Maximum = MathF.Max(0, natural.X - size.X);
        _scroll.SetOffset(ToPhysicalTabScroll(logicalOffset));
        if (_scrollRightToLeft != tabOptions.RightToLeft)
        {
            _scroll.SetOffset(_scroll.Maximum - _scroll.Offset);
            _scrollRightToLeft = tabOptions.RightToLeft;
            _scroll.Selected = null;
            _tabScrollTarget = null;
            _hasTabScrollLayout = false;
            _touchScroll?.Release();
        }
        var allowMotion = !tabOptions.ReducedMotion && !ui.HostPrefersReducedMotion && !context.Theme.ForcedColors.HasValue;
        var animate = options.AnimateSelection && (_hasTabScrollLayout || options.AnimateInitialSelection) && allowMotion;
        _hasTabScrollLayout = true;
        var externalScroll = ApplyTabScrollBinding(options);
        var requestedScroll = TakeTabScrollRequest(options.AnimatedTarget);
        var selectionChanged = _scroll.Selected != selected;
        var edge = options.ShowEdgeActions ? MathF.Min(TPresentation.MeasureOverflow(context, tabOptions).X, size.X / 2) : 0;
        if (requestedScroll is { } target)
            SetTabScrollTarget(target);
        else if (!externalScroll && selectionChanged)
            RevealScrollTab(ui, selected, size.X, edge, tabOptions.RightToLeft, options.CenterSelectedTab, animate);
        _scroll.Selected = selected;
        var mouseScroll = ui.ProcessHorizontalScroll(bounds, edge, _scroll, UiImmediateContext.TabScrollThumb(bounds, _scroll),
            options.ShowOverlayScrollbar && _scroll.Visible, trackPointer: !ui.IsTouchContact && _touchScroll?.IsTracking != true);
        var accessibilityScroll = ui.ApplyTabViewportScroll(id, bounds, _scroll, tabOptions.RightToLeft);
        var touchPress = ui.IsTouchContact && ui.DragPointer.LeftMousePressed && _scroll.Maximum > 0 &&
            ui.CanTrackViewportDrag && ui.IsControlHovering(bounds);
        if (touchPress)
            _touchScroll ??= new();
        var stopAndHold = touchPress && _touchScroll?.IsFlinging == true;
        var touchHandled = false;
        if (_touchScroll is { } touch && (touchPress || touch.IsTracking || touch.IsFlinging))
        {
            var dragId = ui.ResolveViewportId(id + "##touch-scroll");
            touchHandled = touch.Advance(ui, dragId, bounds, _scroll,
                mouseScroll || accessibilityScroll || touchPress || externalScroll || requestedScroll.HasValue || selectionChanged,
                allowMotion && options.TouchFling);
        }
        if (mouseScroll || accessibilityScroll || touchHandled || stopAndHold)
            _tabScrollTarget = null;
        if (!_scroll.Candidate && _touchScroll?.IsTracking != true)
            AdvanceTabScroll(ui, allowMotion);
        var dragging = _scroll.Dragging || _touchScroll?.IsDragging == true;
        _input.SuppressPointerActivation = _scroll.SuppressClick || touchHandled;
        ArrangeScrollingHeader(size, edge, origin);
        UiTabListInteraction interaction;
        var clickRevision = ui.ViewportClickRevision;
        using (context.Clip(bounds))
            interaction = TBehavior.Process(context, id, bounds, _items, _layouts, selected, tabOptions, _input);
        if (touchPress && ui.IsControlHovering(_input.HeaderClip!.Value))
            _touchScroll!.Capture(ui, clickRevision, press: true, stopAndHold);
        var changedFocus = interaction.Control.Focused && ui.TabScrollNavigationRequested;
        if (ui.TabScrollNavigationRequested)
            _scrollMenuFocus = 0;
        var clickedTab = interaction.Control.Activated && interaction.HoveredIndex >= 0 && !_input.SuppressPointerActivation;
        if (changedFocus || _input.Value != selected || clickedTab)
        {
            _touchScroll?.StopFling();
            // Recreate intrinsic geometry before applying the updated scroll translation.
            MeasureTabs(context, _input.Value);
            var centerSelection = _input.Value != selected && options.CenterSelectedTab;
            RevealScrollTab(ui, centerSelection || !changedFocus ? _input.Value : _input.FocusedValue,
                size.X, edge, tabOptions.RightToLeft, centerSelection, animate && _input.Value != selected);
            _scroll.Selected = _input.Value;
            ArrangeScrollingHeader(size, edge, origin);
        }
        var previousBounds = new UiRect(bounds.X, bounds.Y, edge, size.Y);
        var nextBounds = new UiRect(bounds.X + size.X - edge, bounds.Y, edge, size.Y);
        var previous = edge > 0 && _scroll.Offset > .01f;
        var next = edge > 0 && _scroll.Offset < _scroll.Maximum - .01f;
        UiButtonInteraction previousInput = default, nextInput = default;
        if (previous || next)
            UpdateScrollChoices(size.X, edge);
        else
        {
            _scrollMenuFocus = 0;
            _scrollPreviousChoices = _scrollNextChoices = [];
        }
        string? invoked = null;
        if (previous)
        {
            using (context.Clip(bounds))
                previousInput = ui.ProcessMenuTrigger(id + "##scroll-previous", options.PreviousLabel, _scrollPreviousChoices,
                    _scrollPreviousMenu, previousBounds, publish: false, focusOwner: ui.GetID(id), ownerFocused: _scrollMenuFocus == -1);
            invoked = ui.RenderMenuPopup<UiFluentMenuPresentation>(id + "##scroll-previous", options.PreviousLabel,
                _scrollPreviousChoices, UiFluentMenuPresentation.DefaultOptions with
                {
                    RightToLeft = tabOptions.RightToLeft
                },
                _scrollPreviousMenu, previousBounds, previousInput);
            if (previousInput.Focused || _scrollPreviousMenu.Open)
                _scrollMenuFocus = -1;
        }
        else
            ui.CancelMenuPopup(_scrollPreviousMenu, id);
        if (next)
        {
            using (context.Clip(bounds))
                nextInput = ui.ProcessMenuTrigger(id + "##scroll-next", options.NextLabel, _scrollNextChoices,
                    _scrollNextMenu, nextBounds, publish: false, focusOwner: ui.GetID(id), ownerFocused: _scrollMenuFocus == 1);
            invoked = ui.RenderMenuPopup<UiFluentMenuPresentation>(id + "##scroll-next", options.NextLabel,
                _scrollNextChoices, UiFluentMenuPresentation.DefaultOptions with
                {
                    RightToLeft = tabOptions.RightToLeft
                },
                _scrollNextMenu, nextBounds, nextInput) ?? invoked;
            if (nextInput.Focused || _scrollNextMenu.Open)
                _scrollMenuFocus = 1;
        }
        else
            ui.CancelMenuPopup(_scrollNextMenu, id);
        if (invoked is not null)
        {
            _touchScroll?.StopFling();
            _input.Select(invoked);
            _scrollMenuFocus = 0;
            MeasureTabs(context, _input.Value);
            RevealScrollTab(ui, invoked, size.X, edge, tabOptions.RightToLeft, options.CenterSelectedTab, animate);
            _scroll.Selected = invoked;
            ArrangeScrollingHeader(size, edge, origin);
        }
        ui.CommitTabList(id, bounds, _items, _layouts, _input, interaction,
            ui.TabViewportScrollInfo(bounds, _scroll, tabOptions.RightToLeft));
        PaintTabListBackground(context, bounds);
        PaintTabListDivider(context, bounds);
        using (context.Clip(_input.HeaderClip!.Value))
        {
            for (var i = 0; i < _items.Length; i++)
            {
                var rect = _layouts[i] with
                {
                    X = bounds.X + _layouts[i].X,
                    Y = bounds.Y + _layouts[i].Y
                };
                if (rect.X + rect.Width <= _input.HeaderClip.Value.X || rect.X >= _input.HeaderClip.Value.X + _input.HeaderClip.Value.Width)
                    continue;
                var visual = new UiButtonInteraction(false, i == interaction.HoveredIndex && !dragging,
                    i == interaction.HeldIndex && !dragging)
                {
                    Focused = interaction.Control.Focused && i == interaction.FocusedIndex,
                    FocusVisible = interaction.Control.FocusVisible && i == interaction.FocusedIndex
                };
                ui.BeginDisabled(!_items[i].Enabled);
                try
                {
                    PaintTab(context, _items[i], rect, visual, i, _input.ActivatedIndex == i && !dragging);
                }
                finally { ui.EndDisabled(); }
            }
        }
        using (context.Clip(_input.HeaderClip!.Value))
            PaintSelectionIndicator(ui, context, bounds, interaction, _scroll.ContentWidth, TabScrollTranslation(size.X));
        using (context.Clip(bounds))
        {
            if (edge > 0 && _scroll.Offset > .01f)
            {
                ui.PublishTabScrollAction(id + "##scroll-previous", options.PreviousLabel, previousBounds, ui.GetID(id), previousInput, _scrollPreviousMenu);
                TPresentation.PaintOverflow(context, previousBounds, previousInput, tabOptions);
            }
            if (edge > 0 && _scroll.Offset < _scroll.Maximum - .01f)
            {
                ui.PublishTabScrollAction(id + "##scroll-next", options.NextLabel, nextBounds, ui.GetID(id), nextInput, _scrollNextMenu);
                TPresentation.PaintOverflow(context, nextBounds, nextInput, tabOptions);
            }
            ui.PaintTabScrollOverlay(bounds, _scroll, options, dragging);
        }
        ui.FinishLayoutBox(origin, size);
        PublishTabScrollBindings(options, size.X);
        CompleteTabFrame();
    }

    private bool ApplyTabScrollBinding(UiTabListScrollOptions options)
    {
        if (!ReferenceEquals(_tabScrollAnimatingBinding, options.IsAnimating))
        {
            PublishTabScrollValue(_tabScrollAnimatingBinding, false);
            _tabScrollAnimatingBinding = options.IsAnimating;
        }
        var changedBinding = !ReferenceEquals(_tabScrollOffsetBinding, options.Offset);
        _tabScrollOffsetBinding = options.Offset;
        if (options.Offset is not { } binding)
            return false;
        var requested = binding.Value;
        if (!float.IsFinite(requested))
            throw new ArgumentOutOfRangeException(nameof(options.Offset), "The tab scroll offset must be finite.");
        if (!changedBinding && requested == _publishedTabOffset)
            return false;
        _tabScrollTarget = null;
        _scroll.SetOffset(ToPhysicalTabScroll(requested));
        return true;
    }

    private static float? TakeTabScrollRequest(UiBinding<float?>? request)
    {
        if (request?.Value is not { } target)
            return null;
        if (!float.IsFinite(target))
            throw new ArgumentOutOfRangeException(nameof(UiTabListScrollOptions.AnimatedTarget), "The tab scroll target must be finite.");
        request.Value = null;
        return target;
    }

    private float ToLogicalTabScroll(float physical) => _scrollRightToLeft ? _scroll.Maximum - physical : physical;

    private float ToPhysicalTabScroll(float logical) =>
        ToLogicalTabScroll(Math.Clamp(logical, 0, _scroll.Maximum));

    private void PublishTabScrollBindings(UiTabListScrollOptions options, float viewportWidth)
    {
        _publishedTabOffset = ToLogicalTabScroll(_scroll.Offset);
        PublishTabScrollValue(_tabScrollOffsetBinding, _publishedTabOffset);
        PublishTabScrollValue(options.MaximumOffset, _scroll.Maximum);
        PublishTabScrollValue(options.ViewportWidth, viewportWidth);
        PublishTabScrollValue(_tabScrollAnimatingBinding, _tabScrollTarget.HasValue || _touchScroll?.IsFlinging == true);
    }

    private static void PublishTabScrollValue<T>(UiBinding<T>? binding, T value) where T : IEquatable<T>
    {
        if (binding is not null && !binding.Value.Equals(value))
            binding.Value = value;
    }

    private void ReleaseTabScrollMotion()
    {
        _touchScroll?.Release();
        _touchScroll = null;
        PublishTabScrollValue(_tabScrollAnimatingBinding, false);
        _tabScrollAnimatingBinding = null;
        _tabScrollOffsetBinding = null;
        _tabScrollTarget = null;
        _hasTabScrollLayout = false;
    }

    private void AdvanceTabScroll(UiImmediateContext ui, bool animate)
    {
        if (_tabScrollTarget is not { } target)
            return;
        target = ToPhysicalTabScroll(target);
        if (!animate || _scroll.Maximum == 0)
        {
            _scroll.SetOffset(target);
            _tabScrollTarget = null;
            return;
        }
        var frame = SampleTabScroll(ui, _scroll.Offset, target, _resetTabScrollTransition);
        _resetTabScrollTransition = false;
        _scroll.SetOffset(frame.Value);
        if (frame.Running)
            ui.RequestFrameAt(ui.GetTime() + 1d / 60);
        else
            _tabScrollTarget = null;
    }

    private protected virtual UiTransitionFrame SampleTabScroll(UiImmediateContext ui, float current, float target, bool reset)
    {
        if (reset)
            _tabScrollTransition.Reset(current);
        return _tabScrollTransition.Update(target, ui.GetTime());
    }

    private void MoveTabScroll(UiImmediateContext ui, float target, bool animate)
    {
        SetTabScrollTarget(ToLogicalTabScroll(target));
        AdvanceTabScroll(ui, animate);
    }

    private void SetTabScrollTarget(float target)
    {
        _resetTabScrollTransition = !_tabScrollTarget.HasValue;
        _tabScrollTarget = target;
    }

    private void UpdateScrollChoices(float width, float edge)
    {
        var left = _scroll.Offset > .01f ? edge : 0;
        var right = width - (_scroll.Offset < _scroll.Maximum - .01f ? edge : 0);
        UpdateChoices(ref _scrollPreviousChoices, true);
        UpdateChoices(ref _scrollNextChoices, false);
        void UpdateChoices(ref UiMenuOption[] choices, bool leading)
        {
            var count = 0;
            var matches = true;
            for (var i = 0; i < _items.Length; i++)
            {
                if (!(leading ? _layouts[i].X < left : _layouts[i].X + _layouts[i].Width > right))
                    continue;
                var item = new UiMenuOption(_items[i].Value, _items[i].Label, _items[i].Enabled);
                if (count >= choices.Length || choices[count] != item)
                    matches = false;
                count++;
            }
            if (matches && choices.Length == count)
                return;
            choices = new UiMenuOption[count];
            count = 0;
            for (var i = 0; i < _items.Length; i++)
                if (leading ? _layouts[i].X < left : _layouts[i].X + _layouts[i].Width > right)
                    choices[count++] = new(_items[i].Value, _items[i].Label, _items[i].Enabled);
        }
    }
    private void ReleaseScrollingMenus()
    {
        ReleaseTabScrollMotion();
        foreach (var menu in new[] { _scrollPreviousMenu, _scrollNextMenu })
        {
            menu.Open = false;
            menu.ScrollOwner.Release();
            menu.ItemIds = [];
            menu.IdentityItems = null;
        }
        _scrollPreviousChoices = _scrollNextChoices = [];
    }

    private void ArrangeScrollingHeader(UiVector2 size, float edge, UiVector2 origin)
    {
        var leading = _scroll.Offset > .01f ? edge : 0;
        var trailing = _scroll.Offset < _scroll.Maximum - .01f ? edge : 0;
        _input.HeaderClip = new(origin.X + leading, origin.Y, MathF.Max(0, size.X - leading - trailing), size.Y);
        var translation = TabScrollTranslation(size.X);
        for (var i = 0; i < _layouts.Length; i++)
            _layouts[i] = _layouts[i] with
            {
                X = _layouts[i].X - translation,
                Height = size.Y
            };
    }

    private float TabScrollTranslation(float width) =>
        _scroll.Offset - (_scrollRightToLeft ? MathF.Max(0, width - _scroll.ContentWidth) : 0);

    private void RevealScrollTab(UiImmediateContext ui, string? value, float width, float edge, bool rightToLeft, bool center, bool animate)
    {
        for (var i = 0; i < _items.Length; i++)
        {
            if (_items[i].Value != value)
                continue;
            var rect = _layouts[i];
            if (center)
            {
                MoveTabScroll(ui, rect.X + (rect.Width - width) / 2, animate);
                return;
            }
            var offset = _scroll.Offset;
            if (edge == 0)
            {
                // The uncluttered viewport only needs to reveal the requested tab.
                if (rect.X < offset || rect.Width >= width)
                    offset = rect.X;
                else if (rect.X + rect.Width > offset + width)
                    offset = rect.X + rect.Width - width;
                MoveTabScroll(ui, offset, animate);
                return;
            }
            var left = offset + (offset > 0 ? edge : 0);
            var right = offset + width - (offset < _scroll.Maximum ? edge : 0);
            var previous = rightToLeft ? i + 1 : i - 1;
            var next = rightToLeft ? i - 1 : i + 1;
            var previousHidden = (uint)previous < (uint)_items.Length && _layouts[previous].X < left;
            var nextHidden = (uint)next < (uint)_items.Length && _layouts[next].X + _layouts[next].Width > right;
            var targetLeft = rect.X;
            var targetRight = rect.X + rect.Width;
            if (previousHidden && (rect.X < left || targetRight <= right && rect.X - left <= right - targetRight))
                targetLeft = _layouts[previous].X;
            else if (nextHidden)
                targetRight = _layouts[next].X + _layouts[next].Width;
            if (rect.Width >= width - edge * 2)
                offset = rect.X - (rect.X > 0 ? edge : 0);
            else if (targetLeft < left)
                offset = targetLeft - (targetLeft > 0 ? edge : 0);
            else if (targetRight > right)
                offset = targetRight - width + (targetRight < _scroll.ContentWidth ? edge : 0);
            // Keep the selected tab reachable even when its neighbour is wider than the available strip.
            if (rect.Width < width - edge * 2)
                offset = Math.Clamp(offset, MathF.Max(0, rect.X + rect.Width - width + edge), MathF.Max(0, rect.X - edge));
            MoveTabScroll(ui, offset, animate);
            return;
        }
        _tabScrollTarget = null;
    }
}

public sealed partial class UiImmediateContext
{
    internal bool ApplyTabViewportScroll(string id, UiRect bounds, UiHorizontalScrollState state, bool rightToLeft)
    {
        if (_accessibility is not { } tree)
            return false;
        var resolved = ResolveId(id);
        var enabled = IsControlEnabled && _popupTierDepth >= _blockingKeyboardTier;
        var size = new UiVector2(bounds.Width, bounds.Height);
        var offset = new UiVector2(state.Offset, 0);
        if (enabled)
            offset = tree.ApplyScrollIntoView(resolved, offset, new(state.Maximum, 0));
        ApplyAccessibilityScrollRequest(tree, resolved, size, IntersectRect(CurrentClipRect, bounds),
            new(state.ContentWidth, size.Y), 48, enabled, rightToLeft, ref offset);
        return state.SetOffset(offset.X);
    }

    internal UiAccessibilityScrollInfo? TabViewportScrollInfo(UiRect bounds, UiHorizontalScrollState state, bool rightToLeft)
    {
        if (_accessibility is null || state.Maximum <= 0)
            return null;
        var scroll = new UiAccessibilityScrollInfo(new(bounds.Width, bounds.Height), new(state.ContentWidth, bounds.Height),
            new(state.Offset, 0)) { RightToLeft = rightToLeft };
        return CanPublishScroll(IntersectRect(CurrentClipRect, bounds), scroll) ? scroll : null;
    }

    internal bool TabScrollNavigationRequested => _keyEvents.Any(key => key.IsDown
        && key.Key is UiKey.LeftArrow or UiKey.RightArrow or UiKey.Home or UiKey.End);
    internal void PublishTabScrollAction(string id, string label, UiRect bounds, string parent,
        UiButtonInteraction interaction, UiMenuInputState menu)
    {
        var root = ResolveId(id);
        var clip = IntersectRect(CurrentClipRect, bounds);
        _accessibility?.Add(new(root, parent, UiAccessibilityRole.Button, label, clip,
            IsControlEnabled && _popupTierDepth >= _blockingKeyboardTier, clip.Width <= 0 || clip.Height <= 0,
            interaction.Focused, ValuePattern: false)
        {
            Expansion = menu.Open ? UiAccessibilityExpansionState.Expanded : UiAccessibilityExpansionState.Collapsed
        }, bounds);
        if (interaction.Focused)
            (_accessibilityFocusOwner, _accessibilityFocusTarget) = (parent, root);
    }
    internal static UiRect TabScrollThumb(UiRect bounds, UiHorizontalScrollState state)
    {
        var width = MathF.Min(bounds.Width, MathF.Max(24, bounds.Width * bounds.Width / MathF.Max(1, state.ContentWidth)));
        var x = state.Maximum > 0 ? state.Offset / state.Maximum * (bounds.Width - width) : 0;
        return new(bounds.X + x, bounds.Y + bounds.Height - 3, width, 3);
    }
    internal void PaintTabScrollOverlay(UiRect bounds, UiHorizontalScrollState state, UiTabListScrollOptions options, bool dragging)
    {
        var clip = IntersectRect(bounds, CurrentClipRect);
        if (!options.ShowOverlayScrollbar || state.Maximum == 0 || clip.Width <= 0 || clip.Height <= 0)
        {
            state.Motion.Reset();
            state.OpacityValue = 0;
            state.Visible = false;
            return;
        }
        var motion = (options.Motion ?? ScrollbarMotionOptions) with { IdleOpacity = 0 };
        state.OpacityValue = SampleScrollbarMotion(ref state.Motion, state.Offset, dragging, false, motion);
        state.Visible = state.Motion.TargetVisible || state.OpacityValue > 0;
        PaintScrollbarVisual(new(bounds.X, bounds.Y + bounds.Height - 3, bounds.Width, 3), TabScrollThumb(bounds, state),
            clip, state.OpacityValue, dragging, false, 1.5f);
    }
}
