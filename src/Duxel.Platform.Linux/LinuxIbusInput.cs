using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Linux;

/// <summary>One X11 window's connection to the session's IBus daemon.</summary>
internal sealed unsafe partial class LinuxIbusInput : IDisposable
{
    private const string Ibus = "libibus-1.0.so.5";
    private const string ObjectPath = "/org/freedesktop/IBus";
    private const string Service = "org.freedesktop.IBus";
    private const uint ReleaseMask = 1u << 30;
    private const uint PreeditAndFocus = 1u | (1u << 3);
    private const int ReplyTimeoutMilliseconds = 300;

    private readonly Action<string, int> _preedit;
    private readonly Action<string> _commit;
    private readonly Action<uint, uint, bool, uint> _forward;
    private nint _mainContext, _connection, _inputContext;
    private GCHandle _callbackState;
    private readonly nuint[] _signalHandlers = new nuint[5];
    private string? _owner;
    private UiTextInputHints _hints;
    private string _preeditText = string.Empty;
    private int _preeditCursor;

    private LinuxIbusInput(Action<string, int> preedit, Action<string> commit, Action<uint, uint, bool, uint> forward)
        => (_preedit, _commit, _forward) = (preedit, commit, forward);

    internal static LinuxIbusInput? TryCreate(Action<string, int> preedit, Action<string> commit, Action<uint, uint, bool, uint> forward)
    {
        var modifiers = Environment.GetEnvironmentVariable("XMODIFIERS");
        if (modifiers != "@im=ibus" || !NativeLibrary.TryLoad(Ibus, out var library))
            return null;
        try
        {
            if (!NativeLibrary.TryGetExport(library, "ibus_input_context_set_content_type", out _))
                return null;
            if (!NativeLibrary.TryLoad("libxkbcommon.so.0", out var xkb))
                return null;
            NativeLibrary.Free(xkb);
            var input = new LinuxIbusInput(preedit, commit, forward);
            if (input.Connect())
                return input;
            input.Dispose();
            return null;
        }
        finally { NativeLibrary.Free(library); }
    }

    private bool Connect()
    {
        ibus_init();
        var address = Marshal.PtrToStringUTF8(ibus_get_address());
        if (string.IsNullOrEmpty(address))
            return false;
        _mainContext = GioNative.g_main_context_new();
        GioNative.g_main_context_push_thread_default(_mainContext);
        try
        {
            const uint authenticateAndUseMessageBus = 1 | 8;
            _connection = GioNative.g_dbus_connection_new_for_address_sync(address, authenticateAndUseMessageBus, 0, 0, null);
            if (_connection == 0)
                return false;
            GioNative.g_dbus_connection_set_exit_on_close(_connection, 0);
            _callbackState = GCHandle.Alloc(this);
            return true;
        }
        finally { GioNative.g_main_context_pop_thread_default(_mainContext); }
    }

    internal string? Owner => _inputContext != 0 ? _owner : null;
    internal bool Connected => _connection != 0 && GioNative.g_dbus_connection_is_closed(_connection) == 0;

    internal void SetEditor(string? owner, UiTextInputHints hints)
    {
        if (owner != _owner)
        {
            CloseEditor();
            _owner = owner;
            _hints = default;
            if (owner is null || !Connected || !CreateEditor())
                return;
            ApplyHints(hints);
            ibus_input_context_focus_in(_inputContext);
        }
        else if (_inputContext != 0 && _hints != hints)
            ApplyHints(hints);
    }

    private bool CreateEditor()
    {
        using var arguments = GVariant.Tuple(GVariant.String("Duxel"));
        var reply = GioNative.g_dbus_connection_call_sync(_connection, Service, ObjectPath, Service,
            "CreateInputContext", arguments.Handle, 0, 0, ReplyTimeoutMilliseconds, 0, null);
        if (reply == 0)
            return false;
        using var result = GVariant.Owned(reply);
        using var pathValue = result.Child(0);
        GioNative.g_main_context_push_thread_default(_mainContext);
        try { _inputContext = ibus_input_context_new(pathValue.AsString(), _connection, 0, null); }
        finally { GioNative.g_main_context_pop_thread_default(_mainContext); }
        if (_inputContext == 0)
            return false;
        g_dbus_proxy_set_default_timeout(_inputContext, ReplyTimeoutMilliseconds);
        var data = GCHandle.ToIntPtr(_callbackState);
        _signalHandlers[0] = GioNative.g_signal_connect_data(_inputContext, "commit-text", (nint)(delegate* unmanaged<nint, nint, nint, void>)&Commit, data, 0, 0);
        _signalHandlers[1] = GioNative.g_signal_connect_data(_inputContext, "update-preedit-text", (nint)(delegate* unmanaged<nint, nint, uint, int, nint, void>)&Preedit, data, 0, 0);
        _signalHandlers[2] = GioNative.g_signal_connect_data(_inputContext, "hide-preedit-text", (nint)(delegate* unmanaged<nint, nint, void>)&HidePreedit, data, 0, 0);
        _signalHandlers[3] = GioNative.g_signal_connect_data(_inputContext, "forward-key-event", (nint)(delegate* unmanaged<nint, uint, uint, uint, nint, void>)&Forward, data, 0, 0);
        _signalHandlers[4] = GioNative.g_signal_connect_data(_inputContext, "show-preedit-text", (nint)(delegate* unmanaged<nint, nint, void>)&ShowPreedit, data, 0, 0);
        ibus_input_context_set_capabilities(_inputContext, PreeditAndFocus);
        return true;
    }

