namespace Duxel.Core;

/// <summary>Controls the visible text of an input that has password semantics.</summary>
public enum UiTextObfuscationMode
{
    System, Hidden, RevealLastTyped, Visible
}

public readonly record struct UiInputOptions(UiInputTextFlags Flags = UiInputTextFlags.None, string? Placeholder = null, bool Invalid = false)
{
    /// <summary>Uses password semantics and prevents clipboard export and accessible text access.</summary>
    public bool ObscuredText { get; init; }
    public UiTextObfuscationMode ObfuscationMode { get; init; }
    public char? ObfuscationCharacter { get; init; }
    internal bool AndroidLastTypedReveal { get; init; }
    public UiTextInputRules? InputRules { get; init; }
    public string? AutofillHint { get; init; }
    public string? AutofillSuggestionLabel { get; init; }
    /// <summary>Offers a new password from the active provider in this secure field.</summary>
    public bool GeneratePassword { get; init; }
    public UiPasswordGenerationReview? PasswordReview { get; init; }
    public UiTextInputTransformation? InputTransformation { get; init; }
    public UiTextDisplayGrouping? DisplayGrouping { get; init; }
    public UiTextDisplayTransformation? DisplayTransformation { get; init; }
    public UiTextDisplayStyling? DisplayStyling { get; init; }
    public UiTextDisplayParagraphStyling? DisplayParagraphStyling { get; init; }
    /// <summary>Keeps CR and LF in the value while displaying them on one line.</summary>
    public bool PreserveLineBreaks { get; init; }
    internal UiBinding<bool>? ShowSecureText { get; init; }
    public string? ContentBefore
    {
        get; init;
    }
    public string? ContentAfter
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
    internal string? ValidationMessage { get; init; }
    internal bool Required { get; init; }
    internal UiAccessibilityRole? EditorRole { get; init; }
    internal string? AccessibilityHint { get; init; }
    internal bool BeginEditing { get; init; }
    internal Func<bool>? Submit { get; init; }
    internal bool PublishDisplayText { get; init; }
    internal bool TouchSelectionHandles { get; init; }
    internal bool UseParagraphCaretNavigation { get; init; }
    internal bool ImeOwnsSearchKeys { get; init; }
    /// <summary>Controls and observes the horizontal text viewport.</summary>
    public UiTextScrollState? ScrollState { get; init; }
    public UiTextKeyboardOptions? KeyboardOptions { get; init; }
    /// <summary>Horizontal scale and shear for the displayed editor text.</summary>
    public UiTextGeometricTransform? TextGeometricTransform { get; init; }
    public UiTextShapingOptions Shaping { get; init; }
    public UiTextMotion? TextMotion { get; init; }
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
        if (GeneratePassword && (!ObscuredText || AutofillSuggestionLabel is null))
            throw new ArgumentException("Password generation requires a secure field and an autofill suggestion label.", nameof(GeneratePassword));
        if (PasswordReview is not null && !GeneratePassword)
            throw new ArgumentException("A password review requires password generation.", nameof(PasswordReview));
        InputRules?.Validate();
        DisplayGrouping?.Validate();
        if (DisplayGrouping is not null && DisplayTransformation is not null)
            throw new ArgumentException("Choose either display grouping or a display transformation.");
        if (ObscuredText && (DisplayGrouping is not null || DisplayTransformation is not null || DisplayStyling is not null ||
            DisplayParagraphStyling is not null))
            throw new ArgumentException("Secure inputs use their own visual projection.");
        if ((Flags & ~(UiInputTextFlags.ReadOnly | UiInputTextFlags.AutoSelectAll)) != 0)
            throw new ArgumentOutOfRangeException(nameof(Flags));
        if (!Enum.IsDefined(ObfuscationMode))
            throw new ArgumentOutOfRangeException(nameof(ObfuscationMode));
        if (ObfuscationCharacter is { } character && !UiTextEditBuffer.IsObfuscationCharacter(character))
            throw new ArgumentOutOfRangeException(nameof(ObfuscationCharacter), "Use one printable, non-combining BMP character.");
        if (!ObscuredText && (ObfuscationMode != UiTextObfuscationMode.System || ObfuscationCharacter.HasValue || ShowSecureText is not null))
            throw new ArgumentException("Obfuscation settings require password semantics.");
    }
}

