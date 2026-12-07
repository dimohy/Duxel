using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend
{
    private const uint WmPointerUpdate = 0x0245;
    private const uint WmPointerDown = 0x0246;
    private const uint WmPointerUp = 0x0247;
    private const uint WmPointerCaptureChanged = 0x024C;
    private const nuint PointerFirstButton = 0x0010_0000;
    private const nuint PointerPrimary = 0x2000_0000;
    private const nuint PointerCanceled = 0x8000_0000;
    private const uint PointerTouch = 2;
    private const uint PointerPen = 3;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetPointerType(uint pointerId, out uint pointerType);

    private bool HandleDirectContactPointer(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        if (message is not (WmPointerDown or WmPointerUpdate or WmPointerUp or WmPointerCaptureChanged))
            return false;
        var pointerId = (uint)(wParam & 0xffff);
        if (message == WmPointerCaptureChanged)
            return _inputBackend.CancelTouchPointer(pointerId);

        var owned = _inputBackend.OwnsTouchPointer(pointerId);
        if (!owned && (message != WmPointerDown || !GetPointerType(pointerId, out var type)
            || type != PointerTouch && (type != PointerPen || (wParam & PointerFirstButton) == 0)))
            return false;
        if (!owned && ((wParam & PointerPrimary) == 0 || !_inputBackend.CanBeginTouchPointer))
            return true;

        var point = PointFromLParam(lParam);
        if (!ScreenToClient(hwnd, ref point))
        {
            _inputBackend.CancelTouchPointer(pointerId);
            return owned;
        }
        if (!owned)
        {
            // Caption buttons and window dragging retain their existing platform handling.
            if (_titleBarMode == DuxelTitleBarMode.ExtendedContent && TryHitTestExtendedCaptionButtons(hwnd, lParam, out _))
                return false;
            if (_useDuxelTitleBar && IsDuxelCaptionDragClientPoint(hwnd, MakeMousePosition(point.x, point.y),
                    _duxelTitleBarHeightPx, _showMinimizeButton, _showMaximizeButton, _dpiScale))
                return false;
        }

        if ((wParam & PointerCanceled) != 0)
            _inputBackend.CancelTouchPointer(pointerId);
        else
            _inputBackend.UpdateTouchPointer(pointerId, new(point.x, point.y), message != WmPointerUp);
        return true;
    }

    private static nint MakeMousePosition(int x, int y) => (nint)((uint)(ushort)x | ((uint)(ushort)y << 16));

    private sealed partial class WindowsInputBackend
    {
        private uint? _touchPointer;
        private bool _nativeTouchReleased;

        internal bool CanBeginTouchPointer => _touchPointer is null && !_leftDown;
        internal bool OwnsTouchPointer(uint id) => _touchPointer == id;

        internal bool CancelTouchPointer(uint id)
        {
            if (!OwnsTouchPointer(id))
                return false;
            _touchPointer = null;
            _leftDown = _isTouchContact = _nativeTouchReleased = false;
            _leftPressedEvent = _leftReleasedEvent = false;
            if (orderedInput)
                _orderedInputs.Add(CurrentInput());
            return true;
        }

        internal void UpdateTouchPointer(uint id, UiVector2 position, bool down)
        {
            var previous = _mousePosition;
            var wasDown = _touchPointer.HasValue;
            _touchPointer = down ? id : null;
            _mousePosition = position;
            _leftDown = _isTouchContact = down;
            var pressed = !wasDown && down;
            var released = wasDown && !down;
            _leftPressedEvent |= pressed;
            _leftReleasedEvent |= released;
            _nativeTouchReleased |= released;
            if (orderedInput && (pressed || released || position != previous))
                _orderedInputs.Add(CurrentInput() with
                {
                    IsTouchContact = true,
                    LeftMousePressed = pressed,
                    LeftMouseReleased = released
                });
        }
    }
}
