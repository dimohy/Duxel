namespace Duxel.Core;

public static partial class Dux
{
    /// <summary>Shows a theme-aware menu at a caller-owned anchor and binds its open state.</summary>
    public static UiWidget Menu(string label, UiWidget anchor, UiBinding<bool> expanded,
        ReadOnlySpan<UiMenuOption> items, Action<string> onSelect,
        Action? onDismissRequest = null, bool useWindowWorkArea = false, UiMenuOptions? options = null)
        => UiAnchoredMenuPopup<UiThemeMenuPresentation>.Create(label, anchor, expanded, items, onSelect,
            onDismissRequest, useWindowWorkArea, options);

    /// <summary>Shows a theme-aware, value-bound menu at a controlled anchor. Also available in YAML.</summary>
    public static UiWidget Menu(string label, UiWidget anchor, UiBinding<bool> expanded,
        string[] choices, UiBinding<string> selected, Action? onDismissRequest = null, bool useWindowWorkArea = false,
        bool dismissOnBack = false, float? maximumWidth = null)
        => UiAnchoredMenuPopup<UiThemeMenuPresentation>.Create(label, anchor, expanded, choices, selected,
            onDismissRequest, useWindowWorkArea, dismissOnBack, maximumWidth);
}

/// <summary>Places a controlled menu at an owned anchor without adding another trigger.</summary>
public sealed class UiAnchoredMenuPopup<TPresentation> : UiArrangedChildrenWidget where TPresentation : IUiMenuPresentation
{
    private readonly string _label;
    private readonly UiBinding<bool> _expanded;
    private readonly UiMenuOptions _options;
    private readonly UiMenuOption[] _catalog;
    private UiMenuOption[] _items;
    private int _firstItem;
    private readonly Action<string>? _invoked;
    private readonly UiOptionSelection? _selection;
    private readonly UiOwnedMenuState _owner = new();

    internal static UiAnchoredMenuPopup<TPresentation> Create(string label, UiWidget anchor, UiBinding<bool> expanded,
        ReadOnlySpan<UiMenuOption> items, Action<string> onSelect, Action? onDismissRequest, bool useWindowWorkArea,
        UiMenuOptions? options = null)
        => new(label, anchor, expanded, items, onSelect, (options ?? TPresentation.DefaultOptions) with
        {
            OnDismissRequest = onDismissRequest,
            UseWindowWorkArea = useWindowWorkArea
        });

