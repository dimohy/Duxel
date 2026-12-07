namespace Duxel.Core;

/// <summary>Places a controlled menu at an owned anchor without adding another trigger.</summary>
public sealed class UiAnchoredMenuPopup<TPresentation> : UiArrangedChildrenWidget where TPresentation : IUiMenuPresentation
{
    private readonly string _label;
    private readonly UiBinding<bool> _expanded;
    private readonly UiMenuOptions _options;
    private readonly UiMenuOption[] _catalog;
    private UiMenuOption[] _items;
    private int _firstItem;
    private readonly Action<string> _invoked;
    private readonly UiOwnedMenuState _owner = new();

    public UiAnchoredMenuPopup(string label, UiWidget anchor, UiBinding<bool> expanded, ReadOnlySpan<UiMenuOption> items,
        Action<string> invoked, UiMenuOptions? options = null) : base([anchor])
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(expanded);
        ArgumentNullException.ThrowIfNull(invoked);
        _label = label;
        _expanded = expanded;
        _invoked = invoked;
        _catalog = _items = UiMenuItems.Validate(items);
        _options = (options ?? TPresentation.DefaultOptions).Validate();
        UiMenuContentOwnership.Update(this, _items, null, out _);
        _owner.Menu.CanChangeOpen = RequestOpen;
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
            RequestOpen(false);
            if (_owner.Menu.Open)
                ui.CancelMenuPopup(_owner.Menu);
        }
    }

    private bool RequestOpen(bool expanded)
    {
        if (_expanded.Value != expanded)
            _expanded.Value = expanded;
        return _expanded.Value == expanded;
    }

    protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
    {
        var size = context.MeasureConstrained(Children[0], context.LayoutConstraints);
        bounds[0] = new(0, 0, size.X, size.Y);
        return size;
    }

    protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
    {
        var (tier, firstStop) = ui.BeginAnchoredMenuInput(_owner.Menu);
        try { base.RenderArrangedChildren(ui, layout, root); }
        finally { ui.RestoreAnchoredMenuInput(tier); }
        _owner.Attach(ui);
        var invoked = ui.RenderAnchoredMenuPopup<TPresentation>(PrimaryInputId(_label), _label, _items, _options,
            _owner.Menu, root, _expanded.Value, firstStop);
        if (invoked is not null)
            _invoked(invoked);
    }

    private protected override void ReleaseOwnedResources()
    {
        _owner.Menu.CanChangeOpen = null;
        _owner.Dispose();
        base.ReleaseOwnedResources();
    }
}

public sealed partial class UiImmediateContext
{
    internal (int Tier, int FirstStop) BeginAnchoredMenuInput(UiMenuInputState state)
    {
        var prior = _blockingKeyboardTier;
        if (state.Open && IsRegisteredMenu(state))
            _blockingKeyboardTier = _popupTierDepth;
        return (prior, _currentTabStops.Count);
    }

    internal void RestoreAnchoredMenuInput(int tier) => _blockingKeyboardTier = tier;

    internal string? RenderAnchoredMenuPopup<TPresentation>(string id, string label, UiMenuOption[] items,
        UiMenuOptions options, UiMenuInputState state, UiRect anchor, bool expanded, int firstAnchorStop) where TPresentation : IUiMenuPresentation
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
        for (var i = firstAnchorStop; i < _currentTabStops.Count; i++)
            if (_currentTabStops[i].Id == _state.FocusedId)
            {
                anchorFocused = true;
                break;
            }
        if (anchorFocused)
            state.FocusOwnerId = _state.FocusedId;
        else if (expanded && !state.Open)
            state.FocusOwnerId = _state.FocusedId ?? (firstAnchorStop < _currentTabStops.Count ? _currentTabStops[firstAnchorStop].Id : null);
        var button = new UiButtonInteraction(false, anchorFocused && Contains(visible, _mousePosition), false)
        { Focused = anchorFocused };
        return RenderMenuPopup<TPresentation>(id, label, items, options, state, anchor, button, controlledOpen: expanded);
    }
}
