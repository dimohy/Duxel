namespace Duxel.Core;

public readonly record struct UiMultilineInputOptions
{
    public UiInputTextFlags Flags
    {
        get; init;
    }
    public string? Placeholder
    {
        get; init;
    }
    public bool Invalid
    {
        get; init;
    }
    public bool? Wrap
    {
        get; init;
    }
    internal IUiInputPresentationData? PresentationData { get; init; }
    internal UiTextInputLayoutObserver? LayoutObserver { get; init; }
    /// <summary>Observes the displayed line geometry of a mounted input widget.</summary>
    public UiTextInputLayoutState? TextLayoutState { get; init; }
    /// <summary>Runs after a new layout is published.</summary>
    public Action? OnTextLayout { get; init; }
    internal UiBinding<bool>? ValidationState { get; init; }
    internal bool PublishDisplayText { get; init; }
    internal bool TouchSelectionHandles { get; init; }
    internal bool UseParagraphCaretNavigation { get; init; }
    internal bool SubmitOnControlEnter { get; init; }
    internal bool ImeOwnsSearchKeys { get; init; }
    internal string? SearchClearLabel { get; init; }
    /// <summary>Controls and observes the vertical text viewport.</summary>
    public UiTextScrollState? ScrollState { get; init; }
    public UiTextKeyboardOptions? KeyboardOptions { get; init; }
    /// <summary>Horizontal scale and shear for the displayed editor text.</summary>
    public UiTextGeometricTransform? TextGeometricTransform { get; init; }
    [UiDslOptions] public UiTextShapingOptions Shaping { get; init; }
    public UiTextMotion? TextMotion { get; init; }
    public UiTextInputRules? InputRules { get; init; }
    public string? AutofillHint { get; init; }
    public string? AutofillSuggestionLabel { get; init; }
    public UiTextInputTransformation? InputTransformation { get; init; }
    public UiTextDisplayGrouping? DisplayGrouping { get; init; }
    public UiTextDisplayTransformation? DisplayTransformation { get; init; }
    public UiTextDisplayStyling? DisplayStyling { get; init; }
    public UiTextDisplayParagraphStyling? DisplayParagraphStyling { get; init; }
    /// <summary>Preserves CR and LF in the value and starts a new editor row at LF.</summary>
    [UiDslOptions] public bool PreserveLineBreaks { get; init; }
    internal bool ReadOnly => (Flags & UiInputTextFlags.ReadOnly) != 0;
    internal void Validate()
    {
        KeyboardOptions?.Validate();
        TextGeometricTransform?.Validate();
        Shaping.ParagraphStyle?.Validate();
        if (TextMotion is { } motion && !Enum.IsDefined(motion))
            throw new ArgumentOutOfRangeException(nameof(TextMotion));
        if (AutofillHint is not null)
            ArgumentException.ThrowIfNullOrWhiteSpace(AutofillHint);
        UiTextAutofillSuggestion.ValidateLabel(AutofillSuggestionLabel, AutofillHint);
        InputRules?.Validate();
        DisplayGrouping?.Validate();
        if (DisplayGrouping is not null && DisplayTransformation is not null)
            throw new ArgumentException("Choose either display grouping or a display transformation.");
        if ((Flags & ~(UiInputTextFlags.ReadOnly | UiInputTextFlags.AutoSelectAll)) != 0)
            throw new ArgumentOutOfRangeException(nameof(Flags));
    }
}

public readonly record struct UiMultilineInputLayout(UiRect Field, float LineHeight)
{
    /// <summary>Optional surrounding field geometry, including any owned accessory slots.</summary>
    public UiInputLayout? Frame { get; init; }
    /// <summary>Full local allocation when the editable field occupies only part of the control.</summary>
    public UiRect? Allocation { get; init; }
    internal UiRect Root => Allocation ?? Field;
    internal (UiCompositionTextMap Map, string? Text) MeasurementComposition { get; init; }
    public UiMultilineInputOptions Options
    {
        get; init;
    }
    public UiRect? Content
    {
        get; init;
    }
    public bool Wrap
    {
        get; init;
    }
    internal UiVisualTextLines? VisualLines
    {
        get; init;
    }
    internal UiMultilineInputOwner? InputOwner
    {
        get; init;
    }
    internal UiStyledTextSource? StyledSource
    {
        get; init;
    }
    internal string? StyledEditorId
    {
        get; init;
    }
    internal UiButtonInteraction SearchClear { get; init; }
    public UiRect ContentBounds => Content ?? new(Field.X + 6, Field.Y + 4,
        MathF.Max(0, Field.Width - 12), MathF.Max(0, Field.Height - 8));
    public UiVector2 Size => new(Root.Width, Root.Height);
    public UiMultilineInputLayout At(UiVector2 origin) => this with
    {
        Frame = Frame?.At(origin),
        Allocation = Allocation is { } allocation
            ? allocation with { X = allocation.X + origin.X, Y = allocation.Y + origin.Y } : null,
        Field = Field with
        {
            X = Field.X + origin.X,
            Y = Field.Y + origin.Y
        },
        Content = Content is { } content
            ? content with
            {
                X = content.X + origin.X,
                Y = content.Y + origin.Y
            } : null
    };

    internal void Validate()
    {
        Options.Validate();
        static bool Valid(UiRect rect) => float.IsFinite(rect.X) && float.IsFinite(rect.Y)
            && float.IsFinite(rect.Width) && float.IsFinite(rect.Height) && rect.Width >= 0 && rect.Height >= 0;
        if (!Valid(Root) || !Valid(Field) || !Valid(ContentBounds) || !float.IsFinite(LineHeight) || LineHeight <= 0)
            throw new InvalidOperationException("Multiline input requires finite geometry and a positive line height.");
        Frame?.Validate();
    }
}

