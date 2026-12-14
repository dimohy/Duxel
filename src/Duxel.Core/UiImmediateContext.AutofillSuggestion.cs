namespace Duxel.Core;

internal sealed class UiTextAutofillSuggestion(string id, UiTextAutofillRequest request, string prefix,
    CancellationTokenSource cancellation, Task<bool> availability, bool generatePassword)
{
    internal string Id { get; } = id;
    internal UiTextAutofillRequest Request { get; } = request;
    internal string Prefix { get; } = prefix;
    internal CancellationTokenSource Cancellation { get; } = cancellation;
    internal Task<bool> Availability { get; } = availability;
    internal bool GeneratePassword { get; } = generatePassword;
    internal int LastFrame;
    internal UiRect Bounds;
    internal string? ButtonId;
    internal int Tier;
    internal bool Pressed, Dismissed;

    internal static void ValidateLabel(string? label, string? hint)
    {
        if (label is not null && (hint is null || string.IsNullOrWhiteSpace(label) || UiAccessibilityTree.ContainsControl(label, false)))
            throw new ArgumentException("An autofill suggestion requires a field hint and a printable label.", nameof(label));
    }
}

public sealed partial class UiState
{
    internal UiTextAutofillSuggestion? TextAutofillSuggestion { get; set; }

    internal void CancelTextAutofillSuggestion()
    {
        if (TextAutofillSuggestion is not { } suggestion)
            return;
        TextAutofillSuggestion = null;
        CancelTextProviderWork(suggestion.Cancellation, suggestion.Availability);
    }
}

public sealed partial class UiImmediateContext
{
    private void UpdateTextAutofillSuggestion(string id, string? hint, string? label, bool obscured, string text, bool eligible,
        bool generatePassword = false)
    {
        if (label is null)
            return;
        if (!eligible || hint is null || _state.FocusedId != id || _state.ActiveId != id || !IsHostWindowActive || !IsControlEnabled
            || _blockingKeyboardTier > _popupTierDepth || obscured && text.Length != 0)
        {
            if (_state.TextAutofillSuggestion?.Id == id)
                _state.CancelTextAutofillSuggestion();
            return;
        }

        var request = new UiTextAutofillRequest(hint, obscured);
        var provider = _state.TextAutofillProvider as IUiTextAutofillSuggestionProvider;
        var available = generatePassword
            ? obscured && _state.TextAutofillProvider is IUiTextPasswordGenerationProvider generator && generator.CanGeneratePassword(request)
            : provider?.CanFill(request) == true;
        if (!available)
        {
            if (_state.TextAutofillSuggestion?.Id == id)
                _state.CancelTextAutofillSuggestion();
            return;
        }
        var prefix = obscured ? string.Empty : text;
        var suggestion = _state.TextAutofillSuggestion;
        if (suggestion is null || suggestion.Id != id || suggestion.Request != request || suggestion.Prefix != prefix
            || suggestion.GeneratePassword != generatePassword)
        {
            _state.CancelTextAutofillSuggestion();
            var cancellation = new CancellationTokenSource();
            var availability = generatePassword ? Task.FromResult(true)
                : CheckSuggestionAvailability(provider!, request, prefix, cancellation.Token);
            _state.TextAutofillSuggestion = suggestion = new(id, request, prefix, cancellation, availability, generatePassword);
            if (!generatePassword) WakeWhenTextProviderCompletes(availability);
        }
        suggestion.LastFrame = _state.FrameCount;
        if (!suggestion.Dismissed && suggestion.Availability.IsFaulted)
        {
            _ = suggestion.Availability.Exception;
            _state.LogDebug("Autofill suggestion provider failed.");
            suggestion.Dismissed = true;
        }
    }

    private static Task<bool> CheckSuggestionAvailability(IUiTextAutofillSuggestionProvider provider,
        UiTextAutofillRequest request, string prefix, CancellationToken cancellation)
        => Task.Run(async () => await provider.HasSavedTextAsync(request, prefix, cancellation).ConfigureAwait(false), cancellation);

    private bool CanInteractWithAutofillSuggestion(UiTextAutofillSuggestion suggestion) =>
        !suggestion.Dismissed && suggestion.ButtonId is not null && _state.TextAutofill is null
        && suggestion.Id == _state.FocusedId && suggestion.Id == _state.ActiveId && IsHostWindowActive
        && _blockingKeyboardTier <= suggestion.Tier && !IsMouseOverHigherTierPopup(suggestion.Tier);

    private bool PointerTargetsFocusedAutofillSuggestion() => _state.TextAutofillSuggestion is { } suggestion
        && CanInteractWithAutofillSuggestion(suggestion) && IsScreenHovering(suggestion.Bounds);