internal static class UiInputValue
{
    internal static string Validate(string? text, int maxLength, bool preserveLineBreaks)
    {
        if (text is null || text.Length > maxLength || UiAccessibilityTree.ContainsControl(text, preserveLineBreaks))
            throw new InvalidOperationException("The editor value must be non-null and satisfy its length and control-character rules.");
        return text;
    }
}

internal interface IUiInputPresentationData;

public readonly record struct UiInputLayout(UiVector2 Size, UiRect Field, UiRect Content, UiVector2 LabelPosition, float LineHeight)
{
    public UiInputOptions Options
    {
        get; init;
    }
    public UiRect? Editing
    {
        get; init;
    }
    internal bool BeforeChild
    {
        get; init;
    }
    internal bool AfterChild
    {
        get; init;
    }
    public bool HasBeforeChild => BeforeChild;
    public bool HasAfterChild => AfterChild;
    public UiRect? Before
    {
        get; init;
    }
    public UiRect? After
    {
        get; init;
    }
    public UiRect EditingBounds => Editing ?? Field;
    internal UiRect? Interaction { get; init; }
    internal UiRect InteractionBounds => Interaction ?? EditingBounds;
    internal bool AlignTextRight { get; init; }
    internal bool CenterText { get; init; }
    internal float TextAlignmentOffset(float advance)
        => CenterText ? MathF.Max(0, Content.Width - advance) / 2
            : AlignTextRight ? MathF.Max(0, Content.Width - advance) : 0;
    internal UiRect? LabelLane { get; init; }
    internal void Validate()
    {
        static bool Rect(UiRect rect) => float.IsFinite(rect.X) && float.IsFinite(rect.Y) && float.IsFinite(rect.Width) && float.IsFinite(rect.Height);
        if (!float.IsFinite(Size.X) || !float.IsFinite(Size.Y) || Size.X < 0 || Size.Y < 0 || !Rect(Field) || Field.Width < 0 || Field.Height < 0
            || !Rect(Content) || Editing is { } editing && (!Rect(editing) || editing.Width < 0 || editing.Height < 0)
            || Interaction is { } hit && (!Rect(hit) || hit.Width < 0 || hit.Height < 0)
            || LabelLane is { } lane && (!Rect(lane) || lane.Width < 0 || lane.Height < 0)
            || Before is { } before && (!Rect(before) || before.Width < 0 || before.Height < 0) || After is { } after && (!Rect(after) || after.Width < 0 || after.Height < 0)
            || !float.IsFinite(LabelPosition.X) || !float.IsFinite(LabelPosition.Y) || !float.IsFinite(LineHeight) || LineHeight <= 0)
            throw new InvalidOperationException("Input presentation returned invalid layout.");
    }
    public UiInputLayout At(UiVector2 origin) => this with
    {
        Field = Field with
        {
            X = Field.X + origin.X,
            Y = Field.Y + origin.Y
        },
        Content = Content with
        {
            X = Content.X + origin.X,
            Y = Content.Y + origin.Y
        },
        LabelPosition = new(LabelPosition.X + origin.X, LabelPosition.Y + origin.Y),
        Editing = Offset(Editing, origin),
        Interaction = Offset(Interaction, origin),
        LabelLane = Offset(LabelLane, origin),
        Before = Offset(Before, origin),
        After = Offset(After, origin)
    };
    private static UiRect? Offset(UiRect? rect, UiVector2 origin) => rect is { } value ? value with { X = value.X + origin.X, Y = value.Y + origin.Y } : null;
}
public readonly record struct UiInputEditResult(string Id, string Text, UiTextSelection Selection, int CaretIndex, float ScrollX,
    string? CompositionText, float CompositionWidth, bool Active, bool Hovered, bool Changed)
{
    internal UiInteraction ExternalInteractions { get; init; }
    internal float MaximumScrollX { get; init; }
    internal bool HadImeCommit { get; init; }
    internal int CompositionCaretOffset { get; init; }
    internal int LineShapeRevision { get; init; }
    internal float TextAdvance { get; init; }
    internal UiSingleLineTextLayout? LineLayout
    {
        get; init;
    }
    internal UiSingleLineComposition? CompositionLayout
    {
        get; init;
    }
    internal float AlignmentOffset { get; init; }
    internal UiTextDisplayProjection? DisplayProjection { get; init; }
    public UiAccessibilityTextInfo? AccessibilityText
    {
        get; init;
    }
    public bool Held
    {
        get; init;
    }
    public bool FocusWithin
    {
        get; init;
    }
    /// <summary>The current text was accepted from an autofill provider and has not changed since.</summary>
    public bool IsAutofilled { get; init; }
}
public readonly record struct UiInputTextPaint(UiColor Text, UiColor Selection, UiColor Caret)
{
    // A rounded insertion bar is centered on the unrounded glyph advance.
    // Zero keeps the original pixel-snapped, inset line.
    internal float RoundedCaretWidth { get; init; }
    internal UiTouchTextToolbarStyle? TouchToolbar { get; init; }
    internal UiTouchTextMagnifierStyle? TouchMagnifier { get; init; }
    internal UiColor? TouchHandleColor { get; init; }
    internal UiTextDefaults? PlaceholderTypography { get; init; }
    public bool Typography
    {
        get; init;
    }
}