    internal static UiAnchoredMenuPopup<TPresentation> Create(string label, UiWidget anchor, UiBinding<bool> expanded,
        string[] choices, UiBinding<string> selected, Action? onDismissRequest, bool useWindowWorkArea, bool dismissOnBack, float? maximumWidth)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(selected);
        var items = Array.ConvertAll(choices, static choice => new UiMenuOption(choice, choice));
        return Create(label, anchor, expanded, items, value => selected.Value = value, onDismissRequest, useWindowWorkArea,
            TPresentation.DefaultOptions.WithWidthLimit(maximumWidth) with { DismissOnBack = dismissOnBack });
    }

    public UiAnchoredMenuPopup(string label, UiWidget anchor, UiBinding<bool> expanded, ReadOnlySpan<UiMenuOption> items,
        Action<string> invoked, UiMenuOptions? options = null)
        : this(label, anchor, expanded, items, invoked ?? throw new ArgumentNullException(nameof(invoked)), null, options)
    {
    }

    internal UiAnchoredMenuPopup(string label, UiWidget anchor, UiBinding<bool> expanded,
        UiOptionSelection selection, UiMenuOptions options)
        : this(label, anchor, expanded, selection.MenuItems, null, selection, options)
    {
    }

    private UiAnchoredMenuPopup(string label, UiWidget anchor, UiBinding<bool> expanded, ReadOnlySpan<UiMenuOption> items,
        Action<string>? invoked, UiOptionSelection? selection, UiMenuOptions? options) : base([anchor])
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(expanded);
        _label = label;
        _expanded = expanded;
        _invoked = invoked;
        _selection = selection;
        _catalog = _items = UiMenuItems.Validate(items);
        _options = (options ?? TPresentation.DefaultOptions).Validate();
        UiMenuContentOwnership.Update(this, _items, null, out _);
        _owner.Menu.OpenBinding = expanded;
    }

    // Adaptive anchor layouts borrow a suffix of their original, owned menu widgets.
    internal void ShowItemSuffix(UiImmediateContext ui, int first)
    {
        if ((uint)first > (uint)_catalog.Length)
            throw new ArgumentOutOfRangeException(nameof(first));
        if (first != _firstItem)
        {
            var items = first == 0 ? _catalog : _catalog[first..];
            _owner.Menu.ReconcileItems(_items, items);
            _items = items;
            _firstItem = first;
        }
        if (_items.Length == 0)
        {
            _owner.Menu.RequestOpen(false);
            if (_owner.Menu.Open)
                ui.CancelMenuPopup(_owner.Menu);
        }
    }

    protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
    {
        var size = context.MeasureConstrained(Children[0], context.LayoutConstraints);
        bounds[0] = new(0, 0, size.X, size.Y);
        return size;
    }

    protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
    {
        var previouslyExpanded = _expanded.Value;
        var previousActivation = ui.LastControlActivation;
        var (tier, firstStop, keys, editorCapture) = ui.BeginAnchoredMenuInput(_owner.Menu, _options.EditableAnchor);
        try { base.RenderArrangedChildren(ui, layout, root); }
        finally { ui.RestoreAnchoredMenuInput(tier, keys, editorCapture); }
        _owner.Attach(ui);
        var expanded = _expanded.Value;
        // A sibling toggle can change the binding before the anchor is rendered.
        var pointerInAnchor = !previouslyExpanded && ui.LastControlActivation is { ByPointer: true } activation
            && activation != previousActivation;
        var openedByPointer = expanded && (pointerInAnchor || ReferenceEquals(ui.PointerToggledOn, _expanded));
        var invoked = ui.RenderAnchoredMenuPopup<TPresentation>(PrimaryInputId(_label), _label, _items, _options,
            _owner.Menu, root, expanded, firstStop, _selection, openedByPointer);
        if (invoked is not null)
            _invoked?.Invoke(invoked);
    }

    private protected override void ReleaseOwnedResources()
    {
        _owner.Menu.OpenBinding = null;
        _owner.Dispose();
        base.ReleaseOwnedResources();
    }
}

public sealed partial class UiImmediateContext
{
    private UiMenuInputState? _anchoredMenuEditorCapture;

    internal (int Tier, int FirstStop, IReadOnlyList<UiKeyEvent> Keys, UiMenuInputState? EditorCapture)
        BeginAnchoredMenuInput(UiMenuInputState state, bool editableAnchor)
    {
        var prior = _blockingKeyboardTier;
        if (state.Open && IsRegisteredMenu(state))
            _blockingKeyboardTier = _popupTierDepth;
        var keys = _keyEvents;
        state.EditorWasComposing = editableAnchor && !string.IsNullOrEmpty(_imeHandler?.GetCompositionText());
        if (editableAnchor && state.FocusOwnerId is { } editor && editor == _state.FocusedId &&
            _state.HasTextInputStorage(editor) && !state.EditorWasComposing &&
            keys.Any(key => IsAnchoredMenuEditorKey(key, state.Open)))
            _keyEvents = keys.Where(key => !IsAnchoredMenuEditorKey(key, state.Open)).ToArray();
        var previousCapture = _anchoredMenuEditorCapture;
        _anchoredMenuEditorCapture = editableAnchor ? state : null;
        state.EditorAnchorId = null;
        state.EditorAnchorClicked = false;
        state.EditorHadImeCommit = false;
        if (_leftMousePressed)
            state.EditorAnchorPress = null;
        return (prior, _currentTabStops.Count, keys, previousCapture);
    }

    internal void RestoreAnchoredMenuInput(int tier, IReadOnlyList<UiKeyEvent> keys, UiMenuInputState? editorCapture)
    {
        _blockingKeyboardTier = tier;
        _keyEvents = keys;
        _anchoredMenuEditorCapture = editorCapture;
    }

