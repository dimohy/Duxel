namespace Duxel.Core;

internal readonly record struct UiAccessibilityItemScrollLabels(string Previous, string Next);

internal readonly record struct UiAccessibilityItemScroll(UiAccessibilityItemScrollLabels Labels, bool CanGoBack, bool CanGoForward);

public sealed partial class UiAccessibilityTree
{
    internal void SetItemScroll(string id, UiAccessibilityItemScroll navigation)
    {
        if (_entries.TryGetValue(id, out var entry) && entry.Seen == _generation)
            entry.Staged = entry.Staged with { ItemScroll = navigation };
    }

    internal void AttachItemScrollHeading(string id, string viewportId)
    {
        if (TryGetStaged(viewportId, out var viewport) && viewport.ItemScroll is { } navigation
            && _entries.TryGetValue(id, out var entry) && entry.Seen == _generation)
        {
            entry.Staged = entry.Staged with
            {
                Scroll = viewport.Scroll,
                ItemScroll = navigation,
                ItemScrollViewport = viewportId
            };
        }
    }
}
