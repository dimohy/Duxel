namespace Duxel.Core;

internal enum UiTextInputActivation { Pointer, Touch, TextGrowth, Down }

internal sealed class UiTextInputNavigation(Action<UiTextInputActivation> activate,
    UiBinding<string> binding, UiTextInputPositionMemory position)
{
    internal UiBinding<string> Binding => binding;
    internal UiTextInputPositionMemory Position => position;
    internal bool WasFocused;
    internal UiVector2? PressOrigin;
    internal bool TouchPress;
    internal void Activate(UiTextInputActivation activation) => activate(activation);
}

// Offsets are in the bound text. Each editor maps them through its own display transformation.
internal sealed class UiTextInputPositionMemory
{
    private WeakReference<UiBinding<string>>? _binding;
    private object? _context;
    private string? _owner;
    private string? _text;
    private int _caret;
    private UiTextSelection _selection;

    internal (int Caret, UiTextSelection Selection)? Read(object context, UiBinding<string> binding, string id, string text)
    {
        if (!ReferenceEquals(context, _context) || _binding is null ||
            !_binding.TryGetTarget(out var previous) || !ReferenceEquals(previous, binding))
            return null;
        if (!string.Equals(_text, text, StringComparison.Ordinal))
        {
            _text = null;
            return null;
        }
        return _owner != id ? (_caret, _selection) : null;
    }

    internal void Remember(object context, UiBinding<string> binding, string id, string text, int caret, UiTextSelection selection)
    {
        if (_binding is null)
            _binding = new(binding);
        else if (!_binding.TryGetTarget(out var previous) || !ReferenceEquals(previous, binding))
            _binding.SetTarget(binding);
        _context = context;
        _owner = id;
        _text = text;
        _caret = caret;
        _selection = selection;
    }
}

public sealed partial class UiImmediateContext
{
    private static bool ImeOwnsSearchKey(UiKey key, bool composing, bool committed) => key switch
    {
        UiKey.Enter or UiKey.UpArrow or UiKey.DownArrow => composing || committed,
        UiKey.Escape or UiKey.LeftArrow or UiKey.RightArrow or UiKey.Home or UiKey.End or
            UiKey.PageUp or UiKey.PageDown or UiKey.Backspace or UiKey.Delete => composing,
        _ => false
    };

    private bool HasNavigableTextFocus(string id) => IsControlEnabled && IsHostWindowActive &&
        _popupTierDepth >= _blockingKeyboardTier && _state.FocusedId == id;

    internal void RestoreTextInputPosition(UiTextInputNavigation? navigation, string id, string? text)
    {
        if (navigation is null ||
            navigation.Position.Read(_controlActivationToken, navigation.Binding, id, text ?? string.Empty) is not { } saved ||
            _leftMousePressed || !HasNavigableTextFocus(id))
            return;
        _state.SetCursor(id, saved.Caret);
        _state.SetSelection(id, saved.Selection);
    }

    internal void RememberTextInputPosition(UiTextInputNavigation? navigation, string id, string text)
    {
        if (navigation is not null && HasNavigableTextFocus(id))
            navigation.Position.Remember(_controlActivationToken, navigation.Binding, id, text,
                _state.GetCursor(id, text.Length), _state.GetSelection(id));
    }

    internal readonly struct TextInputDownScope(UiImmediateContext ui, IReadOnlyList<UiKeyEvent> keys) : IDisposable
    {
        internal bool Taken => keys is not null;
        public void Dispose()
        {
            if (keys is not null)
                ui._keyEvents = keys;
        }
    }

    internal TextInputDownScope PreviewTextInputDown(string id, UiTextInputNavigation? navigation)
    {
        if (navigation is null || !IsControlEnabled || !IsHostWindowActive || _state.FocusedId != id ||
            _popupTierDepth < _blockingKeyboardTier || !string.IsNullOrEmpty(_imeHandler?.GetCompositionText()))
            return default;
        static bool IsDown(UiKeyEvent key) => key is { Key: UiKey.DownArrow, IsDown: true, Modifiers: KeyModifiers.None };
        var keys = _keyEvents;
        if (!keys.Any(IsDown))
            return default;
        _keyEvents = keys.Count == 1 ? [] : keys.Where(static key => !IsDown(key)).ToArray();
        return new(this, keys);
    }

    internal void ObserveTextInputNavigation(UiTextInputNavigation? navigation, string id, UiRect bounds, bool down)
    {
        if (navigation is null)
            return;
        var focused = HasNavigableTextFocus(id);
        var hadFocus = navigation.WasFocused;
        navigation.WasFocused = focused;
        if (!string.IsNullOrEmpty(_imeHandler?.GetCompositionText()))
        {
            navigation.PressOrigin = null;
            return;
        }
        var point = _leftMousePressed || navigation.PressOrigin.HasValue ? WidgetScreenPoint(_mousePosition) : default;
        if (_leftMousePressed)
        {
            var acceptedPress = focused && _state.ActiveId == id && ItemHoverable(id, bounds);
            navigation.PressOrigin = acceptedPress ? point : null;
            navigation.TouchPress = IsTouchContact;
            if (acceptedPress && IsTouchContact && !hadFocus)
            {
                navigation.PressOrigin = null;
                navigation.Activate(UiTextInputActivation.Touch);
                return;
            }
        }
        if (navigation.PressOrigin is { } origin &&
            (!focused || MathF.Abs(point.X - origin.X) > 8 || MathF.Abs(point.Y - origin.Y) > 8))
            navigation.PressOrigin = null;
        if (_leftMouseReleased)
        {
            var click = navigation.PressOrigin.HasValue && ItemHoverable(id, bounds);
            navigation.PressOrigin = null;
            if (click)
                navigation.Activate(navigation.TouchPress ? UiTextInputActivation.Touch : UiTextInputActivation.Pointer);
        }
        else if (!_leftMouseDown)
            navigation.PressOrigin = null;
        if (focused && down)
            navigation.Activate(UiTextInputActivation.Down);
    }

    internal int CurrentControlTabStopCount => _currentTabStops.Count;

    internal void FocusFirstControlSince(int start)
    {
        for (var i = start; i < _currentTabStops.Count; i++)
        {
            var target = _currentTabStops[i];
            if (target.PopupTier != _popupTierDepth)
                continue;
            FocusGroupControl(target.Id, keyboard: true);
            ObserveControlFocus(target.Id);
            return;
        }
    }
}
