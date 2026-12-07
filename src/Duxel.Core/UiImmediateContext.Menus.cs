using System.Numerics;

namespace Duxel.Core;

public readonly partial struct UiControlContext
{
    internal void PaintFluentMenuShadow(UiRect bounds) => _ui.PaintFluentMenuShadow(bounds);
}

public sealed partial class UiImmediateContext
{
    private static readonly System.Collections.Immutable.ImmutableArray<UiPopupPosition> SubmenuFallbackPositions =
    [
        UiPopupPosition.After, UiPopupPosition.AfterBottom, UiPopupPosition.BeforeTop,
        UiPopupPosition.Before, UiPopupPosition.BeforeBottom
    ];
    private static readonly System.Collections.Immutable.ImmutableArray<UiPopupPosition> SubmenuFullWidthFallbackPositions =
        SubmenuFallbackPositions.Add(UiPopupPosition.Above);
    private const double SubmenuHoverDelay = .5;
    private UiMenuInputState? _activeMenu;
    private UiMenuInputState? _drawingMenu;
    private int _activeMenuFrame;
    private UiBoxShadow? _fluentMenuShadow;
    internal UiRect? HostPopupWorkArea { get; set; }

    internal void PaintFluentMenuShadow(UiRect bounds)
    {
        var options = UiFluentShadow.Resolve(ControlFluentColorScheme, UiShadowElevation.Shadow16);
        var shadow = _fluentMenuShadow ??= new(options);
        shadow.Options = options;
        new UiControlContext(this).BoxShadow(shadow, bounds, 4);
    }

    private void EndMenuFrame()
    {
        if (_activeMenu is not { } active)
            return;
        if (_activeMenuFrame == GetFrameCount())
        {
            PruneUnseenMenuChildren(active);
            return;
        }
        if (active.Open)
            active.DismissalVersion++;
        CloseMenu(active, restoreFocus: false, dismissal: false);
    }

    internal string? RenderMenu<TBehavior, TPresentation>(string id, string label, UiMenuOption[] items,
        UiMenuOptions options, UiMenuInputState state)
        where TBehavior : IUiMenuBehavior
        where TPresentation : IUiMenuPresentation
    {
        EnsureNotMeasuring();
        var context = new UiControlContext(this);
        var size = context.ConstrainToLayout(TPresentation.MeasureTrigger(context, label));
        var origin = AllocateLayoutBox(size);
        var trigger = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var button = ProcessMenuTrigger(id, label, items, state, trigger, activation: TBehavior.TriggerActivation);
        TPresentation.PaintTrigger(context, label, trigger, button);
        FinishLayoutBox(origin, size);
        return RenderMenuPopup<TPresentation>(id, label, items, options, state, trigger, button, optionActivation: TBehavior.OptionActivation);
    }

    internal UiButtonInteraction ProcessMenuTrigger(string id, string label, UiMenuOption[] items, UiMenuInputState state,
        UiRect trigger, string? parent = null, bool tab = false, bool publish = true, string? focusOwner = null, bool ownerFocused = false,
        UiAccessibilityRole triggerRole = UiAccessibilityRole.Button, string? triggerValue = null, bool multipleSelection = false,
        bool invalid = false, UiButtonActivation activation = UiButtonActivation.Release)
    {
        var triggerId = ResolveId(id);
        var root = ResolveCachedIdentifier(triggerId, "##menu", false);
        state.Prepare(root, items);
        state.TriggerId = triggerId;
        state.FocusOwnerId = focusOwner;
        if (ownerFocused && _state.FocusedId == focusOwner)
        {
            _state.FocusedId = _ownedControlFocus = triggerId;
            if (_spacePressOwner == focusOwner)
                _spacePressOwner = triggerId;
        }
        var previousBlocking = _blockingKeyboardTier;
        if (state.Open && IsRegisteredMenu(state))
            _blockingKeyboardTier = _popupTierDepth;
        UiButtonInteraction button;
        try
        {
            button = state.TriggerMenuActivationDisabled
                ? ProcessControlKeyboard<RangeControlKeys>(triggerId, trigger, new(false, ItemHoverable(triggerId, trigger), false))
                : ApplyAccessibilityInvoke(triggerId, trigger, ProcessButton(id, trigger, activation));
            if (tab)
            {
                if (_accessibility?.Take(triggerId, UiAccessibilityAction.Select) is { } select)
                {
                    var clip = IntersectRect(CurrentClipRect, trigger);
                    select.Result = !IsControlEnabled ? UiAccessibilityResult.Disabled : clip.Width <= 0 || clip.Height <= 0
                        ? UiAccessibilityResult.Unavailable : UiAccessibilityResult.Success;
                    if (select.Result == UiAccessibilityResult.Success)
                        button = button with
                        {
                            Activated = true
                        };
                }
                if (_accessibility?.Take(triggerId, UiAccessibilityAction.Deselect) is { } deselect)
                    deselect.Result = UiAccessibilityResult.Success;
                if (publish)
                    PublishMenuTabTrigger(id, label, trigger, parent!, button);
            }
            else if (publish)
            {
                var readOnlyField = triggerRole == UiAccessibilityRole.ComboBox;
                var role = readOnlyField && state.TriggerMenuActivationDisabled ? UiAccessibilityRole.Edit : triggerRole;
                ExposeAccessibility(triggerId, _accessibilityParent, role, label, trigger, triggerValue,
                    readOnly: readOnlyField, valuePattern: readOnlyField,
                    invalid: invalid);
                if (role == UiAccessibilityRole.ComboBox)
                    _accessibility?.SetSelectionPolicy(triggerId, multipleSelection);
                UpdateMenuExpansion(state);
            }
        }
        finally
        {
            _blockingKeyboardTier = previousBlocking;
            if (focusOwner is not null)
            {
                var registered = _currentTabStops.Exists(stop => stop.Id == triggerId);
                _currentTabStops.RemoveAll(stop => stop.Id == triggerId);
                if (registered && !_currentTabStops.Exists(stop => stop.Id == focusOwner))
                    _currentTabStops.Add(new(focusOwner, _popupTierDepth));
                if (_state.FocusedId == triggerId)
                    _state.FocusedId = _ownedControlFocus = focusOwner;
                if (_spacePressOwner == triggerId)
                    _spacePressOwner = focusOwner;
            }
        }
        return button;
    }

    internal void PublishMenuTabTrigger(string id, string label, UiRect trigger, string parent, UiButtonInteraction button, string? focusOwner = null)
    {
        var clipped = IntersectRect(CurrentClipRect, trigger);
        _accessibility?.Add(new(ResolveId(id), parent, UiAccessibilityRole.Tab, label, clipped, IsControlEnabled,
            clipped.Width <= 0 || clipped.Height <= 0, button.Focused, ValuePattern: false)
        {
            Selected = false,
            InvokePattern = true,
            Expansion = _activeMenu is { Open: true } menu && menu.TriggerId == ResolveId(id)
                ? UiAccessibilityExpansionState.Expanded : UiAccessibilityExpansionState.Collapsed
        }, trigger);
        if (focusOwner is not null)
            (_accessibilityFocusOwner, _accessibilityFocusTarget) = (focusOwner, ResolveId(id));
    }

    internal bool IsLogicalControlFocused(string id) => _state.FocusedId == ResolveId(id);

    internal void CancelMenuPopup(UiMenuInputState state, string? restoreOwner = null)
    {
        var restore = _state.FocusedId is { } focused && (focused == state.Root || focused == state.TriggerId || focused == state.FocusOwnerId);
        if (state.Open)
            CloseMenu(state, restoreFocus: false, dismissal: false);
        else
            CancelMenuMotion(state);
        if (restoreOwner is not null && restore)
        {
            _state.FocusedId = _ownedControlFocus = ResolveId(restoreOwner);
            CancelControlSpace();
        }
    }