public interface IUiTextInputBehavior
{
    static virtual bool AccessibilityValue => false;
    static virtual bool AccessibilityFocus => false;
    static abstract UiInputEditResult Process(UiControlContext context, string resolvedId, ref string value, int maxLength, in UiInputLayout layout);
}
public interface IUiInputPresentation
{
    /// <summary>Promises measurement from options, declared slot sizes and the text environment, independently of editor state.</summary>
    static virtual bool CanRetainMeasurement => false;
    static virtual UiControlTypographyScope BeginText(UiControlContext context) => default;
    static virtual UiControlTypographyScope BeginText<TPresentation>(UiControlContext context, UiInputOptions options)
        where TPresentation : IUiInputPresentation => TPresentation.BeginText(context);
    static virtual bool SupportsChildren => false;
    static abstract UiInputLayout Measure(UiControlContext context, string label, float width);
    static virtual UiInputLayout MeasureContent(UiControlContext context, in UiInputLayout local, UiInputOptions options) => local;
    static virtual UiInputLayout Arrange(UiControlContext context, in UiInputLayout local, UiInputOptions options, UiVector2 allocatedSize)
        => throw new NotSupportedException("This Input presentation must implement Arrange to accept a different parent allocation.");
    static virtual UiInputLayout Place(UiControlContext context, in UiInputLayout local, UiVector2 origin) => local.At(origin);
    /// <summary>Paints the autofill indicator after the field and its owned slots.</summary>
    static virtual void PaintAutofillHighlight(UiControlContext context, in UiInputLayout layout) { }
    static virtual void PaintBeforeEdit(UiControlContext context, string label, in UiInputLayout layout)
    {
    }
    static abstract void Paint(UiControlContext context, string label, in UiInputLayout layout, in UiInputEditResult edit);
}
public readonly struct UiStandardTextInputBehavior : IUiTextInputBehavior
{
    public static bool AccessibilityValue => true;
    public static bool AccessibilityFocus => true;
    public static UiInputEditResult Process(UiControlContext context, string resolvedId, ref string value, int maxLength, in UiInputLayout layout) =>
        context.EditSingleLine(resolvedId, ref value, maxLength, layout);
}
internal readonly struct UiLegacyTextInputBehavior : IUiTextInputBehavior
{
    public static bool AccessibilityValue => true;
    public static bool AccessibilityFocus => true;
    public static UiInputEditResult Process(UiControlContext context, string resolvedId, ref string value, int maxLength, in UiInputLayout layout) =>
        context.EditSingleLine(resolvedId, ref value, maxLength, layout, context.LegacyInputSelectAllOnFocus);
}
/// <summary>Compatibility presentation; compiled Fluent input presentations are implemented separately.</summary>
public readonly struct UiContextInputPresentation : IUiInputPresentation
{
    public static UiInputLayout Arrange(UiControlContext context, in UiInputLayout local, UiInputOptions options, UiVector2 allocatedSize) => context.ArrangeContextInput(local, allocatedSize);
    public static UiInputLayout Measure(UiControlContext context, string label, float width) => context.MeasureContextInput(label, width);
    public static UiInputLayout Place(UiControlContext context, in UiInputLayout local, UiVector2 origin) => context.PlaceContextInput(local, origin);
    public static void PaintBeforeEdit(UiControlContext context, string label, in UiInputLayout layout) => context.PaintContextInputLabel(label, layout);
    public static void Paint(UiControlContext context, string label, in UiInputLayout layout, in UiInputEditResult edit) => context.PaintContextInput(layout, edit);
}

