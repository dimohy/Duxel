namespace Duxel.Core;

public enum UiSearchBoxSize
{
    Medium, Small, Large
}

internal sealed record UiSearchBoxConfiguration(UiInputOptions EditingOptions, UiInputSlot? BeforeSlot, UiInputSlot? AfterSlot);

[UiDslOptions]
public readonly record struct UiSearchBoxOptions(float Width = 250, UiSearchBoxSize Size = UiSearchBoxSize.Medium,
    UiInputAppearance Appearance = UiInputAppearance.Outline, string? Placeholder = null,
    bool ReadOnly = false, bool Invalid = false, bool RightToLeft = false, string ClearLabel = "Clear search")
{
    public UiSearchBoxOptions() : this(250, UiSearchBoxSize.Medium, UiInputAppearance.Outline, null, false, false, false, "Clear search") { }
    /// <summary>Controls and observes the horizontal text viewport.</summary>
    public UiTextScrollState? ScrollState { get; init; }
    [UiDslOptions] public UiTextKeyboardOptions? KeyboardOptions { get; init; }
    /// <summary>Changes displayed glyphs without altering the search query or submitted value.</summary>
    public UiTextDisplayTransformation? DisplayTransformation { get; init; }
    public UiTextGeometricTransform? TextGeometricTransform { get; init; }
    [UiDslOptions] public UiTextShapingOptions Shaping { get; init; }
    /// <summary>Keeps CR and LF in the value while displaying them on one line.</summary>
    [UiDslOptions] public bool PreserveLineBreaks { get; init; }
    internal object? PresentationData { get; init; }
    internal UiSearchBoxConfiguration? Configuration { get; init; }
    internal UiInputSlot? BeforeSlot => Configuration?.BeforeSlot;
    internal UiInputSlot? AfterSlot => Configuration?.AfterSlot;
    internal UiSearchBoxOptions WithInheritedDirection(bool rightToLeft) =>
        rightToLeft && !RightToLeft ? this with { RightToLeft = true } : this;

    internal void Validate()
    {
        KeyboardOptions?.Validate();
        TextGeometricTransform?.Validate();
        Shaping.ParagraphStyle?.Validate();
        if (!float.IsFinite(Width) || Width <= 0 || (uint)Size > 2 || (uint)Appearance > 3)
            throw new ArgumentOutOfRangeException(nameof(UiSearchBoxOptions));
        ArgumentException.ThrowIfNullOrWhiteSpace(ClearLabel);
        if (UiAccessibilityTree.ContainsControl(ClearLabel, false) || Placeholder is { } placeholder && UiAccessibilityTree.ContainsControl(placeholder, false))
            throw new ArgumentException("Search labels must be single-line text.");
        Configuration?.EditingOptions.Validate();
    }
}

public interface IUiSearchBoxPresentation
{
    static virtual UiAccessibilityRole EditorRole => UiAccessibilityRole.SearchBox;
    static virtual bool KeepClearForText => false;
    static virtual float MaximumWidth => 468;
    // Leave room for a presentation's exterior outline, without expanding its input target.
    static virtual UiRect PaintBounds(UiRect field) => field;
    static virtual UiColor? SlotColor(UiControlContext context, UiSearchBoxOptions options, UiInputEditResult edit, bool before) => null;
    static abstract UiControlTypographyScope BeginText(UiControlContext context, UiSearchBoxOptions options);
    static abstract UiVector2 Measure(UiControlContext context, UiSearchBoxOptions options);
    static abstract UiInputLayout Arrange(UiControlContext context, UiRect bounds, UiSearchBoxOptions options, bool focused);
    static abstract void Paint(UiControlContext context, UiInputLayout layout, UiInputEditResult edit,
        UiSearchBoxOptions options, UiButtonInteraction clear, bool showClear);
}

