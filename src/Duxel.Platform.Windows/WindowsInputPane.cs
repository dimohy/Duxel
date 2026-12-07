using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Duxel.Core;

namespace Duxel.Platform.Windows;

/// <summary>Owns the shell's input-pane subscription on the HWND owner thread.</summary>
internal sealed unsafe partial class WindowsInputPane(nint pane, bool uninitialize, Action changed) : IDisposable
{
    private sealed record PaneBounds(UiRect Rect);
    private static readonly PaneBounds EmptyBounds = new(default(UiRect));
    private readonly object _callbackLock = new();
    private Action? _changed = changed;
    private nint _pane = pane;
    private uint _cookie;
    private bool _advised;
    private PaneBounds? _bounds;

    internal UiRect Bounds => Volatile.Read(ref _bounds)?.Rect ?? default;
    private void** Table => *(void***)_pane;

    internal static WindowsInputPane? TryAttach(nint window, Action changed)
    {
        const int changedMode = unchecked((int)0x80010106);
        var apartment = Ole32.CoInitializeEx(0, Ole32.CoinitApartmentThreaded);
        if (apartment < 0 && apartment != changedMode)
        {
            Debug.WriteLine($"Windows input pane COM initialization failed: 0x{apartment:X8}.");
            return null;
        }
        // WinSDK ShObjIdl_core.h: FrameworkInputPane / IFrameworkInputPane.
        var clsid = new Guid("D5120AA3-46BA-44C5-822D-CA8092C1FC72");
        var iid = new Guid("5752238B-24F0-495A-82F1-2FD593056796");
        var result = Ole32.CoCreateInstance(ref clsid, 0, Ole32.ClsctxInprocServer, ref iid, out var instance);
        if (result < 0)
        {
            if (apartment >= 0)
                Ole32.CoUninitialize();
            Debug.WriteLine($"Windows input pane is unavailable: 0x{result:X8}.");
            return null;
        }

        var subscription = new WindowsInputPane(instance, apartment >= 0, changed);
        var subscribed = false;
        try
        {
            subscribed = subscription.Advise(window);
            if (subscribed)
                return subscription;
        }
        finally
        {
            if (!subscribed)
                subscription.Dispose();
        }
        return null;
    }

    private bool Advise(nint window)
    {
        var callback = ComInterfaceMarshaller<IWindowsInputPaneHandler>.ConvertToUnmanaged(new Handler(this));
        try
        {
            uint cookie;
            var result = ((delegate* unmanaged[Stdcall]<nint, nint, void*, uint*, int>)Table[4])(_pane, window, callback, &cookie);
            if (result < 0)
            {
                Debug.WriteLine($"Windows input pane could not subscribe to the window: 0x{result:X8}.");
                return false;
            }
            _cookie = cookie;
            _advised = true;
        }
        finally { ComInterfaceMarshaller<IWindowsInputPaneHandler>.Free(callback); }

        WindowsInputPaneRect location;
        if (((delegate* unmanaged[Stdcall]<nint, WindowsInputPaneRect*, int>)Table[6])(_pane, &location) >= 0)
            Interlocked.CompareExchange(ref _bounds, ToBounds(location), null);
        return true;
    }

    private static PaneBounds ToBounds(WindowsInputPaneRect rect) => rect.Right > rect.Left && rect.Bottom > rect.Top
        ? new(new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top)) : EmptyBounds;

    private void SetBounds(PaneBounds bounds)
    {
        lock (_callbackLock)
        {
            if (_changed is not { } notify || _bounds == bounds)
                return;
            Volatile.Write(ref _bounds, bounds);
            notify();
        }
    }

    public void Dispose()
    {
        lock (_callbackLock)
            _changed = null;
        if (_pane == 0)
            return;
        try
        {
            if (_advised)
            {
                _advised = false;
                var result = ((delegate* unmanaged[Stdcall]<nint, uint, int>)Table[5])(_pane, _cookie);
                if (result < 0)
                    Debug.WriteLine($"Windows input pane could not unsubscribe: 0x{result:X8}.");
            }
        }
        finally
        {
            Marshal.Release(_pane);
            _pane = 0;
            if (uninitialize)
                Ole32.CoUninitialize();
        }
    }

    [GeneratedComClass]
    private sealed partial class Handler(WindowsInputPane owner) : IWindowsInputPaneHandler
    {
        public void Showing(in WindowsInputPaneRect location, int ensureFocusedElementInView) => owner.SetBounds(ToBounds(location));
        public void Hiding(int ensureFocusedElementInView) => owner.SetBounds(EmptyBounds);
    }
}

[StructLayout(LayoutKind.Sequential)]
internal struct WindowsInputPaneRect
{
    internal int Left, Top, Right, Bottom;
}

[GeneratedComInterface, Guid("226C537B-1E76-4D9E-A760-33DB29922F18")]
internal partial interface IWindowsInputPaneHandler
{
    void Showing(in WindowsInputPaneRect location, int ensureFocusedElementInView);
    void Hiding(int ensureFocusedElementInView);
}
