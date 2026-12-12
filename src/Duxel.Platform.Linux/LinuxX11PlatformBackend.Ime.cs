using System.Runtime.InteropServices;
using System.Text;
using Duxel.Core;

namespace Duxel.Platform.Linux;

public sealed unsafe partial class LinuxX11PlatformBackend : IUiImeHandler
{
    private const nuint PreeditCallbacks = 0x0002;
    private const nuint PreeditNothing = 0x0008;
    private const nuint PreeditNone = 0x0010;
    private const nuint StatusNothing = 0x0400;
    private const nuint StatusNone = 0x0800;
    private readonly object _textInputLock = new();
    private GCHandle _preeditCallbackHandle;
    private string? _textInputOwner;
    private string? _preeditOwner;
    private string _preedit = string.Empty;
    private int _preeditCaret;
    private int _preeditChanged;
    private int _resetTextInput;

    public IUiImeHandler ImeHandler => this;

    // XIM publishes committed input through Xutf8LookupString on the event thread.
    bool IUiImeHandler.SuppliesCommittedText => false;
    void IUiImeHandler.SetCaretRect(UiRect caretRect, UiRect inputRect, float fontPixelHeight, float fontPixelWidth)
    {
        if (_ibus is null)
            return;
        lock (_textInputLock)
        {
            if (_textInputOwner is null || _ibusCaret == caretRect)
                return;
            _ibusCaret = caretRect;
        }
        WakeEvents();
    }
    string? IUiImeHandler.GetCompositionText()
    {
        lock (_textInputLock)
            return _preedit.Length == 0 ? null : _preedit;
    }
    UiImeComposition IUiImeHandler.GetComposition()
    {
        lock (_textInputLock)
        {
            if (_preedit.Length == 0)
                return default;
            var index = Utf16Index(_preedit, _preeditCaret);
            return new(_preedit, index >= 0 ? index : null);
        }
    }
    string? IUiImeHandler.ConsumeCommittedText(string inputId) => null;
    string? IUiImeHandler.ConsumeRecentCommittedText() => null;
    void IUiImeHandler.SetCompositionOwner(string? inputId) => SetTextInputOwner(inputId, default);
    void IUiImeHandler.SetCompositionOwner(string? inputId, UiTextKeyboardType keyboardType, UiTextImeAction action)
        => SetTextInputOwner(inputId, new(keyboardType, action));
    void IUiImeHandler.SetCompositionOwner(string? inputId, UiTextInputHints hints) => SetTextInputOwner(inputId, hints);

    private void SetTextInputOwner(string? inputId, UiTextInputHints hints)
    {
        bool wake;
        lock (_textInputLock)
        {
            if (_ibus is null)
                hints = default;
            if (_textInputOwner == inputId)
            {
                if (_ibusHints == hints)
                    return;
                wake = true;
            }
            else
            {
                _textInputOwner = inputId;
                _ibusCaret = null;
                wake = ResetPreeditOwner() || _ibus is not null;
            }
            _ibusHints = hints;
        }
        if (wake)
            WakeEvents();
    }

    void IUiImeHandler.ReleaseInput(string inputId)
    {
        bool reset;
        lock (_textInputLock)
        {
            if (_textInputOwner != inputId)
                return;
            _textInputOwner = null;
            _ibusCaret = null;
            _ibusHints = default;
            reset = ResetPreeditOwner() || _ibus is not null;
        }
        if (reset)
            WakeEvents();
    }

    void IUiImeHandler.EndInputSession(string inputId)
    {
        lock (_textInputLock)
        {
            if (_textInputOwner is not null && _textInputOwner != inputId)
                return;
            _textInputOwner = null;
            _ibusCaret = null;
            _ibusHints = default;
            ClearPreedit();
        }
        Volatile.Write(ref _resetTextInput, 1);
        WakeEvents();
    }

    void IUiImeHandler.DiscardComposition(string inputId)
    {
        bool reset;
        lock (_textInputLock)
            reset = _preeditOwner == inputId && ResetPreeditOwner();
        if (reset)
            WakeEvents();
    }

    private void CancelPreedit()
    {
        bool reset;
        lock (_textInputLock)
            reset = ResetPreeditOwner();
        if (reset)
            WakeEvents();
    }

    private bool ResetPreeditOwner()
    {
        if (_preeditOwner is null)
            return false;
        ClearPreedit();
        Volatile.Write(ref _resetTextInput, 1);
        return true;
    }

