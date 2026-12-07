using Duxel.Core;
using Duxel.Material3;

internal static class TextEditIntegrityTests
{
    internal static void Run(Action<bool, string> check)
    {
        RunDisplayTransformation(check);
        RunMultilineDisplayTransformation(check);
        var dirty = new UiTextEditBuffer("old");
        dirty.Replace(0, 3, "pending");
        dirty.Sync("old");
        check(dirty.Text == "old", "buffer Sync replaces dirty builder data even when the requested value equals the previous cache");
        foreach (var multiline in new[] { false, true })
        {
            var kind = multiline ? "multiline" : "single-line";
            void Verify(bool condition, string name) => check(condition, kind + " : " + name);
            using (var input = new Editor(multiline, "base"))
            {
                input.Type('x');
                input.Text = "remote";
                input.Frame();
                input.Key(UiKey.Z, KeyModifiers.Ctrl);
                Verify(input.Text == "remote" && input.Writes == 1, "external model replacement resets undo without notifying the binding");
            }
            using (var input = new Editor(multiline, "base"))
            {
                input.Type('x');
                input.Key(UiKey.Z, KeyModifiers.Ctrl);
                input.Text = "remote";
                input.Frame();
                input.Key(UiKey.Y, KeyModifiers.Ctrl);
                Verify(input.Text == "remote" && input.Writes == 2, "external model replacement invalidates stale redo");
            }
            using (var input = new Editor(multiline, "base"))
            {
                input.Type('x');
                input.Text = "remote";
                input.Frame();
                input.Select(input.Text.Length, input.Text.Length);
                input.Type('h');
                input.Key(UiKey.Z, KeyModifiers.Ctrl);
                Verify(input.Text == "remote", "new editing after external replacement undoes to the new model baseline");
            }
            using (var input = new Editor(multiline, "base"))
            {
                input.Type('x');
                input.Text = new(input.Text.ToCharArray());
                input.Frame();
                input.Key(UiKey.Z, KeyModifiers.Ctrl);
                Verify(input.Text == "base", "equal caller values preserve undo even when string identity changes");
            }
            using (var input = new Editor(multiline, "base"))
            {
                input.Type('x');
                input.QueueValue("api");
                input.Frame();
                input.Key(UiKey.Z, KeyModifiers.Ctrl);
                Verify(input.Text == "basex", "accessibility Value replacement remains an undoable editor transaction");
                input.Key(UiKey.Y, KeyModifiers.Ctrl);
                Verify(input.Text == "api", "accessibility Value replacement retains redo");
            }
            using (var input = new Editor(multiline, "base"))
            {
                input.Type('x');
                input.Text = "remote";
                input.QueueValue("api");
                input.Frame();
                input.Key(UiKey.Z, KeyModifiers.Ctrl);
                Verify(input.Text == "remote", "queued Value action starts from a simultaneous external model replacement");
            }
            using (var input = new Editor(multiline, "base"))
            {
                input.Type('x');
                input.QueueValue("api");
                input.Key(UiKey.Z, KeyModifiers.Ctrl);
                Verify(input.Text == "basex", "keyboard undo in the Value-action frame observes the API transaction first");
            }
            var cases = new (string Source, int Maximum, string Expected)[]
            {
                ("😀", 1, ""),
                ("ab😀c", 3, "ab"),
                ("e\u0301x", 1, ""),
                ("e\u0301x", 2, "e\u0301"),
                ("👩\u200d💻x", 4, ""),
                ("🇰🇷x", 3, ""),
                ("1\ufe0f\u20e3x", 2, ""),
                ("a\nb", 2, multiline ? "a\n" : "ab")
            };
            foreach (var item in cases)
            {
                using var input = new Editor(multiline, "", item.Maximum);
                input.Paste(item.Source);
                Verify(input.Text == item.Expected && ValidUtf16(input.Text) && input.Writes == (item.Expected.Length == 0 ? 0 : 1),
                    "bounded paste keeps a complete text-element prefix : " + item.Source + " / " + item.Maximum);
            }
            using (var input = new Editor(multiline, "abcd", 4))
            {
                input.Select(1, 3);
                input.Type('Z');
                Verify(input.Text == "aZd" && input.Writes == 1, "character input can replace selection at the maximum length");
            }
            using (var input = new Editor(multiline, "abcd", 4))
            {
                input.Select(1, 2);
                input.Paste("😀");
                Verify(input.Text == "abcd" && input.Writes == 0 && input.State.GetSelection(input.Id) == new UiTextSelection(1, 2),
                    "an element that cannot fit leaves both the value and selected range intact");
            }
            using (var input = new Editor(multiline, "", 1))
            {
                input.Type(0x1f600);
                Verify(input.Text.Length == 0 && input.Writes == 0, "a supplementary character event is rejected atomically when one UTF16 unit remains");
            }
            using (var input = new Editor(multiline, "", 2, emoji: true))
            {
                input.Type(0x1f600);
                Verify(input.Text == "😀" && input.Writes == 1, "a supplementary character event fits an exact UTF16 budget");
            }
            using (var input = new Editor(multiline, "", 1))
            {
                input.Commit("😀");
                input.Frame();
                Verify(input.Text.Length == 0 && input.Writes == 0,
                    "bounded committed IME input is consumed atomically without delayed replay");
            }
            using (var input = new Editor(multiline, "", 2))
            {
                input.Commit("e\u0301x");
                Verify(input.Text == "e\u0301" && input.Writes == 1,
                    "committed IME input retains a complete fitting text-element prefix");
                input.Key(UiKey.Z, KeyModifiers.Ctrl);
                Verify(input.Text.Length == 0, "bounded IME insertion remains undoable");
            }
            using (var input = new Editor(multiline, "base"))
            {
                input.Type('x');
                input.Text = "remote";
                input.Commit("!");
                input.Key(UiKey.Z, KeyModifiers.Ctrl);
                Verify(input.Text == "remote", "IME insertion after external replacement undoes to the new model baseline");
            }
            var rules = new UiTextInputRules(UiTextInputCharacters.LettersAndDigits, UiTextInputCase.Uppercase);
            using (var input = new Editor(multiline, "base", maximum: 10, materialOptions: new(InputRules: rules)))
            {
                input.Type('x');
                Verify(input.Text == "baseX" && input.Writes == 1, "Material rules uppercase typed input and preserve the caller's original text");
                input.Select(0, input.Text.Length);
                input.Paste("a!");
                Verify(input.Text == "baseX" && input.State.GetSelection(input.Id) == new UiTextSelection(0, 5) && input.Writes == 1,
                    "Rejecting paste leaves the binding and selection untouched");
                input.Paste("ab3");
                Verify(input.Text == "AB3", "The same rules transform valid pasted input before the binding is written");
                input.Key(UiKey.Z, KeyModifiers.Ctrl);
                Verify(input.Text == "baseX", "Undo returns to the previous accepted value, including its original casing");
                input.Key(UiKey.Y, KeyModifiers.Ctrl);
                Verify(input.Text == "AB3", "Redo restores the accepted value");
                input.Select(3, 3);
                input.Commit("한c");
                Verify(input.Text == "AB3한C", "IME commit runs the same filter and preserves Hangul");
                input.Commit("한?");
                Verify(input.Text == "AB3한C", "A rejected IME commit does not change the value");
                input.QueueValue("zn7");
                input.Frame();
                Verify(input.Text == "ZN7" && input.State.GetCursor(input.Id, 0) == 3,
                    "Accessibility SetValue applies the input filter and publishes its selection");
                input.QueueEdit(0, 1, "k");
                input.Frame();
                Verify(input.Text == "KN7", "Accessibility range replacement uses the same filter");
                input.QueueValue("z!");
                input.Frame();
                Verify(input.Text == "KN7", "Accessibility SetValue cannot bypass rejection");
                input.QueueEdit(0, 1, "?");
                input.Frame();
                Verify(input.Text == "KN7", "Accessibility range replacement cannot bypass rejection");
                input.Text = "external!";
                input.Frame();
                Verify(input.Text == "external!", "Programmatic assignment bypasses the user-input filter");
            }
            var callbackOptions = new Material3TextFieldOptions
            {
                InputTransformation = static (in UiTextInputChange edit) => edit.Replacement.Length == 0 ? null
                    : new UiTextInputResult(edit.ProposedText.Replace("-", string.Empty, StringComparison.Ordinal), new(1, 1)),
            };
            using (var input = new Editor(multiline, "Q", maximum: 3, materialOptions: callbackOptions))
            {
                input.Paste("-12-");
                Verify(input.Text == "Q12" && input.State.GetSelection(input.Id) == new UiTextSelection(1, 1),
                    "A callback may rewrite a paste before capacity checking and set the final caret");
                input.ClipboardText = "sentinel";
                input.Select(0, 1);
                input.Key(UiKey.X, KeyModifiers.Ctrl);
                Verify(input.Text == "Q12" && input.ClipboardText == "sentinel", "Rejecting Cut leaves the binding, selection and clipboard intact");
                input.Key(UiKey.Backspace);
                Verify(input.Text == "Q12" && input.State.GetSelection(input.Id) == new UiTextSelection(0, 1),
                    "Rejecting Backspace preserves the selection");
                input.Select(1, 1);
                input.Type('z');
                Verify(input.Text == "Q12", "Even custom transformed text must fit the field's maximum length");
            }
        }
    }

