namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal interface IControlKeys
    {
        static abstract bool Enter
        {
            get;
        }
        static virtual bool Space => true;
    }
    internal readonly struct RangeControlKeys : IControlKeys
    {
        public static bool Enter => false; public static bool Space => false;
    }
    internal readonly struct ActionControlKeys : IControlKeys
    {
        public static bool Enter => true;
    }
    internal readonly struct LinkControlKeys : IControlKeys
    {
        public static bool Enter => true; public static bool Space => false;
    }
    internal readonly struct SpaceControlKeys : IControlKeys
    {
        public static bool Enter => false;
    }
    private readonly record struct ControlTabStop(string Id, int PopupTier, bool ConsumesArrows = false, bool SkipTab = false,
        int TabRegion = 0);
    private List<ControlTabStop> _previousTabStops = [];
    private List<ControlTabStop> _currentTabStops = [];
    private Dictionary<string, (string? Forward, string? Reverse)>? _previousTabRoutes, _currentTabRoutes;
    private string? _ownedControlFocus;
    private string? _pointerActivatedFocus;
    private string? _ownedPointerControl;
    private bool _ownedPointerControlSeen;
    private string? _spacePressOwner;
    private string? _previousSpacePressOwner;
    private bool _spaceCanceled;
    private bool _focusedControlSeen;
    private int _focusedControlTier;
    private int _smallNavigationFrames;
    private int _blockingKeyboardTier;
    private bool _pointerPressPreservesEditorFocus;
    private bool _navigationCursorBeforePointerPress;
    internal (int References, int Capacity) ControlNavigationStorage =>
        (_previousTabStops.Count + _currentTabStops.Count, _previousTabStops.Capacity + _currentTabStops.Capacity);

    internal void BeginControlNavigation()
    {
        _textKeyboardAction = null;
        _presenceRemovedFocus = null;
        _scrollRevealVersion = 0;
        _scrollRevealDepth = 0;
        _scrollRevealBounds = default;
        BeginFocusGroupNavigation();
        _ownedPointerControlSeen = false;
        _fieldFocusedControlId = null;
        _menuEnteringThroughTab = null;
        _currentTabStops.Clear();
        _focusedControlSeen = false;
        _previousSpacePressOwner = _spacePressOwner;
        _blockingKeyboardTier = 0;
        for (var i = 0; i < _state.PreviousPopupBlockingRects.Count; i++)
        {
            if (_state.PreviousPopupBlocksKeyboard(i))
                _blockingKeyboardTier = Math.Max(_blockingKeyboardTier, _state.PreviousPopupBlockingRects[i].Tier);
        }
        BeginLayoutBack();
        if (!_state.IsKeyDown(UiKey.Space))
            _spaceCanceled = false;
        if (_spacePressOwner != _state.FocusedId)
            CancelControlSpace();
        _navigationCursorBeforePointerPress = _state.NavCursorVisible;
        var backGesturePress = _leftMousePressed && PointerTargetsFocusPreservingBackGesture();
        if (_leftMousePressed && !backGesturePress || _rightMousePressed || _middleMousePressed)
            _state.NavCursorVisible = false;
        if (_rightMousePressed)
            _textContextPressOwner = null;
        if (_leftMousePressed)
        {
            _pointerActivatedFocus = null;
            _pointerPressPreservesEditorFocus = backGesturePress || PointerTargetsNonFocusablePopup() ||
                PointerTargetsFocusedTouchHandle() || ScreenReaderModalMenuTier(_mousePosition) != int.MinValue;
            if (!_pointerPressPreservesEditorFocus && !PointerTargetsFocusedTouchToolbar() && !PointerTargetsFocusedAutofillSuggestion())
            {
                if (_state.FocusedId == _ownedControlFocus)
                    _state.ClearControlFocusForPointer();
                _ownedControlFocus = null;
            }
            CancelControlSpace();
        }
        else
        {
            _pointerPressPreservesEditorFocus = false;
        }
        // Completion is a one-frame lease held only by the editor displaying a candidate.
        var completionOwner = _tabCompletionOwner;
        _tabCompletionOwner = null;
        var sourceKeys = _keyEvents;
        List<UiKeyEvent>? remainingKeys = null;
        for (var keyIndex = 0; keyIndex < sourceKeys.Count; keyIndex++)
        {
            var input = sourceKeys[keyIndex];
            if (TryTakeLayoutBackKey(input) || TryNavigateFocusGroup(input))
            {
                if (remainingKeys is null)
                {
                    remainingKeys = _focusGroupFilteredKeys ??= [];
                    for (var prior = 0; prior < keyIndex; prior++)
                        remainingKeys.Add(sourceKeys[prior]);
                }
                continue;
            }
            remainingKeys?.Add(input);
            if (!input.IsDown || input.Key != UiKey.Tab ||
                (input.Modifiers & (KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Super)) != 0)
                continue;
            if (_activeMenu is { Open: true, EnterFromEditorOnTab: true, FocusOwnerId: { } owner } menu &&
                _state.FocusedId == owner && string.IsNullOrEmpty(_imeHandler?.GetCompositionText()))
            {
                _menuEnteringThroughTab = menu;
                continue;
            }
            if (completionOwner is not null && _state.FocusedId == completionOwner &&
                input.Modifiers == KeyModifiers.None && string.IsNullOrEmpty(_imeHandler?.GetCompositionText()))
                continue;
            var reverse = (input.Modifiers & KeyModifiers.Shift) != 0;
            if (TryNavigateTooltipAction(reverse))
                continue;
            if (_previousTabStops.Count == 0)
                continue;
            var previous = PreviousFocusIndex();
            var next = RoutedTabStop(previous, reverse);
            if (next < 0)
                next = NextControlTabStop(previous, reverse);
            if (next >= 0)
                FocusGroupControl(_previousTabStops[next].Id, keyboard: true);
        }
        if (remainingKeys is not null)
            _keyEvents = remainingKeys;
    }

    internal void EndControlNavigation()
    {
        _requestedFocusTarget = null;
        EndMenuFrame();
        PaintClosingMenus();
        if (_textContextMenu is { Menu.Open: false } textMenu
            && (_state.SmartTextSelection is not { } pending || pending.Menu != textMenu.Menu
                || pending.LastFrame != _state.FrameCount))
        {
            CancelTextMenuSmartActions(textMenu.Menu);
            _textContextMenu = null;
        }
        if (!_rightMouseDown || _rightMouseReleased)
            _textContextPressOwner = null;
        EndOverlayFrame();
        EndLayoutBack();
        if (_ownedPointerControl is not null)
        {
            if (_state.ActiveId == _ownedPointerControl && !_ownedPointerControlSeen)
            {
                _state.ActiveId = null;
                _requestFrame?.Invoke();
            }
            if (_state.ActiveId != _ownedPointerControl)
                _ownedPointerControl = null;
        }
        if (!_leftMouseDown)
            _editedSliderId = null;
        if (!_leftMouseDown || _sliderPointerGesture is { } slider && slider.Id != _state.ActiveId)
            _sliderPointerGesture = null;
        if (!_leftMouseDown || _axisSliderPointer is { } axisSlider && axisSlider.Owner != _state.ActiveId)
            _axisSliderPointer = null;
        var tier = _state.CurrentPopupKeyboardTier;
        var count = 0;
        PrepareFocusGroupStopMap(tier);
        for (var i = 0; i < _currentTabStops.Count; i++)
            if (_currentTabStops[i].PopupTier >= tier)
                _currentTabStops[count++] = _currentTabStops[i];
        if (count < _currentTabStops.Count)
            _currentTabStops.RemoveRange(count, _currentTabStops.Count - count);
        EndFocusGroupNavigation(tier);
        CompletePresenceFocusRetirement();
        if (_ownedControlFocus is not null && _ownedControlFocus == _state.FocusedId && (!_focusedControlSeen || _focusedControlTier < tier))
        {
            if (_state.ActiveId == _ownedControlFocus)
            {
                if (_state.HasTextInputStorage(_ownedControlFocus))
                    _imeHandler?.SetCompositionOwner(null);
                _state.ActiveId = null;
            }
            if (_editedSliderId == _ownedControlFocus)
                _editedSliderId = null;
            _state.FocusedId = null;
            _ownedControlFocus = null;
            CancelControlSpace();
            _requestFrame?.Invoke();
        }
        if (_pointerActivatedFocus != _state.FocusedId || _state.NavCursorVisible)
            _pointerActivatedFocus = null;
        // A sibling rendered before the toggle observes its change in the next frame.
        if (PointerToggledOn is not null && (_pointerActivatedFocus is null || LastControlActivation?.Frame != GetFrameCount()))
            PointerToggledOn = null;
        _state.CompleteControlPointerFocus();
        (_previousTabStops, _currentTabStops) = (_currentTabStops, _previousTabStops);
        _currentTabStops.Clear();
        (_previousTabRoutes, _currentTabRoutes) = (_currentTabRoutes, _previousTabRoutes);
        _currentTabRoutes?.Clear();
        FinishTextKeyboardAction();
        if (Math.Max(_currentTabStops.Capacity, _previousTabStops.Capacity) > Math.Max(64, count * 4))
        {
            if (++_smallNavigationFrames >= 120)
            {
                _currentTabStops.Capacity = 0;
                _previousTabStops.Capacity = Math.Max(count, 64);
                _smallNavigationFrames = 0;
            }
        }
        else
            _smallNavigationFrames = 0;
    }

    internal void CancelControlPointerFocus(bool restoreNavigationCursor = false)
    {
        if (_state.CancelControlPointerFocus())
        {
            _ownedControlFocus = _state.FocusedId;
            if (restoreNavigationCursor)
                _state.NavCursorVisible = _navigationCursorBeforePointerPress;
        }
    }

    internal void ReleaseControlNavigation()
    {
        _state.CancelControlPointerFocus();
        ReleaseTextFocusOwners();
        _state.ReleaseScrollbarMotions();
        _tooltipScrollbarMotions = null;
        ReleaseOverlays();
        ReleaseControlFocusGroups();
        for (var menu = _activeMenu; menu is not null; menu = menu.Child)
        {
            CancelMenuMotion(menu);
            menu.Open = false;
            menu.ReturnStops = [];
        }
        _activeMenu = null;
        ClearClosingMenus();
        _textContextMenu = null;
        _textContextPressOwner = null;
        _editedSliderId = null;
        _sliderPointerGesture = null;
        _previousTabStops.Clear();
        _previousTabStops.Capacity = 0;
        _currentTabStops.Clear();
        _currentTabStops.Capacity = 0;
        _previousTabRoutes = _currentTabRoutes = null;
        _ownedControlFocus = null;
        _pointerActivatedFocus = null;
        PointerToggledOn = null;
        _spacePressOwner = null;
        _ownedPointerControl = null;
        _ownedPointerControlSeen = false;
        _previousSpacePressOwner = null;
        _spaceCanceled = false;
    }

    private void CancelControlSpace()
    {
        if (_spacePressOwner is not null)
            _spaceCanceled = true;
        _spacePressOwner = null;
    }

    private void ObserveControlFocus(string id)
    {
        _focusedControlSeen = true;
        _focusedControlTier = _popupTierDepth;
        _ownedControlFocus = id;
    }

    private UiButtonInteraction ProcessControlKeyboard<TKeys>(UiRect bounds, UiButtonInteraction pointer,
        bool allowDisabledFocus = false, bool textEditor = false)
        where TKeys : IControlKeys
        => ProcessControlKeyboard<TKeys>(_lastItemId!, bounds, pointer, allowDisabledFocus, textEditor);

    private UiButtonInteraction ProcessControlKeyboard<TKeys>(string id, UiRect bounds, UiButtonInteraction pointer,
        bool allowDisabledFocus = false, bool textEditor = false)
        where TKeys : IControlKeys
    {
        if (_state.PopupKeyboardSuppressed)
            return pointer;
        ApplyAccessibilityFocus(id, bounds, allowDisabledFocus);
        ClaimFieldFocus(id, bounds, allowDisabledFocus);
        var clipped = IntersectRect(CurrentClipRect, bounds);
        var canFocus = (IsControlEnabled || allowDisabledFocus) && _popupTierDepth >= _blockingKeyboardTier;
        var revealEditor = textEditor && RevealEditorForWindowInsets && canFocus && _scrollRevealDepth > 0 &&
            _state.ActiveId == id && _state.FocusedId == id && bounds is { Width: > 0, Height: > 0 };
        if (revealEditor)
            RequestScrollReveal(bounds);
        if (!canFocus || (!revealEditor && (clipped.Width <= 0 || clipped.Height <= 0)))
        {
            if (_spacePressOwner == id)
                CancelControlSpace();
            if (!IsControlEnabled && _state.ActiveId == id)
            {
                if (_state.HasTextInputStorage(id))
                    _imeHandler?.SetCompositionOwner(null);
                _state.ActiveId = null;
            }
            if (_ownedControlFocus == id && _state.FocusedId == id)
            {
                _state.FocusedId = null;
                _ownedControlFocus = null;
                _requestFrame?.Invoke();
            }
            return pointer;
        }
        RegisterControlTabStop(id, clipped, !TKeys.Enter && !TKeys.Space);
        ClaimFocusGroupPointer(bounds);
        if (pointer.Hovered && _leftMousePressed)
        {
            _state.SetPointerControlFocus(id);
            _ownedControlFocus = id;
            CancelControlSpace();
        }
        var focused = _state.FocusedId == id;
        if (focused)
        {
            ObserveControlFocus(id);
        }
        if (!focused)
            return pointer;
        var activated = pointer.Activated;
        foreach (var input in _keyEvents)
        {
            if (!IsControlEnabled)
            {
                CancelControlSpace();
                continue;
            }
            if (TKeys.Enter && input.Key == UiKey.Enter && input.IsDown)
            {
                if (_state.LastPressWasKey)
                    _state.NavCursorVisible = true;
                activated = true;
            }
            else if (TKeys.Space && input.Key == UiKey.Space)
            {
                if (input.IsDown)
                {
                    if (!_spaceCanceled)
                    {
                        if (_state.LastPressWasKey)
                            _state.NavCursorVisible = true;
                        _spacePressOwner = id;
                    }
                }
                else
                {
                    activated |= _spacePressOwner == id;
                    _spacePressOwner = null;
                }
            }
            else if (input.Key == UiKey.Escape && input.IsDown)
                CancelControlSpace();
        }
        if (activated)
            _pointerActivatedFocus = pointer.Activated ? id : null;
        if (activated && !pointer.Activated)
        {
            _lastItemEdited = true;
            _requestFrame?.Invoke();
        }
        return new(activated, pointer.Hovered, pointer.Held || _spacePressOwner == id)
        {
            Focused = true,
            FocusVisible = _state.NavCursorVisible
        };
    }
}
