using System.Runtime.InteropServices;
using Duxel.Core;
using static Duxel.MacOS.App.MacNative;

namespace Duxel.MacOS.App;

internal sealed unsafe partial class MacPlatformBackend
{
    private static readonly UiKeyRepeatSettings Repeat = new(.5, .033) { Source = UiKeyRepeatSource.Platform };
    private UiVector2 _pointer = new(-1,-1);
    private bool _left, _right, _middle;
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int RelativeEnabled();
    private readonly RelativeEnabled? _relativeEnabled;
    private readonly UiRelativePointer? _relative;
    private KeyModifiers _modifiers;
    private readonly object _imeLock = new();
    private UiRect _caret;
    private UiImeComposition _composition;
    private string? _owner;
    private bool _discard, _moveCaret;
    public InputSnapshot Snapshot { get; private set; }

    // Window.m sends a scrollWheel: location immediately before its deltas.
    // They describe one NSEvent. Emitting a synthetic hover between every
    // two deltas prevents the scroll owner from batching a trackpad gesture.
    private static bool IsWheelLocation(ReadOnlySpan<Event> events, int index) =>
        events[index].Kind == 0 && index + 1 < events.Length && events[index + 1].Kind == 3;

    private void ReadInput(ReadOnlySpan<Event> events, bool inactive)
    {
        int count = events.Length;
        for (int i = 0; i + 1 < events.Length; i++)
            if (IsWheelLocation(events, i)) count--;
        UiInputState[] steps = count == 0 ? [] : new UiInputState[count];
        int written = 0;
        for (int i = 0; i < events.Length; i++)
        {
            ref readonly var e = ref events[i];
            bool left = _left, right = _right, middle = _middle;
            UiKeyEvent[] keys = [];
            UiCharEvent[] chars = [];
            if (e.Kind is not (6 or 7)) _modifiers = (KeyModifiers)e.Modifiers;
            switch (e.Kind)
            {
                case 0: case 1: case 2:
                    if (_relative?.Captured != true) _pointer = new(e.X, e.Y);
                    if (IsWheelLocation(events, i)) continue;
                    if (e.Kind == 0) break;
                    if (e.Code == 0) _left = e.Kind == 1;
                    if (e.Code == 1)
                    {
                        _right = e.Kind == 1;
                        if (!_right && _relative?.Captured == true) _relative.End(cancelled: false);
                    }
                    if (e.Code == 2) _middle = e.Kind == 1;
                    if (e.Code is 3 or 4)
                        keys = [new(e.Code == 3 ? UiKey.BrowserBack : UiKey.BrowserForward, e.Kind == 1, _modifiers)];
                    break;
                case 4: case 5:
                    var key = FromKeyCode(e.Code);
                    if (key != UiKey.None) keys = [new(key, e.Kind == 4, _modifiers) { IsRepeat = e.Repeat != 0 }];
                    break;
                case 6:
                    chars = [new((uint)e.Code)];
                    break;
                case 7:
                    nint p = dx_preedit(_window, out int caret);
                    lock (_imeLock) _composition = p == 0 ? default : new(Marshal.PtrToStringUTF8(p), caret);
                    break;
                case 9:
                    _left = _middle = _right = false;
                    if (_relative?.Captured == true) _relative.End(cancelled: true);
                    break;
                case 10: // The foreground window acquired this right drag.
                    _pointer = new(e.X, e.Y);
                    _right = true;
                    _relative!.Begin();
                    break;
                case 11:
                    _relative!.Move(e.X, e.Y);
                    break;
                case 12:
                    _right = false;
                    _relative!.End(cancelled: true);
                    break;
            }
            steps[written++] = new(_pointer, _left, _right, !left && _left, left && !_left, !right && _right, right && !_right,
                e.Kind == 3 ? e.Y : 0, e.Kind == 3 ? e.X : 0, keys, chars, Repeat, _modifiers)
            {
                CoordinateScale = _scale, MiddleMouseDown = _middle, MiddleMousePressed = !middle && _middle,
                MiddleMouseReleased = middle && !_middle
            };
        }
        lock (_imeLock)
        {
            if (_discard) { dx_discard(_window); _discard = false; _composition = default; }
            if (_moveCaret) { dx_caret(_window, _caret.X, _caret.Y, _caret.Width, _caret.Height); _moveCaret = false; }
        }
        Snapshot = new(_pointer, _left, _right, _middle, false, false, false, false, false, false,
            0, 0, [], [], Repeat, _modifiers) { OrderedInputs = steps, IsWindowInactive = inactive };
    }

    public bool SuppliesCommittedText => false;
    public string? ConsumeCommittedText(string inputId) => null;
    public string? ConsumeRecentCommittedText() => null;
    public UiImeComposition GetComposition() { lock (_imeLock) return _composition; }
    public string? GetCompositionText() => GetComposition().Text;
    public void SetCaretRect(UiRect caretRect, UiRect inputRect, float fontPixelHeight, float fontPixelWidth)
    {
        lock (_imeLock)
        {
            if (_caret == caretRect) return;
            _caret = caretRect;
            _moveCaret = true;
        }
        WakeEvents();
    }
    public void SetCompositionOwner(string? inputId)
    {
        lock (_imeLock)
        {
            if (_owner == inputId) return;
            _owner = inputId;
            if (_composition.Text is null) return;
            _discard = true;
            _composition = default;
        }
        WakeEvents();
    }
    public void ReleaseInput(string inputId)
    {
        lock (_imeLock) if (_owner == inputId) SetCompositionOwner(null);
    }

    // Hardware key codes preserve commands under the Korean and other IMEs.
    private static UiKey FromKeyCode(int code) => code switch
    {
        0 => UiKey.A, 1 => UiKey.S, 2 => UiKey.D, 3 => UiKey.F, 4 => UiKey.H, 5 => UiKey.G,
        6 => UiKey.Z, 7 => UiKey.X, 8 => UiKey.C, 9 => UiKey.V, 11 => UiKey.B, 12 => UiKey.Q,
        13 => UiKey.W, 14 => UiKey.E, 15 => UiKey.R, 16 => UiKey.Y, 17 => UiKey.T, 31 => UiKey.O,
        32 => UiKey.U, 34 => UiKey.I, 35 => UiKey.P, 37 => UiKey.L, 38 => UiKey.J, 40 => UiKey.K,
        45 => UiKey.N, 46 => UiKey.M, 47 => UiKey.Period,
        36 or 76 => UiKey.Enter, 48 => UiKey.Tab, 49 => UiKey.Space, 51 => UiKey.Backspace, 53 => UiKey.Escape,
        115 => UiKey.Home, 116 => UiKey.PageUp, 117 => UiKey.Delete, 119 => UiKey.End, 121 => UiKey.PageDown,
        123 => UiKey.LeftArrow, 124 => UiKey.RightArrow, 125 => UiKey.DownArrow, 126 => UiKey.UpArrow,
        122 => UiKey.F1, 120 => UiKey.F2, 99 => UiKey.F3, 118 => UiKey.F4, 96 => UiKey.F5, 97 => UiKey.F6,
        98 => UiKey.F7, 100 => UiKey.F8, 101 => UiKey.F9, 109 => UiKey.F10, 103 => UiKey.F11, 111 => UiKey.F12,
        _ => UiKey.None
    };
}
