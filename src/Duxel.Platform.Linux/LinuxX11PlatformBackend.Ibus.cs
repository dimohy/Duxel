using System.Runtime.InteropServices;
using System.Text;
using Duxel.Core;

namespace Duxel.Platform.Linux;

public sealed unsafe partial class LinuxX11PlatformBackend
{
    private LinuxIbusInput? _ibus;
    private UiTextInputHints _ibusHints;
    private UiRect? _ibusCaret;
    private (int X, int Y, int Width, int Height)? _appliedIbusCaret;
    private readonly Dictionary<uint, bool> _ibusHandledPresses = [];

    private void UpdateIbusEditor()
    {
        if (_ibus is not { } ibus)
            return;
        if (!ibus.Connected)
        {
            if (ibus.Owner is not null)
            {
                ibus.SetEditor(null, default);
                CancelPreedit();
            }
            return;
        }
        if (Interlocked.Exchange(ref _resetTextInput, 0) != 0)
            ibus.SetEditor(null, default);
        string? owner;
        UiTextInputHints hints;
        UiRect? caret;
        lock (_textInputLock)
            (owner, hints, caret) = (_textInputOwner, _ibusHints, _ibusCaret);
        if (_input.IsWindowInactive)
            owner = null;
        var previous = ibus.Owner;
        ibus.SetEditor(owner, hints);
        if (previous != ibus.Owner)
            _appliedIbusCaret = null;
        if (ibus.Owner is null || caret is not { } rect)
            return;
        var window = Volatile.Read(ref _windowGeometry);
        var scale = window.ContentScale;
        var position = (window.X + (int)MathF.Round(rect.X * scale), window.Y + (int)MathF.Round(rect.Y * scale),
            Math.Max(1, (int)MathF.Round(rect.Width * scale)), Math.Max(1, (int)MathF.Round(rect.Height * scale)));
        if (_appliedIbusCaret == position)
            return;
        ibus.SetCursor(position.Item1, position.Item2, position.Item3, position.Item4);
        _appliedIbusCaret = position;
    }

    private bool PumpIbus()
    {
        if (_ibus is not { } ibus)
            return false;
        var start = _input.BeginEvent();
        ibus.Pump();
        _input.EndEvent(start, ContentScale);
        return start.KeyCount != _input.Keys.Count || start.CharacterCount != _input.Characters.Count;
    }

    private void UpdateIbusPreedit(string text, int cursor)
    {
        lock (_textInputLock)
        {
            if (_input.IsWindowInactive || _resetTextInput != 0 || _textInputOwner is null || _ibus!.Owner != _textInputOwner)
                return;
            if (_preedit == text && _preeditCaret == cursor)
                return;
            _preeditOwner = text.Length == 0 ? null : _textInputOwner;
            _preedit = text;
            _preeditCaret = cursor;
            Interlocked.Exchange(ref _preeditChanged, 1);
        }
    }

    private void CommitIbusText(string text)
    {
        lock (_textInputLock)
        {
            if (_input.IsWindowInactive || _resetTextInput != 0 || _textInputOwner is null || _ibus!.Owner != _textInputOwner)
                return;
            ClearPreedit();
            foreach (var rune in text.EnumerateRunes())
                if (!Rune.IsControl(rune))
                    _input.Characters.Add(new((uint)rune.Value));
        }
    }

    private void ProcessIbusKey(ref X11Native.InputEvent value, bool down)
    {
        var keycode = (byte)value.Detail;
        var symbol = XkbLookupKeySym(_display, keycode, value.State, out _, out var resolved) != 0
            ? (uint)resolved : (uint)X11Native.XLookupKeysym(ref value, 0);
        var handled = _ibus!.HandleKey(symbol, keycode >= 8 ? (uint)(keycode - 8) : keycode, value.State, down);
        if (down)
        {
            _ibusHandledPresses.TryAdd(keycode, handled);
            if (handled || _ibusHandledPresses[keycode])
                return;
        }
        else if (_ibusHandledPresses.Remove(keycode, out var consumedPress) ? consumedPress : handled)
            return;
        AddIbusKey(symbol, down, value.State, keycode);
    }

    private void HandleIbusForwardedKey(uint symbol, uint keyCode, bool down, uint state)
    {
        if (symbol == Xf86Search && keyCode == 0)
        {
            lock (_textInputLock)
            {
                if (down && InputState.ModifiersFrom(state) == KeyModifiers.None &&
                    !_input.IsWindowInactive && _resetTextInput == 0 &&
                    _textInputOwner is not null && _ibus?.Owner == _textInputOwner)
                    AddImeSearchAction();
            }
            return;
        }

        AddIbusKey(symbol, down, state, keyCode == 0 ? 0 : keyCode + 8);
    }

    private void AddIbusKey(uint symbol, bool down, uint state, uint keycode)
    {
        _input.Key(symbol, down, state, keycode);
        if (!down || (_input.Modifiers & (KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Super)) != 0)
            return;
        var codePoint = LinuxIbusInput.xkb_keysym_to_utf32(symbol);
        if (codePoint != 0 && Rune.TryCreate((int)codePoint, out var rune) && !Rune.IsControl(rune))
            _input.Characters.Add(new(codePoint));
    }

    [LibraryImport("libX11.so.6")]
    private static partial int XkbLookupKeySym(nint display, byte keycode, uint state, out uint consumed, out nuint symbol);
}
