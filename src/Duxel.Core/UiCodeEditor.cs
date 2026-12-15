namespace Duxel.Core;

/// <summary>Offset and range are UTF-16 indices in the original source, independent of visual wrapping.</summary>
public readonly record struct UiCodeCompletionRequest(string Text, int Caret, bool Explicit)
{
    internal UiCodeDocument? Document { get; init; }

    /// <summary>Resolve the innermost C# call at the caret using the editor's lexical tokens.</summary>
    public UiCSharpCall? GetCSharpCall() => UiCSharpCall.Find(Text, Caret, Document);
}

/// <summary>CaretOffset is relative to the beginning of InsertText. Omit it to place the caret at the end.</summary>
public sealed record UiCodeCompletion(string Label, string InsertText, string? Detail = null, int? CaretOffset = null);

/// <summary>The replacement range includes the typed prefix and can include the rest of the word under the caret.</summary>
public sealed record UiCodeCompletionList(int Start, int Length, IReadOnlyList<UiCodeCompletion> Items);

public delegate UiCodeCompletionList? UiCodeCompletionProvider(UiCodeCompletionRequest request);

/// <summary>The active parameter occupies the indicated UTF-16 range in Label. Use zero length for a parameterless call.</summary>
public sealed record UiCodeSignature(string Label, int ActiveStart = 0, int ActiveLength = 0, string? Documentation = null);

/// <summary>Start identifies the call site in the source. Signatures are listed in preferred order.</summary>
public sealed record UiCodeSignatureHelp(int Start, IReadOnlyList<UiCodeSignature> Signatures);

public delegate UiCodeSignatureHelp? UiCodeSignatureProvider(UiCodeCompletionRequest request);

public readonly record struct UiCodeEditorOptions(
    UiCodeLanguage Language = UiCodeLanguage.CSharp, float Width = 0, float Height = 360,
    int MaxLength = 1_048_576, bool Wrap = false, bool LineNumbers = true, int IndentSize = 4)
{
    public UiCodeEditorOptions() : this(UiCodeLanguage.CSharp) { }
    /// <summary>Called after typing and on Ctrl+Space. Return null for positions without suggestions.</summary>
    public UiCodeCompletionProvider? Completions { get; init; }
    /// <summary>Called on caret and text changes, or explicitly on Ctrl+Shift+Space. Return null outside a call.</summary>
    public UiCodeSignatureProvider? SignatureHelp { get; init; }
    public string CompletionLabel { get; init; } = "Suggestions";
    /// <summary>Labels for the context menu and the touch editing toolbar.</summary>
    public UiTextEditMenuLabels ToolbarLabels { get; init; } = UiTextEditMenuLabels.Default;

    internal void Validate()
    {
        if (!Enum.IsDefined(Language)) throw new ArgumentOutOfRangeException(nameof(Language));
        if (!float.IsFinite(Width) || Width < 0) throw new ArgumentOutOfRangeException(nameof(Width));
        if (!float.IsFinite(Height) || Height <= 0) throw new ArgumentOutOfRangeException(nameof(Height));
        if (MaxLength <= 0) throw new ArgumentOutOfRangeException(nameof(MaxLength));
        if (IndentSize is < 1 or > 16) throw new ArgumentOutOfRangeException(nameof(IndentSize));
        ArgumentException.ThrowIfNullOrWhiteSpace(CompletionLabel);
    }
}