public readonly record struct UiMultilineEditResult(
    string Id,
    string Text,
    UiTextSelection Selection,
    int CaretIndex,
    float ScrollX,
    float ScrollY,
    float MaximumScrollX,
    float MaximumScrollY,
    float ContentWidth,
    float ContentHeight,
    string? CompositionText,
    float CompositionWidth,
    bool Active,
    bool Hovered,
    bool Changed)
{
    internal bool HadImeCommit { get; init; }
    internal int CompositionCaretOffset { get; init; }
    internal UiCompositionTextMap? CompositionMap { get; init; }
    internal bool Held { get; init; }
    public UiAccessibilityTextInfo? AccessibilityText
    {
        get; init;
    }
    internal UiVisualTextLines? VisualLines
    {
        get; init;
    }
    internal int VisualVersion
    {
        get; init;
    }
    internal UiRect? VisualContent
    {
        get; init;
    }
    internal UiVisualTextLines? CompositionLines
    {
        get; init;
    }
    internal int CompositionVersion
    {
        get; init;
    }
    internal bool FocusWithin { get; init; }
    internal UiInteraction ExternalInteractions { get; init; }
    internal bool Submitted { get; init; }
    /// <summary>The current text was accepted from an autofill provider and has not changed since.</summary>
    public bool IsAutofilled { get; init; }
}

public interface IUiMultilineInputBehavior
{
    static virtual bool AccessibilityFocus => false;
    static virtual bool AccessibilityValue => false;
    static abstract UiMultilineEditResult Process(UiControlContext context, string resolvedId,
        ref string value, int maxLength, in UiMultilineInputLayout layout);
}

public interface IUiMultilineInputPresentation
{
    static virtual UiAccessibilityRole EditorRole => UiAccessibilityRole.Edit;
    static virtual UiColor? SlotColor(UiControlContext context, UiMultilineInputOptions options, bool focused, bool before) => null;
    /// <summary>Promises measurement from declared extents, options and the text environment, independently of editor values.</summary>
    static virtual bool CanRetainMeasurement => false;
    static virtual bool MeasuresValue => false;
    static virtual bool SupportsChildren => false;
    static virtual UiControlTypographyScope BeginText(UiControlContext context) => default;
    static virtual UiControlTypographyScope BeginText<TPresentation>(UiControlContext context, UiMultilineInputOptions options)
        where TPresentation : IUiMultilineInputPresentation => TPresentation.BeginText(context);
    static abstract UiMultilineInputLayout Measure(UiControlContext context, float width, float height);
    static virtual UiMultilineInputLayout MeasureContent(UiControlContext context, in UiMultilineInputLayout natural,
        float width, string value, UiMultilineInputOwner? owner, UiInputSlot? before, UiInputSlot? after) => natural;
    static virtual UiMultilineInputLayout Arrange(UiControlContext context, in UiMultilineInputLayout natural, UiVector2 size) =>
        throw new NotSupportedException("This multiline presentation must implement Arrange to accept parent allocation.");
    static abstract void Paint(UiControlContext context, in UiMultilineInputLayout layout, in UiMultilineEditResult edit);
    /// <summary>Paints the autofill indicator after the multiline field and its owned slots.</summary>
    static virtual void PaintAutofillHighlight(UiControlContext context, in UiMultilineInputLayout layout) { }
    static virtual void PaintLabeled<TPresentation>(UiControlContext context, string label, in UiMultilineInputLayout layout,
        in UiMultilineEditResult edit) where TPresentation : IUiMultilineInputPresentation
        => TPresentation.Paint(context, layout, edit);
}

