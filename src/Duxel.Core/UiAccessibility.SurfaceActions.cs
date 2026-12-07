namespace Duxel.Core;

internal readonly record struct UiAccessibilitySurfaceActions(
    UiAccessibilityExpansionState? Expansion, bool CanExpand, bool CanCollapse, string? DismissLabel)
{
    internal bool Supports(UiAccessibilityAction action) => action switch
    {
        UiAccessibilityAction.Expand => CanExpand,
        UiAccessibilityAction.Collapse => CanCollapse,
        UiAccessibilityAction.Invoke => DismissLabel is not null,
        _ => false
    };
}

public sealed partial class UiAccessibilityTree
{
    internal void SetSurfaceActions(string id, UiAccessibilitySurfaceActions actions)
    {
        if (_entries.TryGetValue(id, out var entry) && entry.Seen == _generation)
            entry.Staged = entry.Staged with
            {
                Expansion = actions.Expansion,
                CanExpand = actions.CanExpand,
                CanCollapse = actions.CanCollapse,
                DismissLabel = actions.DismissLabel
            };
    }
}

public sealed partial class UiImmediateContext
{
    internal void ProcessAccessibilityDismiss(string id, UiRect bounds, UiAccessibilitySurfaceActions actions, Action dismiss)
    {
        var request = TakeSurfaceAction(id, IntersectRect(CurrentClipRect, bounds), _popupTierDepth >= _blockingKeyboardTier, actions);
        if (request is null)
            return;
        dismiss();
        request.Result = UiAccessibilityResult.Success;
    }

    internal UiAccessibilityTree.Request? TakeSurfaceAction(string id, UiRect visibleBounds,
        bool inputAvailable, UiAccessibilitySurfaceActions actions)
    {
        var request = _accessibility?.Take(id, UiAccessibilityAction.Expand)
            ?? _accessibility?.Take(id, UiAccessibilityAction.Collapse)
            ?? _accessibility?.Take(id, UiAccessibilityAction.Invoke);
        if (request is null)
            return null;
        if (!IsControlEnabled)
            request.Result = UiAccessibilityResult.Disabled;
        else if (!inputAvailable || visibleBounds.Width <= 0 || visibleBounds.Height <= 0)
            request.Result = UiAccessibilityResult.Unavailable;
        else if (!actions.Supports(request.Action))
            request.Result = UiAccessibilityResult.InvalidOperation;
        else
            return request;
        return null;
    }
}
