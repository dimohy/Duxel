namespace Duxel.Core;

/// <summary>The action associated with an editor's Enter key or input-method action.</summary>
public enum UiTextImeAction { Default, None, Done, Next, Previous, Go, Search, Send }

/// <summary>A keyboard layout hint. Use input rules to validate text separately.</summary>
public enum UiTextKeyboardType { Default, Text, Ascii, Number, Phone, Uri, Email, Password, NumberPassword, Decimal }

public enum UiTextKeyboardCapitalization { Unspecified, None, Characters, Words, Sentences }

/// <summary>Layout and text assistance preferences for an input method.</summary>
public readonly record struct UiTextInputHints(UiTextKeyboardType KeyboardType, UiTextImeAction ImeAction,
    UiTextKeyboardCapitalization Capitalization = default, bool? AutoCorrectEnabled = null);

[UiDslOptions]
public sealed record UiTextKeyboardOptions(UiTextImeAction ImeAction = UiTextImeAction.Default, bool PerformDefaultAction = false)
{
    /// <summary>Hints the type of input to the native input method.</summary>
    [UiDslOptions] public UiTextKeyboardType KeyboardType { get; init; }

    /// <summary>Requests the software keyboard when an editable field gains focus. Touch taps can still open it.</summary>
    [UiDslOptions] public bool? ShowKeyboardOnFocus { get; init; }

    [UiDslOptions] public UiTextKeyboardCapitalization Capitalization { get; init; }
    [UiDslOptions] public bool? AutoCorrectEnabled { get; init; }

    /// <summary>Runs after editing and binding updates. Set PerformDefaultAction to continue with the default action.</summary>
    [UiDslOptions] public Action? OnAction { get; init; }

    /// <summary>Receives the search query before the action runs. An explicit IME Search includes text still being composed.</summary>
    [UiDslOptions] public UiBinding<string>? SubmittedQuery { get; init; }

    /// <summary>Runs after binding updates and can synchronously invoke the default action at most once.</summary>
    public Action<Action>? HandleAction { get; init; }

    internal Action? DefaultAction { get; init; }

    internal bool HasAction => ImeAction != UiTextImeAction.Default || OnAction is not null
        || HandleAction is not null || DefaultAction is not null;

    internal void Validate()
    {
        if (!Enum.IsDefined(ImeAction))
            throw new ArgumentOutOfRangeException(nameof(ImeAction));
        if (!Enum.IsDefined(KeyboardType))
            throw new ArgumentOutOfRangeException(nameof(KeyboardType));
        if (!Enum.IsDefined(Capitalization))
            throw new ArgumentOutOfRangeException(nameof(Capitalization));
        if (SubmittedQuery is not null && ImeAction != UiTextImeAction.Search)
            throw new ArgumentException("A submitted query requires the Search keyboard action.", nameof(SubmittedQuery));
        if (HandleAction is not null && (OnAction is not null || PerformDefaultAction))
            throw new ArgumentException("Use either a keyboard action handler or an action with an optional default.");
    }
}
