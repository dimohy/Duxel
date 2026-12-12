namespace Duxel.Core;

public sealed partial class UiAccessibilityTree
{
    private List<string>? _invocationIds;
    private List<string>? _longPressIds;
    private List<UiAccessibilityElement>? _invocations;

    internal bool TryAddLongPressAction(string id, string label)
    {
        if (!TryGetStaged(id, out var node) || node.LongPressLabel is not null)
            return false;
        _entries[id].Staged = node with { LongPressLabel = label };
        return true;
    }

    internal void MarkInvoked(string id, bool longPress = false)
    {
        if (!_building || !_entries.TryGetValue(id, out var entry) || entry.Seen != _generation ||
            !(longPress ? entry.Staged.LongPressLabel is not null : entry.Staged.SupportsInvoke))
            throw new InvalidOperationException("Invocation requires a staged action element.");
        if (AutomationEvent is null)
            return;
        var ids = longPress ? _longPressIds ??= [] : _invocationIds ??= [];
        if (!ids.Contains(id))
            ids.Add(id);
    }

    private void FlushInvocations(Action<UiAccessibilityEvent>? observer)
    {
        FlushInvocations(_invocationIds, observer, UiAccessibilityEventKind.Invoked);
        FlushInvocations(_longPressIds, observer, UiAccessibilityEventKind.LongPressed);
    }

    private void FlushInvocations(List<string>? ids, Action<UiAccessibilityEvent>? observer, UiAccessibilityEventKind kind)
    {
        if (ids is not { Count: > 0 })
            return;
        var elements = _invocations ??= [];
        if (observer is not null)
            foreach (var id in ids)
                if (_entries.TryGetValue(id, out var entry) && entry.Seen == _generation && entry.HasPublished)
                    elements.Add(entry.Published);
        ids.Clear();
        if (observer is not null)
            NotifySurfaces(observer, elements, kind);
    }

    private void ClearInvocations()
    {
        _invocationIds?.Clear();
        _longPressIds?.Clear();
        _invocations?.Clear();
    }
}
