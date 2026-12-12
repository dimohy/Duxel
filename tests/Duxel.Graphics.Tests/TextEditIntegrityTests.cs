using Duxel.Core;
using Duxel.Material3;

internal static class TextEditIntegrityTests
{
    internal static void Run(Action<bool, string> check)
    {
        RunDisplayTransformation(check);
        RunMultilineDisplayTransformation(check);
        RunDisplayRangeDeletion(check);
        RunDisplayStyling(check);
        RunDisplayParagraphStyling(check);
        RunEditorParagraphDefaults(check);
        RunParagraphCaretAndVerticalMetrics(check);
        RunDiscretionaryHyphenEditing(check);
        RunLocaleLineBreakOptions(check);
        RunContentParagraphDirection(check);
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
        var beforeSeparator = ReadCaret(editor);
        editor.Key(UiKey.RightArrow);
        var afterSeparator = ReadCaret(editor);
        editor.Key(UiKey.RightArrow);
        var next = ReadCaret(editor);
        editor.Key(UiKey.LeftArrow);
        var reverseAfter = ReadCaret(editor);
        editor.Key(UiKey.LeftArrow);
        check(beforeSeparator == (2, 2) && afterSeparator == (2, 5) && next == (3, 6)
              && reverseAfter == (2, 5) && ReadCaret(editor) == (2, 2),
            "Single-line arrows visit both visual separator edges at the same source offset");
        editor.Key(UiKey.Delete);
        check(editor.Text == "abcd" && ReadCaret(editor) == (2, 2),
            "Delete at the leading edge of an inserted separator preserves the source");
        editor.Click(new(before.X + before.Width + gap * .85f, before.Y + before.Height / 2));
        check(ReadCaret(editor) == (2, 5), "Clicking near the trailing edge of a separator preserves its display position");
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
        var left = ReadCaret(editor);
        editor.Key(UiKey.RightArrow);
        var right = ReadCaret(editor);
        editor.Key(UiKey.RightArrow);
        check(left == (7, 10) && right == (7, 13) && ReadCaret(editor) == (8, 14),
            "Multiline arrows visit both visual separator edges at the same source offset");

        var before = layout.GetCharacterExtents(9);
        var after = layout.GetCharacterExtents(13);
        var gap = after.X - (before.X + before.Width);
        check(gap > 4 && before.Y == after.Y, "Accessible character boxes describe the separator gap on the second line");
        editor.QueueSelection(13, 15);
        editor.Frame();
        check(editor.State.GetSelection(editor.Id) == new UiTextSelection(7, 9)
            && editor.AccessibleText is { AnchorUtf16: 13, CaretUtf16: 15 },
            "Accessibility selects the corresponding source characters and reports the second-line display offsets");
        editor.Click(new(before.X + before.Width + gap * .15f, before.Y + before.Height / 2));
        check(ReadCaret(editor) == (7, 10), "Clicking near the leading edge on the second line preserves its display position");
        editor.Key(UiKey.Delete);
        check(editor.Text == "abcd\nefgh", "Multiline Delete preserves the source at the leading edge of an inserted separator");
        editor.Key(UiKey.RightArrow);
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

    private static (int Source, int Display) ReadCaret(Editor editor) =>
        (editor.State.GetCursor(editor.Id, -1), editor.AccessibleText.CaretUtf16);

    private static void RunDisplayRangeDeletion(Action<bool, string> check)
    {
        foreach (var multiline in new[] { false, true })
        {
            var layout = multiline ? "multiline" : "single line";
            using var replacement = new Editor(multiline, "abcdef", materialOptions: new()
            {
                DisplayTransformation = text => text.Length < 4 ? [] : [new(1, 3, "XYZ")]
            });
            replacement.Select(1, 1);
            replacement.Key(UiKey.RightArrow);
            check(ReadCaret(replacement) == (4, 4), $"A displayed replacement acts as one caret step ({layout})");
            replacement.Key(UiKey.Backspace);
            check(replacement.Text == "aef" && ReadCaret(replacement) == (1, 1),
                $"Backspace removes the source behind a displayed replacement ({layout})");

            using var hidden = new Editor(multiline, "abcdef", materialOptions: new()
            {
                DisplayTransformation = text => text.Length < 4 ? [] : [new(1, 3, "")]
            });
            hidden.Select(0, 0);
            hidden.Key(UiKey.RightArrow);
            check(ReadCaret(hidden) == (4, 1), $"Arrows move directly across a hidden source range ({layout})");
            hidden.Key(UiKey.Delete);
            check(hidden.Text == "af" && ReadCaret(hidden) == (1, 1),
                $"Delete covers a hidden source range and the next displayed grapheme ({layout})");
        }
    }

    private static void RunDisplayStyling(Action<bool, string> check)
    {
        var ink = new UiColor(211, 47, 47);
        foreach (var multiline in new[] { false, true })
        {
            var kind = multiline ? "multiline" : "single line";
            var layout = new UiTextInputLayoutState();
            using var editor = new Editor(multiline, "ABCD", materialOptions: new()
            {
                TextLayoutState = layout,
                DisplayStyling = text => text.Length < 3 ? [] :
                    [new(1, 3, new(FontSize: 27, Weight: UiTextWeight.Bold, Color: ink))],
            });
            var row = layout.Result!.Lines[0];
            var hasGeometry = row.TryGetCaretX(0, out var a) && row.TryGetCaretX(1, out var b) &&
                row.TryGetCaretX(2, out var c) && c - b > b - a;
            check(hasGeometry && editor.Text == "ABCD" && editor.Writes == 0 && editor.AccessibleValue == "ABCD",
                $"Display styles measure the formatted glyphs without modifying the bound text ({kind})");

            editor.Select(2, 2);
            editor.Preview("ㅎ");
            check(layout.Result!.DisplayedLength == 5 && editor.TextLayout.HasComposition && editor.AccessibleValue == "ABCD",
                $"Display styles keep the rendered IME preview out of the committed text ({kind})");
            editor.Commit("한");
            check(editor.Text == "AB한CD" && editor.AccessibleValue == "AB한CD",
                $"Committing IME input refreshes the styled display from the source ({kind})");
        }
    }

    private static void RunDisplayParagraphStyling(Action<bool, string> check)
    {
        foreach (var multiline in new[] { false, true })
        {
            var kind = multiline ? "multiline" : "single line";
            var layout = new UiTextInputLayoutState();
            using var editor = new Editor(multiline, "ABCD", materialOptions: new()
            {
                TextLayoutState = layout,
                DisplayParagraphStyling = text => multiline
                    ? [new(1, text.Length - 1, new(UiParagraphAlignment.Right, 36))]
                    : [new(0, text.Length, new(UiParagraphAlignment.Right, 36))],
            });
            var result = layout.Result!;
            var row = result.Lines[multiline ? 1 : 0];
            check(result.Lines.Count == (multiline ? 3 : 1) && row.Bounds.Height == 36 &&
                MathF.Abs(row.Bounds.X + row.Bounds.Width - result.ViewportSize.X) < .03f &&
                editor.AccessibleValue == "ABCD" && editor.Writes == 0,
                $"Paragraph display styling sets geometry without inserting characters in the binding ({kind})");

            editor.Select(2, 2);
            editor.Preview("ㅎ");
            check(layout.Result!.DisplayedLength == 5 && editor.TextLayout.HasComposition &&
                layout.Result.Lines[multiline ? 1 : 0].Bounds.Height == 36 && editor.AccessibleValue == "ABCD",
                $"Paragraph display styling keeps preedit in the formatted layout ({kind})");
            editor.Commit("한");
            check(editor.Text == "AB한CD" && editor.AccessibleValue == "AB한CD" && editor.Writes == 1,
                $"Paragraph display styling preserves the source location of committed IME input ({kind})");
        }
    }

    private static void RunEditorParagraphDefaults(Action<bool, string> check)
    {
        foreach (var multiline in new[] { false, true })
        {
            var layout = new UiTextInputLayoutState();
            var style = new Material3TextFieldTextStyle()
            {
                ParagraphStyle = new(UiParagraphAlignment.Right, 36)
                {
                    TextDirection = UiTextParagraphDirection.Rtl,
                },
            };
            using var editor = new Editor(multiline, "ABCD", materialOptions: new()
            {
                TextLayoutState = layout,
                TextStyle = style,
            });
            var row = layout.Result!.Lines[0];
            check(row.Bounds.Height == 36 && row.ParagraphRightToLeft == true &&
                MathF.Abs(row.Bounds.X + row.Bounds.Width - layout.Result.ViewportSize.X) < .03f,
                $"Editor paragraph options reach native alignment and direction (multiline: {multiline})");
            editor.Select(2, 2);
            editor.Preview("ㅎ");
            check(layout.Result!.DisplayedLength == 5 && layout.Result.Lines[0].Bounds.Height == 36 &&
                layout.Result.Lines[0].ParagraphRightToLeft == true && editor.AccessibleValue == "ABCD",
                $"Editor paragraph options remain active during IME preedit (multiline: {multiline})");
            editor.Commit("한");
            check(editor.Text == "AB한CD" && editor.Writes == 1,
                $"IME commit preserves its original source offset with paragraph options (multiline: {multiline})");

            var overrideLayout = new UiTextInputLayoutState();
            using var overridden = new Editor(multiline, "ABCD", materialOptions: new()
            {
                TextLayoutState = overrideLayout,
                TextStyle = style,
                DisplayParagraphStyling = text => [new(0, text.Length, new(UiParagraphAlignment.Left))],
            });
            var overrideRow = overrideLayout.Result!.Lines[0];
            check(overrideRow.Bounds.X == 0 && overrideRow.Bounds.Height == 36 && overrideRow.ParagraphRightToLeft == true,
                $"Display styling overrides alignment while inheriting the field's height and direction (multiline: {multiline})");
        }
    }

    private static void RunParagraphCaretAndVerticalMetrics(Action<bool, string> check)
    {
        foreach (var multiline in new[] { false, true })
        {
            var kind = multiline ? "multiline" : "single line";
            var layout = new UiTextInputLayoutState();
            using var editor = new Editor(multiline, "ABC", materialOptions: new()
            {
                TextLayoutState = layout,
                DisplayParagraphStyling = text => [new(0, text.Length, new(UiParagraphAlignment.End, RightToLeft: true))],
            });
            var row = layout.Result!.Lines[0];
            check(row.TryGetCaretX(0, out var start) && MathF.Abs(start - row.Bounds.X - row.Bounds.Width) < .03f &&
                row.TryGetCaretX(3, out var end) && MathF.Abs(end - row.Bounds.X) < .03f,
                $"Explicit RTL keeps the primary carets at the RTL paragraph edges ({kind})");
            var interior = editor.TextLayout.GetRangeExtents(1, 1);
            editor.Click(new(interior.X, interior.Y + interior.Height / 2));
            check(ReadCaret(editor) == (1, 1), $"A click still resolves to the source inside the Latin run ({kind})");
            editor.Key(UiKey.RightArrow);
            check(ReadCaret(editor) == (0, 0), $"Material Right Arrow moves toward the start in an RTL paragraph, including inside a Latin run ({kind})");
            editor.Key(UiKey.LeftArrow, KeyModifiers.Shift);
            check(editor.AccessibleText.AnchorUtf16 == 0 && editor.AccessibleText.CaretUtf16 == 1,
                $"Material Shift+Left Arrow extends the selection by one source character in an RTL paragraph ({kind})");

            using var mixed = new Editor(multiline, "AB-12 אבג (7) XY", materialOptions: new()
            {
                TextStyle = new() { ParagraphStyle = new(RightToLeft: false) },
            }, width: 300);
            var hebrew = mixed.TextLayout.GetRangeExtents(7, 8);
            var digit = mixed.TextLayout.GetRangeExtents(11, 12);
            check(digit.X + digit.Width < hebrew.X,
                $"The parenthesized digit follows the RTL run's visual ordering ({kind})");
            mixed.Click(new(hebrew.X + hebrew.Width / 4, hebrew.Y + hebrew.Height / 2));
            check(ReadCaret(mixed) == (8, 8), $"A click on the left of a Hebrew letter chooses its next source boundary ({kind})");
        }

        var rtlLayout = new UiTextInputLayoutState();
        var rtlOptions = new Material3TextFieldOptions
        {
            TextLayoutState = rtlLayout,
            TextStyle = new() { ParagraphStyle = new(RightToLeft: true) },
        };
        foreach (var multiline in new[] { false, true })
        {
            using var rtlSpaces = new Editor(multiline, multiline ? "אב  \u2028AB" : "אב  ", materialOptions: rtlOptions);
            var result = rtlLayout.Result!;
            var row = result.Lines[0];
            var layout = rtlSpaces.TextLayout;
            var ink = layout.GetRangeExtents(0, 2);
            var spaces = layout.GetRangeExtents(2, 4);
            var edge = layout.GetRangeExtents(4, 4);
            check(row.End == 4 && (!multiline || result.Lines[1].Start == 5) && row.TryGetCaretX(0, out var start) &&
                MathF.Abs(start - result.ViewportSize.X) < .05f &&
                MathF.Abs(row.Bounds.X + row.Bounds.Width - start) < .05f &&
                MathF.Abs(ink.X - spaces.X - spaces.Width) < .05f &&
                spaces.Width > 0 && MathF.Abs(edge.X - spaces.X) < .05f,
                $"RTL trailing spaces keep their selection width without moving the visible right edge (multiline: {multiline})");
            rtlSpaces.Click(new(edge.X, edge.Y + edge.Height / 2));
            check(ReadCaret(rtlSpaces) == (4, 4), $"An RTL trailing-space click places the caret at the line end (multiline: {multiline})");
        }

        var metrics = new UiTextInputLayoutState();
        var wrapped = new PlatformTextLineGeometry(27, [0, 11, 22, 27],
            [new(0, 1, 0, 11, 0), new(1, 1, 11, 11, 0), new(2, 1, 22, 5, 0)])
            .WithCollapsedTrailingSpaces(2, rightToLeft: false);
        check(wrapped.HitTestPrimaryCaret(30) is { Position: 2, X: 22 } && wrapped.HitTestPrimaryCaret(4).Position == 0 &&
            wrapped.CaretX(3) == 22 && wrapped.SelectionFragments(2, 3).Length == 0,
            "The primary pointer and selection use the visible line edge at collapsed wrap whitespace");

        var wrapLayout = new UiTextInputLayoutState();
        const string wrappingText = "AB AB AB AB AB AB\u2028end";
        using (var wrapping = new Editor(true, wrappingText, materialOptions: new()
        {
            TextLayoutState = wrapLayout,
            TextStyle = new() { ParagraphStyle = new(RightToLeft: false) },
        }, width: 95))
        {
            var rows = wrapLayout.Result!.Lines;
            var row = rows.Zip(rows.Skip(1)).Select(pair => pair.First.End == pair.Second.Start
                ? pair.First : default).FirstOrDefault(candidate => candidate.End > candidate.Start &&
                    wrappingText[candidate.End - 1] == ' ');
            var softEnd = row.End;
            var layout = wrapping.TextLayout;
            check(softEnd > 0 && row.TryGetCaretX(softEnd - 1, out var before) && row.TryGetCaretX(softEnd, out var after) &&
                MathF.Abs(before - after) < .05f && layout.GetRangeExtents(softEnd - 1, softEnd).Width < .05f &&
                wrapping.AccessibleValue == wrappingText,
                "An automatic wrap collapses trailing-space geometry and keeps the original space");
        }

        using var trimmed = new Editor(true, "AB\nCD\nEF", materialOptions: new()
        {
            TextLayoutState = metrics,
            DisplayParagraphStyling = text => [new(0, text.Length, new(LineHeight: 40)
            {
                LineHeightStyle = new(UiLineHeightAlignment.Center, UiLineHeightTrim.Both),
            })],
        });
        var lines = metrics.Result!.Lines;
        check(lines.Count == 3 && lines[0].Bounds.Height < 40 && lines[1].Bounds.Height == 40 &&
            lines[2].Bounds.Height < 40 && MathF.Abs(lines[1].Baseline - lines[0].Baseline - 40) < .03f &&
            MathF.Abs(lines[2].Baseline - lines[1].Baseline - 40) < .03f,
            "Paragraph trimming removes outer space without changing the baseline intervals");
        var hit = trimmed.TextLayout.GetRangeExtents(4, 4);
        trimmed.Click(new(hit.X, hit.Y + hit.Height / 2));
        trimmed.Type('!');
        check(trimmed.Text == "AB\nC!D\nEF", "Click and type use the line position after paragraph trimming");
    }

    private static void RunDiscretionaryHyphenEditing(Action<bool, string> check)
    {
        VerifyDiscretionaryHyphenEditing(check, useCallback: true);
        VerifyDiscretionaryHyphenEditing(check, useCallback: false);
    }

    private static void VerifyDiscretionaryHyphenEditing(Action<bool, string> report, bool useCallback)
    {
        void Check(bool condition, string expectation) => report(condition,
            $"{expectation} ({(useCallback ? "display range" : "field text style")})");
        const string source = "university";
        var layout = new UiTextInputLayoutState();
        var options = Options(layout, Material3Hyphens.Auto);
        Material3TextFieldOptions Options(UiTextInputLayoutState state, Material3Hyphens hyphens) => new()
        {
            TextLayoutState = state,
            DisplayParagraphStyling = useCallback ? text => [new(0, text.Length, new()
            {
                Wrapping = Material.ParagraphWrapping(new(Material3LineBreakPreset.Paragraph, Locale: "en-GB"), hyphens)
            })] : null,
            TextStyle = useCallback ? null : new()
            {
                LocaleList = "en-GB, ja-JP",
                LineBreak = new(Material3LineBreakPreset.Paragraph),
                Hyphens = hyphens,
            }
        };
        using var editor = new Editor(true, source, materialOptions: options, width: 92);
        var result = layout.Result!;
        var row = result.Lines[0];
        Check(row.HasDiscretionaryHyphen && row.End < source.Length && result.DisplayedLength == source.Length,
            "A discretionary hyphen is painted in the multiline editor without changing text offsets");

        editor.Select(0, source.Length);
        editor.Key(UiKey.C, KeyModifiers.Ctrl);
        Check(editor.ClipboardText == source && editor.AccessibleValue == source && editor.Writes == 0,
            "Copy and accessibility keep the original letters at a hyphenated line break");
        var lineStart = editor.TextLayout.GetRangeExtents(row.Start, row.Start);
        editor.Click(new(lineStart.X + row.Bounds.Width - 1, lineStart.Y + lineStart.Height / 2));
        Check(ReadCaret(editor) == (row.End, row.End), "Clicking a generated hyphen places the caret at the source break");
        editor.Type('!');
        Check(editor.Text == source.Insert(row.End, "!") && editor.Writes == 1,
            "Typing on a generated hyphen inserts at the source break");

        const string authored = "co\u00adoperate";
        var disabledLayout = new UiTextInputLayoutState();
        using var disabled = new Editor(true, authored, materialOptions: Options(disabledLayout, Material3Hyphens.None), width: 92);
        Check(disabledLayout.Result!.Lines.All(line => !line.HasDiscretionaryHyphen) && disabled.AccessibleValue == authored,
            "Material field None suppresses authored soft hyphens while preserving them in the source");

        using var single = new Editor(false, source, materialOptions: options with { TextLayoutState = new() }, width: 92);
        var singleLayout = single.TextLayout;
        Check(singleLayout.LineCount == 1 && single.AccessibleValue == source,
            "Single-line input retains the text when paragraph wrapping is configured");
    }

    private static void RunLocaleLineBreakOptions(Action<bool, string> check)
    {
        const string text = "東京都々へぁ進む";
        var font = Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts", "NotoSansCJK", "NotoSansCJKsc-Regular.otf");
        var normal = FirstBreak(Material3LineBreakStrictness.Normal);
        var strict = FirstBreak(Material3LineBreakStrictness.Strict);
        check(normal == 5 && strict == 4,
            $"The editor uses the field locale for Japanese line-break strictness ({normal}/{strict})");

        int FirstBreak(Material3LineBreakStrictness strictness)
        {
            var layout = new UiTextInputLayoutState();
            using var editor = new Editor(true, text, materialOptions: new()
            {
                TextLayoutState = layout,
                TextStyle = new(FontSize: 16, LineHeight: 24, LetterSpacing: 0)
                {
                    FontFamily = new(font, font, font), LocaleList = "ja-JP",
                    LineBreak = new(Material3LineBreakPreset.Simple, Strictness: strictness),
                },
            }, width: 118);
            check(editor.Text == text && editor.AccessibleValue == text && editor.Writes == 0,
                $"Japanese line breaking preserves source and accessible text ({strictness})");
            return layout.Result!.Lines[0].End;
        }
    }

    private static void RunContentParagraphDirection(Action<bool, string> check)
    {
        var layout = new UiTextInputLayoutState();
        var options = new Material3TextFieldOptions
        {
            TextLayoutState = layout,
            DisplayParagraphStyling = text => [new(0, text.Length, new(UiParagraphAlignment.Start)
                { TextDirection = UiTextParagraphDirection.Content })],
        };
        const string mixed = "ABC\nאבג\nDEF";
        using (var editor = new Editor(true, mixed, materialOptions: options))
        {
            var result = layout.Result!;
            check(result.Lines.Select(line => line.ParagraphRightToLeft).SequenceEqual(new bool?[] { false, true, false }),
                "Content direction is resolved separately after each hard paragraph break");
            var row = result.Lines[1];
            check(row.Bounds.X > 0 && MathF.Abs(row.Bounds.X + row.Bounds.Width - result.ViewportSize.X) < .03f &&
                row.TryGetCaretX(4, out var start) && MathF.Abs(start - result.ViewportSize.X) < .03f,
                "The RTL paragraph is aligned to reading start and publishes the same primary caret");
        }

        using (var editor = new Editor(true, "\u2067אבג\u2069 ABC", materialOptions: options))
            check(layout.Result!.Lines[0].ParagraphRightToLeft == false && editor.AccessibleValue == editor.Text,
                "Content direction skips a directional isolate while retaining it in the value");

        using (var editor = new Editor(true, "אבג AB", materialOptions: options))
        {
            var caret = editor.TextLayout.GetRangeExtents(5, 5);
            editor.Click(new(caret.X, caret.Y + caret.Height / 2));
            editor.Key(UiKey.LeftArrow);
            var left = ReadCaret(editor);
            editor.Key(UiKey.RightArrow);
            check(left == (6, 6) && ReadCaret(editor) == (5, 5),
                "Material multiline arrows follow RTL paragraph direction at a bidirectional run boundary");
        }

        using (var editor = new Editor(false, "12-34", materialOptions: options, locale: "ar-SA"))
        {
            check(layout.Result!.Lines[0].ParagraphRightToLeft == true,
                "A neutral editor paragraph uses its primary text locale");
            var boundary = editor.TextLayout.GetRangeExtents(2, 2);
            editor.Click(new(boundary.X, boundary.Y + boundary.Height / 2));
            check(ReadCaret(editor) == (2, 2), "Clicking inside European digits uses the visible caret edge under an Arabic locale");
            editor.Select(0, 0);
            editor.Type('A');
            check(layout.Result!.Lines[0].ParagraphRightToLeft == false && editor.Text == "A12-34",
                "Typing a first strong character recomputes content direction from the edited source");
        }

        const string neutral = " … : + ( / ) ";
        using (var editor = new Editor(true, neutral, materialOptions: options with
        {
            DisplayParagraphStyling = text => [new(0, text.Length, new(UiParagraphAlignment.Start)
                { TextDirection = UiTextParagraphDirection.ContentOrRtl })],
        }))
        {
            var result = layout.Result!;
            var row = result.Lines.Single();
            check(row.ParagraphRightToLeft == true && row.Start == 0 && row.End == neutral.Length &&
                row.TryGetCaretX(0, out var start) && row.TryGetCaretX(neutral.Length, out var end) &&
                MathF.Abs(start - result.ViewportSize.X) < .03f && MathF.Abs(end - row.Bounds.X) < .03f &&
                MathF.Abs(row.Bounds.Width - (start - end)) < .03f,
                "A terminal neutral RTL row aligns its full width including trailing space to the editor's reading start");
        }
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
            Material3TextFieldOptions? materialOptions = null, float width = 180, string? locale = null)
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
                    multiline ? materialOptions with { LineLimits = new(2, 4) } : materialOptions, maximum, width)
                : multiline ? Fluent.Textarea("Editor", binding, maximum, width, 80) : Fluent.Input("Editor", binding, maximum, width);
            if (locale is not null)
                _widget = new UiTextDefaultsProvider(_widget, new() { LocaleList = locale });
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