    private void ApplyHints(UiTextInputHints hints)
    {
        _hints = hints;
        var purpose = hints.KeyboardType switch
        {
            UiTextKeyboardType.Number => 2u,
            UiTextKeyboardType.Decimal => 3u,
            UiTextKeyboardType.Phone => 4u,
            UiTextKeyboardType.Uri => 5u,
            UiTextKeyboardType.Email => 6u,
            UiTextKeyboardType.Password => 8u,
            UiTextKeyboardType.NumberPassword => 9u,
            _ => 0u
        };
        var flags = purpose switch
        {
            8 or 9 => (1u << 11) | (1u << 1), // Private and no spellcheck.
            2 or 3 or 4 => 0u,
            _ => Capitalization(hints.Capitalization) | (hints.AutoCorrectEnabled switch
            {
                true => (1u << 0) | (1u << 2),
                false => 1u << 1,
                null => 0u
            })
        };
        ibus_input_context_set_content_type(_inputContext, purpose, flags);
    }

    private static uint Capitalization(UiTextKeyboardCapitalization capitalization) => capitalization switch
    {
        UiTextKeyboardCapitalization.Characters => 1u << 4,
        UiTextKeyboardCapitalization.Words => 1u << 5,
        UiTextKeyboardCapitalization.Sentences => 1u << 6,
        _ => 0u
    };

    internal void SetCursor(int x, int y, int width, int height)
    {
        if (_inputContext != 0)
            ibus_input_context_set_cursor_location(_inputContext, x, y, width, height);
    }

    internal bool HandleKey(uint symbol, uint keyCode, uint modifiers, bool down)
    {
        if (_inputContext == 0 || !Connected)
            return false;
        var state = down ? modifiers : modifiers | ReleaseMask;
        var handled = ibus_input_context_process_key_event(_inputContext, symbol, keyCode, state) != 0;
        Pump();
        return handled;
    }

    internal void Pump()
    {
        while (GioNative.g_main_context_iteration(_mainContext, 0) != 0)
        {
        }
    }

    // GLib uses the same pollfd layout as X11Native on Linux.
    internal int Poll(Span<X11Native.PollDescriptor> xDescriptors, int timeout)
    {
        if (g_main_context_acquire(_mainContext) == 0)
            throw new InvalidOperationException("The IBus event context is owned by another thread.");
        int result;
        int error;
        try
        {
            result = PollAcquired(xDescriptors, timeout);
            error = Marshal.GetLastPInvokeError();
        }
        finally { g_main_context_release(_mainContext); }
        if (result < 0)
            Marshal.SetLastPInvokeError(error);
        return result;
    }

    private int PollAcquired(Span<X11Native.PollDescriptor> xDescriptors, int timeout)
    {
        g_main_context_prepare(_mainContext, out var priority);
        var count = g_main_context_query(_mainContext, priority, out var glibTimeout, null, 0);
        Span<X11Native.PollDescriptor> stack = stackalloc X11Native.PollDescriptor[8];
        var required = xDescriptors.Length + count;
        var descriptors = required <= stack.Length ? stack[..required] : new X11Native.PollDescriptor[required];
        fixed (X11Native.PollDescriptor* pointer = descriptors)
        {
            var actual = g_main_context_query(_mainContext, priority, out glibTimeout, pointer + xDescriptors.Length, count);
            // Sources can be attached from another thread. Let Pump rebuild the GLib set if it grew.
            if (actual > count)
                return 0;
            if (glibTimeout >= 0 && (timeout < 0 || timeout > glibTimeout))
                timeout = glibTimeout;
            xDescriptors.CopyTo(descriptors);
            var status = X11Native.poll(pointer, (nuint)(xDescriptors.Length + actual), timeout);
            if (status >= 0)
                _ = g_main_context_check(_mainContext, priority, pointer + xDescriptors.Length, actual);
            descriptors[..xDescriptors.Length].CopyTo(xDescriptors);
            return status;
        }
    }

