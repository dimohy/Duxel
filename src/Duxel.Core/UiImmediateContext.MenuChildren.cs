namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private bool IsRegisteredMenu(UiMenuInputState menu) => ReferenceEquals(_activeMenu, menu)
        || ReferenceEquals(menu.EmbeddedParent?.EmbeddedChild, menu);

    private bool HasEmbeddedPopup(UiMenuInputState menu) => menu.EmbeddedChild is { Open: true }
        || _overlays?.Exists(overlay => overlay.Open && ReferenceEquals(overlay.MenuParent, menu)) == true;

    private bool MenuChildrenContainPoint(UiMenuInputState menu, UiVector2 screenPoint)
    {
        if (MenuContainsPoint(menu.Child, screenPoint) || MenuContainsPoint(menu.EmbeddedChild, screenPoint))
            return true;
        return _overlays?.Exists(overlay => overlay.Open && ReferenceEquals(overlay.MenuParent, menu)
            && overlay.ContainsScreenPoint(screenPoint)) == true;
    }

    private bool MenuContainsPoint(UiMenuInputState? menu, UiVector2 screenPoint) => menu is { Open: true }
        && (Contains(menu.BlockingRect, screenPoint) || MenuChildrenContainPoint(menu, screenPoint));

    private static bool MenuContainsControl(UiMenuInputState? menu, string id) => menu is { Open: true }
        && (menu.Root == id || menu.ContentFocusStops?.Contains(id) == true ||
            MenuContainsControl(menu.Child, id) || MenuContainsControl(menu.EmbeddedChild, id));

    private UiMenuInputState? FindMenuInOverlay(UiMenuInputState? menu, UiOverlayInputState overlay)
    {
        if (menu is not { Open: true })
            return null;
        if (ReferenceEquals(menu.ContainingOverlay, overlay) || OverlayOwnsControl(overlay, menu.TriggerId))
            return menu;
        return FindMenuInOverlay(menu.EmbeddedChild, overlay) ?? FindMenuInOverlay(menu.Child, overlay);
    }

    private void CloseEmbeddedPopups(UiMenuInputState menu, bool dismissal)
    {
        if (menu.EmbeddedChild is { Open: true } child && !CloseMenu(child, restoreFocus: false, dismissal: dismissal))
            CloseMenu(child, restoreFocus: false, dismissal: false);
        if (_overlays is not { Count: > 0 } overlays)
            return;
        while (overlays.FindLast(overlay => ReferenceEquals(overlay.MenuParent, menu)) is { } overlay)
        {
            if (!dismissal || !RequestOverlayChange(overlay, false, restoreFocus: false))
                CancelOverlay(overlay, restoreFocus: false, releaseResources: true, notify: true);
        }
    }

    private void PruneUnseenMenuChildren(UiMenuInputState menu)
    {
        if (menu.EmbeddedChild is { Open: true } embedded)
        {
            if (embedded.SeenFrame != GetFrameCount())
                CloseMenu(embedded, restoreFocus: false, dismissal: false);
            else
                PruneUnseenMenuChildren(embedded);
        }
        if (menu.Child is { Open: true } branch)
            PruneUnseenMenuChildren(branch);
    }
}
