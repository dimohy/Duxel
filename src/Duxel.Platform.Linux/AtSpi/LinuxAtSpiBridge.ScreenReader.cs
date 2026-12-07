using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static Duxel.Platform.Linux.GioNative;

namespace Duxel.Platform.Linux;

internal sealed unsafe partial class LinuxAtSpiBridge
{
    private const string AccessibilityStatus = "org.a11y.Status", ScreenReaderProperty = "ScreenReaderEnabled";
    private const string Properties = "org.freedesktop.DBus.Properties";
    private readonly Action? _screenReaderChanged;
    private bool _screenReaderEnabled;
    internal bool ScreenReaderEnabled => Volatile.Read(ref _screenReaderEnabled);

    private uint WatchScreenReader(nint session) =>
        g_dbus_connection_signal_subscribe(session, AccessibilityBus, Properties, "PropertiesChanged",
            AccessibilityBusPath, AccessibilityStatus, 0,
            (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, nint, nint, nint, nint, void>)&ScreenReaderStatusChanged,
            GCHandle.ToIntPtr(_self), 0);

    private bool QueryScreenReader(nint session)
    {
        using var request = GVariant.Tuple(GVariant.String(AccessibilityStatus), GVariant.String(ScreenReaderProperty));
        nint error = 0;
        var reply = g_dbus_connection_call_sync(session, AccessibilityBus, AccessibilityBusPath, Properties, "Get",
            request.Handle, 0, 0, Math.Min(200, _options.CallTimeoutMilliseconds), _cancellable, &error);
        if (reply == 0)
        {
            // A bus provider may omit this optional status property.
            if (error != 0)
                g_error_free(error);
            return false;
        }

        using var result = GVariant.Owned(reply);
        if (!result.HasType("(v)"))
            return false;
        using var variant = result.Child(0);
        using var value = variant.Unbox();
        return value.HasType("b") && value.AsBool();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ScreenReaderStatusChanged(nint session, nint sender, nint path, nint @interface,
        nint signal, nint parameters, nint data)
    {
        var owner = (LinuxAtSpiBridge)GCHandle.FromIntPtr(data).Target!;
        try
        {
            if (owner._stopping)
                return;
            using var change = GVariant.Referenced(parameters);
            if (!change.HasType("(sa{sv}as)"))
                return;
            using var changed = change.Child(1);
            using var value = changed.Lookup(ScreenReaderProperty, "b");
            if (value is not null)
            {
                owner.SetScreenReaderEnabled(value.AsBool());
                return;
            }
            using var invalidated = change.Child(2);
            for (var i = 0; i < invalidated.ChildCount; i++)
            {
                using var key = invalidated.Child(i);
                if (key.AsString() != ScreenReaderProperty)
                    continue;
                owner.SetScreenReaderEnabled(owner.QueryScreenReader(session));
                return;
            }
        }
        catch (Exception error) { owner.Fail(error); }
    }

    private void SetScreenReaderEnabled(bool enabled)
    {
        if (_screenReaderEnabled == enabled)
            return;
        Volatile.Write(ref _screenReaderEnabled, enabled);
        _screenReaderChanged?.Invoke();
    }
}