    // Called with the text input lock held, including from Xlib callbacks.
    private void ClearPreedit()
    {
        _preeditOwner = null;
        _preeditCaret = 0;
        if (_preedit.Length == 0)
            return;
        _preedit = string.Empty;
        Interlocked.Exchange(ref _preeditChanged, 1);
    }

    private void InitializeTextInput()
    {
        _ibus = LinuxIbusInput.TryCreate(UpdateIbusPreedit, CommitIbusText, HandleIbusForwardedKey);
        if (_ibus is not null)
            return;
        _inputMethod = X11Native.XOpenIM(_display, 0, 0, 0);
        if (_inputMethod == 0)
            throw new InvalidOperationException("XOpenIM failed for the configured input locale.");
        fixed (byte* query = "queryInputStyle\0"u8)
        {
            var error = X11Native.XGetIMValues(_inputMethod, query, out var value, 0);
            try
            {
                if (error != null || value == 0)
                    throw new InvalidOperationException("XIM did not report its supported input styles.");
                var styles = (InputStyles*)value;
                var supported = new ReadOnlySpan<nuint>(styles->Styles, styles->Count);
                ReadOnlySpan<nuint> preferred = [PreeditCallbacks | StatusNothing, PreeditCallbacks | StatusNone,
                    PreeditNothing | StatusNothing, PreeditNothing | StatusNone, PreeditNone | StatusNone];
                foreach (var style in preferred)
                {
                    if (!supported.Contains(style))
                        continue;
                    _inputContext = CreateInputContext(style);
                    if (_inputContext != 0)
                        return;
                }
            }
            finally
            {
                if (error == null && value != 0)
                    X11Native.XFree(value);
            }
        }
        throw new InvalidOperationException("XCreateIC failed for the supported XIM input styles.");
    }

    private nint CreateInputContext(nuint inputStyle)
    {
        fixed (byte* style = "inputStyle\0"u8, client = "clientWindow\0"u8, focus = "focusWindow\0"u8)
        {
            if ((inputStyle & PreeditCallbacks) == 0)
                return X11Native.XCreateIC(_inputMethod, style, inputStyle, client, _window, focus, _window, 0);

            if (!_preeditCallbackHandle.IsAllocated)
                _preeditCallbackHandle = GCHandle.Alloc(this, GCHandleType.Weak);
            var state = GCHandle.ToIntPtr(_preeditCallbackHandle);
            var start = new PreeditCallback(state, (nint)(delegate* unmanaged<nint, nint, void*, int>)&PreeditStart);
            var done = new PreeditCallback(state, (nint)(delegate* unmanaged<nint, nint, void*, void>)&PreeditDone);
            var draw = new PreeditCallback(state, (nint)(delegate* unmanaged<nint, nint, PreeditDrawData*, void>)&PreeditDraw);
            var caret = new PreeditCallback(state, (nint)(delegate* unmanaged<nint, nint, PreeditCaretData*, void>)&PreeditCaret);
            fixed (byte* startName = "preeditStartCallback\0"u8, doneName = "preeditDoneCallback\0"u8,
                drawName = "preeditDrawCallback\0"u8, caretName = "preeditCaretCallback\0"u8, attributes = "preeditAttributes\0"u8)
            {
                var list = X11Native.XVaCreateNestedList(0, startName, (nint)(&start), doneName, (nint)(&done),
                    drawName, (nint)(&draw), caretName, (nint)(&caret), 0);
                if (list == 0)
                    return 0;
                try
                {
                    return X11Native.XCreatePreeditIC(_inputMethod, style, inputStyle, client, _window, focus, _window, attributes, list, 0);
                }
                finally { X11Native.XFree(list); }
            }
        }
    }

    [UnmanagedCallersOnly]
    private static int PreeditStart(nint _, nint state, void* data)
    {
        if (GCHandle.FromIntPtr(state).Target is not LinuxX11PlatformBackend backend)
            return 0;
        lock (backend._textInputLock)
        {
            backend.ClearPreedit();
            backend._preeditOwner = backend._resetTextInput == 0 ? backend._textInputOwner : null;
            return backend._preeditOwner is null ? 0 : -1;
        }
    }

    [UnmanagedCallersOnly]
    private static void PreeditDone(nint _, nint state, void* data)
    {
        if (GCHandle.FromIntPtr(state).Target is LinuxX11PlatformBackend backend)
            lock (backend._textInputLock)
                backend.ClearPreedit();
    }