    internal string? RenderMenuPopup<TPresentation>(string id, string label, UiMenuOption[] items,
        UiMenuOptions options, UiMenuInputState state, UiRect trigger, UiButtonInteraction button,
        IUiOptionSelectionView? selection = null, bool? controlledOpen = null, UiAccessibilityTree.Request? expansionRequest = null,
        UiButtonActivation optionActivation = UiButtonActivation.Release)
        where TPresentation : IUiMenuPresentation
    {
        if (RightToLeft)
            options = options with { RightToLeft = true };
        state.PointerOnly = options.PointerOnly || _state.PopupKeyboardSuppressed;
        state.SeenFrame = GetFrameCount();
        if (state.Parent is null)
        {
            state.EmbeddedParent = _drawingMenu;
            state.ContainingOverlay = _drawingOverlay;
        }
        if (options.ReducedMotion || HostPrefersReducedMotion)
            CancelMenuMotion(state);
        if (state.PopupMotion is { } existingMotion)
            existingMotion.SeenFrame = GetFrameCount();
        try
        {
            var context = new UiControlContext(this);
            var root = state.Root ?? throw new InvalidOperationException("Prepare the menu trigger identity before rendering its popup.");
            var display = new UiRect(0, 0, _displaySize.X, _displaySize.Y);
            var measureHeight = state.Parent is null ? options.MeasurePopupHeightLimit : null;
            var usesWorkArea = measureHeight is not null ||
                (state.Parent ?? state.EmbeddedParent) is { UsesPopupWorkArea: true };
            state.UsesPopupWorkArea = usesWorkArea;
            var window = usesWorkArea ? GetMenuWorkArea(display) : display;
            var screenTrigger = measureHeight is null ? default : WidgetScreenBounds(trigger);
            var heightLimit = MathF.Min(options.MaximumHeight ?? window.Height, window.Height);
            if (measureHeight is not null)
                heightLimit = MathF.Min(heightLimit, measureHeight(screenTrigger, window));

            var first = Array.FindIndex(items, static item => item.Enabled);
            var last = Array.FindLastIndex(items, static item => item.Enabled);
            var hasViewport = !usesWorkArea || heightLimit > 2 * options.Padding && window.Width > 2 * options.Padding;
            var canOpen = hasViewport && (first >= 0 || selection is { Editable: true } ||
                options.AllowMenusWithOnlyDisabledItems && items.Length != 0 || HasDisplayableMenuContent(items));
            if (!state.TriggerMenuActivationDisabled)
                expansionRequest ??= _accessibility?.Take(state.TriggerId!, UiAccessibilityAction.Expand)
                    ?? _accessibility?.Take(state.TriggerId!, UiAccessibilityAction.Collapse);
            var expandRequested = false;
            if (expansionRequest is { } request)
            {
                var clip = IntersectRect(CurrentClipRect, trigger);
                request.Result = !IsControlEnabled ? UiAccessibilityResult.Disabled : clip.Width <= 0 || clip.Height <= 0
                    ? UiAccessibilityResult.Unavailable : request.Action == UiAccessibilityAction.Expand && !canOpen
                    ? UiAccessibilityResult.InvalidOperation : UiAccessibilityResult.Success;
                if (request.Result == UiAccessibilityResult.Success)
                {
                    if (request.Action == UiAccessibilityAction.Collapse)
                    {
                        if (!state.Open || CloseMenu(state, restoreFocus: true))
                            return null;
                        request.Result = UiAccessibilityResult.InvalidOperation;
                    }
                    else
                        expandRequested = true;
                    button = button with
                    {
                        Activated = false
                    };
                }
            }
            if (controlledOpen == false && state.Open && CloseMenu(state, restoreFocus: false))
                return null;
            if (controlledOpen == true && !state.Open)
                expandRequested = true;
            var openKey = false;
            var openLast = false;
            if (button.Focused && !state.TriggerMenuActivationDisabled)
                foreach (var key in _keyEvents)
                    if (key.IsDown && (key.Modifiers == 0 || selection is not null && key.Modifiers == KeyModifiers.Alt) && key.Key is UiKey.DownArrow or UiKey.UpArrow)
                    {
                        openKey = true;
                        openLast = key.Key == UiKey.UpArrow;
                    }
            if (selection is { Editable: false } && button.Focused && !state.TriggerMenuActivationDisabled)
                foreach (var character in _charEvents)
                    if (System.Text.Rune.IsValid(character.CodePoint))
                    {
                        var rune = new System.Text.Rune((int)character.CodePoint);
                        if (!System.Text.Rune.IsControl(rune) && !System.Text.Rune.IsWhiteSpace(rune))
                            openKey = true;
                    }
            if (selection is not null && state.Open)
                foreach (var key in _keyEvents)
                    if (key.IsDown && key.Key == UiKey.UpArrow && key.Modifiers == KeyModifiers.Alt)
                    {
                        if (CloseMenu(state, restoreFocus: true))
                            return null;
                    }
            if (!IsControlEnabled || !canOpen)
            {
                if (state.Open)
                    CloseMenu(state, restoreFocus: IsControlEnabled && (hasViewport || OwnsMenuFocus(state)), dismissal: false);
                return null;
            }
            if (button.Activated && state.Open)
            {
                if (CloseMenu(state, restoreFocus: true))
                    return null;
                button = button with
                {
                    Activated = false
                };
            }
            var opened = !state.Open && (button.Activated || openKey || expandRequested);
            if (opened)
            {
                var previous = state.EmbeddedParent is { } host ? host.EmbeddedChild : _activeMenu;
                if (state.CanChangeOpen is { } authorize && !authorize(true)
                    || state.Parent is null && previous is { Open: true } && !ReferenceEquals(previous, state) && !CloseMenu(previous, restoreFocus: false))
                {
                    if (expansionRequest is { } denied)
                        denied.Result = UiAccessibilityResult.InvalidOperation;
                    return null;
                }
                state.Open = true;
                _menuPopupExits?.Remove(state);
                if (state.Entrance is { } entrance)
                    entrance.StartedAt = _state.TimeSeconds;
                var selected = selection?.FirstSelected() ?? -1;
                state.Focused = selected >= 0 ? selected : openLast ? last : first;
                selection?.ResetSearch();
                if (selection is { Editable: true })
                    selection.Navigated = openKey;
                state.FocusOnOpen = expandRequested || openKey || !button.Hovered;
                state.LastPointer = _mousePosition;
                state.KeyboardPressed = false;
                state.PressedValue = null;
                if (!options.RememberScrollOffset)
                    state.ScrollOffset = 0;
                state.ReturnStops = _previousTabStops.Where(stop => stop.PopupTier == _popupTierDepth).Select(stop => stop.Id).ToArray();
                _requestFrame?.Invoke();
            }
            if (!state.Open)
                return null;
            trigger = measureHeight is null ? WidgetScreenBounds(trigger) : screenTrigger;
            using var screenSpace = BeginWidgetScreenSpace();
            if (state.Parent is null)
            {
                if (state.EmbeddedParent is { } host)
                    host.EmbeddedChild = state;
                else
                {
                    _activeMenu = state;
                    _activeMenuFrame = GetFrameCount();
                }
            }

            var childIndex = state.Child is { Open: true }
                ? Array.FindIndex(items, item => item.Value == state.ChildValue && item.Enabled && item.SubmenuItems is not null)
                : -1;
            if (childIndex < 0 && state.Child is { Open: true } removedChild)
                CloseMenu(removedChild, restoreFocus: OwnsMenuFocus(removedChild));
            var openSubmenu = -1;
            var openFromHover = false;
            var openArrow = options.RightToLeft ? UiKey.LeftArrow : UiKey.RightArrow;
            var closeArrow = options.RightToLeft ? UiKey.RightArrow : UiKey.LeftArrow;

            var hasCheckmarks = false;
            var hasIcons = false;
            var hasSupportingText = false;
            var hasSubmenus = false;
            var hasVisualGroups = false;
            var hasStyledItems = false;
            var allStyledGroups = items.Length > 0;
            for (var i = 0; i < state.Groups.Length; i++)
                state.Selection[i] = state.Groups[i].Selection.Value;
            for (var i = 0; i < items.Length; i++)
            {
                hasIcons |= !items[i].Icon.IsEmpty;
                hasSupportingText |= items[i].SecondaryContent is not null || items[i].SubText is not null || items[i].Slots is not null;
                hasSubmenus |= items[i].SubmenuItems is not null;
                hasVisualGroups |= items[i].VisualGroup is not null;
                hasStyledItems |= TPresentation.UseItemStyles && items[i].ItemStyle is not null;
                allStyledGroups &= items[i].VisualGroup?.CreatePaint is not null;
                var binding = items[i].Checked;
                state.Checked[i] = null;
                if (state.GroupIndex[i] is var group && group >= 0)
                {
                    hasCheckmarks = true;
                    state.Checked[i] = items[i].Value == state.Selection[group];
                    continue;
                }
                if (binding is null)
                    continue;
                hasCheckmarks = true;
                var previous = -1;
                for (var j = 0; j < i; j++)
                    if (ReferenceEquals(items[j].Checked, binding))
                    {
                        previous = j;
                        break;
                    }
                state.Checked[i] = previous < 0 ? binding.Value : state.Checked[previous];
            }
            if (selection is not null)
            {
                selection.Synchronize();
                hasCheckmarks = true;
                for (var i = 0; i < items.Length; i++)
                    state.Checked[i] = selection.Selected[i];
            }
            var hasContent = hasCheckmarks || hasIcons || hasSupportingText || hasSubmenus || hasVisualGroups || hasStyledItems;
            UiMenuItemContent Content(int index) => new(items[index].Label, state.Checked[index], hasCheckmarks)
            {
                Icon = items[index].Icon,
                HasIcons = hasIcons,
                SecondaryContent = items[index].SecondaryContent,
                SubText = items[index].SubText,
                Slots = items[index].Slots,
                HasSubmenu = items[index].SubmenuItems is not null,
                MultipleSelection = selection?.Multiple == true,
                ItemStyle = items[index].ItemStyle
            };
            var emptyText = items.Length == 0 ? selection?.EmptyText : null;
            if (!options.ReducedMotion && !HostPrefersReducedMotion && state.PopupMotion is null &&
                (options.CreatePopupMotion ?? TPresentation.DefaultOptions.CreatePopupMotion) is { } createMotion)
                state.PopupMotion = new(createMotion(context.Theme, !opened));
            var popupMotion = state.PopupMotion;
            if (popupMotion is not null)
                popupMotion.UsesPopupWorkArea = usesWorkArea;
            var motion = new UiMenuMotionSample(1, 1, false);
            if (popupMotion is not null)
            {
                popupMotion.SeenFrame = GetFrameCount();
                motion = popupMotion.Advance(_state.TimeSeconds, open: true);
                if (motion.Active)
                    RequestFrameAt(_state.TimeSeconds + 1d / 60);
            }
            (float Width, double Height, float Gutter) MeasurePopup()
            {
                // While scaling, the popup paints vector glyphs. Use their advances for layout too.
                using var vectorText = BeginWidgetVectorMeasurement(motion.Scale != 1);
                var maximumWidth = options.MaximumWidth ?? (options.TextScaledMaximumWidth is { } textMaximum
                    ? MathF.Max(options.MinimumWidth, textMaximum * MathF.Max(1, _textSettings.Scale))
                    : float.PositiveInfinity);
                var widthLimit = MathF.Min(maximumWidth, window.Width);
                var width = MathF.Min(options.MinimumWidth, widthLimit);
                if (emptyText is not null && width < widthLimit)
                    width = MathF.Max(width, TPresentation.MeasureItem(context, emptyText) + 2 * options.Padding);
                for (var i = 0; i < items.Length && width < widthLimit; i++)
                    if (!items[i].IsSeparator)
                        width = MathF.Max(width, (items[i].Content is { } widget
                            ? UiMenuSlotLayout.MeasureWidget(context, widget, float.PositiveInfinity).X
                            : hasContent
                            ? TPresentation.MeasureItem(context, Content(i))
                            : TPresentation.MeasureItem(context, items[i].Label)) + 2 * options.Padding
                            + (items[i].VisualGroup is { } visual ? visual.Padding.Left + visual.Padding.Right : 0));
                // A row subtracts several insets and slot widths from the popup width. Round
                // the natural size up so floating-point subtraction doesn't wrap a fitted label.
                width = MathF.Min(MathF.Ceiling(width), widthLimit);
                var widthInsidePadding = MathF.Max(0, width - 2 * options.Padding);
                double MeasureRows(float rowWidth)
                {
                    double offset = 0;
                    for (var i = 0; i < items.Length; i++)
                    {
                        var group = items[i].VisualGroup;
                        var groupWidth = group?.ContentWidth(rowWidth).Width ?? rowWidth;
                        if (group is not null && (i == 0 || !ReferenceEquals(group, items[i - 1].VisualGroup)))
                            offset += group.Padding.Top;
                        var itemHeight = items[i].Content is { } widget
                            ? MathF.Max(1, UiMenuSlotLayout.MeasureWidget(context, widget, groupWidth).Y)
                            : items[i].IsSeparator ? 9 : TPresentation.MeasureItemHeight(context, Content(i), groupWidth, options);
                        if (!float.IsFinite(itemHeight) || itemHeight <= 0)
                            throw new InvalidOperationException("A menu presentation must measure a finite positive row height.");
                        state.ItemOffsets[i] = offset;
                        state.ItemHeights[i] = itemHeight;
                        offset += itemHeight;
                        var next = i + 1 < items.Length ? items[i + 1].VisualGroup : null;
                        if (group is not null && !ReferenceEquals(group, next))
                            offset += group.Padding.Bottom;
                        if (i + 1 < items.Length)
                        {
                            offset += options.ItemSpacing;
                            if (!ReferenceEquals(group, next))
                                offset += group?.Gap ?? next?.Gap ?? 0;
                        }
                    }
                    return offset + 2 * options.Padding + (emptyText is null ? 0 : options.ItemHeight);
                }
                var height = MeasureRows(widthInsidePadding);
                var gutter = height > heightLimit ? MathF.Min(ScrollbarSize, MathF.Max(0, widthLimit - 2 * options.Padding)) : 0;
                if (gutter > 0)
                {
                    // Reserve the scrollbar beside the measured items whenever the screen and
                    // explicit maximum allow it. The label column should keep its natural width.
                    width = MathF.Min(width + gutter, widthLimit);
                    widthInsidePadding = MathF.Max(0, width - 2 * options.Padding);
                    gutter = MathF.Min(gutter, widthInsidePadding);
                    height = MeasureRows(widthInsidePadding - gutter);
                }
                return (width, height, gutter);
            }
            var (width, height, gutter) = MeasurePopup();
            if (!double.IsFinite(height) || height > float.MaxValue || !float.IsFinite(width))
                throw new InvalidOperationException("Menu geometry exceeds finite coordinate capacity.");
            var surfaceHeight = MathF.Min((float)height, heightLimit);
            var submenuFallbacks = width == _displaySize.X && trigger.Y >= surfaceHeight
                ? SubmenuFullWidthFallbackPositions : SubmenuFallbackPositions;
            var positioning = state.Parent is null
                ? options.Positioning ?? new UiPopupPositioning { Position = UiPopupPosition.BelowStart }
                : new UiPopupPositioning
                {
                    Position = UiPopupPosition.AfterTop,
                    FallbackPositions = submenuFallbacks,
                    TetherMode = UiPopupTetherMode.DisabledAllAxes
                };
            var menuSize = new UiVector2(width, surfaceHeight);
            var bounds = state.Parent is null && options.Positioning is null &&
                (options.ArrangePopup ?? TPresentation.DefaultOptions.ArrangePopup) is { } arrange
                ? arrange(trigger, menuSize, window, options.RightToLeft)
                : UiPopupPlacement.Arrange(trigger, menuSize, window,
                    positioning with { RightToLeft = options.RightToLeft || positioning.RightToLeft }).Bounds;
            var definition = options.Surface ?? TPresentation.DefaultOptions.Surface;
            var usesGroupSurfaces = allStyledGroups && TPresentation.StyledGroupsSupplySurface && definition?.PaintBehindGroups != true;
            var popupSurface = usesGroupSurfaces ? null : definition?.Resolve(context, bounds, options.RightToLeft);
            if (popupMotion is not null)
                popupMotion.Origin = UiMenuPopupMotionState.ResolveOrigin(trigger, bounds);
            var transform = popupMotion?.Transform(motion.Scale) ?? Matrix3x2.Identity;
            var displayedBounds = UiWidgetAffineLayout.MapBounds(bounds, transform);
            if (!opened && !options.KeepOpenOnOutsidePress && _leftMousePressed &&
                !Contains(trigger, _mousePosition) && !ContainsOpenChild(state, _mousePosition))
            {
                var inside = Contains(displayedBounds, _mousePosition);
                if (inside && popupSurface is { } outline)
                {
                    var mapped = motion.Scale == 1 ? _mousePosition : new(
                        bounds.X + (_mousePosition.X - displayedBounds.X) / motion.Scale,
                        bounds.Y + (_mousePosition.Y - displayedBounds.Y) / motion.Scale);
                    inside = outline.Style.ContainsPointer(bounds, mapped);
                }
                if (!inside && CloseMenu(state, restoreFocus: false))
                    return null;
            }
            if (!state.PointerOnly && !opened && !HasEmbeddedPopup(state))
                foreach (var key in _keyEvents)
                    if (key.IsDown && (key.Key == UiKey.Tab && (key.Modifiers & ~KeyModifiers.Shift) == 0 &&
                        state.Parent is null && !MenuContentContainsFocus(state)
                        || key.Key == UiKey.Escape && !options.KeepOpenOnEscape && childIndex < 0 &&
                        string.IsNullOrEmpty(_imeHandler?.GetCompositionText())
                        || state.Parent is not null && state.Root == _state.FocusedId && key.Key == closeArrow))
                    {
                        if (!CloseMenu(state, restoreFocus: key.Key != UiKey.Tab))
                            continue;
                        if (key.Key == UiKey.Tab && state.ReturnStops.Length > 0)
                        {
                            var previous = Array.IndexOf(state.ReturnStops, state.FocusOwnerId ?? state.TriggerId);
                            var reverse = (key.Modifiers & KeyModifiers.Shift) != 0;
                            var next = previous < 0 ? 0 : (previous + (reverse ? -1 : 1) + state.ReturnStops.Length) % state.ReturnStops.Length;
                            _state.FocusedId = _ownedControlFocus = state.ReturnStops[next];
                            _state.NavCursorVisible = true;
                            _focusedControlSeen = true;
                        }
                        return null;
                    }

            PushPopup();
            PushClipRect(window, false);
            var oldParent = _accessibilityParent;
            string? invoked = null;
            var keepOpen = false;
            InteractivePaintCapture? entranceCapture = null;
            WidgetAffineSpaceScope? popupCoordinates = null;
            var opacity = 1f;
            var paintCompleted = false;
            try
            {
                _state.AddPopupBlockingRect(displayedBounds, _popupTierDepth,
                    state.PointerOnly ? UiPopupInputMode.NonModal : UiPopupInputMode.Exclusive, root);
                state.BlockingRect = displayedBounds;
                state.BlockingTier = _popupTierDepth;
                state.BlockingFrame = GetFrameCount();
                if (!state.PointerOnly)
                {
                    _blockingKeyboardTier = Math.Max(_blockingKeyboardTier, _popupTierDepth);
                    if (button.Focused)
                    {
                        _focusedControlSeen = true;
                        _focusedControlTier = _popupTierDepth;
                    }
                }
                using var pointerInput = state.PointerOnly ? new MenuPointerInputScope(this, state) : default;
                if (popupMotion is not null)
                {
                    popupMotion.Tier = _popupTierDepth;
                    var captureBounds = IntersectRect(popupSurface is { } surface
                        ? surface.Style.Shadow.PaintBounds(bounds) : bounds with { Height = bounds.Height + 2 }, window);
                    if (IsPresentationPass && captureBounds.Width > 0 && captureBounds.Height > 0)
                        entranceCapture = BeginInteractivePaintGroup(popupMotion.Paint, captureBounds);
                    if (motion.Scale != 1)
                        popupCoordinates = BeginWidgetAffineSpace(transform, 1, window, rasterScale: 1);
                    opacity = motion.Opacity;
                }
                else if (IsPresentationPass && state.Entrance is { StartedAt: { } started } entrance)
                {
                    var end = started + UiMenuEntrance.DurationSeconds;
                    var now = _state.TimeSeconds;
                    if (now < end)
                    {
                        var remaining = (float)Math.Clamp((end - now) / UiMenuEntrance.DurationSeconds, 0, 1);
                        opacity = 1 - remaining * remaining * remaining;
                        RequestFrameAt(Math.Min(end, now + 1d / 60));
                        var shadow = UiFluentShadow.Resolve(ControlFluentColorScheme, UiShadowElevation.Shadow16);
                        var captureBounds = IntersectRect(shadow.PaintBounds(bounds), CurrentClipRect);
                        if (captureBounds is { Width: > 0, Height: > 0 })
                            entranceCapture = BeginInteractivePaintGroup(entrance.Paint ??= new(), captureBounds);
                    }
                    else
                        entrance.Reset();
                }
                if (popupSurface is { } paintedSurface)
                    state.PaintSurface(context, bounds, paintedSurface.Style);
                else if (!usesGroupSurfaces)
                    TPresentation.PaintSurface(context, bounds);
                using var popupClip = popupSurface is { } clippedSurface ? clippedSurface.Style.ClipContents(context, bounds) : default;
                using var tonalScope = popupSurface is { } tonal ? BeginSurfaceTonalScope(tonal.Tone) : (SurfaceTonalScope?)null;
                var pointerInSurface = popupSurface is not { } hitSurface || hitSurface.Style.ContainsPointer(bounds, _mousePosition);
                var contentHeight = (float)height - 2 * options.Padding;
                var viewportHeight = MathF.Max(0, bounds.Height - 2 * options.Padding);
                var maximumScroll = MathF.Max(0, contentHeight - viewportHeight);
                var scrollBinding = state.Parent is null ? options.ScrollOffsetBinding : null;
                var requestedOffset = scrollBinding?.Value;
                if (requestedOffset is { } requested && !float.IsFinite(requested))
                    throw new ArgumentOutOfRangeException(nameof(UiMenuOptions.ScrollOffsetBinding), "A menu scroll offset must be finite.");
                var requestedScroll = requestedOffset is { } offsetRequest && offsetRequest != state.ScrollOffset;
                state.ScrollOffset = Math.Clamp(requestedOffset ?? state.ScrollOffset, 0, maximumScroll);
                var initialScrollOffset = state.ScrollOffset;
                var viewport = new UiRect(bounds.X + options.Padding + (options.RightToLeft ? gutter : 0), bounds.Y + options.Padding,
                    MathF.Max(0, bounds.Width - 2 * options.Padding - gutter), viewportHeight);
                var contentSize = new UiVector2(viewport.Width, contentHeight);
                var viewportSize = new UiVector2(viewport.Width, viewport.Height);
                var revealAfterResize = measureHeight is not null &&
                    (viewportSize.X != state.ViewportSize.X || viewportSize.Y < state.ViewportSize.Y) &&
                    _state.FocusedId == root && _state.NavCursorVisible && selection is not { Editable: true, Navigated: false };
                if (revealAfterResize)
                    state.RevealFocused = true;
                state.ViewportSize = viewportSize;
                if (_accessibility is { } scrollTree)
                {
                    var offset = scrollTree.ApplyScrollIntoView(root, new(0, state.ScrollOffset), new(0, maximumScroll));
                    ApplyAccessibilityScrollRequest(scrollTree, root, viewportSize, IntersectRect(CurrentClipRect, viewport),
                        contentSize, options.ItemHeight * 3, IsControlEnabled, options.RightToLeft, ref offset);
                    state.ScrollOffset = offset.Y;
                }
                state.ScrollOwner.Bind(this, root);
                var track = new UiRect(options.RightToLeft ? bounds.X + options.Padding : viewport.X + viewport.Width,
                    viewport.Y, gutter, viewport.Height);
                var scrollOptions = state.Parent is null ? options.Scroll : null;
                var hoverScroll = maximumScroll > 0 && pointerInSurface && IsScrollHoverable(bounds, CurrentClipRect);
                var wheelInterruptedScroll = false;
                if (maximumScroll > 0)
                {
                    if (hoverScroll)
                    {
                        wheelInterruptedScroll = MathF.Abs(_mouseWheel) > .001f;
                        state.ScrollOffset = ApplyScrollWheel(state.ScrollOffset, maximumScroll, options.ItemHeight * 3, ref _mouseWheel);
                    }
                    state.ScrollOwner.UseAxis(horizontal: false);
                }
                else
                    state.ScrollOwner.ReleaseAxis(horizontal: false);
                var touchPress = options.TouchScroll && maximumScroll > 0 && pointerInSurface &&
                    IsVerticalContentPress(viewport, allowMouse: false) && !ContainsOpenChild(state, _mousePosition);
                // The popup entrance changes scale while the finger stays in window coordinates.
                var contentScroll = options.TouchScroll
                    ? UiVerticalContentScroll.Get(ref state.ContentScroll, state, state.ScrollOwner, this, touchPress, screenSpace: true)
                    : null;
                var scrollKey = (scrollOptions is not null || contentScroll is not null) &&
                    !state.PointerOnly && _state.FocusedId == root && HasMenuScrollKey();
                var userInterruptedScroll = (scrollOptions is not null || contentScroll is not null) &&
                    (state.ScrollOffset != initialScrollOffset || wheelInterruptedScroll || scrollKey ||
                        _leftMousePressed && pointerInSurface && IsScrollHoverable(bounds, CurrentClipRect));
                var stoppingFling = touchPress && contentScroll is { Fling.IsActive: true };
                var dragging = stoppingFling;
                var clickRevision = ViewportClickRevision;
                if (contentScroll is not null)
                {
                    state.TouchScrollRange = maximumScroll;
                    var wasDragging = contentScroll.IsDragging;
                    contentScroll.Advance(this, requestedScroll || userInterruptedScroll, options.ReducedMotion);
                    contentScroll.Start(this);
                    dragging |= wasDragging || contentScroll.IsDragging;
                    if (dragging)
                        state.PressedValue = null;
                }
                var animationFrame = new UiTransitionFrame(state.ScrollOffset, false, null);
                if (scrollOptions is not null)
                {
                    if (scrollBinding is not null && ReferenceEquals(scrollBinding, scrollOptions.AnimatedTarget))
                        throw new ArgumentException("The menu scroll offset and animated target require separate bindings.");
                    var interrupted = requestedScroll && !opened || userInterruptedScroll || dragging
                        || state.ScrollOffset != initialScrollOffset
                        || maximumScroll > 0 && state.ScrollOwner.VerticalId == _state.ActiveId;
                    animationFrame = (state.ScrollAnimation ??= new()).Sample(scrollOptions, state.ScrollOffset, maximumScroll,
                        GetTime(), options.ReducedMotion || HostPrefersReducedMotion, InitialAnimationFrameDelayed, interrupted);
                    state.ScrollOffset = animationFrame.Value;
                }
                else if (state.ScrollAnimation is { } previousScrollAnimation)
                {
                    previousScrollAnimation.Cancel(state.ScrollOffset);
                    state.ScrollAnimation = null;
                }
                var keepScrollPosition = options.RememberScrollOffset && (requestedScroll || animationFrame.Running || state.ScrollOffset != initialScrollOffset ||
                    (opened ? !openKey : state.RevealFocused && !revealAfterResize));
                if (keepScrollPosition)
                    KeepVisibleMenuFocus(state, items, viewportHeight);
                else if (((uint)state.Focused >= (uint)items.Length || !items[state.Focused].Enabled) &&
                    (!options.RememberScrollOffset || opened || state.RevealFocused))
                {
                    state.Focused = first;
                    state.RevealFocused = true;
                }
                if (!state.PointerOnly && (opened || _leftMousePressed && button.Hovered))
                {
                    _state.FocusedId = root;
                    _ownedControlFocus = root;
                    _state.NavCursorVisible = state.FocusOnOpen;
                }
                void Reveal(int index)
                {
                    if ((uint)index >= (uint)items.Length)
                        return;
                    var top = (float)state.ItemOffsets[index];
                    state.ScrollOffset = Math.Clamp(MathF.Min(top, MathF.Max(state.ScrollOffset, top + state.ItemHeights[index] - viewport.Height)), 0, maximumScroll);
                }
                if (!keepScrollPosition && (opened && state.FocusOnOpen || state.RevealFocused))
                    Reveal(state.Focused);
                state.RevealFocused = false;
                var hit = -1;
                var held = false;
                UiButtonInteraction interaction;
                UiRect Row(int i)
                {
                    var (left, itemWidth) = items[i].VisualGroup?.ContentWidth(viewport.Width) ?? (0, viewport.Width);
                    return new(viewport.X + left, (float)(viewport.Y + state.ItemOffsets[i] - state.ScrollOffset),
                        itemWidth, state.ItemHeights[i]);
                }
                using (context.Clip(viewport))
                {
                    if (!dragging && pointerInSurface && !ContainsOpenChild(state, _mousePosition))
                        for (var i = 0; i < items.Length; i++)
                            if (items[i].Enabled && IsHovering(Row(i)))
                                hit = i;
                    var hitBounds = hit < 0 ? default : Row(hit);
                    UiButtonInteraction pointer;
                    if (touchPress)
                    {
                        pointer = ProcessControlPointer(id + "##menu", hitBounds, UiButtonActivation.Release);
                        held = pointer.Held;
                    }
                    else
                    {
                        var pressed = ButtonBehavior(id + "##menu", hitBounds, out var hovered, out held, optionActivation);
                        pointer = new(pressed, hovered, held);
                    }
                    interaction = ProcessControlKeyboard<RangeControlKeys>(root, bounds, pointer);
                    if (_leftMousePressed)
                    {
                        state.PressedValue = hit >= 0 ? items[hit].Value : null;
                        if (hit >= 0)
                            state.Focused = hit;
                    }
                    if (interaction.Activated && hit >= 0 && state.PressedValue == items[hit].Value)
                        invoked = items[hit].Value;
                    if (interaction.Hovered && hit >= 0 && !opened && state.Focused != hit)
                    {
                        state.Focused = hit;
                        state.KeyboardPressed = false;
                    }
                    if (interaction.Focused && !opened && first >= 0)
                        foreach (var key in _keyEvents)
                        {
                            if ((key.Modifiers & (KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Super)) != 0)
                                continue;
                            var hasFocusedItem = (uint)state.Focused < (uint)items.Length;
                            if (key.Key == UiKey.Space)
                            {
                                if (!hasFocusedItem || selection is { Editable: true, Navigated: false })
                                    continue;
                                if (selection?.HasSearch(GetTime()) == true)
                                {
                                    state.KeyboardPressed = false;
                                    continue;
                                }
                                if (key.IsDown)
                                    state.KeyboardPressed = true;
                                else
                                {
                                    if (state.KeyboardPressed)
                                        invoked = items[state.Focused].Value;
                                    state.KeyboardPressed = false;
                                }
                                continue;
                            }
                            if (!key.IsDown)
                                continue;
                            if (key.Key == openArrow && hasFocusedItem && items[state.Focused].SubmenuItems is not null)
                            {
                                openSubmenu = state.Focused;
                                continue;
                            }
                            if (key.Key == UiKey.Enter && hasFocusedItem && selection is not { Editable: true, Navigated: false })
                                invoked = items[state.Focused].Value;
                            var next = state.Focused;
                            if (key.Key is UiKey.Home or UiKey.End or UiKey.UpArrow or UiKey.DownArrow or UiKey.PageUp or UiKey.PageDown)
                            {
                                selection?.ResetSearch();
                                if (selection is { Editable: true })
                                    selection.Navigated = true;
                            }
                            if (key.Key == UiKey.Home)
                                next = first;
                            else if (key.Key == UiKey.End)
                                next = last;
                            else if (key.Key is UiKey.UpArrow or UiKey.DownArrow)
                            {
                                var direction = key.Key == UiKey.UpArrow ? -1 : 1;
                                if (!hasFocusedItem)
                                    next = direction > 0 ? first : last;
                                else if (selection is null)
                                    do
                                    {
                                        next = (next + direction + items.Length) % items.Length;
                                    } while (!items[next].Enabled);
                                else
                                {
                                    var candidate = next + direction;
                                    while (candidate >= 0 && candidate < items.Length)
                                    {
                                        if (items[candidate].Enabled)
                                        {
                                            next = candidate;
                                            break;
                                        }
                                        candidate += direction;
                                    }
                                }
                            }
                            if (selection is not null && key.Key is UiKey.PageUp or UiKey.PageDown)
                            {
                                var direction = key.Key == UiKey.PageUp ? -1 : 1;
                                if (!hasFocusedItem)
                                    next = direction > 0 ? first : last;
                                var steps = Math.Max(1, (int)(viewport.Height / (options.ItemHeight + options.ItemSpacing)));
                                for (var step = 0; hasFocusedItem && step < steps; step++)
                                {
                                    var candidate = next + direction;
                                    while (candidate >= 0 && candidate < items.Length && !items[candidate].Enabled)
                                        candidate += direction;
                                    if (candidate < 0 || candidate >= items.Length)
                                        break;
                                    next = candidate;
                                }
                            }
                            if (next != state.Focused)
                            {
                                state.Focused = next;
                                state.KeyboardPressed = false;
                                Reveal(next);
                                _requestFrame?.Invoke();
                            }
                        }
                    if (selection is not { Editable: true } && interaction.Focused && (!opened || selection is not null) && (_state.Modifiers & (KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Super)) == 0)
                        foreach (var character in _charEvents)
                        {
                            if (!System.Text.Rune.IsValid(character.CodePoint))
                                continue;
                            var rune = new System.Text.Rune((int)character.CodePoint);
                            if (System.Text.Rune.IsControl(rune) || System.Text.Rune.IsWhiteSpace(rune) && selection?.HasSearch(GetTime()) != true)
                                continue;
                            var prefix = rune.ToString();
                            if (selection is not null)
                            {
                                var next = selection.Search(prefix, GetTime(), state.Focused);
                                if (next != state.Focused)
                                {
                                    state.Focused = next;
                                    state.KeyboardPressed = false;
                                    state.PressedValue = null;
                                    Reveal(next);
                                    _state.NavCursorVisible = true;
                                    interaction = interaction with
                                    {
                                        FocusVisible = true
                                    };
                                    _requestFrame?.Invoke();
                                }
                                continue;
                            }
                            for (var step = 1; step <= items.Length; step++)
                            {
                                var next = (state.Focused + step) % items.Length;
                                if (!items[next].Enabled || !items[next].Label.AsSpan().TrimStart().StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                                    continue;
                                state.Focused = next;
                                state.KeyboardPressed = false;
                                state.PressedValue = null;
                                Reveal(next);
                                _state.NavCursorVisible = true;
                                interaction = interaction with
                                {
                                    FocusVisible = true
                                };
                                _requestFrame?.Invoke();
                                break;
                            }
                        }
                    for (var i = 0; i < items.Length; i++)
                    {
                        if (_accessibility?.Take(state.ItemIds[i], UiAccessibilityAction.Focus) is not { } focus)
                            continue;
                        BeginDisabled(!items[i].Enabled);
                        try
                        {
                            ApplyAccessibilityFocus(root, Row(i), focus);
                        }
                        finally { EndDisabled(); }
                        if (focus.Result == UiAccessibilityResult.Success)
                        {
                            state.Focused = i;
                            state.KeyboardPressed = false;
                            interaction = interaction with
                            {
                                Focused = true,
                                FocusVisible = true
                            };
                            _focusedControlSeen = true;
                            _focusedControlTier = _popupTierDepth;
                        }
                    }
                }
                if (maximumScroll > 0)
                {
                    var offsetBeforeScrollbar = state.ScrollOffset;
                    state.ScrollOffset = RenderScrollbarV(state.ScrollOwner.VerticalId, track, state.ScrollOffset,
                        maximumScroll, contentHeight, CurrentClipRect);
                    if (options.RememberScrollOffset && state.ScrollOffset != offsetBeforeScrollbar)
                        KeepVisibleMenuFocus(state, items, viewportHeight);
                }
                if (scrollBinding is not null && requestedOffset != state.ScrollOffset)
                    scrollBinding.Value = state.ScrollOffset;
                if (scrollOptions is not null && state.ScrollAnimation is { } scrollAnimation)
                {
                    var running = animationFrame.Running && state.ScrollOffset == animationFrame.Value;
                    scrollAnimation.PublishFrame(scrollOptions, state.ScrollOffset, maximumScroll, viewportHeight, running);
                    if (running && animationFrame.NextFrameTimeSeconds is { } next)
                        RequestFrameAt(next);
                }
                var scrollRange = new UiAccessibilityScrollInfo(viewportSize, contentSize, new(0, state.ScrollOffset))
                {
                    RightToLeft = options.RightToLeft
                };
                ExposeAccessibility(root, oldParent, selection is null ? UiAccessibilityRole.Menu : UiAccessibilityRole.ListBox,
                    label, bounds, focusable: false, valuePattern: false,
                    scroll: CanPublishScroll(IntersectRect(CurrentClipRect, viewport), scrollRange) ? scrollRange : null);
                if (selection is not null)
                    _accessibility?.SetSelectionPolicy(root, selection.Multiple);
                state.PublishedFrame = GetFrameCount();
                state.PublishedRoot = root;
                _accessibility?.CaptureScrollViewport(root, viewport, CurrentClipRect, scrollRange, independentRoot: true);
                UiRect focusedBounds = default;
                UiButtonInteraction focusedVisual = default;
                UiRoundedSurfaceStyle? focusedGroup = null;
                UiRect focusedGroupBounds = default;
                UiMenuItemPaint? focusedItem = null;
                var paintFocus = false;
                var trackTouchScroll = contentScroll is not null && (touchPress || contentScroll.IsTracking);
                using (context.Clip(viewport))
                using (trackTouchScroll ? BeginVerticalNesting(state, viewport, contentScroll, touchPress, enabled: true) : default)
                using (trackTouchScroll ? BeginScrollContentViewport(viewport, viewport, UiScrollAxis.Vertical, state.ScrollOwner,
                    0, 0, rightToLeft: false, interruptedFling: false) : (ScrollContentViewportScope?)null)
                {
                    if (emptyText is not null)
                    {
                        var emptyBounds = new UiRect(viewport.X, viewport.Y, viewport.Width, options.ItemHeight);
                        if (popupSurface is { } emptySurface)
                            TPresentation.PaintItem(context, new UiMenuItemContent(emptyText, null, false)
                                { VisualGroupForeground = emptySurface.Style.Foreground }, emptyBounds, default, options);
                        else
                            TPresentation.PaintItem(context, emptyText, emptyBounds, default, options);
                        ExposeAccessibility(ResolveCachedIdentifier(root, "##empty", false), root, UiAccessibilityRole.Label,
                            emptyText, emptyBounds, focusable: false, valuePattern: false);
                    }
                    // Resolve all activation before painting/publishing so shared bindings agree in this frame.
                    for (var i = 0; i < items.Length; i++)
                    {
                        if (invoked is not null)
                            break;
                        BeginDisabled(!items[i].Enabled);
                        try
                        {
                            if (items[i].SubmenuItems is { } children
                                && (_accessibility?.Take(state.ItemIds[i], UiAccessibilityAction.Expand)
                                    ?? _accessibility?.Take(state.ItemIds[i], UiAccessibilityAction.Collapse)) is { } branchRequest)
                            {
                                var clip = IntersectRect(CurrentClipRect, Row(i));
                                branchRequest.Result = !IsControlEnabled ? UiAccessibilityResult.Disabled
                                    : clip.Width <= 0 || clip.Height <= 0 ? UiAccessibilityResult.Unavailable
                                    : branchRequest.Action == UiAccessibilityAction.Expand && !HasDisplayableMenuContent(children)
                                        ? UiAccessibilityResult.InvalidOperation : UiAccessibilityResult.Success;
                                if (branchRequest.Result == UiAccessibilityResult.Success)
                                {
                                    if (branchRequest.Action == UiAccessibilityAction.Expand)
                                        openSubmenu = i;
                                    else if (childIndex == i)
                                    {
                                        CloseMenu(state.Child!, restoreFocus: OwnsMenuFocus(state.Child!));
                                        childIndex = -1;
                                    }
                                }
                            }
                            if (ApplyAccessibilityInvoke(state.ItemIds[i], Row(i), default).Activated)
                                invoked = items[i].Value;
                            else if (_accessibility?.Take(state.ItemIds[i], UiAccessibilityAction.Toggle) is { } toggle)
                            {
                                var clip = IntersectRect(CurrentClipRect, Row(i));
                                toggle.Result = !IsControlEnabled ? UiAccessibilityResult.Disabled
                                    : clip.Width <= 0 || clip.Height <= 0 ? UiAccessibilityResult.Unavailable
                                    : items[i].Checked is null ? UiAccessibilityResult.InvalidOperation : UiAccessibilityResult.Success;
                                if (toggle.Result == UiAccessibilityResult.Success)
                                    invoked = items[i].Value;
                            }
                            else if ((_accessibility?.Take(state.ItemIds[i], UiAccessibilityAction.Select)
                                ?? _accessibility?.Take(state.ItemIds[i], UiAccessibilityAction.Deselect)) is { } selectionRequest)
                            {
                                var clip = IntersectRect(CurrentClipRect, Row(i));
                                selectionRequest.Result = !IsControlEnabled ? UiAccessibilityResult.Disabled
                                    : clip.Width <= 0 || clip.Height <= 0 ? UiAccessibilityResult.Unavailable
                                    : items[i].RadioGroup is null || selectionRequest.Action == UiAccessibilityAction.Deselect && state.Checked[i] == true
                                        ? UiAccessibilityResult.InvalidOperation : UiAccessibilityResult.Success;
                                if (selectionRequest.Result == UiAccessibilityResult.Success && selectionRequest.Action == UiAccessibilityAction.Select)
                                    invoked = items[i].Value;
                            }
                        }
                        finally { EndDisabled(); }
                    }
                    if (invoked is not null)
                        for (var i = 0; i < items.Length; i++)
                        {
                            if (items[i].Value != invoked)
                                continue;
                            if (items[i].SubmenuItems is not null)
                            {
                                if (childIndex == i && state.Child is { Open: true } currentChild)
                                {
                                    CloseMenu(currentChild, restoreFocus: OwnsMenuFocus(currentChild));
                                    childIndex = -1;
                                }
                                else
                                    openSubmenu = i;
                                invoked = null;
                            }
                            else if (selection is not null)
                            {
                                selection.Activate(i);
                                for (var j = 0; j < items.Length; j++)
                                    state.Checked[j] = selection.Selected[j];
                                keepOpen = selection.Multiple;
                            }
                            else if (items[i].Checked is { } binding)
                            {
                                var next = !state.Checked[i]!.Value;
                                binding.Value = next;
                                for (var j = 0; j < items.Length; j++)
                                    if (ReferenceEquals(items[j].Checked, binding))
                                        state.Checked[j] = next;
                                keepOpen = true;
                            }
                            else if (items[i].RadioGroup is { } radio)
                            {
                                if (state.Selection[state.GroupIndex[i]] != items[i].Value)
                                    radio.Selection.Value = items[i].Value;
                                state.Selection[state.GroupIndex[i]] = items[i].Value;
                                for (var j = 0; j < items.Length; j++)
                                    if (ReferenceEquals(items[j].RadioGroup, radio))
                                        state.Checked[j] = items[j].Value == items[i].Value;
                            }
                            state.KeyboardPressed = false;
                            _requestFrame?.Invoke();
                            break;
                        }
                    if (hasSubmenus && invoked is null && openSubmenu < 0 && !_leftMouseDown && _keyEvents.Count == 0
                        && (options.SubmenuPointerProtectionSeconds is null || !_leftMousePressed && !_leftMouseReleased))
                    {
                        var branch = childIndex >= 0 ? IntersectRect(viewport, Row(childIndex)) : default;
                        openSubmenu = UpdateSubmenuHover(state, items, hit, childIndex, branch,
                            options.SubmenuPointerProtectionSeconds, out var closeHoveredChild, out var protecting);
                        openFromHover = openSubmenu >= 0;
                        if (protecting)
                        {
                            state.Focused = childIndex;
                            hit = -1;
                        }
                        if (closeHoveredChild && state.Child is { Open: true } hoveredChild)
                        {
                            CloseMenu(hoveredChild, restoreFocus: OwnsMenuFocus(hoveredChild));
                            childIndex = -1;
                        }
                    }
                    else
                    {
                        state.LastPointer = _mousePosition;
                        state.HoverDeadline = null;
                        ResetSubmenuPointerProtection(state);
                    }
                    if (openSubmenu >= 0 && items[openSubmenu].SubmenuItems is { } nextItems && HasDisplayableMenuContent(nextItems))
                    {
                        state.Focused = openSubmenu;
                        if (openSubmenu != childIndex)
                        {
                            if (state.Child is { Open: true } previousChild)
                                CloseMenu(previousChild, restoreFocus: false);
                            state.Child ??= new() { Parent = state };
                            state.ChildValue = items[openSubmenu].Value;
                            childIndex = openSubmenu;
                            ResetSubmenuPointerProtection(state);
                        }
                    }
                    if (childIndex >= 0 && state.Child is { } childState)
                    {
                        var anchor = IntersectRect(viewport, Row(childIndex));
                        if (anchor.Width <= 0 || anchor.Height <= 0)
                        {
                            CloseMenu(childState, restoreFocus: OwnsMenuFocus(childState));
                            childIndex = -1;
                        }
                    }
                    state.ContentFocusStops?.Clear();
                    UiRect? visualBounds = null;
                    string? visualId = null;
                    var visualHovered = false;
                    UiRoundedSurfaceStyle? visualStyle = null;
                    var visualEnd = -1;
                    for (var i = 0; i < items.Length; i++)
                    {
                        var row = Row(i);
                        if (i > visualEnd)
                        {
                            visualBounds = null;
                            visualId = null;
                            visualHovered = false;
                            visualStyle = null;
                            if (items[i].VisualGroup is { } visualGroup)
                            {
                                visualEnd = i;
                                while (visualEnd + 1 < items.Length && ReferenceEquals(items[visualEnd + 1].VisualGroup, visualGroup))
                                    visualEnd++;
                                var lastVisualRow = Row(visualEnd);
                                var top = row.Y - visualGroup.Padding.Top;
                                var surface = new UiRect(viewport.X, top, viewport.Width,
                                    lastVisualRow.Y + lastVisualRow.Height + visualGroup.Padding.Bottom - top);
                                var visibleGroup = IntersectRect(CurrentClipRect, surface);
                                visualBounds = surface;
                                visualHovered = pointerInSurface && IsHovering(visibleGroup) && !ContainsOpenChild(state, _mousePosition);
                                if (state.VisualGroupPaint(i, visualGroup, _requestFrame) is { } groupPaint)
                                {
                                    // Keep side shadows within the popup padding while rows scroll vertically.
                                    var paintClip = maximumScroll > 0
                                        ? new UiRect(bounds.X, viewport.Y, bounds.Width, viewport.Height) : bounds;
                                    PushClipRect(paintClip, false);
                                    try { visualStyle = groupPaint.Paint(context, surface, visualHovered, options.RightToLeft); }
                                    finally { PopClipRect(); }
                                }
                                else
                                    TPresentation.PaintGroup(context, surface, visualHovered);
                                if (_accessibility is { } accessibility)
                                {
                                    visualId = ResolveCachedIdentifier(state.ItemIds[i], "##visualGroup", false);
                                    accessibility.Add(new(visualId, root, UiAccessibilityRole.Group, visualGroup.Name, visibleGroup,
                                        IsControlEnabled, visibleGroup.Width <= 0 || visibleGroup.Height <= 0, false,
                                        Focusable: false, ValuePattern: false));
                                }
                            }
                        }
                        if (items[i].IsSeparator)
                        {
                            using var shape = visualStyle is { } style ? style.ClipContents(context, visualBounds!.Value) : default;
                            context.Frame(new(row.X + 4, row.Y + 4, MathF.Max(0, row.Width - 8), 1),
                                context.Theme.Border, default, 0, 0);
                            continue;
                        }
                        if (items[i].Content is { } widget)
                        {
                            using var shape = visualStyle is { } style ? style.ClipContents(context, visualBounds!.Value) : default;
                            using var pointer = new LayoutPointerBlockScope(this, !pointerInSurface ||
                                visualStyle is { } silhouette && !silhouette.ContainsPointer(visualBounds!.Value, _mousePosition));
                            RenderMenuContent(context, state, items[i], widget, state.ItemIds[i], visualId ?? root,
                                row, visualStyle?.Foreground ?? popupSurface?.Style.Foreground ?? context.Theme.Text);
                            continue;
                        }
                        var itemId = state.ItemIds[i];
                        var group = state.GroupIndex[i];
                        var parentId = group < 0 ? visualId ?? root : state.GroupIds[group];
                        if (group >= 0 && i == state.GroupStarts[group])
                        {
                            var lastRow = Row(state.GroupEnds[group]);
                            var groupBounds = new UiRect(row.X, row.Y, row.Width, lastRow.Y + lastRow.Height - row.Y);
                            var groupClip = IntersectRect(CurrentClipRect, groupBounds);
                            var required = false;
                            for (var j = i; j <= state.GroupEnds[group]; j++)
                                required |= state.Checked[j] == true;
                            var radioParent = visualId is not null && state.GroupEnds[group] <= visualEnd ? visualId : root;
                            _accessibility?.Add(new(parentId, radioParent, UiAccessibilityRole.MenuGroup, state.Groups[group].Name, groupClip,
                                IsControlEnabled, groupClip.Width <= 0 || groupClip.Height <= 0, false, Focusable: false, ValuePattern: false)
                            {
                                SelectionRequired = required
                            });
                        }
                        BeginDisabled(!items[i].Enabled);
                        try
                        {
                            var visual = new UiButtonInteraction(false, hit == i || childIndex == i, held && state.PressedValue == items[i].Value || state.KeyboardPressed && state.Focused == i)
                            {
                                Focused = interaction.Focused && state.Focused == i && childIndex < 0,
                                FocusVisible = interaction.FocusVisible && state.Focused == i && childIndex < 0
                            };
                            var itemPaint = TPresentation.UseItemStyles ? state.ItemPaint(i, items[i].ItemStyle, _requestFrame) : null;
                            using (visualStyle is { } style ? style.ClipContents(context, visualBounds!.Value) : default)
                            {
                                if (hasContent || popupSurface is not null)
                                    TPresentation.PaintItem(context, Content(i) with
                                    {
                                        VisualGroupBounds = visualStyle is null ? visualBounds : null,
                                        VisualGroupHovered = visualHovered,
                                        VisualGroupForeground = visualStyle?.Foreground ?? popupSurface?.Style.Foreground,
                                        ItemPaint = itemPaint
                                    }, row, visual, options);
                                else
                                    TPresentation.PaintItem(context, items[i].Label, row, visual, options);
                            }
                            var clip = IntersectRect(CurrentClipRect, row);
                            if (IsControlEnabled && visual.FocusVisible && clip.Width > 0 && clip.Height > 0)
                            {
                                focusedBounds = row;
                                focusedVisual = visual;
                                focusedGroup = visualStyle;
                                focusedGroupBounds = visualBounds.GetValueOrDefault();
                                focusedItem = itemPaint;
                                paintFocus = true;
                            }
                            var name = state.SubTextNames?[i] ?? items[i].Label;
                            _accessibility?.Add(new(itemId, parentId, selection is null ? UiAccessibilityRole.MenuItem : UiAccessibilityRole.Option, name, clip,
                                IsControlEnabled, clip.Width <= 0 || clip.Height <= 0, visual.Focused, Hint: items[i].SecondaryContent, ValuePattern: false)
                            {
                                Checked = items[i].Checked is null ? null : state.Checked[i],
                                Selected = selection is not null ? state.Checked[i] : group < 0 ? null : state.Checked[i],
                                Expansion = items[i].SubmenuItems is null ? null
                                    : childIndex == i ? UiAccessibilityExpansionState.Expanded : UiAccessibilityExpansionState.Collapsed
                            }, row);
                            if (visual.Focused)
                                (_accessibilityFocusOwner, _accessibilityFocusTarget) = (root, itemId);
                        }
                        finally { EndDisabled(); }
                    }
                }
                contentScroll?.Capture(this, clickRevision, touchPress, stoppingFling);
                if (paintFocus)
                {
                    using var groupViewport = focusedGroup.HasValue || focusedItem is not null ? context.Clip(viewport) : default;
                    using var groupShape = focusedGroup is { } shape ? shape.ClipContents(context, focusedGroupBounds) : default;
                    if (focusedItem is { } item)
                        item.PaintFocus(context);
                    else
                        TPresentation.PaintFocus(context, focusedBounds, focusedVisual, options);
                }
                if (popupSurface is { } borderedSurface)
                    borderedSurface.Style.PaintBorder(context, bounds);
                if (childIndex >= 0 && state.Child is { } activeChild && invoked is null)
                {
                    var item = items[childIndex];
                    var itemId = state.ItemIds[childIndex];
                    activeChild.Prepare(ResolveCachedIdentifier(itemId, "##menu", false), item.SubmenuItems!);
                    activeChild.TriggerId = itemId;
                    _accessibilityParent = itemId;
                    invoked = RenderMenuPopup<TPresentation>(itemId, state.SubTextNames?[childIndex] ?? item.Label, item.SubmenuItems!, options, activeChild,
                        IntersectRect(viewport, Row(childIndex)), new(!activeChild.Open, openFromHover, false),
                        optionActivation: optionActivation);
                    keepOpen = activeChild.Open;
                }
                if (!_leftMouseDown)
                    state.PressedValue = null;
                paintCompleted = true;
            }
            finally
            {
                try
                {
                    popupCoordinates?.Dispose();
                    if (entranceCapture is { } capture)
                        EndInteractivePaintGroup(capture, paintCompleted, opacity, UiWidgetAffineLayout.MapBounds(capture.Bounds, transform));
                }
                finally
                {
                    _accessibilityParent = oldParent;
                    PopClipRect();
                    PopPopup();
                }
            }
            if (invoked is not null && !keepOpen && CloseMenu(state, restoreFocus: true))
                _accessibility?.MarkDismissingMenu(root);
            return invoked;
        }
        finally { UpdateMenuExpansion(state); }
    }

    private static void KeepVisibleMenuFocus(UiMenuInputState state, UiMenuOption[] items, float viewportHeight)
    {
        var focused = state.Focused;
        var firstPixel = (double)state.ScrollOffset;
        var lastPixel = firstPixel + viewportHeight;
        if ((uint)focused < (uint)items.Length && items[focused].Enabled &&
            state.ItemOffsets[focused] < lastPixel && state.ItemOffsets[focused] + state.ItemHeights[focused] > firstPixel)
            return;

        var start = Array.BinarySearch(state.ItemOffsets, firstPixel);
        if (start < 0)
            start = Math.Max(0, ~start - 1);
        state.Focused = -1;
        state.KeyboardPressed = false;
        for (var i = start; i < items.Length && state.ItemOffsets[i] < lastPixel; i++)
        {
            if (!items[i].Enabled || state.ItemOffsets[i] + state.ItemHeights[i] <= firstPixel)
                continue;
            state.Focused = i;
            break;
        }
    }

    private bool HasMenuScrollKey()
    {
        foreach (var key in _keyEvents)
            if (key.IsDown && (key.Modifiers & (KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Super)) == 0
                && key.Key is UiKey.Home or UiKey.End or UiKey.UpArrow or UiKey.DownArrow or UiKey.PageUp or UiKey.PageDown)
                return true;
        return false;
    }

    private bool CloseMenu(UiMenuInputState state, bool restoreFocus, bool dismissal = true)
    {
        if (state.Open && dismissal && state.CanChangeOpen is { } authorize && !authorize(false))
            return false;
        if (state.Child is { Open: true } child)
            CloseMenu(child, restoreFocus: false, dismissal: dismissal);
        CloseEmbeddedPopups(state, dismissal);
        state.Child = null;
        state.ChildValue = null;
        if (state.Open && dismissal)
            state.DismissalVersion++;
        if (state.Open || !dismissal)
            CloseMenuMotion(state, dismissal);
        state.Open = false;
        state.ScrollAnimation?.Cancel(state.ScrollOffset);
        state.ContentScroll = null;
        state.PointerState = default;
        restoreFocus &= !state.PointerOnly;
        state.ReleasePaint();
        state.Entrance?.Reset();
        state.HoverDeadline = null;
        ResetSubmenuPointerProtection(state);
        UpdateMenuExpansion(state);
        state.PressedValue = null;
        state.KeyboardPressed = false;
        state.ScrollOwner.Release();
        if (state.BlockingFrame == GetFrameCount())
        {
            _state.RemoveCurrentPopupBlockingRect(state.BlockingRect, state.BlockingTier);
            state.BlockingFrame = -1;
        }
        if (ReferenceEquals(_activeMenu, state))
            _activeMenu = null;
        if (state.EmbeddedParent is { } parent && ReferenceEquals(parent.EmbeddedChild, state))
            parent.EmbeddedChild = null;
        if (state.Root is { } root)
            _state.ReleasePreviousPopupKeyboard(root);
        _currentTabStops.RemoveAll(stop => stop.Id == state.Root || state.ContentFocusStops?.Contains(stop.Id) == true);
        if (state.ContentFocusStops is { Count: > 0 } contentStops)
        {
            if (_state.ActiveId is { } active && contentStops.Contains(active))
            {
                if (_state.HasTextInputStorage(active))
                    _imeHandler?.SetCompositionOwner(null);
                _state.ActiveId = null;
            }
            if (_state.PendingTextInputFocusId is { } pending && contentStops.Contains(pending))
                _state.PendingTextInputFocusId = null;
        }
        if (_state.FocusedId == state.Root || restoreFocus || state.ContentFocusStops?.Contains(_state.FocusedId!) == true)
        {
            _state.FocusedId = restoreFocus ? state.Parent?.Root ?? state.FocusOwnerId ?? state.TriggerId : null;
            _ownedControlFocus = _state.FocusedId;
            _focusedControlSeen = restoreFocus;
            _focusedControlTier = _popupTierDepth;
        }
        state.ContentFocusStops?.Clear();
        _blockingKeyboardTier = Math.Max(_popupTierDepth, Math.Max(_state.PreviousPopupKeyboardTier, _state.CurrentPopupKeyboardTier));
        _requestFrame?.Invoke();
        return true;
    }

    private static bool Contains(UiRect rect, UiVector2 point) => point.X >= rect.X && point.X < rect.X + rect.Width
        && point.Y >= rect.Y && point.Y < rect.Y + rect.Height;

    private static bool HasDisplayableMenuContent(UiMenuOption[] items)
        => Array.Exists(items, static item => item.Enabled || item.Content is not null);

    private void RenderMenuContent(UiControlContext context, UiMenuInputState state, UiMenuOption item,
        UiWidget widget, string id, string parent, UiRect row, UiColor color)
    {
        if (item.InteractiveContentEnabled is not { } enabled)
        {
            UiMenuSlotLayout.RenderWidget(context, widget, row, color);
            ExposeAccessibility(id, parent, UiAccessibilityRole.Label, item.Label, row, focusable: false, valuePattern: false);
            return;
        }
        var start = _currentTabStops.Count;
        var previousMenu = _drawingMenu;
        _drawingMenu = state;
        PushStyleColor(UiStyleColor.Text, color);
        BeginDisabled(!enabled);
        try
        {
            ExposeAccessibility(id, parent, UiAccessibilityRole.Group, item.Label, row, focusable: false, valuePattern: false);
            RenderInteractiveLayoutSlot(widget, row, id, enabled);
        }
        finally
        {
            _drawingMenu = previousMenu;
            EndDisabled();
            PopStyleColor();
        }
        for (var index = start; index < _currentTabStops.Count; index++)
            if (_currentTabStops[index].PopupTier == _popupTierDepth)
                (state.ContentFocusStops ??= []).Add(_currentTabStops[index].Id);
    }

    private int UpdateSubmenuHover(UiMenuInputState state, UiMenuOption[] items, int hit, int childIndex,
        UiRect branch, double? protection, out bool close, out bool protecting)
    {
        close = protecting = false;
        var moved = state.LastPointer != _mousePosition;
        state.LastPointer = _mousePosition;
        if (childIndex >= 0 && (hit == childIndex || ContainsOpenChild(state, _mousePosition)))
        {
            state.HoverDeadline = null;
            ResetSubmenuPointerProtection(state);
            if (protection.HasValue && hit == childIndex)
                state.SubmenuPointerOrigin = _mousePosition;
            return -1;
        }
        var target = hit >= 0 && items[hit].SubmenuItems is not null ? items[hit].Value : null;
        if (childIndex >= 0 && protection is { } timeout && state.SubmenuPointerOrigin is { } origin
            && ContainsSubmenuPointerApproach(branch, state.Child!.BlockingRect, origin, _mousePosition))
        {
            state.HoverDeadline = null;
            // Continue protecting a moving pointer without delaying a stationary one indefinitely.
            if (moved || state.SubmenuPointerDeadline is null)
                state.SubmenuPointerDeadline = GetTime() + timeout;
            if (GetTime() < state.SubmenuPointerDeadline.Value)
            {
                protecting = true;
                RequestFrameAt(state.SubmenuPointerDeadline.Value);
                return -1;
            }
            ResetSubmenuPointerProtection(state);
            close = target is null || !HasDisplayableMenuContent(items[hit].SubmenuItems!);
            return close ? -1 : hit;
        }
        ResetSubmenuPointerProtection(state);
        if (moved && (target is not null || childIndex >= 0)
            && (state.HoverDeadline is null || state.HoverBranch != target))
        {
            state.HoverBranch = target;
            state.HoverDeadline = GetTime() + SubmenuHoverDelay;
        }
        if (state.HoverDeadline is not { } deadline)
            return -1;
        if (state.HoverBranch != target)
        {
            state.HoverDeadline = null;
            return -1;
        }
        if (GetTime() < deadline)
        {
            RequestFrameAt(deadline);
            return -1;
        }
        state.HoverDeadline = null;
        close = target is null;
        return target is null ? -1 : hit;
    }

    private static void ResetSubmenuPointerProtection(UiMenuInputState state)
    {
        state.SubmenuPointerOrigin = null;
        state.SubmenuPointerDeadline = null;
    }

    private static bool ContainsSubmenuPointerApproach(UiRect branch, UiRect child, UiVector2 origin, UiVector2 pointer)
    {
        if (branch.Width <= 0 || branch.Height <= 0 || child.Width <= 0 || child.Height <= 0
            || !Contains(branch, origin))
            return false;
        Span<UiVector2> corners =
        [
            new(child.X, child.Y), new(child.X + child.Width, child.Y),
            new(child.X + child.Width, child.Y + child.Height), new(child.X, child.Y + child.Height)
        ];
        static float Cross(UiVector2 from, UiVector2 to, UiVector2 point) =>
            (to.X - from.X) * (point.Y - from.Y) - (to.Y - from.Y) * (point.X - from.X);

        // A corner approach can see two adjacent edges. Their outer vertices
        // and the pointer's last position on the row bound the approach area.
        for (var i = 0; i < corners.Length; i++)
        {
            var first = corners[i];
            var end = corners[(i + 1) % corners.Length];
            if (Cross(first, end, origin) >= 0 || Cross(corners[(i + 3) % corners.Length], first, origin) < 0)
                continue;
            if (Cross(origin, first, pointer) > 0 || Cross(first, end, pointer) > 0)
                return false;
            var next = corners[(i + 2) % corners.Length];
            if (Cross(end, next, origin) < 0)
            {
                if (Cross(end, next, pointer) > 0)
                    return false;
                end = next;
            }
            return Cross(end, origin, pointer) <= 0;
        }
        return false;
    }

    private bool ContainsOpenChild(UiMenuInputState state, UiVector2 pointer)
        => MenuChildrenContainPoint(state, WidgetScreenPoint(pointer));

    private bool OwnsMenuFocus(UiMenuInputState state)
    {
        for (UiMenuInputState? menu = state; menu is { Open: true }; menu = menu.Child)
            if (menu.Root == _state.FocusedId || menu.ContentFocusStops?.Contains(_state.FocusedId!) == true)
                return true;
        return false;
    }

    private bool MenuContentContainsFocus(UiMenuInputState state)
    {
        if (_state.FocusedId is not { } focus)
            return false;
        for (UiMenuInputState? menu = state; menu is { Open: true }; menu = menu.Child)
            if (menu.ContentFocusStops?.Contains(focus) == true)
                return true;
        return false;
    }

    private void UpdateMenuExpansion(UiMenuInputState state)
    {
        if (!state.TriggerMenuActivationDisabled && state.TriggerId is { } id)
            _accessibility?.SetExpansion(id, state.Open ? UiAccessibilityExpansionState.Expanded : UiAccessibilityExpansionState.Collapsed);
    }
}