    private void ObserveAnchoredMenuEditor(string id, UiInputLayout layout, bool hadImeCommit)
    {
        if (_anchoredMenuEditorCapture is not { } state || !IsControlEnabled ||
            (layout.Options.Flags & UiInputTextFlags.ReadOnly) != 0)
            return;
        state.EditorAnchorId ??= id;
        if (id != _state.FocusedId)
            return;
        state.EditorAnchorId = id;
        state.EditorHadImeCommit = hadImeCommit;
        state.EditorAnchorClicked |= TrackMenuEditorAnchor(id, ref state.EditorAnchorPress, layout.InteractionBounds, true);
    }

    private static bool IsAnchoredMenuEditorKey(UiKeyEvent key, bool open)
        => !key.IsImeAction && (key.Modifiers == KeyModifiers.None &&
            (key.Key == UiKey.Enter || open && key.Key is UiKey.UpArrow or UiKey.DownArrow or UiKey.Escape) ||
            key.Modifiers == KeyModifiers.Alt && (key.Key == UiKey.DownArrow || open && key.Key == UiKey.UpArrow));

    internal string? RenderAnchoredMenuPopup<TPresentation>(string id, string label, UiMenuOption[] items,
        UiMenuOptions options, UiMenuInputState state, UiRect anchor, bool expanded, int firstAnchorStop,
        UiOptionSelection? selection, bool openedByPointer) where TPresentation : IUiMenuPresentation
    {
        var trigger = ResolveId(id);
        state.Prepare(ResolveCachedIdentifier(trigger, "##menu", false), items);
        state.TriggerId = trigger;
        var visible = IntersectRect(CurrentClipRect, anchor);
        if (visible.Width <= 0 || visible.Height <= 0)
        {
            CancelMenuPopup(state);
            return null;
        }
        var anchorFocused = false;
        string? accessibleTrigger = null;
        bool? pointerOnly = null;
        UiAccessibilityTree.Request? expansionRequest = null;
        for (var i = firstAnchorStop; i < _currentTabStops.Count; i++)
        {
            var stop = _currentTabStops[i].Id;
            anchorFocused |= stop == _state.FocusedId;
            if (accessibleTrigger is null && selection is not null && state.EditorAnchorId is null && items.Length > 0 &&
                _accessibility?.TryGetStaged(stop, out var candidate) == true &&
                candidate is { Role: UiAccessibilityRole.Button, Enabled: true, CanReceiveFocus: true, Expansion: null })
                accessibleTrigger = stop;
        }
        if (state.EditorAnchorId is { } editor)
        {
            var editorFocused = editor == _state.FocusedId;
            var composing = !string.IsNullOrEmpty(_imeHandler?.GetCompositionText());
            var available = !_state.PopupKeyboardSuppressed && editorFocused && !state.EditorWasComposing && !composing && !state.EditorHadImeCommit;
            var activateWithEnter = state.ProcessEditorEnter(_keyEvents, available);
            if (!_state.PopupKeyboardSuppressed && editorFocused)
            {
                var toggle = state.EditorAnchorClicked || activateWithEnter;
                if (toggle || available && !expanded && _keyEvents.Any(static key => key.IsDown &&
                    key.Key == UiKey.DownArrow && key.Modifiers == KeyModifiers.Alt))
                {
                    state.RequestOpen(!expanded);
                    expanded = state.OpenBinding?.Value ?? !expanded;
                }
                if (available && state.Open && expanded && (_menuEnteringThroughTab == state ||
                    _keyEvents.Any(static key => key.IsDown && key.Modifiers == KeyModifiers.None &&
                        key.Key is UiKey.UpArrow or UiKey.DownArrow)))
                    FocusGroupControl(state.Root!, keyboard: true);
            }
            state.FocusOwnerId = editor;
            accessibleTrigger = editor;
            expansionRequest = ConfigureAnchoredMenuExpansion(state, editor);
            var openingFromAnotherAnchor = expanded && !state.Open && anchorFocused && !editorFocused;
            var focusMenuOnOpen = openingFromAnotherAnchor && HostScreenReaderEnabled;
            if (_state.ActiveId != editor && !focusMenuOnOpen && !_state.PopupKeyboardSuppressed && IsControlEnabled &&
                (expanded && !state.Open || expansionRequest is { Action: UiAccessibilityAction.Expand }))
                ActivateAnchoredMenuEditor(editor);
            state.EnterFromEditorOnTab = editor == _state.FocusedId;
            pointerOnly = !focusMenuOnOpen && state.Root != _state.FocusedId;
            anchorFocused = false;
        }
        else
        {
            state.ProcessEditorEnter([], false);
            if (accessibleTrigger is not null)
                expansionRequest = ConfigureAnchoredMenuExpansion(state, accessibleTrigger);
            if (expansionRequest is { Action: UiAccessibilityAction.Expand })
                state.FocusOwnerId = accessibleTrigger;
            else if (anchorFocused)
                state.FocusOwnerId = _state.FocusedId;
            else if (expanded && !state.Open)
                state.FocusOwnerId = _state.FocusedId ?? (firstAnchorStop < _currentTabStops.Count ? _currentTabStops[firstAnchorStop].Id : null);
        }
        var button = new UiButtonInteraction(false, anchorFocused && Contains(visible, _mousePosition), false)
        { Focused = anchorFocused };
        selection?.Synchronize();
        var wasOpen = state.Open;
        var selectedByAccessibility = wasOpen && selection is not null && _accessibility?.HasPendingActions == true &&
            ProcessOptionSelectionRequests(selection, state, IsControlEnabled);
        if (selectedByAccessibility)
            expanded = state.OpenBinding?.Value ?? state.Open;
        var keys = _keyEvents;
        if (state.EditorAnchorId is not null && (state.EditorHadImeCommit || keys.Any(static key => key.IsImeAction)))
            _keyEvents = keys.Where(key => !key.IsImeAction &&
                !(state.EditorHadImeCommit && ImeOwnsSearchKey(key.Key, composing: false, committed: true))).ToArray();
        string? invoked;
        try
        {
            invoked = RenderMenuPopup<TPresentation>(id, label, items, options, state, anchor, button, selection,
                controlledOpen: expanded, expansionRequest: expansionRequest,
                focusOnOpen: openedByPointer ? false : null, pointerOnly: pointerOnly);
        }
        finally { _keyEvents = keys; }
        if (selection is not null && (invoked is not null || selectedByAccessibility) &&
            state.EditorAnchorId is { } selectedEditor && selectedEditor == _state.FocusedId && _imeHandler is { } ime &&
            !string.IsNullOrEmpty(ime.GetCompositionText()))
        {
            ime.DiscardComposition(selectedEditor);
            _requestFrame?.Invoke();
        }
        if (state.Open && accessibleTrigger is not null && state.Root is { } listId &&
            _accessibility?.TryGetStaged(listId, out _) == true)
            _accessibility.SetControlledElement(accessibleTrigger, listId);
        if (wasOpen && !state.Open && state.EditorAnchorId is { } returnEditor &&
            _state.FocusedId == returnEditor && _state.ActiveId != returnEditor && !_state.PopupKeyboardSuppressed)
            ActivateAnchoredMenuEditor(returnEditor);
        return invoked;
    }

    private UiAccessibilityTree.Request? ConfigureAnchoredMenuExpansion(UiMenuInputState state, string trigger)
    {
        state.TriggerId = trigger;
        _accessibility?.SetExpansion(trigger, state.Open ? UiAccessibilityExpansionState.Expanded : UiAccessibilityExpansionState.Collapsed);
        return _accessibility?.Take(trigger, UiAccessibilityAction.Expand)
            ?? _accessibility?.Take(trigger, UiAccessibilityAction.Collapse);
    }

    private void ActivateAnchoredMenuEditor(string editor)
    {
        FocusGroupControl(editor, keyboard: false);
        ObserveControlFocus(editor);
        _state.ActiveId = editor;
        _state.PendingTextInputFocusId = null;
        _imeHandler?.SetCompositionOwner(editor);
        ResetCaretBlink();
    }
}
