using System.Runtime.InteropServices;
using System.Runtime.ExceptionServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend : IPlatformOwnedPopupDispatcher, IPlatformOwnedPopupMotionHost,
    IPlatformBitmapPopupHost, IPlatformOwnedPopupCaptureHost
{
    bool IPlatformOwnedPopupMotionHost.SupportsPopupMotion => true;
    private const uint PopupStyle = 0x80000100; // WS_POPUP | SS_NOTIFY
    private const uint PopupExtendedStyle = 0x08000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
    private const uint NoOwnerZOrder = 0x0200;
    private const uint ShowWithoutActivation = 4;
    private const uint MouseActivate = 0x0021;
    private const int MouseNoActivate = 3;
    private const uint WmErasePopupBackground = 0x0014;
    private const uint WmDispatchOwnedPopup = WmApp + 0x52;
    private static readonly PopupSubclassProc PopupSubclass = HandlePopupWindowMessage;
    private Dictionary<nint, OwnedPopup>? _ownedPopups;
    private PopupAction? _ownedPopupAction;

    void IPlatformOwnedPopupDispatcher.DispatchOwnedPopupAction(Action action)
    {
        if (Environment.CurrentManagedThreadId == _windowThreadId)
        {
            action();
            return;
        }

        var work = new PopupAction(action);
        if (Interlocked.CompareExchange(ref _ownedPopupAction, work, null) is not null)
            throw new InvalidOperationException("Only one owned popup action can be pending.");
        try
        {
            // The native interactive-resize wait dispatches sent messages while
            // waiting for the render thread. A queued platform wake would stall both.
            _ = SendMessageW(_windowHandle, WmDispatchOwnedPopup, 0, 0);
            if (!work.Completed)
                throw new InvalidOperationException("The popup owner closed before accepting the action.");
            work.Error?.Throw();
        }
        finally { Interlocked.CompareExchange(ref _ownedPopupAction, null, work); }
    }

    private sealed class PopupAction(Action action)
    {
        internal bool Completed;
        internal ExceptionDispatchInfo? Error;

        internal void Run()
        {
            try { action(); }
            catch (Exception error) { Error = ExceptionDispatchInfo.Capture(error); }
            finally { Completed = true; }
        }
    }

    bool IPlatformBitmapPopupHost.SupportsBitmapPopups => true;
    IPlatformBitmapPopup IPlatformBitmapPopupHost.CreateBitmapPopup(bool inputEnabled) =>
        CreateOwnedPopup(bitmap: true, inputEnabled, IsWindowCaptureExcluded);
    public IPlatformOwnedPopup CreateOwnedPopup() =>
        CreateOwnedPopup(bitmap: false, inputEnabled: true, IsWindowCaptureExcluded);

    bool IPlatformOwnedPopupCaptureHost.SupportsOwnedPopupCapturePolicy => SupportsOwnedPopupCapturePolicy;

    IPlatformOwnedPopup IPlatformOwnedPopupCaptureHost.CreateOwnedPopup(
        UiOwnedPopupCapturePolicy capturePolicy, bool bitmap, bool inputEnabled)
    {
        var exclude = capturePolicy switch
        {
            UiOwnedPopupCapturePolicy.Inherit => IsWindowCaptureExcluded,
            UiOwnedPopupCapturePolicy.Exclude when SupportsOwnedPopupCapturePolicy => true,
            UiOwnedPopupCapturePolicy.Exclude => throw new PlatformNotSupportedException("Owned window capture exclusion requires Windows 10 version 2004 or later."),
            UiOwnedPopupCapturePolicy.Allow => false,
            _ => throw new ArgumentOutOfRangeException(nameof(capturePolicy))
        };
        return CreateOwnedPopup(bitmap, inputEnabled, exclude);
    }

    private OwnedPopup CreateOwnedPopup(bool bitmap, bool inputEnabled, bool excludeFromCapture)
    {
        CheckPopupThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        var windowClass = Marshal.StringToHGlobalUni("STATIC");
        try
        {
            var extendedStyle = PopupExtendedStyle;
            if (!inputEnabled)
                extendedStyle |= LayeredInputTransparent;
            else if (bitmap)
                extendedStyle |= PopupLayeredStyle;
            var window = CreateWindowExW(extendedStyle, windowClass, "", PopupStyle,
                0, 0, 1, 1, _windowHandle, 0, _instanceHandle, 0);
            if (window == 0)
                throw new InvalidOperationException($"Creating the owned popup failed: {Marshal.GetLastPInvokeError()}.");
            ApplyOwnedWindowCaptureExclusion(window, excludeFromCapture);
            if (!SetWindowSubclass(window, Marshal.GetFunctionPointerForDelegate(PopupSubclass), 1, 0))
            {
                _ = DestroyWindow(window);
                throw new InvalidOperationException("Installing the owned popup window procedure failed.");
            }
            var popup = new OwnedPopup(this, window, excludeFromCapture);
            (_ownedPopups ??= []).Add(window, popup);
            return popup;
        }
        finally { Marshal.FreeHGlobal(windowClass); }
    }

    private static nint HandlePopupWindowMessage(nint window, uint message, nuint wParam, nint lParam,
        nuint subclassId, nuint referenceData)
    {
        if (message == MouseActivate)
            return MouseNoActivate;
        if (message == WmErasePopupBackground)
            return 1;
        if (message == WmPaint)
        {
            // The Vulkan surface owns every client pixel. The STATIC procedure
            // would otherwise fill the client area with a Win32 brush.
            _ = ValidateRect(window, 0);
            return 0;
        }
        return DefSubclassProc(window, message, wParam, lParam);
    }

    private void CheckPopupThread()
    {
        if (Environment.CurrentManagedThreadId != _windowThreadId)
            throw new InvalidOperationException("Windows popup operations require the owner window thread.");
    }

    private void DisposeOwnedPopups()
    {
        if (_ownedPopups is { Count: > 0 } popups)
            foreach (var popup in popups.Values.ToArray())
                popup.Dispose();
    }

    private void RepositionOwnedPopups(nint owner)
    {
        if (_ownedPopups is not { Count: > 0 } popups)
            return;
        var origin = new Point();
        if (!ClientToScreen(owner, ref origin))
            return;
        foreach (var popup in popups.Values)
            popup.MoveWithOwner(origin);
    }

    private bool TryDispatchOwnedPopupInput(in Msg message)
    {
        if (_ownedPopups is not { Count: > 0 } popups)
            return false;
        var code = message.message;
        var point = message.pt;
        if (code is WmMouseWheel or WmMouseHWheel)
        {
            // Wheel messages can be delivered to the focused owner instead of the popup.
            point = PointFromLParam(message.lParam);
            if (!popups.ContainsKey(message.hwnd)
                && (message.hwnd != _windowHandle || !popups.ContainsKey(WindowFromPoint(point))))
                return false;
        }
        else
        {
            if (!popups.TryGetValue(message.hwnd, out var popup))
                return false;
            switch (code)
            {
                case WmMouseMove:
                    popup.TrackPointerLeave();
                    break;
                case WmMouseLeave:
                    popup.TrackingPointerLeave = false;
                    if (!GetCursorPos(out point))
                        return false;
                    var next = WindowFromPoint(point);
                    if (next != _windowHandle && !popups.ContainsKey(next))
                    {
                        _inputBackend.HandlePopupPointerLeave();
                        _frameInvalidated?.Invoke();
                        return true;
                    }
                    code = WmMouseMove;
                    break;
                case WmLButtonDown or WmLButtonUp or WmLButtonDblClk
                    or WmRButtonDown or WmRButtonUp or WmMButtonDown or WmMButtonUp:
                    break;
                default:
                    return false;
            }
        }
        if (!ScreenToClient(_windowHandle, ref point))
            return false;
        _inputBackend.HandleMessage(code, message.wParam, message.lParam, new(point.x, point.y));
        _frameInvalidated?.Invoke();
        return true;
    }

    private sealed class OwnedPopup(WindowsPlatformBackend owner, nint window, bool excludeFromCapture) : IPlatformOwnedPopup,
        IPlatformOwnedPopupShape, IPlatformOwnedPopupShadow, IPlatformOwnedPopupMotion, IPlatformBitmapPopup
    {
        private readonly WindowsVulkanSurfaceSource _surface = new(owner._instanceHandle, window);
        private nint _window = window;
        private PlatformPopupBounds? _placement;
        private Point _origin;
        private OwnedPopupShadowWindow? _shadow;
        internal bool TrackingPointerLeave;
        public PlatformSize FramebufferSize { get; private set; } = new(1, 1);
        public IReadOnlyList<string> RequiredInstanceExtensions => _surface.RequiredInstanceExtensions;

        public nuint CreateSurface(nuint instanceHandle)
        {
            _ = GetHandle();
            return _surface.CreateSurface(instanceHandle);
        }

        public void Place(PlatformPopupBounds bounds)
        {
            var handle = GetHandle();
            bounds.Validate();
            var origin = new Point();
            if (!ClientToScreen(owner._windowHandle, ref origin))
                throw new InvalidOperationException($"Mapping the popup position failed: {Marshal.GetLastPInvokeError()}.");
            if (!SetWindowPos(handle, 0, checked(origin.x + bounds.X), checked(origin.y + bounds.Y), bounds.Width, bounds.Height,
                SwpNoActivate | NoOwnerZOrder))
                throw new InvalidOperationException($"Positioning the owned popup failed: {Marshal.GetLastPInvokeError()}.");
            _origin = origin;
            _placement = bounds;
            FramebufferSize = new(bounds.Width, bounds.Height);
            _shadow?.Move(origin, bounds);
        }

        internal void MoveWithOwner(Point origin)
        {
            if (_placement is not { } bounds || (origin.x == _origin.x && origin.y == _origin.y))
                return;
            if (SetWindowPos(_window, 0, origin.x + bounds.X, origin.y + bounds.Y, 0, 0,
                SwpNoActivate | NoOwnerZOrder | SwpNoSize))
            {
                _origin = origin;
                _shadow?.Move(origin, bounds);
            }
        }

        public void SetVisible(bool visible)
        {
            _ = ShowWindow(GetHandle(), visible ? ShowWithoutActivation : 0);
            _shadow?.SetVisible(visible);
            if (!visible)
                TrackingPointerLeave = false;
        }

        public void UploadPremultipliedBgra(ReadOnlySpan<uint> pixels, byte opacity)
        {
            var window = GetHandle();
            var bounds = _placement ?? throw new InvalidOperationException("Place the passive popup before uploading its pixels.");
            var screen = new Point { x = checked(_origin.x + bounds.X), y = checked(_origin.y + bounds.Y) };
            UploadLayeredBitmap(window, screen, bounds.Width, bounds.Height, pixels, opacity);
        }

        public void SetBitmapInputEnabled(bool enabled) => UpdateLayeredInputStyle(GetHandle(), enabled);

        public void SetMotion(byte opacity, bool inputEnabled)
        {
            var handle = GetHandle();
            UpdateLayeredInputStyle(handle, inputEnabled);
            if (!SetLayeredWindowAttributes(handle, 0, opacity, 2))
                throw new InvalidOperationException($"Updating owned popup opacity failed: {Marshal.GetLastPInvokeError()}.");
        }

        private static void UpdateLayeredInputStyle(nint handle, bool inputEnabled)
        {
            const int extendedStyle = -20;
            var current = GetWindowLongPtrW(handle, extendedStyle);
            var next = inputEnabled ? (current | (nint)PopupLayeredStyle) & ~(nint)PopupInputTransparent : current | (nint)LayeredInputTransparent;
            if (current != next && SetWindowLongPtrW(handle, extendedStyle, next) == 0)
                throw new InvalidOperationException("Enabling owned popup composition failed.");
        }

        public void SetShadow(UiOwnedPopupShadow? shadow, byte opacity = 255)
        {
            var handle = GetHandle();
            if (shadow is not { } description)
            {
                _shadow?.Dispose();
                _shadow = null;
                return;
            }
            var placement = _placement ?? throw new InvalidOperationException("Place the owned popup before configuring its shadow.");
            var layer = _shadow ??= new(owner, handle, excludeFromCapture);
            layer.Upload(description, _origin, placement, opacity);
            if (IsWindowVisible(handle))
                layer.SetVisible(true);
        }

        public unsafe void SetOutline(UiOwnedPopupOutline? outline)
        {
            var handle = GetHandle();
            nint region = 0;
            if (outline is { } shape)
            {
                var rectangles = shape.Rectangles();
                if (rectangles.Count == 0)
                    region = CreateRectRgn(0, 0, 0, 0);
                else
                {
                    const int headerLength = 8;
                    var data = new int[checked(headerLength + rectangles.Count * 4)];
                    data[0] = headerLength * sizeof(int);
                    data[1] = 1; // RDH_RECTANGLES
                    data[2] = rectangles.Count;
                    data[3] = rectangles.Count * 4 * sizeof(int);
                    data[4] = int.MaxValue;
                    data[5] = rectangles[0].Y;
                    for (var i = 0; i < rectangles.Count; i++)
                    {
                        var rect = rectangles[i];
                        var index = headerLength + i * 4;
                        data[index] = rect.X;
                        data[index + 1] = rect.Y;
                        data[index + 2] = rect.X + rect.Width;
                        data[index + 3] = rect.Y + rect.Height;
                        data[4] = Math.Min(data[4], rect.X);
                        data[6] = Math.Max(data[6], data[index + 2]);
                        data[7] = Math.Max(data[7], data[index + 3]);
                    }
                    fixed (int* pointer = data)
                        region = ExtCreateRegion(0, checked((uint)(data.Length * sizeof(int))), pointer);
                }
                if (region == 0)
                    throw new InvalidOperationException("Creating the owned popup window region failed.");
            }
            if (SetWindowRgn(handle, region, IsWindowVisible(handle)) != 0)
                return; // Windows now owns the region.
            if (region != 0)
                _ = DeleteObject(region);
            throw new InvalidOperationException("Setting the owned popup window region failed.");
        }

        internal void TrackPointerLeave()
        {
            if (TrackingPointerLeave)
                return;
            var tracking = new TrackMouseEventData
            {
                cbSize = (uint)Marshal.SizeOf<TrackMouseEventData>(),
                dwFlags = TmeLeave,
                hwndTrack = _window
            };
            TrackingPointerLeave = TrackMouseEventNative(ref tracking);
        }

        public void Dispose()
        {
            if (_window == 0)
                return;
            owner.CheckPopupThread();
            _shadow?.Dispose();
            _shadow = null;
            _ = DestroyWindow(_window);
            owner._ownedPopups!.Remove(_window);
            _window = 0;
        }

        private nint GetHandle()
        {
            owner.CheckPopupThread();
            ObjectDisposedException.ThrowIf(_window == 0, this);
            return _window;
        }
    }

    [LibraryImport("user32.dll")]
    private static partial nint WindowFromPoint(Point point);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ValidateRect(nint window, nint rect);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetLayeredWindowAttributes(nint window, uint colorKey, byte alpha, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int SetWindowRgn(nint window, nint region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateRectRgn(int left, int top, int right, int bottom);

    [LibraryImport("gdi32.dll")]
    private static unsafe partial nint ExtCreateRegion(nint transform, uint size, int* data);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(nint value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint PopupSubclassProc(nint window, uint message, nuint wParam, nint lParam,
        nuint subclassId, nuint referenceData);

    [LibraryImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowSubclass(nint window, nint procedure, nuint subclassId, nuint referenceData);

    [LibraryImport("comctl32.dll")]
    private static partial nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);
}