    private static void RunDisplayTransformation(Action<bool, string> check)
    {
        var options = new Material3TextFieldOptions(DisplayGrouping: new(2, " - "));
        using var editor = new Editor(false, "abcd", materialOptions: options);
        editor.Frame();
        var layout = editor.TextLayout;
        var projection = layout.Content.DisplayProjection!;
        check(editor.Text == "abcd" && editor.Writes == 0 && editor.AccessibleValue == "ab - cd"
            && layout.Content.Text == projection.Text && layout.Content.SourceText == "abcd",
            "Material display transformations publish the rendered value and preserve the source binding");
        var before = layout.GetRangeExtents(1, 2);
        var after = layout.GetRangeExtents(5, 6);
        var gap = after.X - (before.X + before.Width);
        check(gap > 4, "Accessibility ranges align with the rendered letters on both sides of a visual separator");
        var separator = layout.GetCharacterExtents(3);
        check(separator.Width > 0 && separator.X > before.X && separator.X < after.X,
            "The inserted separator exposes its own accessible character geometry");
        editor.QueueSelection(3, 4);
        editor.Frame();
        check(editor.State.GetCursor(editor.Id, -1) == 2 && !editor.AccessibleText.HasSelection,
            "An accessible selection inside an inserted separator collapses to the source boundary");

        editor.Select(1, 1);
        editor.Key(UiKey.RightArrow);
        var separatorStop = editor.State.GetCursor(editor.Id, -1);
        editor.Key(UiKey.RightArrow);
        var next = editor.State.GetCursor(editor.Id, -1);
        editor.Key(UiKey.LeftArrow);
        check(separatorStop == 2 && next == 3 && editor.State.GetCursor(editor.Id, -1) == 2,
            "Arrows traverse source boundaries without stopping inside a multi-character visual separator");
        editor.Click(new(before.X + before.Width + gap / 2, before.Y + before.Height / 2));
        check(editor.State.GetCursor(editor.Id, -1) == 2, "Clicking inside the visual separator selects its source boundary");
        editor.Key(UiKey.Delete);
        check(editor.Text == "abd" && editor.TextLayout.Content.Text == "ab - d", "Delete edits a source character, then projects the new value");
        editor.Key(UiKey.Z, KeyModifiers.Ctrl);
        editor.Key(UiKey.A, KeyModifiers.Ctrl);
        editor.Key(UiKey.C, KeyModifiers.Ctrl);
        check(editor.Text == "abcd" && editor.ClipboardText == "ab - cd", "Copy uses the same displayed value while undo restores the source");
        editor.Select(2, 2);
        editor.Preview("ㅎ");
        check(editor.TextLayout.HasComposition && editor.TextLayout.Content.Text == "ab - cd",
            "IME preedit stays outside the committed accessible text");
        editor.Commit("한");
        check(editor.Text == "ab한cd" && editor.TextLayout.Content.Text == "ab - 한c - d",
            "A Hangul IME commit edits the source and regroups complete text elements");
        editor.QueueEdit(5, 6, "Z");
        editor.Frame();
        check(editor.Text == "abZcd" && editor.TextLayout.Content.Text == "ab - Zc - d",
            "Accessible range edits map shown offsets into the source and publish the refreshed value");

        var customOptions = new Material3TextFieldOptions
        {
            DisplayTransformation = static text => text == "abcd" ? [new(0, 0, "("), new(1, 2, "XYZ"), new(3, 1, "")] : [],
        };
        using var custom = new Editor(false, "abcd", materialOptions: customOptions);
        custom.Frame();
        var transformed = custom.TextLayout.Content.DisplayProjection!;
        check(custom.Text == "abcd" && transformed.Text == "(aXYZ" && transformed.Source(2) == 1
            && transformed.Source(4) == 3 && transformed.Source(5) == 4,
            "C# display edits insert, replace, or remove text while mapping visual positions to the original range boundaries");
        custom.QueueEdit(3, 4, "Q");
        custom.Frame();
        check(custom.Text == "aQd", "Editing part of a displayed replacement applies to the entire underlying range and leaves hidden trailing text");

        using var hidden = new Editor(false, "hide", materialOptions: new()
        {
            DisplayTransformation = static text => text.Length == 0 ? [] : [new(0, text.Length, "")],
        });
        check(hidden.AccessibleValue == "", "An entirely hidden display still has a source value");
        hidden.QueueEdit(0, 0, "next", replacesAll: true);
        hidden.Frame();
        check(hidden.Text == "next" && hidden.AccessibleValue == "", "Replacing an empty display value can replace all hidden source text");
        hidden.QueueEdit(0, 0, "stale", replacesAll: true);
        hidden.Text = "external";
        hidden.Frame();
        check(hidden.Text == "external" && hidden.AccessibleValue == "",
            "A changed source invalidates an accessible edit even when the displayed string stays the same");

        using var unicode = new Editor(false, "abcd", emoji: true, materialOptions: new(DisplayGrouping: new(2, "💡")));
        var displayed = unicode.AccessibleText.Content;
        check(displayed.Text == "ab💡cd" && displayed.CharacterCount == 5 && displayed.GetUtf16Offset(3) == 4,
            "An inserted supplementary scalar occupies one accessible character and two UTF16 units");
        unicode.QueueEdit(displayed.GetUtf16Offset(3), displayed.GetUtf16Offset(4), "z");
        unicode.Frame();
        check(unicode.Text == "abzd" && unicode.AccessibleValue == "ab💡zd",
            "An accessible edit after a supplementary separator targets the source character");

        editor.Text = new string('W', 35);
        editor.Select(0, 0);
        editor.Frame();
        var end = editor.AccessibleText.Content.Text.Length;
        editor.QueueScroll(end - 1, end);
        editor.Frame();
        var scrolled = editor.TextLayout;
        check(scrolled.GetCharacterExtents(scrolled.Content.CharacterCount - 1).X < scrolled.ClipBounds.X + scrolled.ClipBounds.Width
            && editor.State.GetScrollX(editor.Id) > 0 && editor.State.GetCursor(editor.Id, -1) == 0,
            "An accessible scroll reveals the displayed end without moving the source caret");
    }
    private static void RunMultilineDisplayTransformation(Action<bool, string> check)
    {
        var options = new Material3TextFieldOptions(DisplayGrouping: new(2, " - "));
        using var editor = new Editor(true, "abcd\nefgh", materialOptions: options);
        editor.Frame();
        var layout = editor.TextLayout;
        var formatter = editor.State.GetEditBuffer(editor.Id, editor.Text).DisplayFormatter!;
        check(layout.LineCount == 2 && formatter.Project(editor.Text)!.Text == "ab - cd\nef - gh"
            && layout.Content.Text == "ab - cd\nef - gh" && editor.Writes == 0,
            "Multiline grouping restarts at source newlines in both the rendered and accessible text");

        editor.Select(1, 1);
        editor.Key(UiKey.DownArrow);
        var secondLine = editor.State.GetCursor(editor.Id, -1);
        editor.Key(UiKey.UpArrow);
        check(secondLine == 6 && editor.State.GetCursor(editor.Id, -1) == 1,
            "Up and Down retain the horizontal position across formatted hard lines");

        editor.Select(5, 5);
        editor.Key(UiKey.RightArrow);
        editor.Key(UiKey.RightArrow);
        var left = editor.State.GetCursor(editor.Id, -1);
        editor.Key(UiKey.RightArrow);
        check(left == 7 && editor.State.GetCursor(editor.Id, -1) == 8,
            "Multiline arrows skip the complete inserted separator");

        var before = layout.GetCharacterExtents(9);
        var after = layout.GetCharacterExtents(13);
        var gap = after.X - (before.X + before.Width);
        check(gap > 4 && before.Y == after.Y, "Accessible character boxes describe the separator gap on the second line");
        editor.QueueSelection(13, 15);
        editor.Frame();
        check(editor.State.GetSelection(editor.Id) == new UiTextSelection(7, 9)
            && editor.AccessibleText is { AnchorUtf16: 13, CaretUtf16: 15 },
            "Accessibility selects the corresponding source characters and reports the second-line display offsets");
        editor.Click(new(before.X + before.Width + gap / 2, before.Y + before.Height / 2));
        check(editor.State.GetCursor(editor.Id, -1) == 7, "Clicking the formatted gap on the second line selects the corresponding source boundary");
        editor.Key(UiKey.Delete);
        check(editor.Text == "abcd\nefh", "Deletion beside a displayed separator removes the original character only");

        editor.Select(2, 2);
        editor.Preview("ㅎ");
        check(editor.TextLayout.HasComposition && editor.TextLayout.Content.Text == "ab - cd\nef - h",
            "Preedit combines visually with the multiline projection while semantic text stays committed");
        editor.Commit("한");
        check(editor.Text == "ab한cd\nefh" && formatter.Project(editor.Text)!.Text == "ab - 한c - d\nef - h",
            "A Korean IME commit regroups a multiline input without grouping across the original newline");

        editor.Text = new string('A', 69);
        editor.Frame();
        editor.Key(UiKey.End, KeyModifiers.Ctrl);
        var wrapped = editor.TextLayout;
        var last = wrapped.GetCharacterExtents(wrapped.Content.CharacterCount - 1);
        check(wrapped.LineCount > 4 && editor.State.GetScrollY(editor.Id) > 0 && last.Y < wrapped.ClipBounds.Y + wrapped.ClipBounds.Height
            && wrapped.Content.Text.Length == 171 && wrapped.GetLine(wrapped.LineCount - 1).End == 171,
            "Wrapping and scrolling align accessible line offsets with the displayed characters");

        using var projectionOnly = new Editor(true, "abcd\nefgh", materialOptions: new()
        {
            DisplayTransformation = static text => text == "abcd\nefgh" ? [new(0, 0, ">"), new(6, 2, "XYZ")] : [],
        });
        projectionOnly.Frame();
        var custom = projectionOnly.State.GetEditBuffer(projectionOnly.Id, projectionOnly.Text).DisplayFormatter!.Project(projectionOnly.Text)!;
        check(custom.Text == ">abcd\neXYZh" && projectionOnly.AccessibleValue == custom.Text
            && projectionOnly.TextLayout.GetCharacterExtents(0).Width > 0,
            "The multiline C# callback can prepend and replace visible text without changing the source value");
    }

