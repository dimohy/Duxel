using System.Runtime.InteropServices;
using Duxel.Core;

namespace Duxel.Platform.Windows;

public sealed partial class WindowsImeHandler
{
    private const uint WmDuxelImeInputScope = 0x8000 + 0x42;
    private WindowsInputScope _requestedInputScope;
    private WindowsInputScope _appliedInputScope;
    private bool _inputScopeChangePosted;

    public void SetCompositionOwner(string? inputId, UiTextKeyboardType keyboardType, UiTextImeAction action)
    {
        var scope = keyboardType switch
        {
            UiTextKeyboardType.Text => WindowsInputScope.Text,
            UiTextKeyboardType.Ascii => WindowsInputScope.AlphanumericHalfWidth,
            UiTextKeyboardType.Number => WindowsInputScope.Digits,
            UiTextKeyboardType.Phone => WindowsInputScope.Telephone,
            UiTextKeyboardType.Uri => WindowsInputScope.Url,
            UiTextKeyboardType.Email => WindowsInputScope.Email,
            UiTextKeyboardType.Password => WindowsInputScope.Password,
            UiTextKeyboardType.NumberPassword => WindowsInputScope.NumericPassword,
            UiTextKeyboardType.Decimal => WindowsInputScope.Number,
            UiTextKeyboardType.Default when action == UiTextImeAction.Search => WindowsInputScope.Search,
            _ => WindowsInputScope.Default
        };
        UpdateCompositionOwner(inputId, scope);
    }

    // Called under the IME state lock. The window thread reads the latest requested scope.
    private bool QueueInputScopeChange(WindowsInputScope scope)
    {
        if (_requestedInputScope == scope)
            return false;
        _requestedInputScope = scope;
        if (_inputScopeChangePosted)
            return false;
        return _inputScopeChangePosted = true;
    }

    private void DispatchInputScope()
    {
        WindowsInputScope scope;
        lock (_imeStateLock)
        {
            _inputScopeChangePosted = false;
            if (_disposed || _requestedInputScope == _appliedInputScope)
                return;
            scope = _requestedInputScope;
        }
        // Setting the scope can synchronously notify text services, so do not hold the state lock.
        ApplyInputScope(scope);
    }

    private void ClearInputScope()
    {
        if (_appliedInputScope != WindowsInputScope.Default)
            ApplyInputScope(WindowsInputScope.Default);
    }

    private void ApplyInputScope(WindowsInputScope scope)
    {
        var result = SetInputScope(_hwnd, scope);
        if (result >= 0)
            _appliedInputScope = scope;
        if (_diagnosticsEnabled)
            DiagLog($"SetInputScope {scope} hr=0x{result:X8}");
    }

    private enum WindowsInputScope
    {
        Default = 0,
        Url = 1,
        Email = 5,
        Digits = 28,
        Number = 29,
        Password = 31,
        Telephone = 32,
        AlphanumericHalfWidth = 40,
        Search = 50,
        Text = 57,
        NumericPassword = 63
    }

    [LibraryImport("msctf.dll")]
    private static partial int SetInputScope(nint hwnd, WindowsInputScope scope);
}
