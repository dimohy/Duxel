namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal void RenderDropdown<TBehavior, TPresentation>(string id, string label, UiOptionSelection selection,
        UiMenuInputState state, UiDropdownOptions options, Func<string> countText, bool commitClosedSelection = false, bool? controlledOpen = null)
        where TBehavior : IUiMenuBehavior
        where TPresentation : IUiDropdownPresentation
    {
        var context = new UiControlContext(this);
        options = options.WithInheritedDirection(RightToLeft);
        var size = context.ConstrainToLayout(TPresentation.Measure(context, options));
        var origin = AllocateLayoutBox(size);
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var root = ResolveId(id);
        if (_currentField is { Invalid: true })
            options = options with
            {
                Invalid = true
            };
        ClaimAccessibilityField(root);
        ClaimFieldFocus(root, bounds);
        var parent = _accessibilityParent;
        var widget = _accessibilityWidget;
        var menuEnabled = options.IsPrimaryMenuAnchorEnabled;
        state.TriggerMenuActivationDisabled = !menuEnabled;
        using var clip = context.Clip(bounds);
        var interaction = ProcessMenuTrigger(id, label, selection.MenuItems, state, bounds,
            triggerRole: UiAccessibilityRole.ComboBox, triggerValue: selection.Text, multipleSelection: selection.Multiple,
            invalid: options.Invalid, activation: TBehavior.TriggerActivation);
        var expandId = ResolveCachedIdentifier(root, "##expand", true);
        var expand = TPresentation.ExpandBounds(bounds, options);
        try
        {
            _accessibilityWidget = null;
            var available = IsControlEnabled && (_popupTierDepth >= _blockingKeyboardTier || IsRegisteredMenu(state));
            if (menuEnabled && _accessibility?.Take(expandId, UiAccessibilityAction.Invoke) is { } invoke)
            {
                var visible = IntersectRect(CurrentClipRect, expand);
                invoke.Result = !available ? UiAccessibilityResult.Disabled : visible.Width <= 0 || visible.Height <= 0
                    ? UiAccessibilityResult.Unavailable : UiAccessibilityResult.Success;
                if (invoke.Result == UiAccessibilityResult.Success)
                    interaction = interaction with
                    {
                        Activated = true
                    };
            }
            if ((menuEnabled || state.Open) && ProcessOptionSelectionRequests(selection, state, available))
                controlledOpen = state.OpenBinding?.Value ?? controlledOpen;
            var visibleRoot = IntersectRect(CurrentClipRect, bounds);
            if (visibleRoot.Width <= 0 || visibleRoot.Height <= 0)
                CancelMenuPopup(state);
            if (menuEnabled && commitClosedSelection && !state.Open && interaction.Focused && available
                && visibleRoot.Width > 0 && visibleRoot.Height > 0 && ProcessClosedSelectNavigation(selection, options))
                interaction = interaction with { Focused = false, Activated = false };
            _accessibilityParent = root;
            RenderMenuPopup<TPresentation>(id, label, selection.MenuItems,
                SelectionMenuOptions<TPresentation>(bounds.Width, options), state, bounds, interaction, selection,
                visibleRoot.Width > 0 && visibleRoot.Height > 0 ? controlledOpen : false, optionActivation: TBehavior.OptionActivation);
            if (menuEnabled && (state.PublishedFrame != GetFrameCount() || state.PublishedRoot != state.Root))
                PublishClosedOptionList(selection, state, root, label, available);
            _accessibility?.SetSelectionPolicy(state.Root!, selection.Multiple, selection.Required);
            _accessibility?.SetControlValue(root, selection.Text);
            if (menuEnabled)
            {
                _accessibility?.SetSelectionPolicy(root, selection.Multiple, selection.Required);
                _accessibility?.SetControlledElement(root, state.Root!);
                var expandClip = IntersectRect(CurrentClipRect, expand);
                _accessibility?.Add(new(expandId, root, UiAccessibilityRole.Button, options.ExpandLabel, expandClip,
                    available, expandClip.Width <= 0 || expandClip.Height <= 0, false, Focusable: false, ValuePattern: false), expand);
            }
            var text = selection.Count == 0 ? options.Placeholder ?? string.Empty : selection.Text;
            TPresentation.PaintField<TPresentation>(context with { MotionKey = root }, bounds, label, text, selection.Count == 0, options,
                interaction with
                {
                    Focused = _state.FocusedId == root
                }, state.Open, selection.Multiple ? countText() : string.Empty);
        }
        finally
        {
            _accessibilityWidget = widget;
            _accessibilityParent = parent;
            FinishLayoutBox(origin, size);
        }
    }

    private UiMenuOptions SelectionMenuOptions<TPresentation>(float anchorWidth, UiDropdownOptions options)
        where TPresentation : IUiMenuPresentation
    {
        var metrics = TPresentation.DefaultOptions;
        var width = options.UseNaturalPopupWidth ? metrics.MinimumWidth : MathF.Max(1, anchorWidth);
        return metrics with
        {
            MinimumWidth = width,
            MaximumWidth = options.MatchAnchorWidth ? width : metrics.MaximumWidth is { } maximum ? MathF.Max(maximum, width) : null,
            MaximumHeight = options.MaximumPopupHeight ??
                (metrics.MeasurePopupHeightLimit is null ? MathF.Max(40, _displaySize.Y * .8f) : null),
            ScrollOffsetBinding = options.ScrollOffsetBinding,
            Scroll = options.Scroll,
            RightToLeft = options.RightToLeft,
            Surface = options.MenuSurface ?? metrics.Surface,
            OnDismissRequest = options.OnMenuDismissRequest ?? metrics.OnDismissRequest
        };
    }
    private bool ProcessOptionSelectionRequests(UiOptionSelection selection, UiMenuInputState state, bool available)
    {
        var handled = false;
        for (var i = 0; i < selection.Options.Length; i++)
        {
            var id = state.ItemIds[selection.MenuRow(i)];
            var request = _accessibility?.Take(id, UiAccessibilityAction.Select)
                ?? _accessibility?.Take(id, UiAccessibilityAction.AddToSelection)
                ?? _accessibility?.Take(id, UiAccessibilityAction.Deselect);
            if (request is null)
                continue;
            request.Result = !available || !selection.Options[i].Enabled ? UiAccessibilityResult.Disabled
                : request.Action == UiAccessibilityAction.Deselect && selection.Required && selection.Selected[i] && selection.Count == 1
                    ? UiAccessibilityResult.InvalidOperation
                : request.Action == UiAccessibilityAction.AddToSelection && !selection.Multiple
                    && selection.Count > 0 && !selection.Selected[i] ? UiAccessibilityResult.InvalidOperation
                    : UiAccessibilityResult.Success;
            if (request.Result != UiAccessibilityResult.Success)
                continue;
            handled = true;
            if (request.Action == UiAccessibilityAction.Deselect)
                selection.Deselect(i);
            else
                selection.Select(i, request.Action == UiAccessibilityAction.AddToSelection);
            if (!selection.Multiple && request.Action == UiAccessibilityAction.Select && state.Open)
                CloseMenu(state, restoreFocus: true);
            _requestFrame?.Invoke();
        }
        return handled;
    }
    private void PublishClosedOptionList(UiOptionSelection selection, UiMenuInputState state, string root, string label, bool available)
    {
        if (_accessibility is not { } tree)
            return;
        tree.Add(new(state.Root!, root, UiAccessibilityRole.ListBox, label, default, available, true, false,
            Focusable: false, ValuePattern: false)
        {
            CanSelectMultiple = selection.Multiple
        });
        for (var i = 0; i < selection.Options.Length; i++)
            tree.Add(new(state.ItemIds[selection.MenuRow(i)], state.Root!, UiAccessibilityRole.Option, selection.Options[i].Text, default,
                available && selection.Options[i].Enabled, true, false, Hint: selection.Options[i].Description,
                Focusable: false, ValuePattern: false)
            {
                Selected = selection.Selected[i]
            });
    }
}