    [UnmanagedCallersOnly]
    private static void PreeditDraw(nint _, nint state, PreeditDrawData* data)
    {
        if (data == null || GCHandle.FromIntPtr(state).Target is not LinuxX11PlatformBackend backend)
            return;
        lock (backend._textInputLock)
        {
            if (backend._preeditOwner is null || backend._preeditOwner != backend._textInputOwner)
                return;
            var text = backend._preedit;
            var first = Utf16Index(text, data->First);
            var last = data->Count is >= 0 and <= ushort.MaxValue && data->First is >= 0 and <= ushort.MaxValue
                ? Utf16Index(text, data->First + data->Count) : -1;
            if (first < 0 || last < first)
                return;
            if (data->Text == null)
                text = string.Concat(text.AsSpan(0, first), text.AsSpan(last));
            else if (data->Text->String != 0)
            {
                var replacement = DecodePreedit(data->Text);
                if (replacement is null)
                    return;
                text = string.Concat(text.AsSpan(0, first), replacement, text.AsSpan(last));
            }
            if (text == backend._preedit && backend._preeditCaret == data->Caret)
                return;
            backend._preeditCaret = data->Caret;
            backend._preedit = text;
            Interlocked.Exchange(ref backend._preeditChanged, 1);
        }
    }

    [UnmanagedCallersOnly]
    private static void PreeditCaret(nint _, nint state, PreeditCaretData* data)
    {
        if (data == null || GCHandle.FromIntPtr(state).Target is not LinuxX11PlatformBackend backend)
            return;
        lock (backend._textInputLock)
        {
            if (backend._preeditOwner is null || backend._preeditOwner != backend._textInputOwner)
                return;
            var length = 0;
            foreach (var rune in backend._preedit.EnumerateRunes())
                length++;
            var position = data->Direction switch
            {
                0 => backend._preeditCaret + 1, // XIMForwardChar
                1 => backend._preeditCaret - 1, // XIMBackwardChar
                8 => 0,                         // XIMLineStart
                9 => length,                    // XIMLineEnd
                10 => data->Position,           // XIMAbsolutePosition
                _ => backend._preeditCaret
            };
            data->Position = Math.Clamp(position, 0, length);
            if (data->Position == backend._preeditCaret)
                return;
            backend._preeditCaret = data->Position;
            Interlocked.Exchange(ref backend._preeditChanged, 1);
        }
    }

    private static int Utf16Index(string text, int character)
    {
        if (character < 0)
            return -1;
        var i = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (character == 0)
                return i;
            character--;
            i += rune.Utf16SequenceLength;
        }
        return character == 0 ? i : -1;
    }

    private static string? DecodePreedit(InputText* text)
    {
        if (text->Wide != 0)
            return DecodeWide(new((uint*)text->String, text->Length));
        var buffer = new uint[text->Length + 1];
        fixed (uint* wide = buffer)
        {
            var count = X11Native.mbstowcs(wide, (byte*)text->String, (nuint)buffer.Length);
            return count == nuint.MaxValue || count == (nuint)buffer.Length ? null : DecodeWide(buffer.AsSpan(0, (int)count));
        }
    }

    private static string? DecodeWide(ReadOnlySpan<uint> text)
    {
        var result = new StringBuilder(text.Length);
        Span<char> buffer = stackalloc char[2];
        foreach (var codePoint in text)
        {
            if (!Rune.TryCreate(unchecked((int)codePoint), out var rune))
                return null;
            result.Append(buffer[..rune.EncodeToUtf16(buffer)]);
        }
        return result.ToString();
    }

    private void ResetEndingTextInput()
    {
        if (Interlocked.Exchange(ref _resetTextInput, 0) == 0 || _inputContext == 0)
            return;
        var preedit = X11Native.XmbResetIC(_inputContext);
        if (preedit != 0)
            X11Native.XFree(preedit);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct InputStyles { internal ushort Count; internal nuint* Styles; }
    [StructLayout(LayoutKind.Sequential)]
    private struct PreeditCallback(nint state, nint callback) { internal nint State = state, Callback = callback; }
    [StructLayout(LayoutKind.Sequential)]
    private struct InputText { internal ushort Length; internal nint Feedback; internal int Wide; internal nint String; }
    [StructLayout(LayoutKind.Sequential)]
    private struct PreeditDrawData { internal int Caret, First, Count; internal InputText* Text; }
    [StructLayout(LayoutKind.Sequential)]
    private struct PreeditCaretData { internal int Position, Direction, Style; }
}