/// <summary>One logical input owns its edit history independently of its presentation.</summary>
public sealed class UiTextInputOwner : IDisposable
{
    internal Action<UiImmediateContext, string, string?>? FocusLost;
    private readonly WeakReference<UiImmediateContext> _context = new(null!);
    private string? _id;
    private UiTextScrollState? _scrollState;
    internal UiInteractionSource? InteractionSource { get; private set; }
    internal UiControlInteraction? Interaction { get; private set; }
    internal UiTextInputLayoutObserver? LayoutObserver { get; private set; }
    private bool ObservesFocus => FocusLost is not null || Interaction is not null;
    private bool _disposed;
    internal bool IsDisposed => _disposed;
    internal void Validate() => ObjectDisposedException.ThrowIf(_disposed, this);
    internal void SetInteractionSource(UiWidget widget, UiInteractionSource? source)
    {
        Validate();
        if (ReferenceEquals(InteractionSource, source))
            return;
        var previous = Interaction;
        InteractionSource = source;
        Interaction = source is null ? null : new(source, widget.RequestFrame);
        if (!ObservesFocus && _id is { } id && _context.TryGetTarget(out var context))
            context.UnregisterTextFocusOwner(id, this);
        previous?.Dispose();
        widget.RequestFrame();
    }
    internal void SetScrollState(UiWidget widget, UiTextScrollState? state, bool rendering = false)
    {
        if (ReferenceEquals(_scrollState, state) || (!rendering && _id is null))
            return;
        state?.Attach(widget.RequestFrame);
        _scrollState?.Detach();
        _scrollState = state;
    }
    internal void SetLayoutObserver(UiTextInputLayoutState? state, Action? callback)
    {
        if (LayoutObserver?.Matches(state, callback) == true)
            return;
        LayoutObserver?.Dispose();
        LayoutObserver = state is null && callback is null ? null : new(state, callback);
    }
    internal void Bind(UiImmediateContext context, string id)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_id == id && _context.TryGetTarget(out var previous) && ReferenceEquals(previous, context))
        {
            if (ObservesFocus)
                context.RegisterTextFocusOwner(id, this);
            return;
        }
        Release();
        _id = id;
        _context.SetTarget(context);
        if (ObservesFocus)
            context.RegisterTextFocusOwner(id, this);
    }
    private void Release()
    {
        var id = _id;
        _context.TryGetTarget(out var context);
        _id = null;
        _context.SetTarget(null!);
        if (id is not null && context is not null)
        {
            context.UnregisterTextFocusOwner(id, this);
            context.ReleaseOwnedTextInput(id);
        }
    }
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        FocusLost = null;
        _scrollState?.Detach();
        _scrollState = null;
        LayoutObserver?.Dispose();
        LayoutObserver = null;
        var interaction = Interaction;
        Interaction = null;
        InteractionSource = null;
        try { interaction?.Dispose(); }
        finally { Release(); }
    }
}

