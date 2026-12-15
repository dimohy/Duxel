using System.Runtime.InteropServices;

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
    private readonly List<string> _expansionChildren = [];
    private Dictionary<string, bool>? _expansionAncestors;

    internal ReadOnlySpan<string> FindExpansionChildren(string ownerId, int start)
    {
        _expansionChildren.Clear();
        _expansionAncestors?.Clear();
        var end = StagedCount;
        for (var i = start; i < end; i++)
        {
            ref readonly var node = ref _order[i].Staged;
            if ((node.Role == UiAccessibilityRole.Button || node.InheritsExpansionAction) && node.Enabled && node.CanReceiveFocus
                && node.Expansion is null && node.DismissLabel is null
                && BelongsToExpansionOwner(node.ParentId, ownerId))
                _expansionChildren.Add(node.Id);
        }
        return CollectionsMarshal.AsSpan(_expansionChildren);
    }

    private bool BelongsToExpansionOwner(string parentId, string ownerId)
    {
        if (parentId == ownerId)
            return true;

        var ancestors = _expansionAncestors ??= new(StringComparer.Ordinal);
        var ancestorId = parentId;
        bool belongs;
        // Some containers publish themselves after their children. Memoize ancestry independent of publication order.
        for (var depth = 0; ; depth++)
        {
            if (ancestorId == ownerId)
            {
                belongs = true;
                break;
            }
            if (ancestors.TryGetValue(ancestorId, out belongs))
                break;
            if (!TryGetStaged(ancestorId, out var ancestor) || ancestor.Expansion is not null || ancestor.DismissLabel is not null
                || ancestor.Role is UiAccessibilityRole.Dialog or UiAccessibilityRole.AlertDialog
                    or UiAccessibilityRole.Menu or UiAccessibilityRole.Tooltip)
                break;
            if (depth == _entries.Count)
                throw new InvalidOperationException("Accessibility parent chains must be acyclic.");
            ancestorId = ancestor.ParentId;
        }
        while (parentId != ancestorId)
        {
            ancestors.Add(parentId, belongs);
            parentId = _entries[parentId].Staged.ParentId;
        }
        return belongs;
    }

    internal void SetSurfaceActions(string id, UiAccessibilitySurfaceActions actions, string? hint = null)
    {
        if (_entries.TryGetValue(id, out var entry) && entry.Seen == _generation)
            entry.Staged = entry.Staged with
            {
                Expansion = actions.Expansion,
                CanExpand = actions.CanExpand,
                CanCollapse = actions.CanCollapse,
                DismissLabel = actions.DismissLabel,
                Hint = hint ?? entry.Staged.Hint
            };
    }
}

public sealed partial class UiImmediateContext
{
    internal int StagedAccessibilityCount => _accessibility?.StagedCount ?? 0;

    internal bool? ApplyAccessibilityExpansion(string id, UiRect bounds, bool expanded,
        string? expandHint = null, string? collapseHint = null)
    {
        if (_accessibility is not { } tree)
            return null;
        var resolved = ResolveId(id);
        var actions = ExpansionActions(expanded);
        var request = TakeSurfaceAction(resolved, IntersectRect(CurrentClipRect, bounds),
            _popupTierDepth >= _blockingKeyboardTier, actions);
        if (request is null)
        {
            tree.SetSurfaceActions(resolved, actions, expanded ? collapseHint : expandHint);
            return null;
        }
        var open = request.Action == UiAccessibilityAction.Expand;
        tree.SetSurfaceActions(resolved, ExpansionActions(open), open ? collapseHint : expandHint);
        request.Result = UiAccessibilityResult.Success;
        return open;
    }

    /// <summary>Shares a group's expansion action with eligible visible children in a slot.</summary>
    internal bool? ApplyAccessibilityChildExpansion(string groupId, int start, bool expanded)
    {
        if (_accessibility is not { } tree)
            return null;
        var parent = ResolveId(groupId);
        var children = tree.FindExpansionChildren(parent, start);
        var open = expanded;
        foreach (var id in children)
        {
            // The child's activation is independent of the expansion action provided by its parent.
            var request = tree.Take(id, UiAccessibilityAction.Expand)
                ?? tree.Take(id, UiAccessibilityAction.Collapse);
            if (request is null)
                continue;
            if (!ExpansionActions(open).Supports(request.Action))
            {
                request.Result = UiAccessibilityResult.InvalidOperation;
                continue;
            }
            open = request.Action == UiAccessibilityAction.Expand;
            request.Result = UiAccessibilityResult.Success;
        }
        var actions = ExpansionActions(open);
        foreach (var id in children)
            tree.SetSurfaceActions(id, actions);
        if (open == expanded)
            return null;
        tree.SetSurfaceActions(parent, actions);
        return open;
    }

    private static UiAccessibilitySurfaceActions ExpansionActions(bool open) => new(
        open ? UiAccessibilityExpansionState.Expanded : UiAccessibilityExpansionState.Collapsed,
        CanExpand: !open, CanCollapse: open, DismissLabel: null);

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
