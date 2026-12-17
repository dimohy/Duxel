using System.Globalization;

namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private const int CompletionPageSize = 7;

    private static bool IsCompletionKey(UiKeyEvent input) =>
        input is { IsDown: true, Key: UiKey.Space, Modifiers: KeyModifiers.Ctrl };

    private static bool IsSignatureKey(UiKeyEvent input) =>
        input.IsDown && input.Key == UiKey.Space && input.Modifiers == (KeyModifiers.Ctrl | KeyModifiers.Shift);

    // A platform may send translated text in the same snapshot as key-down, or
    // as a separate ordered step before key-up. Don't swallow the next plain space.
    private bool HasCompletionChord(UiCodeEditorOptions options) =>
        options.Completions is not null && (_state.Modifiers == KeyModifiers.Ctrl && _state.IsKeyDown(UiKey.Space) ||
            _keyEvents.Any(IsCompletionKey)) ||
        options.SignatureHelp is not null && (_state.Modifiers == (KeyModifiers.Ctrl | KeyModifiers.Shift) &&
            _state.IsKeyDown(UiKey.Space) || _keyEvents.Any(IsSignatureKey));

    private bool ProcessCodeKey(UiCodeEditor editor, UiKeyEvent input, UiTextEditBuffer buffer, ref string text,
        ref int caret, ref UiTextSelection selection, ref bool changed)
    {
        if (IsSignatureKey(input) && editor.Options.SignatureHelp is not null)
        {
            (editor.SignatureState ??= new()).Explicit = true;
            CloseCodeCompletions(editor);
            return true;
        }
        if (IsCompletionKey(input) && editor.Options.Completions is not null)
        {
            editor.ExplicitRequest = true;
            return true;
        }
        var menu = editor.Menu;
        if (menu.Open && input.Modifiers == KeyModifiers.None && !selection.HasSelection &&
            editor.SuggestionSource == text && editor.SuggestionCaret == caret && editor.Suggestions is { } list)
        {
            switch (input.Key)
            {
                case UiKey.Escape:
                    CloseCodeCompletions(editor);
                    return true;
                case UiKey.Tab:
                case UiKey.Enter:
                    changed |= InsertCompletion(editor, buffer, ref text, ref caret, ref selection, menu.Focused);
                    CloseCodeCompletions(editor);
                    return true;
                case UiKey.UpArrow:
                case UiKey.DownArrow:
                case UiKey.PageUp:
                case UiKey.PageDown:
                    var delta = input.Key switch
                    {
                        UiKey.UpArrow => -1, UiKey.DownArrow => 1, UiKey.PageUp => -CompletionPageSize, _ => CompletionPageSize
                    };
                    menu.Focused = Math.Clamp(menu.Focused + delta, 0, list.Items.Count - 1);
                    menu.RevealFocused = true;
                    RequestFrameAt(_state.TimeSeconds);
                    return true;
            }
        }
        if (!selection.HasSelection && editor.SignatureState?.HandleKey(input) == true)
        {
            RequestFrameAt(_state.TimeSeconds);
            return true;
        }
        if (input.Key != UiKey.Enter || input.Modifiers != KeyModifiers.None)
            return false;
        var start = selection.HasSelection ? Math.Min(selection.Start, selection.End) : caret;
        var line = text.AsSpan(0, start);
        line = line[(line.LastIndexOf('\n') + 1)..];
        var indent = line.Length - line.TrimStart(' ').Length;
        var last = line.TrimEnd();
        if (editor.Options.Language != UiCodeLanguage.PlainText &&
            !last.IsEmpty && (last[^1] == '{' || editor.Options.Language == UiCodeLanguage.Yaml && last[^1] is ':' or '['))
            indent += editor.Options.IndentSize;
        var insert = "\n" + new string(' ', indent);
        changed |= InsertText(ref buffer, ref text, ref caret, ref selection, insert, editor.Options.MaxLength);
        return true;
    }

    private void CloseCodeCompletions(UiCodeEditor editor)
    {
        if (editor.Menu.Open) CancelMenuPopup(editor.Menu);
        editor.SuggestionSource = null;
        editor.Suggestions = null;
        editor.Choices = [];
        editor.SuppressSuggestions = true;
    }

    private static bool InsertCompletion(UiCodeEditor editor, UiTextEditBuffer buffer, ref string text, ref int caret,
        ref UiTextSelection selection, int index)
    {
        var list = editor.Suggestions;
        if (list is null || (uint)index >= (uint)list.Items.Count || editor.SuggestionSource != text || caret != editor.SuggestionCaret)
            return false;
        var item = list.Items[index];
        if (item.InsertText.Length > editor.Options.MaxLength - (text.Length - list.Length)) return false;
        if (!ApplyUserTextChange(buffer, ref text, ref caret, ref selection, list.Start, list.Start + list.Length, item.InsertText))
            return false;
        if (item.CaretOffset is { } relative)
        {
            caret = buffer.SnapTextElement(list.Start + relative);
            selection = new(caret, caret);
        }
        return true;
    }

    private int? OfferCodeCompletions(UiCodeEditor editor, string root, in UiMultilineInputLayout layout,
        in UiMultilineEditResult edit, ref string text)
    {
        var menu = editor.Menu;
        var caret = edit.CaretIndex;
        if (!edit.Active || !IsControlEnabled || editor.SuppressSuggestions || edit.Selection.HasSelection ||
            !string.IsNullOrEmpty(edit.CompositionText) || editor.Options.Completions is not { } provider ||
            (_leftMousePressed && !_pointerPressPreservesEditorFocus) || !IsHostWindowActive)
        {
            CloseCodeCompletions(editor);
            return null;
        }

        var typed = edit.Changed && (_charEvents.Count > 0 || edit.HadImeCommit ||
            _keyEvents.Any(k => k.IsDown && k.Key == UiKey.Backspace));
        var refresh = typed || editor.ExplicitRequest;
        if (!refresh && (!menu.Open || editor.SuggestionSource != text || editor.SuggestionCaret != caret))
        {
            CloseCodeCompletions(editor);
            return null;
        }
        if (refresh)
        {
            if (provider(CodeRequest(editor, text, caret, editor.ExplicitRequest)) is not { Items.Count: > 0 } list)
            {
                CloseCodeCompletions(editor);
                return null;
            }
            if (list.Start < 0 || list.Start > caret || list.Length < caret - list.Start || list.Length > text.Length - list.Start ||
                !IsBoundary(text, list.Start) || !IsBoundary(text, list.Start + list.Length))
                throw new ArgumentException("The completion range must contain the caret and align to valid character boundaries.");
            var choices = new UiMenuOption[list.Items.Count];
            for (var i = 0; i < choices.Length; i++)
            {
                var item = list.Items[i];
                ArgumentException.ThrowIfNullOrWhiteSpace(item.Label);
                ArgumentException.ThrowIfNullOrEmpty(item.InsertText);
                if (item.CaretOffset is int offset && ((uint)offset > (uint)item.InsertText.Length ||
                    !IsBoundary(item.InsertText, offset)))
                    throw new ArgumentOutOfRangeException(nameof(item.CaretOffset));
                choices[i] = new(i.ToString(CultureInfo.InvariantCulture), item.Label)
                    { SecondaryContent = item.Detail };
            }
            editor.Suggestions = list;
            editor.Choices = choices;
            editor.SuggestionSource = text;
            editor.SuggestionCaret = caret;
            menu.Focused = 0;
            menu.Prepare(ResolveCachedIdentifier(root, "##suggest", false), choices);
            menu.FocusOwnerId = menu.TriggerId = root;
        }

        var content = edit.VisualContent!.Value;
        var position = VisualCaret(editor.Owner.Lines, caret, new(content.X - edit.ScrollX, content.Y - edit.ScrollY), layout.LineHeight);
        var anchor = new UiRect(position.X, position.Y, 1, layout.LineHeight);
        if (IntersectRect(IntersectRect(content, CurrentClipRect), anchor) is not { Width: > 0, Height: > 0 })
        {
            CloseCodeCompletions(editor);
            return null;
        }
        var viewport = CodePopupViewport(layout.Field);
        var defaults = UiFluentMenuPresentation.DefaultOptions;
        var options = defaults with
        {
            MinimumWidth = 220, MaximumWidth = Math.Clamp(viewport.Width, 220, 420), ReducedMotion = true,
            Positioning = new()
            {
                Position = UiPopupPosition.BelowStart, TetherMode = UiPopupTetherMode.Disabled,
                FlipBoundary = viewport, OverflowBoundary = viewport
            },
            MaximumHeight = defaults.Padding * 2 + defaults.ItemHeight * CompletionPageSize
                + defaults.ItemSpacing * (CompletionPageSize - 1)
        };
        var widget = _accessibilityWidget;
        _accessibilityWidget = null;
        string? invoked;
        try
        {
            // A non-focusable popup provides normal menu measurement, collision handling,
            // scrolling and mouse input while the editor continues to own the caret and IME.
            invoked = RenderMenuPopup<UiFluentMenuPresentation>(menu.Root!, editor.Options.CompletionLabel,
                editor.Choices, options, menu, anchor, default, controlledOpen: refresh ? true : null,
                focusOnOpen: false, pointerOnly: true, focusedEditor: root);
        }
        finally { _accessibilityWidget = widget; }

        int? next = null;
        if (invoked is not null)
        {
            var buffer = _state.GetEditBuffer(root, text);
            var history = _state.GetHistory(root, text);
            var selection = edit.Selection;
            if (InsertCompletion(editor, buffer, ref text, ref caret, ref selection,
                int.Parse(invoked, CultureInfo.InvariantCulture)))
            {
                history.Push(text);
                next = caret;
            }
        }
        if (!menu.Open) CloseCodeCompletions(editor);
        return next;

        static bool IsBoundary(string value, int position) => position == value.Length || !char.IsLowSurrogate(value[position]);
    }
}
