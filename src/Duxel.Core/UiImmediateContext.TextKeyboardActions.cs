namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private readonly record struct TextKeyboardAction(string Editor, UiTextKeyboardOptions Options, bool IncludeComposition)
    {
        internal string? Query { get; init; }
        internal string? Composition { get; init; }
        internal UiCompositionTextMap CompositionMap { get; init; }
    }

    private TextKeyboardAction? _textKeyboardAction;
    private (string Editor, UiVector2 Origin, double Deadline)? _softwareKeyboardTouch;
    private string? _showSoftwareKeyboardFor;
    private string? _softwareKeyboardFocusCandidate;
    private string? _softwareKeyboardFocus;
    private bool _suppressSoftwareKeyboardRequests;
    private static readonly UiTextKeyboardOptions MenuEditorKeyboardOptions = new(UiTextImeAction.Done);

    internal SoftwareKeyboardRequestScope SuppressSoftwareKeyboardRequests(bool suppress)
    {
        if (!suppress || _suppressSoftwareKeyboardRequests)
            return default;
        _suppressSoftwareKeyboardRequests = true;
        return new(this);
    }

    internal readonly struct SoftwareKeyboardRequestScope(UiImmediateContext? owner) : IDisposable
    {
        public void Dispose()
        {
            if (owner is not null)
                owner._suppressSoftwareKeyboardRequests = false;
        }
    }

    private static UiInputLayout WithMenuEditorKeyboardOptions(UiInputLayout layout)
    {
        var options = layout.Options.KeyboardOptions;
        if (options?.HasAction == true)
            return layout;
        var keyboard = options is null ? MenuEditorKeyboardOptions : options with { ImeAction = UiTextImeAction.Done };
        return layout with { Options = layout.Options with { KeyboardOptions = keyboard } };
    }

    private void ObserveSoftwareKeyboardTap(string editor, bool acceptedPress, bool editableTarget)
    {
        if (_imeHandler is null)
            return;
        if (_suppressSoftwareKeyboardRequests)
        {
            if (_softwareKeyboardTouch?.Editor == editor)
                _softwareKeyboardTouch = null;
            if (_showSoftwareKeyboardFor == editor)
                _showSoftwareKeyboardFor = null;
            return;
        }
        if (_leftMousePressed && (acceptedPress || _softwareKeyboardTouch?.Editor == editor))
            _softwareKeyboardTouch = acceptedPress && editableTarget && IsTouchContact
                ? (editor, WidgetScreenPoint(_mousePosition), _state.InputTimeSeconds + DirectContactLongPress) : null;
        if (_softwareKeyboardTouch is not { } touch || touch.Editor != editor)
            return;
        var point = WidgetScreenPoint(_mousePosition);
        if (!editableTarget || !IsHostWindowActive || DirectContactCancelled || _state.InputTimeSeconds >= touch.Deadline
            || MathF.Abs(point.X - touch.Origin.X) > DirectContactSlop || MathF.Abs(point.Y - touch.Origin.Y) > DirectContactSlop)
        {
            _softwareKeyboardTouch = null;
            return;
        }
        if (_leftMouseReleased || !_leftMouseDown)
        {
            _softwareKeyboardTouch = null;
            if (_leftMouseReleased)
                _showSoftwareKeyboardFor = editor;
        }
    }

    private void SetTextEditorCompositionOwner(string editor, bool readOnly, bool secure, UiTextKeyboardOptions? options)
    {
        if (_imeHandler is not { } ime)
            return;
        if (readOnly)
        {
            ime.SetCompositionOwner(null);
            return;
        }
        var type = options?.KeyboardType ?? UiTextKeyboardType.Default;
        if (secure)
            type = type is UiTextKeyboardType.Number or UiTextKeyboardType.NumberPassword
                ? UiTextKeyboardType.NumberPassword : UiTextKeyboardType.Password;
        var sensitive = type is UiTextKeyboardType.Password or UiTextKeyboardType.NumberPassword;
        ime.SetCompositionOwner(editor, new UiTextInputHints(type, options?.ImeAction ?? UiTextImeAction.Default,
            sensitive ? default : options?.Capitalization ?? default, sensitive ? false : options?.AutoCorrectEnabled));
        if (!IsHostWindowActive || _state.FocusedId != editor)
            return;
        for (var overlay = _drawingOverlay; overlay is not null; overlay = overlay.Parent)
        {
            if (!overlay.EndsTextInputOnClose)
                continue;
            overlay.TextInputSession = editor;
            break;
        }
        if (!_suppressSoftwareKeyboardRequests && options?.ShowKeyboardOnFocus == true)
            _softwareKeyboardFocusCandidate = editor;
    }

    private bool QueueTextKeyboardAction(string editor, UiTextKeyboardOptions? options, UiKeyEvent input,
        bool multiline, bool readOnly, bool composing, bool committed, bool submitOnControlEnter = false)
    {
        var requested = input.RequestedImeAction;
        if (requested is not null && options?.ImeAction != requested)
            return true;
        if (options is not { HasAction: true } || (input.Key != UiKey.Enter && requested is null))
            return false;
        var imeAction = requested is not null || input.IsImeAction;
        var controlSubmit = submitOnControlEnter && input.Modifiers == KeyModifiers.Ctrl && !imeAction;
        if (!controlSubmit && (input.Modifiers != KeyModifiers.None || multiline && !imeAction))
            return false;

        var includeComposition = imeAction && options.ImeAction == UiTextImeAction.Search && options.SubmittedQuery is not null;
        if (!input.IsRepeat && !readOnly && (!composing || includeComposition) && (!committed || imeAction) &&
            IsControlEnabled && IsHostWindowActive && _state.FocusedId == editor)
        {
            if (_textKeyboardAction is null || includeComposition && _textKeyboardAction is { IncludeComposition: false })
                _textKeyboardAction = new(editor, options, includeComposition);
        }

        return true;
    }

    private void CaptureTextKeyboardQuery(string editor, string text, UiTextSelection selection, int caret, string? composition)
    {
        if (_textKeyboardAction is { Options.SubmittedQuery: not null } action && action.Editor == editor)
        {
            var included = action.IncludeComposition ? composition : null;
            _textKeyboardAction = action with { Query = text, Composition = included,
                CompositionMap = UiCompositionTextMap.FromSelection(selection, caret, included?.Length ?? 0) };
        }
    }

    internal void UseAcceptedTextKeyboardQuery(string editor, string text)
    {
        if (_textKeyboardAction is { Query: not null } action && action.Editor == editor && action.Query != text)
            _textKeyboardAction = action with { Query = text, CompositionMap = new(text.Length, action.CompositionMap.Length) };
    }

    private void CancelTextKeyboardAction(string editor)
    {
        if (_textKeyboardAction is { } action && action.Editor == editor)
            _textKeyboardAction = null;
    }

    private void FinishTextKeyboardAction()
    {
        var show = _showSoftwareKeyboardFor;
        _showSoftwareKeyboardFor = null;
        var focus = _softwareKeyboardFocusCandidate;
        _softwareKeyboardFocusCandidate = null;
        if (focus != _state.FocusedId || focus != _state.ActiveId)
            focus = null;
        if (show is null && focus is not null && focus != _softwareKeyboardFocus && _softwareKeyboardTouch?.Editor != focus)
            show = focus;
        _softwareKeyboardFocus = focus;
        if (show is not null && _state.FocusedId == show && _state.ActiveId == show && WindowInsets.Ime == default)
            _imeHandler?.ShowSoftwareKeyboard(show);
        var pending = _textKeyboardAction;
        _textKeyboardAction = null;
        if (pending is not { } action || _state.FocusedId != action.Editor)
            return;

        DispatchTextKeyboardAction(action);
    }

    private void DispatchTextKeyboardAction(TextKeyboardAction action)
    {
        var options = action.Options;
        if (options.SubmittedQuery is { } submitted && action.Query is { } query)
            submitted.Value = action.CompositionMap.Apply(query, action.Composition);
        if (options.HandleAction is { } handler)
        {
            var canPerform = true;
            try
            {
                handler(() =>
                {
                    if (!canPerform)
                        return;
                    canPerform = false;
                    PerformTextKeyboardAction(action.Editor, options);
                });
            }
            finally { canPerform = false; }
            return;
        }

        options.OnAction?.Invoke();
        if (options.OnAction is null || options.PerformDefaultAction)
            PerformTextKeyboardAction(action.Editor, options);
    }

    private void PerformTextKeyboardAction(string editor, UiTextKeyboardOptions options)
    {
        if (_state.FocusedId != editor)
            return;
        if (options.DefaultAction is { } defaultAction)
        {
            defaultAction();
            return;
        }
        var action = options.ImeAction;
        if (action == UiTextImeAction.Done)
        {
            _imeHandler?.DismissSoftwareKeyboard(editor);
            return;
        }
        if (action is not (UiTextImeAction.Next or UiTextImeAction.Previous))
            return;

        var focused = PreviousFocusIndex();
        if (focused < 0)
            return;
        var reverse = action == UiTextImeAction.Previous;
        var next = RoutedTabStop(focused, reverse);
        if (next < 0)
            next = NextControlTabStop(focused, reverse);
        if (next >= 0 && next != focused)
            FocusGroupControl(_previousTabStops[next].Id, keyboard: true);
    }
}