    private static bool ValidUtf16(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            if (char.IsHighSurrogate(text[index]))
            {
                if (++index >= text.Length || !char.IsLowSurrogate(text[index]))
                    return false;
            }
            else if (char.IsLowSurrogate(text[index]))
                return false;
        }
        return true;
    }
    private sealed class Editor : IDisposable
    {
        private readonly UiContext _context;
        private readonly UiAccessibilityTree _tree = new();
        private readonly Clipboard _clipboard = new();
        private readonly Ime _ime = new();
        private readonly UiWidget _widget;
        private readonly UiInputState _idle = new(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        internal string Text;
        internal int Writes;
        internal string Id
        {
            get;
        }
        internal UiState State => _context.State;
        internal UiAccessibilityTextLayout TextLayout => _tree.TryGet(Id, out var entry) && entry.Node.TextLayout is { } layout
            ? layout : throw new InvalidOperationException("The editor has no accessible text layout.");
        internal UiAccessibilityTextInfo AccessibleText => _tree.TryGet(Id, out var entry) && entry.Node.TextInfo is { } text
            ? text : throw new InvalidOperationException("The editor has no accessible text state.");
        internal string? AccessibleValue => _tree.TryGet(Id, out var entry) ? entry.Node.Value : null;
        internal string ClipboardText { get => _clipboard.Text; set => _clipboard.Text = value; }
        internal Editor(bool multiline, string initial, int maximum = 256, bool emoji = false,
            Material3TextFieldOptions? materialOptions = null)
        {
            Text = initial;
            _context = new(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
            if (emoji)
                ControlFontFixture.ConfigureEmoji(_context);
            else
                ControlFontFixture.Configure(_context);
            _context.SetAccessibilityTree(_tree);
            _context.SetClipboard(_clipboard);
            var binding = new UiBinding<string>(() => Text, next => { Text = next; Writes++; });
            _widget = materialOptions is not null
                ? Material.OutlinedTextField("Editor", binding,
                    multiline ? materialOptions with { LineLimits = new(2, 4) } : materialOptions, maximum, 180)
                : multiline ? Fluent.Textarea("Editor", binding, maximum, 180, 80) : Fluent.Input("Editor", binding, maximum, 180);
            Frame();
            Id = _tree.Root.First!;
            State.ActiveId = State.FocusedId = Id;
            Select(Text.Length, Text.Length);
        }
        internal void Frame(UiInputState? input = null)
        {
            _context.NewFrame(new(1f / 60, new(320, 240), new(1, 1)), input ?? _idle, new(0, 0, 320, 240), UiTextSettings.Default);
            _context.Render(new Screen(ui =>
            {
                ui.EnableRootViewportContentLayout(contentPadding: 0);
                ui.SetCursorScreenPos(new(20, 20));
                _widget.Render(ui);
            }));
            using var draw = _context.GetDrawData();
        }
        internal void Select(int start, int end)
        {
            State.SetSelection(Id, new(start, end));
            State.SetCursor(Id, end);
        }
        internal void Type(int scalar) => Frame(_idle with { CharEvents = [new((uint)scalar)] });
        internal void Click(UiVector2 point)
        {
            Frame(new(point, true, false, true, false, false, false, 0, 0, [], [], default, default));
            Frame(new(point, false, false, false, true, false, false, 0, 0, [], [], default, default));
        }
        internal void Key(UiKey key, KeyModifiers modifiers = default) => Frame(_idle with
        {
            KeyEvents = [new(key, true, modifiers), new(key, false, modifiers)],
            Modifiers = modifiers
        });
        internal void Paste(string source)
        {
            _clipboard.Text = source;
            Key(UiKey.V, KeyModifiers.Ctrl);
        }
        internal void Commit(string source)
        {
            _ime.Target = Id;
            _ime.Pending = source;
            _ime.Preedit = null;
            _context.SetImeHandler(_ime);
            Frame();
        }
        internal void Preview(string source)
        {
            _ime.Target = Id;
            _ime.Preedit = source;
            _context.SetImeHandler(_ime);
            Frame();
        }
        internal void QueueValue(string value)
        {
            _tree.TryGet(Id, out var entry);
            if (_tree.RequestAction(Id, entry.RuntimeId, UiAccessibilityAction.SetValue, value, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Value action was not queued.");
        }
        internal void QueueSelection(int anchor, int caret)
        {
            _tree.TryGet(Id, out var entry);
            var selection = new UiAccessibilityTextInfo(AccessibleText.Content, caret, anchor, true, true);
            if (_tree.RequestTextSelection(Id, entry.RuntimeId, selection, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Text selection was not queued.");
        }
        internal void QueueScroll(int start, int end)
        {
            _tree.TryGet(Id, out var entry);
            var scroll = new UiAccessibilityTextScroll(AccessibleText.Content, start, end);
            if (_tree.RequestTextScroll(Id, entry.RuntimeId, scroll, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Text scroll was not queued.");
        }
        internal void QueueEdit(int start, int end, string replacement, bool replacesAll = false)
        {
            _tree.TryGet(Id, out var entry);
            var edit = new UiAccessibilityTextEdit(entry.Node.TextInfo!.Content, UiAccessibilityTextEditKind.Replace,
                start, end, replacement) { ReplacesAll = replacesAll };
            if (_tree.RequestTextEdit(Id, entry.RuntimeId, edit, wait: false) != UiAccessibilityResult.Success)
                throw new InvalidOperationException("Text edit was not queued.");
        }
        public void Dispose()
        {
            _widget.Dispose();
            _context.Dispose();
            _tree.Dispose();
        }
    }
    private sealed class Clipboard : IUiClipboard
    {
        internal string Text = "";
        public string GetText() => Text;
        public void SetText(string text) => Text = text;
    }
    private sealed class Ime : IUiImeHandler
    {
        internal string? Pending, Target, Preedit;
        public string? ConsumeCommittedText(string inputId)
        {
            if (Target != inputId)
                return null;
            var result = Pending;
            Pending = null;
            return result;
        }
        public void ReleaseInput(string inputId) => _ = ConsumeCommittedText(inputId);
        public string? ConsumeRecentCommittedText() => null;
        public string? GetCompositionText() => Preedit;
        public void SetCompositionOwner(string? inputId)
        {
        }
        public void SetCaretRect(UiRect caretRect, UiRect inputRect, float fontPixelHeight, float fontPixelWidth)
        {
        }
    }
    private sealed class Screen(Action<UiImmediateContext> draw) : UiScreen
    {
        public override void Render(UiImmediateContext ui) => draw(ui);
    }
}
