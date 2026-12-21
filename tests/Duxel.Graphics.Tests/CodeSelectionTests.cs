using Duxel.Core;

internal static class CodeSelectionTests
{
    internal static void Run(Action<bool, string> check)
    {
        const string sample = "UiWidget Build()\n{\n    return Fluent.Button(\"Test\", () => {}, UiWidgetIdentity.Instance);\n}";
        foreach (bool editable in new[] { false, true })
        {
            Verify(sample, editable, wrap: false, check);
            Verify("첫 줄\n\n" + new string('w', 90) + " 한글 😀", editable, wrap: true, check);
        }
    }

    private static void Verify(string text, bool editable, bool wrap, Action<bool, string> check)
    {
        var name = (editable ? "CodeEditor" : "CodeView") + (wrap ? " wrapped" : " unwrapped");
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        ControlFontFixture.ConfigureEmoji(context, korean: true);
        var clipboard = new MultilineElementTests.Clipboard();
        context.SetClipboard(clipboard);
        using var tree = new UiAccessibilityTree();
        context.SetAccessibilityTree(tree);
        var value = new UiState<string>(text);
        using UiWidget widget = editable
            ? Dux.CodeEditor("Code", value.Binding, new(Wrap: wrap, Height: 310))
            : new UiCodeView(text, new(Wrap: wrap, ShowToolbar: false));
        var screen = new Screen(widget);
        var idle = new UiInputState(new(-100, -100), false, false, false, false, false, false, 0, 0, [], [], default, default);
        UiAccessibilityNode Frame(UiInputState input)
        {
            context.NewFrame(new(1f / 60, new(420, 340), new(1, 1)), input, new(0, 0, 420, 340), UiTextSettings.Default);
            context.Render(screen);
            using var data = context.GetDrawData();
            return tree.CaptureSnapshot().Elements.Single(e => e.Node.Role == UiAccessibilityRole.Edit).Node;
        }

        void Key(UiKey key, KeyModifiers modifiers = default) => Frame(idle with
        {
            Modifiers = modifiers, KeyEvents = [new(key, true, modifiers), new(key, false, modifiers)]
        });

        bool Selected(int start, int end)
        {
            var info = Frame(idle).TextInfo!;
            return info.AnchorUtf16 == start && info.CaretUtf16 == end;
        }

        var first = Frame(idle).TextLayout!.GetCharacterExtents(0);
        var point = new UiVector2(first.X + 1, first.Y + first.Height / 2);
        Frame(idle with { MousePosition = point, LeftMouseDown = true, LeftMousePressed = true });
        Frame(idle with { MousePosition = point, LeftMouseReleased = true });
        Key(UiKey.End, KeyModifiers.Ctrl);
        Key(UiKey.Home);
        var last = Frame(idle).TextInfo!.CaretUtf16;
        check(last < text.Length && (wrap ? last > text.LastIndexOf('\n') + 1 : last == text.Length - 1),
            name + " Home reaches the start of the final visual row");

        Key(UiKey.Home, KeyModifiers.Ctrl);
        var rows = widget is UiCodeEditor editor ? editor.Owner.Lines.Count : ((UiCodeView)widget).Owner.Lines.Count;
        for (int i = 1; i < rows; i++)
            Key(UiKey.DownArrow, KeyModifiers.Shift);
        check(Selected(0, last), name + " Shift+Down stops at the start of each row before the final extension");
        Key(UiKey.C, KeyModifiers.Ctrl);
        check(clipboard.Text.ReplaceLineEndings("\n") == text[..last], name + " copies only the preceding rows");
        Key(UiKey.DownArrow, KeyModifiers.Shift);
        check(Selected(0, text.Length), name + " Shift+Down includes the final row without a trailing newline");
        Key(UiKey.C, KeyModifiers.Ctrl);
        check(clipboard.Text.ReplaceLineEndings("\n") == text, name + " copies the last character with the selection");
        Key(UiKey.DownArrow, KeyModifiers.Shift);
        check(Selected(0, text.Length), name + " repeated Shift+Down stops at the document end");
        Key(UiKey.DownArrow);
        var collapsed = Frame(idle).TextInfo!;
        check(collapsed.AnchorUtf16 == collapsed.CaretUtf16, name + " plain Down clears the selection");

        Key(UiKey.End, KeyModifiers.Ctrl);
        Key(UiKey.Home);
        Key(UiKey.DownArrow, KeyModifiers.Shift);
        check(Selected(last, text.Length), name + " Shift+Down can select only the final row");
        Key(UiKey.UpArrow, KeyModifiers.Shift);
        var anchor = Frame(idle).TextInfo!.CaretUtf16;
        Key(UiKey.DownArrow, KeyModifiers.Shift);
        check(Selected(last, last), name + " returning to the final row preserves the preferred column");
        Key(UiKey.UpArrow);
        check(Selected(anchor, anchor) && anchor < last, name + " Up reaches the preceding row");
        var shift = idle with { Modifiers = KeyModifiers.Shift };
        Frame(shift with { KeyEvents = [new(UiKey.DownArrow, true, KeyModifiers.Shift)] });
        context.State.SetRepeatTime(UiKey.DownArrow, context.State.TimeSeconds - 1);
        Frame(shift);
        Frame(shift with { KeyEvents = [new(UiKey.DownArrow, false, KeyModifiers.Shift)] });
        check(Selected(anchor, text.Length), name + " held Shift+Down extends a partial selection to the end");
        Frame(idle with { CharEvents = [new('x')] });
        check(value.Value == (editable ? text[..anchor] + "x" : text),
            name + " typing respects the selected end and read-only state");
    }

    private sealed class Screen(UiWidget widget) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 0);
            widget.Render(ui);
        }
    }
}