public class UiInput<TBehavior, TPresentation> : UiControlWidget, IUiLabelTarget
    where TBehavior : IUiTextInputBehavior where TPresentation : IUiInputPresentation
{
    private string _label;
    private UiBinding<string>? _value;
    private readonly UiTextInputOwner _owner = new();
    private float _width;
    private int _maxLength;
    private UiInputOptions _options;
    private ChildSlots? _children;
    public UiInputSlot? BeforeSlot
    {
        get => _children?.Before; set => SetSlots(value, AfterSlot);
    }
    public UiInputSlot? AfterSlot
    {
        get => _children?.After; set => SetSlots(BeforeSlot, value);
    }
    public void SetSlots(UiInputSlot? before, UiInputSlot? after)
    {
        ThrowIfDisposed();
        UiInputChildren.Validate(before, after, TPresentation.SupportsChildren);
        if (BeforeSlot == before && AfterSlot == after)
            return;
        ThrowIfBuilding();
        if (before is { } b)
            ValidateOwnedChild(b.Key, b.Content);
        if (after is { } a)
            ValidateOwnedChild(a.Key, a.Content);
        if (before is { } b2)
            OwnChild(b2.Key, b2.Content);
        if (after is { } a2)
            OwnChild(a2.Key, a2.Content);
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
    private sealed class ChildSlots(UiInput<TBehavior, TPresentation> owner) : UiInputChildren, IUiView
    {
        public void Render(UiImmediateContext ui) => owner.RenderControl(ui);
    }
    public UiInput(string label, UiBinding<string> value, int maxLength, float width = 0, UiWidgetIdentity identity = UiWidgetIdentity.Instance) : base(identity)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        if (maxLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxLength));
        if (!float.IsFinite(width) || width < 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        _label = label;
        _value = value;
        _maxLength = maxLength;
        _width = width;
    }
    public string Label
    {
        get => _label; set
        {
            ThrowIfDisposed();
            ArgumentNullException.ThrowIfNull(value);
            if (_label == value)
                return;
            _label = value;
            RequestRebuild();
        }
    }
    public UiBinding<string> Value => _value ?? throw new ObjectDisposedException(nameof(UiInput<TBehavior, TPresentation>));
    /// <summary>Shares this editor's hover, press and focus with external observers.</summary>
    public UiInteractionSource? InteractionSource
    {
        get => _owner.InteractionSource;
        set => _owner.SetInteractionSource(this, value);
    }
    public UiInputOptions Options
    {
        get => _options; set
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
        get => _width; set
        {
            ThrowIfDisposed();
            if (!float.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_width == value)
                return;
            _width = value;
            RequestRebuild();
        }
    }
    public int MaxLength
    {
        get => _maxLength; set
        {
            ThrowIfDisposed();
            if (value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (_maxLength == value)
                return;
            _maxLength = value;
            RequestRebuild();
        }
    }
    protected override bool CanRetainMeasurement => TPresentation.CanRetainMeasurement;
    protected virtual void OnChanged(string value) => Value.Value = value;
    protected override UiVector2 MeasureContent(UiControlContext context) => context.MeasureInput<TPresentation>(Label, Width, Options, _children);
    protected override void RenderControl(UiImmediateContext ui)
    {
        _owner.SetScrollState(this, Options.ScrollState, rendering: true);
        var value = Value.Value;
        var inputId = PrimaryInputId(Label);
        var editing = _owner.LayoutObserver is { } observer ? Options with { LayoutObserver = observer } : Options;
        if (ui.InputText<TBehavior, TPresentation>(inputId, Label, ref value, MaxLength, Width, _owner, editing, _children, constrainLayout: true))
        {
            OnChanged(value);
            if (editing.KeyboardOptions?.SubmittedQuery is not null)
                ui.UseAcceptedTextKeyboardQuery(ui.GetID(inputId), Value.Value);
        }
    }
    private protected override void ReleaseOwnedResources()
    {
        try
        {
            _owner.Dispose();
        }
        finally { _value = null; _label = string.Empty; _options = default; _children = null; base.ReleaseOwnedResources(); }
    }
}
