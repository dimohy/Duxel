namespace Duxel.Core;

internal enum UiTextInputActivation { Pointer, Touch, TextGrowth, Down }

internal sealed class UiTextInputNavigation(Action<UiTextInputActivation, string> activate,
    UiBinding<string> binding, UiTextInputPositionMemory position, Func<string?>? itemStatus = null)
{
    internal string? ItemStatus => itemStatus?.Invoke();
    internal UiBinding<string> Binding => binding;
    internal UiTextInputPositionMemory Position => position;
    internal bool WasFocused;
    internal UiVector2? PressOrigin;
    internal bool TouchPress;
    internal (object Context, string Editor, int Frame, int Length, bool Focused)? ObservedText;
    internal void Activate(UiTextInputActivation activation, string input) => activate(activation, input);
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

    internal bool OwnsFocus(object context, string? id) =>
        id is not null && ReferenceEquals(context, _context) && _owner == id;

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

    internal bool CanNavigateFromTextInput(string id) =>
        HasNavigableTextFocus(id) && string.IsNullOrEmpty(_imeHandler?.GetCompositionText());

    internal bool IsComposing(UiTextInputPositionMemory position) =>
        IsHostWindowActive && position.OwnsFocus(_controlActivationToken, _state.FocusedId) &&
        !string.IsNullOrEmpty(_imeHandler?.GetCompositionText());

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
        if (navigation is null || !CanNavigateFromTextInput(id))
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
                navigation.Activate(UiTextInputActivation.Touch, id);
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
                navigation.Activate(navigation.TouchPress ? UiTextInputActivation.Touch : UiTextInputActivation.Pointer, id);
        }
        else if (!_leftMouseDown)
            navigation.PressOrigin = null;
        if (focused && down)
            navigation.Activate(UiTextInputActivation.Down, id);
    }

    internal void ObserveTextGrowth(UiTextInputNavigation? navigation, string id, int initialLength, int length)
    {
        if (navigation is null)
            return;

        var frame = GetFrameCount();
        var previous = navigation.ObservedText;
        var focused = HasNavigableTextFocus(id);
        navigation.ObservedText = (_controlActivationToken, id, frame, length, focused);
        // A hidden or inactive editor must not treat stale text as a new edit when focus returns.
        if (focused && (length > initialLength ||
            previous is { Focused: true } last && last.Frame >= frame - 1 &&
            ReferenceEquals(last.Context, _controlActivationToken) && last.Editor == id && length > last.Length))
            navigation.Activate(UiTextInputActivation.TextGrowth, id);
    }

    private DownwardFocusSearch? _downwardFocus;

    internal readonly record struct DownwardFocusSearch(UiRect Origin, int Tier, string? Candidate = null, UiRect Bounds = default);

    internal readonly struct DownwardFocusScope(UiImmediateContext ui, DownwardFocusSearch? previous) : IDisposable
    {
        internal bool TryFocus()
        {
            if (ui?._downwardFocus is not { Candidate: { } id } search || search.Tier != ui._popupTierDepth)
                return false;
            ui.FocusGroupControl(id, keyboard: true);
            ui.ObserveControlFocus(id);
            return true;
        }

        public void Dispose()
        {
            if (ui is not null)
                ui._downwardFocus = previous;
        }
    }

    internal DownwardFocusScope BeginDownwardFocusSearch(UiRect origin)
    {
        var scope = new DownwardFocusScope(this, _downwardFocus);
        _downwardFocus = new(WidgetScreenBounds(origin), _popupTierDepth);
        return scope;
    }

    private void RegisterControlTabStop(string id, UiRect visibleBounds, bool consumesArrows = false)
    {
        _currentTabStops.Add(new(id, _popupTierDepth, consumesArrows));
        if (_downwardFocus is not { } search || search.Tier != _popupTierDepth ||
            visibleBounds is not { Width: > 0, Height: > 0 })
            return;
        var bounds = WidgetScreenBounds(visibleBounds);
        var origin = search.Origin;
        var originBottom = origin.Y + origin.Height;
        if (bounds.Y <= origin.Y || bounds.Y + bounds.Height <= originBottom)
            return;

        // Vertical focus gives an aligned candidate priority unless the other is entirely closer.
        bool Aligned(UiRect rect) => rect.X < origin.X + origin.Width && rect.X + rect.Width > origin.X;
        bool WinsAlignment(UiRect a, UiRect b) => Aligned(a) && !Aligned(b) &&
            (b.Y < originBottom || MathF.Max(0, a.Y - originBottom) < MathF.Max(1, b.Y + b.Height - originBottom));
        double Distance(UiRect rect)
        {
            var vertical = Math.Max(0, (double)rect.Y - originBottom);
            var horizontal = (double)rect.X + rect.Width * .5 - origin.X - origin.Width * .5;
            return 13 * vertical * vertical + horizontal * horizontal;
        }

        var best = search.Bounds;
        if (search.Candidate is null || WinsAlignment(bounds, best) ||
            !WinsAlignment(best, bounds) && Distance(bounds) < Distance(best))
            _downwardFocus = search with { Candidate = id, Bounds = bounds };
    }
}
