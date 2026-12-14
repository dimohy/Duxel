using System.Runtime.InteropServices;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsPlatformBackend
{
    [LibraryImport("kernel32.dll")]
    private static partial ulong GetTickCount64();

    private static double MessageTimeSeconds(uint postedMilliseconds, ulong nowMilliseconds)
        => (nowMilliseconds - unchecked((uint)nowMilliseconds - postedMilliseconds)) / 1000d;

    [LibraryImport("imm32.dll")] private static partial uint ImmGetVirtualKey(nint window);
    [LibraryImport("user32.dll")] private static partial uint MapVirtualKeyW(uint code, uint mode);

    // Windows substitutes VK_PROCESSKEY for an IME keystroke. Resolve it before TranslateMessage.
    // A key-up does not necessarily have a pending IME translation. Recover its scan code as well.
    private bool DispatchLetterKey(ref Msg message)
    {
        const uint processKey = 0xe5;
        if (message.wParam != processKey || message.message is not (WmKeyDown or WmKeyUp) ||
            message.hwnd != _windowHandle || _imeHandler.HasTextOwner)
            return false;

        uint key = message.message == WmKeyDown ? ImmGetVirtualKey(message.hwnd) : 0;
        if (key is 0 or processKey)
        {
            if (((nuint)message.lParam & 0x01000000) != 0) return false;
            uint scan = ((uint)message.lParam >> 16) & 0xff;
            key = MapVirtualKeyW(scan, 3); // MAPVK_VSC_TO_VK_EX
        }
        if (key is < VkA or > VkZ) return false;
        message.wParam = key;
        _ = DispatchMessageW(ref message);
        return true;
    }

    private void DispatchQueuedInput(ref Msg message)
    {
        var previous = _inputBackend.BeginMessageTime(message.time);
        try
        {
            if (TryDispatchOwnedPopupInput(in message))
                return;
            if (_useLetterKeysOutsideEditors && DispatchLetterKey(ref message))
                return;
            _ = TranslateMessage(ref message);
            _ = DispatchMessageW(ref message);
        }
        finally { _inputBackend.RestoreMessageTime(previous); }
    }

    private sealed partial class WindowsInputBackend
    {
        private double? _messageTime;
        private double EventTimeSeconds => _messageTime ?? GetTickCount64() / 1000d;
        internal double? BeginMessageTime(uint postedMilliseconds)
        {
            var previous = _messageTime;
            if (orderedInput)
                _messageTime = MessageTimeSeconds(postedMilliseconds, GetTickCount64());
            return previous;
        }
        internal void RestoreMessageTime(double? previous) => _messageTime = previous;
    }
}