/// <summary>A single-line search editor with a decorative search icon and a non-tab-stop clear action.</summary>
public class UiSearchBox<TBehavior, TPresentation> : UiControlWidget, IUiLabelTarget
    where TBehavior : IUiPointerActivationBehavior
    where TPresentation : IUiSearchBoxPresentation
{
    private UiBinding<string>? _text;
    private readonly UiTextInputOwner _editor = new();
    private UiSearchBoxOptions _options;
    private bool _reportedFocus;
    // RenderSearchBox clips painting to the presentation's PaintBounds. Plain
    // layout parents must not clip an external focus ring to the input target.
    internal override bool AllowsContentOverflow => true;
    public Action<string>? Submitted { get; set; }
    public Action<bool>? FocusChanged { get; set; }
    public Action? EscapePressed { get; set; }
    internal UiTextInputNavigation? SearchNavigation { get; set; }
    public string Label
    {
        get;
    }
    public int MaxLength
    {
        get;
    }
    public UiBinding<string> Text => _text ?? throw new ObjectDisposedException(GetType().Name);
    /// <summary>Shares this editor's hover, press and focus with external observers.</summary>
    public UiInteractionSource? InteractionSource
    {
        get => _editor.InteractionSource;
        set => _editor.SetInteractionSource(this, value);
    }
    public UiSearchBoxOptions Options
    {
        get => _options;
        set
        {
            ThrowIfDisposed();
            value.Validate();
            if (value.BeforeSlot != _options.BeforeSlot || value.AfterSlot != _options.AfterSlot)
                throw new InvalidOperationException("Search slots are owned for the lifetime of their editor.");
            if (value == _options)
                return;
            ThrowIfBuilding();
            _editor.SetScrollState(this, value.ScrollState);
            _options = value;
            RequestRebuild();
        }
    }
    public UiSearchBox(string label, UiBinding<string> text, int maxLength = 4096,
        UiSearchBoxOptions? options = null, UiWidgetIdentity identity = UiWidgetIdentity.Instance) : base(identity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(text);
        if (maxLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxLength));
        _options = options ?? new();
        _options.Validate();
        var before = _options.BeforeSlot;
        var after = _options.AfterSlot;
        UiInputChildren.Validate(before, after, supportsChildren: true);
        if (before is { } first)
            ValidateOwnedChild(first.Key, first.Content);
        if (after is { } second)
            ValidateOwnedChild(second.Key, second.Content);
        if (before is { } adoptedBefore)
            OwnChild(adoptedBefore.Key, adoptedBefore.Content);
        if (after is { } adoptedAfter)
            OwnChild(adoptedAfter.Key, adoptedAfter.Content);
        Label = label;
        _text = text;
        MaxLength = maxLength;
    }
    internal static string ValidateText(string? text, int maxLength, bool preserveLineBreaks)
        => UiInputValue.Validate(text, maxLength, preserveLineBreaks);
    protected override UiVector2 MeasureContent(UiControlContext context)
        => context.LayoutConstraints.Constrain(TPresentation.Measure(context, _options.WithInheritedDirection(context.RightToLeft)));
    protected override void RenderControl(UiImmediateContext ui)
    {
        _editor.SetScrollState(this, _options.ScrollState, rendering: true);
        var signal = ui.RenderSearchBox<TPresentation>(PrimaryInputId(Label), Label, Text, MaxLength, _editor,
            _options.WithInheritedDirection(ui.RightToLeft), TBehavior.PointerActivation,
            observeCommands: Submitted is not null || EscapePressed is not null, SearchNavigation);
        if (_reportedFocus != signal.Focused)
        {
            _reportedFocus = signal.Focused;
            FocusChanged?.Invoke(signal.Focused);
        }
        if (signal.Submit)
            Submitted?.Invoke(Text.Value);
        if (signal.Dismiss)
            EscapePressed?.Invoke();
    }
    private protected override void ReleaseOwnedResources()
    {
        FocusChanged = null;
        Submitted = null;
        EscapePressed = null;
        SearchNavigation = null;
        try
        {
            _editor.Dispose();
        }
        finally { _text = null; _options = default; base.ReleaseOwnedResources(); }
    }
}

/// <summary>Search editor whose clear button activates on pointer release.</summary>
public class UiSearchBox<TPresentation> : UiSearchBox<UiReleaseButtonBehavior, TPresentation>
    where TPresentation : IUiSearchBoxPresentation
{
    public UiSearchBox(string label, UiBinding<string> text, int maxLength = 4096,
        UiSearchBoxOptions? options = null, UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : base(label, text, maxLength, options, identity) { }
}