public readonly struct UiStandardMultilineInputBehavior : IUiMultilineInputBehavior
{
    public static bool AccessibilityValue => true;
    public static UiMultilineEditResult Process(UiControlContext context, string resolvedId,
        ref string value, int maxLength, in UiMultilineInputLayout layout) =>
        context.EditMultiline(resolvedId, ref value, maxLength, layout);
}

public sealed class UiMultilineInputOwner : IDisposable
{
    private readonly UiTextInputOwner _editor = new();
    private readonly UiScrollOwner _scrollbars = new();
    private UiVisualTextLines? _lines;
    internal UiTextDisplayFormatter? DisplayFormatter { get; private set; }
    internal void ConfigureDisplayTransformation(in UiMultilineInputOptions options)
        => DisplayFormatter = UiTextDisplayFormatter.Configure(DisplayFormatter, options);
    internal UiVisualTextLines Lines => _lines ??= new();
    internal float MeasureWrappedHeight(UiControlContext context, in UiMultilineInputLayout layout, string text, float width, float height)
    {
        var (map, preedit) = layout.MeasurementComposition;
        if (!string.IsNullOrEmpty(preedit))
        {
            var composed = map.Apply(text, preedit);
            var projection = DisplayFormatter?.ProjectComposition(composed);
            var lines = Lines.Composition;
            lines.Prepare(context.Immediate, composed, width, height, layout.LineHeight, 0, projection: projection, shapeEditor: true);
            return lines.Height;
        }
        if (text.Length == 0)
            return layout.LineHeight;
        Lines.Prepare(context.Immediate, text, width, height, layout.LineHeight, 0, formatter: DisplayFormatter, shapeEditor: true);
        return Lines.Height;
    }
    internal void UsePreparedLines(UiVisualTextLines lines) => _lines = lines;
    internal void ClearLines() => _lines?.Clear();
    internal UiScrollOwner Scrollbars => _scrollbars;
    internal UiInteractionSource? InteractionSource => _editor.InteractionSource;
    internal UiControlInteraction? Interaction => _editor.Interaction;
    internal void SetInteractionSource(UiWidget widget, UiInteractionSource? source) => _editor.SetInteractionSource(widget, source);
    internal void Validate() => _editor.Validate();
    internal void SetScrollState(UiWidget widget, UiTextScrollState? state, bool rendering = false)
        => _editor.SetScrollState(widget, state, rendering);
    internal UiTextInputLayoutObserver? LayoutObserver => _editor.LayoutObserver;
    internal void SetLayoutObserver(UiTextInputLayoutState? state, Action? callback) => _editor.SetLayoutObserver(state, callback);
    internal void Bind(UiImmediateContext context, string id)
    {
        Validate();
        if (!_scrollbars.IsBoundTo(context, id))
        {
            _scrollbars.ReleaseAuxiliary("##dragAutoScrollTime");
            ClearLines();
        }
        _editor.Bind(context, id);
        _scrollbars.Bind(context, id);
    }
    public void Dispose()
    {
        _scrollbars.ReleaseAuxiliary("##dragAutoScrollTime");
        ClearLines();
        _lines = null;
        _scrollbars.Release();
        _editor.Dispose();
    }
}

