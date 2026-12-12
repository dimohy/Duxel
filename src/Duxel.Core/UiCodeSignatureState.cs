namespace Duxel.Core;

internal sealed class UiCodeSignatureState
{
    internal readonly UiInlineTextSource Content = new();
    internal readonly UiVisualTextLines Lines = new();
    internal readonly UiInlineTextSource Description = new();
    internal readonly UiVisualTextLines DescriptionLines = new();
    internal bool HasDescription => Description.Source.Length != 0;
    internal string AccessibleName { get; private set; } = string.Empty;
    internal UiCodeSignature? Visible;
    internal bool Explicit;
    private UiCodeSignatureHelp? _help;
    private string? _text;
    private int _caret;
    private int _index;
    private int? _dismissed;
    private (UiCodeSignature Signature, UiColor Accent, int Index, int Count)? _rendered;

    internal void Clear()
    {
        if (_text is null && !Explicit) return;
        _text = null;
        _help = null;
        Visible = null;
        Explicit = false;
        _dismissed = null;
        _rendered = null;
        Lines.Clear();
        Content.Clear();
        Description.Clear();
        DescriptionLines.Clear();
        AccessibleName = string.Empty;
    }

    internal bool HandleKey(UiKeyEvent input)
    {
        if (Visible is null || _help is null) return false;
        if (input is { Key: UiKey.Escape, Modifiers: KeyModifiers.None })
        {
            _dismissed = _help.Start;
            return true;
        }
        var count = _help.Signatures.Count;
        if (count < 2 || input.Modifiers != KeyModifiers.Alt || input.Key is not (UiKey.UpArrow or UiKey.DownArrow))
            return false;
        _index = (_index + (input.Key == UiKey.DownArrow ? 1 : count - 1)) % count;
        return true;
    }

    internal bool Update(UiCodeSignatureProvider provider, UiCodeCompletionRequest request, UiColor accent)
    {
        Visible = null;
        if (Explicit || _caret != request.Caret || _text != request.Text)
        {
            var help = provider(request);
            if (help is not null) Validate(help, request);
            if (Explicit || _dismissed != help?.Start) _dismissed = null;
            var previous = _help;
            if (previous is null || help is null || previous.Start != help.Start || _index >= help.Signatures.Count ||
                previous.Signatures[_index].Label != help.Signatures[_index].Label)
                _index = 0;
            _text = request.Text;
            _caret = request.Caret;
            _help = help;
            Explicit = false;
        }
        if (_help is null || _dismissed == _help.Start) return false;
        var signature = _help.Signatures[_index];
        var count = _help.Signatures.Count;
        var key = (signature, accent, _index, count);
        if (_rendered != key)
        {
            var runs = new List<UiInlineTextRun>();
            if (count > 1)
                runs.Add(new($"{_index + 1}/{count}  Alt+↑↓    ", UiInlineTextWeight.Semibold));
            runs.Add(new(signature.Label[..signature.ActiveStart]));
            if (signature.ActiveLength > 0)
                runs.Add(new(signature.Label.Substring(signature.ActiveStart, signature.ActiveLength),
                    UiInlineTextWeight.Bold) { Color = accent });
            runs.Add(new(signature.Label[(signature.ActiveStart + signature.ActiveLength)..]));
            Content.Replace(runs);
            Description.Replace(string.IsNullOrWhiteSpace(signature.Documentation) ? [] : [new(signature.Documentation)]);
            AccessibleName = HasDescription ? Content.Source + "\n" + Description.Source : Content.Source;
            _rendered = key;
        }
        return true;
    }

    internal void Show() => Visible = _help!.Signatures[_index];

    private static void Validate(UiCodeSignatureHelp help, UiCodeCompletionRequest request)
    {
        if (help.Signatures is not { Count: > 0 } || (uint)help.Start > (uint)request.Caret ||
            !Boundary(request.Text, help.Start))
            throw new ArgumentException("Signature help must identify a call at or before the caret and include at least one signature.");
        foreach (var item in help.Signatures)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Label);
            if ((uint)item.ActiveStart > (uint)item.Label.Length ||
                (uint)item.ActiveLength > (uint)(item.Label.Length - item.ActiveStart) ||
                !Boundary(item.Label, item.ActiveStart) || !Boundary(item.Label, item.ActiveStart + item.ActiveLength))
                throw new ArgumentException("The active parameter must align with character boundaries in the signature.");
        }

        static bool Boundary(string text, int position) => position == text.Length || !char.IsLowSurrogate(text[position]);
    }
}