/// <summary>A bound source editor with syntax colors, a line gutter, undo and caret-anchored completion.
/// The editable buffer uses LF line endings and expands tab characters to spaces.
/// Typing keeps focus in the editor. Ctrl+Space requests suggestions, Up/Down select, Enter/Tab insert
/// and Escape dismisses. With no suggestions, Tab continues normal focus traversal.
/// Ctrl+Shift+Space reopens parameter help. Alt+Up/Down cycles overloads.</summary>
public sealed class UiCodeEditor : UiControlWidget, IUiLabelTarget, IUiTextContextMenuPresentation
{
    private UiBinding<string>? _value;
    private UiCodeEditorOptions _options;
    internal readonly UiMultilineInputOwner Owner = new();
    internal readonly UiCodeLineNumbers Numbers = new();
    internal UiCodeDocument Document { get; private set; }
    internal readonly UiMenuInputState Menu = new() { EnterFromEditorOnTab = true, HighlightEditorSelection = true };
    internal UiCodeCompletionList? Suggestions;
    internal UiMenuOption[] Choices = [];
    internal string? SuggestionSource;
    internal int SuggestionCaret;
    internal UiCodeSignatureState? SignatureState;
    internal bool ExplicitRequest;
    internal bool SuppressSuggestions;

    public UiCodeEditor(string label, UiBinding<string> value, UiCodeEditorOptions? options = null,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance) : base(identity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(value);
        Label = label;
        _value = value;
        _options = options ?? new();
        _options.Validate();
        Document = new(_options.Language);
        ValidateValue();
    }

    public string Label { get; }
    public UiBinding<string> Value => _value ?? throw new ObjectDisposedException(GetType().Name);
    public int CaretIndex { get; internal set; }
    public int Line { get; internal set; } = 1;
    public int Column { get; internal set; } = 1;
    public bool SuggestionsOpen => Menu.Open;
    /// <summary>The parameter hint currently visible at the caret, if any.</summary>
    public UiCodeSignature? CurrentSignature => SignatureState?.Visible;
    public int SyntaxParses => Document.ParseCount;
    public UiCodeEditorOptions Options
    {
        get => _options;
        set
        {
            ThrowIfDisposed();
            value.Validate();
            if (value.MaxLength < Value.Value.Length) throw new ArgumentOutOfRangeException(nameof(value));
            if (_options == value) return;
            ThrowIfBuilding();
            if (value.Language != _options.Language)
            {
                Document = new(value.Language);
                Owner.ClearLines();
            }
            SignatureState?.Clear();
            _options = value;
            SuggestionSource = null;
            RequestRebuild();
        }
    }

    UiTextEditMenuLabels IUiTextContextMenuPresentation.EditMenuLabels => _options.ToolbarLabels;

    string? IUiTextContextMenuPresentation.RenderTextContextMenu(UiImmediateContext ui, UiMenuInputState menu,
        UiMenuOption[] items, UiRect anchor, float viewportWidth, bool opening, bool focusOnOpen)
    {
        var style = UiFluentMenuPresentation.DefaultOptions;
        return ui.RenderMenuPopup<UiFluentMenuPresentation>(menu.Root!, _options.ToolbarLabels.Name, items,
            style with { MinimumWidth = MathF.Min(style.MinimumWidth, viewportWidth) }, menu, anchor, default,
            controlledOpen: opening ? true : null, focusOnOpen: focusOnOpen);
    }

    internal string ValidateValue()
    {
        var text = Value.Value;
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > _options.MaxLength)
            throw new ArgumentOutOfRangeException(nameof(Value), "Code exceeds the configured editor limit.");
        return text;
    }

    protected override bool CanRetainMeasurement => true;
    protected override UiVector2 MeasureContent(UiControlContext context) =>
        context.LayoutConstraints.Constrain(new(_options.Width > 0 ? _options.Width : context.AvailableWidth, _options.Height));
    protected override void RenderControl(UiImmediateContext ui) => ui.RenderCodeEditor(this, PrimaryInputId(Label));

    private protected override void ReleaseOwnedResources()
    {
        Owner.Dispose();
        Menu.ReleasePaint();
        Menu.ScrollOwner.Release();
        Numbers.Clear();
        SignatureState?.Clear();
        SignatureState = null;
        Suggestions = null;
        SuggestionSource = null;
        Choices = [];
        _options = default;
        _value = null;
        base.ReleaseOwnedResources();
    }
}

public static partial class Dux
{
    public static UiCodeEditor CodeEditor(string label, UiBinding<string> value, UiCodeEditorOptions? options = null) =>
        new(label, value, options);
}
