namespace Duxel.Core;

internal sealed class UiMenuContentOwnership
{
    private readonly Dictionary<UiWidget, string> _keys = new(ReferenceEqualityComparer.Instance);
    private int _nextKey;

    internal static UiMenuContentOwnership? Update(UiWidget owner, ReadOnlySpan<UiMenuOption> items,
        UiMenuContentOwnership? previous, out List<(UiWidget Widget, string Key)>? retired)
    {
        HashSet<UiWidget>? widgets = null;
        Collect(items, ref widgets);
        return Install(owner, widgets, previous, out retired);
    }

    internal static void Adopt(UiWidget owner, ReadOnlySpan<UiMenuBarEntry> entries)
    {
        HashSet<UiWidget>? widgets = null;
        foreach (var entry in entries)
            Collect(entry.Items, ref widgets);
        Install(owner, widgets, null, out _);
    }

    private static void Collect(ReadOnlySpan<UiMenuOption> items, ref HashSet<UiWidget>? widgets)
    {
        foreach (var item in items)
        {
            Add(item.Content, ref widgets);
            if (item.Slots is { } slots)
            {
                Add(slots.Label, ref widgets);
                Add(slots.Supporting, ref widgets);
                Add(slots.Leading, ref widgets);
                Add(slots.SelectedLeading, ref widgets);
                Add(slots.Trailing, ref widgets);
            }
            if (item.SubmenuItems is { } children)
                Collect(children, ref widgets);
        }
    }

    private static void Add(UiWidget? widget, ref HashSet<UiWidget>? widgets)
    {
        if (widget is not null && !(widgets ??= new(ReferenceEqualityComparer.Instance)).Add(widget))
            throw new ArgumentException("A menu cannot render the same widget in multiple content slots.");
    }

    private static UiMenuContentOwnership? Install(UiWidget owner, HashSet<UiWidget>? widgets,
        UiMenuContentOwnership? previous, out List<(UiWidget Widget, string Key)>? retired)
    {
        retired = null;
        var next = widgets is null && previous is null ? null : new UiMenuContentOwnership { _nextKey = previous?._nextKey ?? 0 };
        if (widgets is not null)
        {
            foreach (var widget in widgets)
            {
                if (previous is not null && previous._keys.TryGetValue(widget, out var key))
                    next!._keys.Add(widget, key);
                else
                {
                    key = FormattableString.Invariant($"menu-content-{next!._nextKey++}");
                    owner.ValidateOwnedChild(key, widget);
                    next._keys.Add(widget, key);
                }
            }
        }
        if (previous is not null)
            foreach (var (widget, key) in previous._keys)
                if (widgets?.Contains(widget) != true)
                {
                    widget.ValidateRetirement();
                    (retired ??= []).Add((widget, key));
                }
        if (next is not null)
            foreach (var (widget, key) in next._keys)
                if (previous?._keys.ContainsKey(widget) != true)
                    owner.OwnChild(key, widget);
        return next;
    }

    internal static void Retire(UiWidget owner, List<(UiWidget Widget, string Key)>? retired)
    {
        if (retired is null)
            return;
        List<Exception>? errors = null;
        foreach (var (widget, key) in retired)
            try { owner.ReleaseOwnedChild(key, widget); }
            catch (Exception failure) { (errors ??= []).Add(failure); }
        if (errors is not null)
            throw new AggregateException("Could not dispose one or more retired menu widgets.", errors);
    }
}
