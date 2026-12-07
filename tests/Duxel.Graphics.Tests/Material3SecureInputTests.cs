using Duxel.Core;
using Duxel.Material3;
using Duxel.Platform.Windows;

internal static class Material3SecureInputTests
{
    internal static void Run(Action<bool, string> check)
    {
        using var context = new UiContext(new(1, 1, UiTextureFormat.Rgba8Unorm, [255, 255, 255, 255]), new(1), new(2));
        using var accessibility = new WindowsAccessibility(0);
        var tree = accessibility.Tree;
        context.SetAccessibilityTree(tree);
        ControlFontFixture.ConfigureEmoji(context, korean: true);
        var clipboard = new Clipboard();
        context.SetClipboard(clipboard);

        var value = new UiState<string>("");
        var show = new UiState<bool>(false);
        var options = new Material3TextFieldOptions(ObfuscationMode: UiTextObfuscationMode.RevealLastTyped,
            ObfuscationCharacter: "◆");
        using var controls = Dux.Column(new UiFlexOptions(Spacing: 8),
            Material.OutlinedSecureTextField("Timed", value.Binding, options, width: 300, showText: show.Binding),
            Material.SecureTextField("System", value.Binding, width: 300),
            Material.SecureTextField("Hidden", value.Binding, options with { ObfuscationMode = UiTextObfuscationMode.Hidden }, width: 300),
            Material.SecureTextField("Visible", value.Binding, options with { ObfuscationMode = UiTextObfuscationMode.Visible }, width: 300));
        var screen = new Screen(controls);

        void Frame(UiVector2? pointer = null, bool down = false, bool up = false, UiCharEvent[]? characters = null,
            UiKeyEvent[]? keys = null, float elapsed = 1f / 60, bool inactive = false)
        {
            var input = new UiInputState(pointer ?? new(-100, -100), down, false, down, up, false, false, 0, 0,
                keys ?? [], characters ?? [], default, default);
            context.NewFrame(new(elapsed, new(640, 480), new(1, 1)) { IsWindowInactive = inactive }, input,
                new(0, 0, 640, 480), UiTextSettings.Default);
            context.Render(screen);
            using var draw = context.GetDrawData();
        }
        UiAccessibilityElement Find(string name) => tree.CaptureSnapshot().Elements.Single(element =>
            element.Node.Name == name && element.Node.Role == UiAccessibilityRole.Edit);
        UiTextEditBuffer Buffer(string name) => context.State.GetEditBuffer(Find(name).Node.Id, value.Value);
        string Display(string name = "Timed") => Buffer(name).VisualText(value.Value);
        void Focus(string name)
        {
            var rect = Find(name).Node.Bounds;
            var pointer = new UiVector2(rect.X + rect.Width - 20, rect.Y + rect.Height / 2);
            Frame(pointer, down: true);
            Frame(pointer, up: true);
        }
        void Press(UiKey key, KeyModifiers modifiers = KeyModifiers.None)
        {
            Frame(keys: [new(key, true, modifiers)]);
            Frame(keys: [new(key, false, modifiers)]);
        }

        Frame();
        Focus("Timed");
        Frame(characters: [new('A')]);
        check(value.Value == "A" && Display() == "A" && Buffer("Timed").RevealDeadline - context.State.TimeSeconds == 1.5,
            "Secure Material input reveals a typed character for an editor-specific 1.5-second deadline");
        check(Display("System") == "•" && Display("Hidden") == "◆" && Display("Visible") == "A",
            "System, explicit hidden and explicit visible modes render independently for shared input");

        Frame(characters: [new(0x1f510)]);
        check(value.Value == "A🔐" && Display() == "◆🔐", "Only the new Unicode text element is revealed");
        Frame(elapsed: 1.49f);
        check(Display() == "◆🔐", "The reveal lasts until the scheduled deadline");
        Frame(elapsed: .02f);
        check(Display() == "◆◆◆" && Buffer("Timed").RevealDeadline == 0,
            "The editor remasks at the deadline without receiving additional input");

        Frame(characters: [new('b')]);
        Press(UiKey.A, KeyModifiers.Ctrl);
        check(Display() == "◆◆◆◆", "Selecting the value immediately hides the previously revealed character");
        clipboard.Text = "p";
        Press(UiKey.V, KeyModifiers.Ctrl);
        check(value.Value == "p" && Display() == "◆", "A one-character clipboard paste stays masked");
        Frame(characters: [new('q')]);
        check(Display() == "◆q", "Typing after pasting starts a new reveal");
        Frame(inactive: true);
        check(Display() == "◆◆", "Deactivating the host hides the revealed character");
        Focus("Timed");
        Frame(characters: [new('r')]);
        Focus("Hidden");
        check(Display() == "◆◆◆", "Moving focus to another control hides the revealed character");

        Focus("Timed");
        Frame(characters: [new('s')]);
        value.Value = "abcd";
        Frame();
        check(Display() == "◆◆◆◆", "A same-length programmatic update also clears the reveal");

        show.Value = true;
        Frame();
        var visible = Find("Timed");
        check(Display() == "abcd" && visible.Node.IsPassword && visible.Node.Value is null && visible.Node.TextLayout is null &&
            visible.Node.TextInfo is null, "The show binding changes display without exposing the secure value to accessibility");
        clipboard.Text = "sentinel";
        Press(UiKey.A, KeyModifiers.Ctrl);
        Press(UiKey.C, KeyModifiers.Ctrl);
        Press(UiKey.X, KeyModifiers.Ctrl);
        check(clipboard.Text == "sentinel" && value.Value == "abcd", "Visually readable secure text remains protected from copy and cut");
        show.Value = false;
        Frame();
        check(Display() == "◆◆◆◆", "Disabling the show binding returns to the original obfuscation mode without re-revealing text");

        var ime = new Ime();
        context.SetImeHandler(ime);
        value.Value = "a";
        Focus("Timed");
        Press(UiKey.End);
        ime.Preedit = "ㅎ";
        Frame();
        check(value.Value == "a" && Buffer("Timed").VisualComposition(ime.Preedit) == "◆",
            "Korean IME preedit is masked separately and does not update the value");
        ime.Preedit = null;
        ime.Commit = "한";
        Frame();
        check(value.Value == "a한" && Display() == "◆한",
            $"A committed Korean character participates in timed reveal ({value.Value}, {Display()})");
        ime.Commit = "글자";
        Frame();
        check(value.Value == "a한글자" && Display() == "◆◆◆◆", "A multi-character IME commit stays masked");

        ControlFontFixture.Configure(context);
        value.Value = "A";
        Press(UiKey.End);
        ime.Commit = "🔐";
        Frame();
        var maskedAdvance = Buffer("Hidden").SingleLine.Geometry!.Advance;
        check(value.Value == "A🔐" && Buffer("Timed").SingleLine.Geometry!.Advance == maskedAdvance,
            "A timed reveal with a missing glyph renders the masks and preserves the full input value");

        show.Value = true;
        Frame();
        var visibleAdvance = Buffer("Timed").SingleLine.Geometry!.Advance;
        var id = Find("Timed").Node.Id;
        Press(UiKey.LeftArrow);
        var beforeEmoji = context.State.GetCursor(id, 0);
        Press(UiKey.RightArrow);
        check(beforeEmoji == 1 && context.State.GetCursor(id, 0) == 3,
            "Visual cursor movement crosses an unsupported grapheme as one source element in both directions");
        value.Value = "A◆◆";
        Frame();
        check(Buffer("Timed").SingleLine.Geometry!.Advance == visibleAdvance,
            "The show binding exposes supported text and masks only an unsupported text element");

        value.Value = "A";
        Frame();
        ime.Preedit = "🔐";
        Frame();
        check(value.Value == "A" && Find("Timed").Node.Value is null,
            "Visible preedit with an unsupported glyph preserves the uncommitted and inaccessible value");
        ime.Preedit = null;
        value.Value = "A🔐";
        Frame();
        ControlFontFixture.ConfigureEmoji(context, korean: true);
        Frame();
        check(Buffer("Timed").SingleLine.Geometry!.Advance != visibleAdvance && value.Value == "A🔐",
            "Switching to a font with the glyph reprojects the unchanged supported password text");

        var fontFolder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var glyphs = (IPlatformTextGlyphCoverageBackend)WindowsPlatformTextBackend.Instance;
        var request = new PlatformTextMeasureRequest(Path.Combine(fontFolder, "segoeui.ttf"), null, "A\U0010FFFF\u0301Z", 16);
        check(glyphs.MaskMissingGlyphs(request, '\uE000') == "A•••Z",
            "Windows masks a complete unsupported grapheme with a supported default mask");
    }

    private sealed class Clipboard : IUiClipboard
    {
        internal string Text { get; set; } = "";
        public string GetText() => Text;
        public void SetText(string text) => Text = text;
    }

    private sealed class Ime : IUiImeHandler
    {
        internal string? Preedit { get; set; }
        internal string? Commit { get; set; }
        private string? _owner;

        public string? GetCompositionText() => _owner is null ? null : Preedit;
        public void SetCompositionOwner(string? inputId) => _owner = inputId;
        public string? ConsumeCommittedText(string inputId)
        {
            if (inputId != _owner)
                return null;
            var value = Commit;
            Commit = null;
            return value;
        }
        public void ReleaseInput(string inputId) => _ = ConsumeCommittedText(inputId);
        public string? ConsumeRecentCommittedText() => null;
        public void SetCaretRect(UiRect caretRect, UiRect inputRect, float fontPixelHeight, float fontPixelWidth) { }
    }

    private sealed class Screen(UiWidget root) : UiScreen
    {
        public override void Render(UiImmediateContext ui)
        {
            ui.EnableRootViewportContentLayout(contentPadding: 8);
            root.Render(ui);
        }
    }
}
