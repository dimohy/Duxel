namespace Duxel.Platform.Windows;

public sealed partial class WindowsImeHandler
{
    private const uint WmDuxelImeHideInputPane = 0x8000 + 0x40;
    private const uint WmDuxelImeShowInputPane = 0x8000 + 0x41;

    public void ShowSoftwareKeyboard(string inputId)
    {
        ArgumentException.ThrowIfNullOrEmpty(inputId);
        uint version;
        lock (_imeStateLock)
        {
            if (_disposed || !_isEnabled || _activeInputId != inputId)
                return;
            version = _focusVersion;
        }
        PostImeCommand(WmDuxelImeShowInputPane, version);
    }

    private void ShowInputPane(uint version)
    {
        lock (_imeStateLock)
            if (_disposed || version != _focusVersion || _activeInputId is null)
                return;
        DispatchInputScope();
        var accepted = WindowsInputPane.TryShowForWindow(_hwnd);
        if (_diagnosticsEnabled)
            DiagLog($"InputPane.TryShow accepted={accepted}");
    }

    public void EndInputSession(string inputId)
    {
        ReleaseInput(inputId);
        uint version;
        lock (_imeStateLock)
        {
            if (_disposed || !_isEnabled || _activeInputId is not null)
                return;
            version = _focusVersion;
        }
        PostImeCommand(WmDuxelImeHideInputPane, version);
    }

    public void DismissSoftwareKeyboard(string inputId) => TryDismissSoftwareKeyboard(inputId);

    public bool TryDismissSoftwareKeyboard(string inputId)
    {
        ArgumentException.ThrowIfNullOrEmpty(inputId);
        uint version;
        lock (_imeStateLock)
        {
            if (_disposed || !_isEnabled || _activeInputId != inputId || _isComposing)
                return false;
            version = _focusVersion;
        }
        return PostImeCommand(WmDuxelImeHideInputPane, version, 1);
    }

    private void HideInputPane(uint version, bool keepEditor)
    {
        lock (_imeStateLock)
            if (_disposed || version != _focusVersion || keepEditor != (_activeInputId is not null)
                || keepEditor && _isComposing)
                return;
        var accepted = WindowsInputPane.TryHideForWindow(_hwnd);
        if (_diagnosticsEnabled)
            DiagLog($"InputPane.TryHide keepEditor={keepEditor} accepted={accepted}");
    }

    public void ReleaseInput(string inputId) => ReleaseInput(inputId, keepEditor: false);

    public void DiscardComposition(string inputId) => ReleaseInput(inputId, keepEditor: true);

    private void ReleaseInput(string inputId, bool keepEditor)
    {
        ArgumentException.ThrowIfNullOrEmpty(inputId);
        uint? complete = null;
        var postScope = false;
        lock (_imeStateLock)
        {
            _committedByInput.Remove(inputId);
            // Keep a pending UTF-16 unit ownerless so its low half cannot attach to later focus.
            if (_characterMessages.Owner == inputId)
                _characterMessages.Owner = null;
            if (_imeCharacterMessages.Owner == inputId)
                _imeCharacterMessages.Owner = null;
            if (!keepEditor && _activeInputId == inputId)
            {
                _activeInputId = null;
                _focusVersion = unchecked(_focusVersion + 1);
                postScope = !_disposed && QueueInputScopeChange(WindowsInputScope.Default);
            }
            if (_compositionOwnerId == inputId)
            {
                _compositionOwnerId = null;
                _compositionText = null;
                _compositionCaret = null;
            }
            if (_pendingCaretPlacement?.Input == inputId)
                _pendingCaretPlacement = null;
            if (_lastAppliedCaretPlacement?.Input == inputId)
                _lastAppliedCaretPlacement = null;
            if (!_disposed && _operationFailure is null && _isComposing && NativeCompositionCurrent
                && (_compositionOwnerId is null || _compositionOwnerId != _activeInputId) && _completionRequestedSession != _compositionSession)
                complete = _completionRequestedSession = _compositionSession;
        }
        if (complete is { } session)
            PostImeCommand(WmDuxelImeCompleteComposition, session);
        if (postScope)
            PostImeCommand(WmDuxelImeInputScope);
    }
}