/// <summary>Owns one multiline editor while statically selecting its behavior and presentation.</summary>
[UiComponent("MultilineInput", UiComponentExposure.Infrastructure)]
public class UiMultilineInput<TBehavior, TPresentation> : UiControlWidget, IUiLabelTarget
    where TBehavior : IUiMultilineInputBehavior where TPresentation : IUiMultilineInputPresentation
{
    private string _label;
    private UiBinding<string>? _value;
    private readonly UiMultilineInputOwner _owner = new();
    private float _width;
    private float _height;
    private int _maxLength;
    private UiMultilineInputOptions _options;
    private ChildSlots? _children;

    public void SetSlots(UiInputSlot? before, UiInputSlot? after)
    {
        ThrowIfDisposed();
        UiInputChildren.Validate(before, after, TPresentation.SupportsChildren);
        if (_children?.Before == before && _children?.After == after)
            return;
        ThrowIfBuilding();
        if (before is { } b)
            ValidateOwnedChild(b.Key, b.Content);
        if (after is { } a)
            ValidateOwnedChild(a.Key, a.Content);
        if (before is { } leading)
            OwnChild(leading.Key, leading.Content);
        if (after is { } trailing)
            OwnChild(trailing.Key, trailing.Content);
        _children ??= new(this);
        _children.Before = before;
        _children.After = after;
        RequestRebuild();
    }

    protected override IUiView Build(UiBuildContext context)
    {
        var children = _children!;
        if (children.Before is { } before)
            context.Child(before.Key, () => before.Content);
        if (children.After is { } after)
            context.Child(after.Key, () => after.Content);
        return children;
    }

    protected override void RenderContent(UiImmediateContext ui)
    {
        if (_children is null)
            RenderControl(ui);
        else
            RenderBuiltContent(ui);
    }

    private sealed class ChildSlots(UiMultilineInput<TBehavior, TPresentation> owner) : UiInputChildren, IUiView
    {
        public void Render(UiImmediateContext ui) => owner.RenderControl(ui);
    }

    public UiMultilineInput(string label, UiBinding<string> value, int maxLength = 4096,
        float width = 0, float height = 0, UiWidgetIdentity identity = UiWidgetIdentity.Instance) : base(identity)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        ValidateExtent(width, nameof(width));
        ValidateExtent(height, nameof(height));
        if (maxLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxLength));
        _label = label;
        _value = value;
        _width = width;
        _height = height;
        _maxLength = maxLength;
    }

    public string Label
    {
        get => _label;
        set
        {
            ThrowIfDisposed();
            ArgumentNullException.ThrowIfNull(value);
            if (_label == value)
                return;
            _label = value;
            RequestRebuild();
        }
    }
    public UiBinding<string> Value => _value ?? throw new ObjectDisposedException(nameof(UiMultilineInput<TBehavior, TPresentation>));
    /// <summary>Shares this editor's hover, press and focus with external observers.</summary>
    public UiInteractionSource? InteractionSource
    {
        get => _owner.InteractionSource;
        set => _owner.SetInteractionSource(this, value);
    }
    public UiMultilineInputOptions Options
    {
        get => _options;
        set
        {
            ThrowIfDisposed();
            value.Validate();
            if (_options == value)
                return;
            _owner.SetScrollState(this, value.ScrollState);
            _owner.SetLayoutObserver(value.TextLayoutState, value.OnTextLayout);
            _options = value;
            RequestRebuild();
        }
    }
    public float Width
    {
        get => _width;
        set
        {
            ThrowIfDisposed();
            ValidateExtent(value, nameof(value));
            if (_width == value)
                return;
            _width = value;
            RequestRebuild();
        }
    }
    public float Height
    {
        get => _height;
        set
        {
            ThrowIfDisposed();
            ValidateExtent(value, nameof(value));
            if (_height == value)
                return;
            _height = value;
            RequestRebuild();
        }
    }
    public int MaxLength
    {
        get => _maxLength;
        set
        {
            ThrowIfDisposed();
            if (value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            _maxLength = value;
            RequestRebuild();
        }
    }

    protected virtual void OnChanged(string value) => Value.Value = value;
    protected virtual void OnSubmitted(string value) { }
    internal UiTextInputNavigation? SearchNavigation { get; set; }
    protected override bool CanRetainMeasurement => TPresentation.CanRetainMeasurement && !TPresentation.MeasuresValue;
    protected override UiVector2 MeasureContent(UiControlContext context) =>
        context.Immediate.MeasureMultiline<TPresentation>(Width, Height, Options,
            TPresentation.MeasuresValue ? Value.Value : null, _owner, _children,
            TPresentation.MeasuresValue ? PrimaryInputId(Label) : null);
    protected override void RenderControl(UiImmediateContext ui)
    {
        _owner.SetScrollState(this, Options.ScrollState, rendering: true);
        var value = Value.Value;
        var initialLength = value?.Length ?? 0;
        var inputId = PrimaryInputId(Label);
        var navigation = SearchNavigation;
        var editing = _owner.LayoutObserver is { } observer ? Options with { LayoutObserver = observer } : Options;
        var changed = ui.InputTextMultiline<TBehavior, TPresentation>(inputId, Label, ref value!, MaxLength, Width, Height, _owner,
            constrainLayout: true, out var submitted, editing, _children, navigation);
        if (changed)
        {
            OnChanged(value);
            if (editing.KeyboardOptions?.SubmittedQuery is not null)
                ui.UseAcceptedTextKeyboardQuery(ui.GetID(inputId), Value.Value);
            if (TPresentation.MeasuresValue)
            {
                InvalidateMeasurementChain();
                RequestFrame();
            }
        }
        if (navigation is not null)
        {
            var navigationId = ui.GetID(inputId);
            var accepted = Value.Value;
            if (navigation.WasFocused && accepted is not null && string.Equals(value, accepted, StringComparison.Ordinal))
                ui.RememberTextInputPosition(navigation, navigationId, accepted);
            ui.ObserveTextGrowth(navigation, navigationId, initialLength, accepted?.Length ?? 0);
        }
        if (submitted)
            OnSubmitted(Value.Value);
    }

    private static void ValidateExtent(float value, string name)
    {
        if (!float.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(name);
    }
    private protected override void ReleaseOwnedResources()
    {
        try
        {
            _owner.Dispose();
        }
        finally
        {
            _value = null;
            _label = string.Empty;
            _options = default;
            _children = null;
            SearchNavigation = null;
            base.ReleaseOwnedResources();
        }
    }
}