    private static bool IsAutofillSuggestionShortcut(UiKeyEvent key) => key.IsDown && !key.IsRepeat
        && key.Key == UiKey.DownArrow && key.Modifiers == KeyModifiers.Alt;

    private bool TakeAutofillSuggestionInput(string id, string? hint, bool obscured, string text, bool eligible,
        out UiTextEditCommand action, bool generatePassword = false)
    {
        action = UiTextEditCommand.None;
        if (!eligible || !IsControlEnabled || _state.TextAutofillSuggestion is not { } suggestion || suggestion.Id != id
            || suggestion.Request != new UiTextAutofillRequest(hint ?? string.Empty, obscured) || suggestion.Prefix != (obscured ? string.Empty : text)
            || suggestion.GeneratePassword != generatePassword || generatePassword && text.Length != 0
            || !CanInteractWithAutofillSuggestion(suggestion))
            return false;

        var over = IsScreenHovering(suggestion.Bounds);
        if (_leftMousePressed && over)
            suggestion.Pressed = true;
        var ownsPress = suggestion.Pressed;
        if (!_leftMouseDown)
            suggestion.Pressed = false;
        var invocation = _accessibility?.Take(suggestion.ButtonId!, UiAccessibilityAction.Invoke);
        if (invocation is not null)
            invocation.Result = UiAccessibilityResult.Success;
        if (invocation is not null || _leftMouseReleased && ownsPress && over || _keyEvents.Any(IsAutofillSuggestionShortcut))
        {
            suggestion.Dismissed = true;
            action = UiTextEditCommand.Autofill;
        }
        return over || ownsPress;
    }

    private void PaintAutofillSuggestion(string id, string? label, UiRect anchor, UiTouchTextToolbarStyle? style)
    {
        if (label is null || _state.TextAutofillSuggestion is not { } suggestion || suggestion.Id != id)
            return;
        suggestion.ButtonId = null;
        if (suggestion.Dismissed || !suggestion.Availability.IsCompletedSuccessfully || !suggestion.Availability.Result
            || suggestion.LastFrame != _state.FrameCount || _state.TextAutofill is not null || _textContextMenu?.Editor == id
            || _state.TouchTextSelection.Owner == id && _state.TouchTextSelection.ToolbarRequested)
            return;
        var visibleAnchor = WidgetScreenBounds(IntersectRect(anchor, CurrentClipRect));
        var viewport = new UiRect(0, 0, _displaySize.X, _displaySize.Y);
        var labelSize = MeasureTextInternal(label, _textSettings, _lineHeight);
        var width = MathF.Min(MathF.Max(48, labelSize.X + 24), viewport.Width);
        var height = MathF.Min(MathF.Max(32, labelSize.Y + 12), viewport.Height);
        if (visibleAnchor.Width <= 0 || visibleAnchor.Height <= 0 || width <= 8 || height <= 8)
            return;
        suggestion.Bounds = UiPopupPlacement.Arrange(visibleAnchor, new(width, height), viewport,
            new() { Position = UiPopupPosition.Below, Gap = 6, TetherMode = UiPopupTetherMode.Disabled }).Bounds;
        suggestion.ButtonId = ResolveCachedIdentifier(id, "##autofill-suggestion", false);

        PushPopup();
        PushClipRect(viewport, false);
        var widget = _accessibilityWidget;
        _accessibilityWidget = null;
        try
        {
            suggestion.Tier = _popupTierDepth;
            var bounds = suggestion.Bounds;
            _state.AddPopupBlockingRect(bounds, suggestion.Tier, UiPopupInputMode.NonModal, suggestion.ButtonId);
            var hovered = IsScreenHovering(bounds) && !IsMouseOverHigherTierPopup(suggestion.Tier);
            var surface = hovered || suggestion.Pressed ? style?.Interaction ?? _theme.ButtonHovered : style?.Surface ?? _theme.PopupBg;
            var text = hovered || suggestion.Pressed ? style?.InteractionText ?? _theme.InputText : style?.Text ?? _theme.InputText;
            AddDesignedFrame(bounds, surface, style?.Outline ?? _theme.InputBorder, 8, 1);
            var location = new UiVector2(bounds.X + MathF.Max(4, (width - labelSize.X) / 2), bounds.Y + (height - labelSize.Y) / 2);
            PaintInputRun(label, location, text, bounds, style.HasValue);
            ExposeAccessibility(suggestion.ButtonId, id, UiAccessibilityRole.Button, label, bounds,
                focusable: false, valuePattern: false, literalLabel: true, hint: "Alt+↓");
        }
        finally
        {
            _accessibilityWidget = widget;
            PopClipRect();
            PopPopup();
        }
    }
}
