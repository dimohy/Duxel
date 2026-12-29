using System.Runtime.InteropServices.JavaScript;
using System.Text;
using Duxel.Core;

namespace Duxel.Browser;

/// <summary>Preserve transitions even when press and release arrive before a single animation frame.</summary>
internal sealed partial class BrowserInput : IUiClipboard, IUiDeferredPaste, IUiImeHandler
{
    private static readonly UiTextSettings TextSettings = UiTextSettings.Default with
    {
        LineHeightScale = new Duxel.App.DuxelFrameOptions().LineHeightScale
    };

    private readonly List<UiInputState> _pending = [];
    private readonly HashSet<UiKey> _held = [];
    private UiVector2 _position = new(-1000, -1000);
    private KeyModifiers _modifiers;
    private int _buttons;
    private bool _touch;
    private string _clipboard = "";
    private int _pasteRequest;
    private string? _pasteTarget;
    private UiTextSelection _pasteSelection;
    private string? _owner;
    internal bool Editing => _owner is not null;
    internal string? Preedit { get; set; }

    public bool SuppliesCommittedText => false;
    public string? GetCompositionText() => Preedit;
    public string? ConsumeCommittedText(string inputId) => null;
    public string? ConsumeRecentCommittedText() => null;
    public void SetCompositionOwner(string? inputId)
    {
        if (_owner == inputId) return;
        Preedit = null;
        _owner = inputId;
    }

    public void ReleaseInput(string inputId)
    {
        if (_owner == inputId) SetCompositionOwner(null);
    }

    public void SetCaretRect(UiRect caretRect, UiRect inputRect, float fontPixelHeight, float fontPixelWidth)
        => Caret(caretRect.X, caretRect.Y + caretRect.Height);

    [JSImport("caret", "duxel")]
    private static partial void Caret(float x, float y);

    // Do not read clipboard contents to decide whether to show the Paste command.
    public bool HasText() => _clipboard.Length != 0 || CanRequestPaste();

    public bool RequestPaste(string editor, UiTextSelection selection)
    {
        if (!CanRequestPaste()) return false;
        _pasteTarget = editor;
        _pasteSelection = selection;
        ReadClipboard(++_pasteRequest);
        return true;
    }

    // A permission prompt can outlive the selection or even the editor.
    internal void CompletePaste(int request, UiState? state, string text)
    {
        if (request != _pasteRequest || _pasteTarget is not { } editor) return;
        _pasteTarget = null;
        if (text.Length == 0 || state is null || state.ActiveId != editor || state.FocusedId != editor
            || state.GetSelection(editor) != _pasteSelection || !string.IsNullOrEmpty(Preedit))
            return;
        Insert(text, paste: true);
    }

    [JSImport("canRequestPaste", "duxel")]
    private static partial bool CanRequestPaste();

    [JSImport("readClipboard", "duxel")]
    private static partial void ReadClipboard(int request);

    public string GetText() => _clipboard;
    public void SetText(string text)
    {
        _clipboard = text;
        WriteClipboard(text);
    }

    [JSImport("copy", "duxel")]
    private static partial void WriteClipboard(string text);

    private UiInputState Snapshot(int changed = 0) =>
        new(_position, (_buttons & 1) != 0, (_buttons & 2) != 0,
            (changed & _buttons & 1) != 0, (changed & ~_buttons & 1) != 0,
            (changed & _buttons & 2) != 0, (changed & ~_buttons & 2) != 0,
            0, 0, [], [], new(.45, .033) { Source = UiKeyRepeatSource.Platform }, _modifiers)
        {
            IsTouchContact = _touch,
            MiddleMouseDown = (_buttons & 4) != 0,
            MiddleMousePressed = (changed & _buttons & 4) != 0,
            MiddleMouseReleased = (changed & ~_buttons & 4) != 0
        };

    internal void Pointer(UiVector2 position, int buttons, float wheelX, float wheelY, KeyModifiers modifiers, bool touch)
    {
        var changed = buttons ^ _buttons;
        if ((changed & buttons) != 0) _pasteTarget = null;
        _buttons = buttons;
        _position = position;
        _touch = touch;
        _modifiers = modifiers;
        if (changed != 0 || wheelX != 0 || wheelY != 0)
            _pending.Add(Snapshot(changed) with { MouseWheel = wheelY, MouseWheelHorizontal = wheelX });
    }

    internal void Key(string code, bool down, KeyModifiers modifiers, bool repeat)
    {
        _modifiers = modifiers;
        if (!Enum.TryParse<UiKey>(code, out var key) || key == UiKey.None) return;
        if (down) { _pasteTarget = null; _held.Add(key); }
        else if (!_held.Remove(key)) return;
        _pending.Add(Snapshot() with { KeyEvents = [new UiKeyEvent(key, down, modifiers) { IsRepeat = repeat }] });
    }

    internal void Insert(string text, bool paste)
    {
        _pasteTarget = null;
        if (paste)
        {
            _clipboard = text;
            Key("V", true, KeyModifiers.Ctrl, false);
            Key("V", false, KeyModifiers.None, false);
            return;
        }
        var input = new List<UiCharEvent>();
        foreach (var rune in text.EnumerateRunes()) input.Add(new((uint)rune.Value));
        if (input.Count > 0) _pending.Add(Snapshot() with { CharEvents = input });
    }

    internal void CancelPointer()
    {
        // Losing capture ends the contact without a click or a tap.
        _buttons = 0;
        _position = new(-1000, -1000);
        _pending.Add(Snapshot());
    }

    internal void Blur()
    {
        _pasteTarget = null;
        Preedit = null;
        foreach (var key in _held.ToArray()) Key(key.ToString(), false, default, false);
        CancelPointer();
        _modifiers = default;
    }

    internal void BeginFrame(UiContext context, UiFrameInfo frame, UiRect clip)
    {
        if (_pending.Count == 0)
            context.NewFrame(frame, Snapshot(), clip, TextSettings);
        else
        {
            if (_pending[^1].MousePosition != _position)
                _pending.Add(Snapshot());
            context.NewInputBatch(frame, _pending.ToArray(), clip, TextSettings);
            _pending.Clear();
        }
    }
}