    private void CloseEditor()
    {
        var context = _inputContext;
        _inputContext = 0;
        _preeditText = string.Empty;
        _preeditCursor = 0;
        if (context == 0)
            return;
        foreach (var handler in _signalHandlers)
            GioNative.g_signal_handler_disconnect(context, handler);
        ibus_input_context_focus_out(context);
        ibus_proxy_destroy(context);
        GioNative.g_object_unref(context);
    }

    public void Dispose()
    {
        CloseEditor();
        if (_connection != 0)
        {
            GioNative.g_dbus_connection_close_sync(_connection, 0, null);
            GioNative.g_object_unref(_connection);
            _connection = 0;
        }
        if (_callbackState.IsAllocated)
            _callbackState.Free();
        if (_mainContext != 0)
        {
            GioNative.g_main_context_unref(_mainContext);
            _mainContext = 0;
        }
    }

    private static LinuxIbusInput? ForCallback(nint context, nint data) =>
        GCHandle.FromIntPtr(data).Target is LinuxIbusInput input && input._inputContext == context ? input : null;

    [UnmanagedCallersOnly]
    private static void Commit(nint context, nint text, nint data)
    {
        var input = ForCallback(context, data);
        if (input is not null && Marshal.PtrToStringUTF8(ibus_text_get_text(text)) is { } value)
        {
            input._preeditText = string.Empty;
            input._preeditCursor = 0;
            input._commit(value);
        }
    }

    [UnmanagedCallersOnly]
    private static void Preedit(nint context, nint text, uint cursor, int visible, nint data)
    {
        var input = ForCallback(context, data);
        if (input is not null)
        {
            input._preeditText = Marshal.PtrToStringUTF8(ibus_text_get_text(text)) ?? string.Empty;
            input._preeditCursor = (int)cursor;
            if (visible != 0)
                input._preedit(input._preeditText, input._preeditCursor);
            else
                input._preedit(string.Empty, 0);
        }
    }

    [UnmanagedCallersOnly]
    private static void HidePreedit(nint context, nint data) =>
        ForCallback(context, data)?._preedit(string.Empty, 0);

    [UnmanagedCallersOnly]
    private static void ShowPreedit(nint context, nint data)
    {
        if (ForCallback(context, data) is { } input)
            input._preedit(input._preeditText, input._preeditCursor);
    }

    [UnmanagedCallersOnly]
    private static void Forward(nint context, uint symbol, uint keyCode, uint state, nint data) =>
        ForCallback(context, data)?._forward(symbol, keyCode, (state & ReleaseMask) == 0, state & ~ReleaseMask);

    [LibraryImport(Ibus)] private static partial void ibus_init();
    [LibraryImport(Ibus)] private static partial nint ibus_get_address();
    [LibraryImport(Ibus, StringMarshalling = StringMarshalling.Utf8)] private static partial nint ibus_input_context_new(string path, nint connection, nint cancellable, nint* error);
    [LibraryImport(Ibus)] private static partial void ibus_input_context_focus_in(nint context);
    [LibraryImport(Ibus)] private static partial void ibus_input_context_focus_out(nint context);
    [LibraryImport(Ibus)] private static partial void ibus_input_context_set_capabilities(nint context, uint capabilities);
    [LibraryImport(Ibus)] private static partial void ibus_input_context_set_content_type(nint context, uint purpose, uint hints);
    [LibraryImport(Ibus)] private static partial void ibus_input_context_set_cursor_location(nint context, int x, int y, int width, int height);
    [LibraryImport(Ibus)] private static partial int ibus_input_context_process_key_event(nint context, uint symbol, uint code, uint state);
    [LibraryImport(Ibus)] private static partial void ibus_proxy_destroy(nint proxy);
    [LibraryImport(Ibus)] private static partial nint ibus_text_get_text(nint text);
    [LibraryImport("libxkbcommon.so.0")] internal static partial uint xkb_keysym_to_utf32(uint symbol);
    [LibraryImport("libgio-2.0.so.0")] private static partial void g_dbus_proxy_set_default_timeout(nint proxy, int milliseconds);
    [LibraryImport("libglib-2.0.so.0")] private static partial int g_main_context_acquire(nint context);
    [LibraryImport("libglib-2.0.so.0")] private static partial void g_main_context_release(nint context);
    [LibraryImport("libglib-2.0.so.0")] private static partial int g_main_context_prepare(nint context, out int priority);
    [LibraryImport("libglib-2.0.so.0")] private static partial int g_main_context_query(nint context, int priority, out int timeout, X11Native.PollDescriptor* descriptors, int count);
    [LibraryImport("libglib-2.0.so.0")] private static partial int g_main_context_check(nint context, int priority, X11Native.PollDescriptor* descriptors, int count);
}
