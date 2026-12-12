namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private bool PointerTargetsNonFocusablePopup()
    {
        var tier = GetHoveredPopupTier();
        if (_activeMenu is { Open: true } menu && FindPointerOnlyMenu(menu, tier, _mousePosition))
            return true;
        if (_overlays is { } overlays)
            foreach (var overlay in overlays)
                if (overlay is { Open: true, PointerOnly: true } && overlay.Tier == tier &&
                    overlay.ContainsScreenPoint(_mousePosition))
                    return true;
        return false;
    }

    private static bool FindPointerOnlyMenu(UiMenuInputState? menu, int tier, UiVector2 position)
        => menu is { Open: true } &&
            (menu.PointerOnly && menu.BlockingTier == tier && Contains(menu.BlockingRect, position)
                || FindPointerOnlyMenu(menu.Child, tier, position) || FindPointerOnlyMenu(menu.EmbeddedChild, tier, position));

    private int ScreenReaderModalMenuTier(UiVector2 screenPoint)
    {
        if (!HostScreenReaderEnabled || _activeMenu is null ||
            !Contains(new UiRect(0, 0, _displaySize.X, _displaySize.Y), screenPoint))
            return int.MinValue;
        return FindScreenReaderModalMenuTier(_activeMenu, GetFrameCount() - 1);
    }

    private static int FindScreenReaderModalMenuTier(UiMenuInputState? menu, int frame)
    {
        if (menu is not { Open: true })
            return int.MinValue;
        var tier = menu.TouchModalWithScreenReader && menu.BlockingFrame == frame ? menu.BlockingTier : int.MinValue;
        return Math.Max(tier, Math.Max(FindScreenReaderModalMenuTier(menu.Child, frame),
            FindScreenReaderModalMenuTier(menu.EmbeddedChild, frame)));
    }

    /// <summary>Keeps a menu's pointer capture separate from the focused editor.</summary>
    private readonly struct MenuPointerInputScope : IDisposable
    {
        private readonly UiImmediateContext? _ui;
        private readonly UiMenuInputState _menu;
        private readonly UiState.PopupPointerState _pointer;
        private readonly PopupKeyboardScope _keyboard;

        internal MenuPointerInputScope(UiImmediateContext ui, UiMenuInputState menu)
        {
            _ui = ui;
            _menu = menu;
            _pointer = ui._state.ExchangePopupPointer(menu.PointerState);
            _keyboard = new(ui);
        }

        public void Dispose()
        {
            if (_ui is not { } ui)
                return;
            var state = ui._state.ExchangePopupPointer(_pointer);
            _menu.PointerState = _menu.Open ? state : default;
            _keyboard.Dispose();
        }
    }

    /// <summary>Leaves keyboard focus and composition with the owner while a pointer-only popup draws.</summary>
    internal readonly struct PopupKeyboardScope : IDisposable
    {
        private readonly UiImmediateContext? _ui;
        private readonly IReadOnlyList<UiKeyEvent> _keys;
        private readonly IReadOnlyList<UiCharEvent> _chars;
        private readonly IUiImeHandler? _ime;
        private readonly (bool Suppressed, bool AutomationSuppressed, string? Focus, bool FocusSeen, int FocusTier, int Stops, int BlockingTier) _navigation;

        internal PopupKeyboardScope(UiImmediateContext ui)
        {
            _ui = ui;
            _keys = ui._keyEvents;
            _chars = ui._charEvents;
            _ime = ui._imeHandler;
            _navigation = (ui._state.PopupKeyboardSuppressed, ui._accessibility?.PopupKeyboardSuppressed ?? false,
                ui._ownedControlFocus, ui._focusedControlSeen, ui._focusedControlTier, ui._currentTabStops.Count, ui._blockingKeyboardTier);
            ui._state.PopupKeyboardSuppressed = true;
            if (ui._accessibility is { } automation)
                automation.PopupKeyboardSuppressed = true;
            ui._keyEvents = Array.Empty<UiKeyEvent>();
            ui._charEvents = Array.Empty<UiCharEvent>();
            ui._imeHandler = null;
        }

        public void Dispose()
        {
            if (_ui is not { } ui)
                return;
            ui._keyEvents = _keys;
            ui._charEvents = _chars;
            ui._imeHandler = _ime;
            ui._state.PopupKeyboardSuppressed = _navigation.Suppressed;
            if (ui._accessibility is { } automation)
                automation.PopupKeyboardSuppressed = _navigation.AutomationSuppressed;
            (ui._ownedControlFocus, ui._focusedControlSeen, ui._focusedControlTier, ui._blockingKeyboardTier) =
                (_navigation.Focus, _navigation.FocusSeen, _navigation.FocusTier, _navigation.BlockingTier);
            if (ui._currentTabStops.Count > _navigation.Stops)
                ui._currentTabStops.RemoveRange(_navigation.Stops, ui._currentTabStops.Count - _navigation.Stops);
        }
    }
}
