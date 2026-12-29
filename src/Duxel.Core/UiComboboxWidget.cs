namespace Duxel.Core;

[UiDslOptions]
public readonly record struct UiComboboxOptions(UiDropdownOptions? Field = null, int MaxLength = 4096, bool Freeform = false, string EmptyText = "No matches")
{
    public UiComboboxOptions() : this(null, 4096, false) { }
    internal UiDropdownOptions FieldOptions => Field ?? new();
    internal bool SplitMenuAnchors { get; init; }
    internal void Validate()
    {
        FieldOptions.Validate();
        ArgumentException.ThrowIfNullOrWhiteSpace(EmptyText);
        if (UiAccessibilityTree.ContainsControl(EmptyText, false))
            throw new ArgumentException("Empty-result text must be single-line.", nameof(EmptyText));
        if (MaxLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(MaxLength));
    }
}

public interface IUiComboboxPresentation : IUiDropdownPresentation
{
    /// <summary>Room for an outer bezel or focus ring, still clipped to the parent. Input uses the original bounds.</summary>
    static virtual UiRect EditorClip(UiRect bounds) => bounds;
    static abstract UiControlTypographyScope BeginText(UiControlContext context, UiDropdownOptions options);
    static abstract UiInputLayout EditingLayout(UiControlContext context, UiRect bounds, UiDropdownOptions options);
    static abstract void PaintEditor(UiControlContext context, UiInputLayout layout, UiInputEditResult edit, UiDropdownOptions options, bool open);
    static virtual void PaintEditorField<TPresentation>(UiControlContext context, UiInputLayout layout, UiInputEditResult edit,
        UiDropdownOptions options, bool open, string label) where TPresentation : IUiComboboxPresentation
        => TPresentation.PaintEditor(context, layout, edit, options, open);
}

/// <summary>One text editor, canonical selection and filtered popup retain their independent state and ownership.</summary>
public class UiCombobox<TBehavior, TPresentation> : UiControlWidget, IUiLabelTarget
    where TBehavior : IUiMenuBehavior
    where TPresentation : IUiComboboxPresentation
{
    private UiOptionSelection? _selection;
    private UiFilteredOptionSelection? _filtered;
    private UiBinding<string>? _text;
    private Action<bool>? _openChanged;
    private bool _lastReportedOpen;
    private readonly UiTextInputOwner _editor = new();
    private readonly UiOwnedMenuState _popup = new();
    private readonly UiMenuInputState _logical = new();
    private UiComboboxOptions _options;
    public string Label
    {
        get;
    }
    public bool IsOpen => _popup.Menu.Open;
    /// <summary>Optional authoritative state. Its setter receives requests and may reject them by retaining the previous value.</summary>
    public UiBinding<bool>? Open
    {
        get => _popup.Menu.OpenBinding;
        set
        {
            ThrowIfDisposed();
            if (ReferenceEquals(value, Open))
                return;
            ThrowIfBuilding();
            _popup.Menu.OpenBinding = value;
            RequestRebuild();
        }
    }
    /// <summary>Notifies actual observed transitions once; rejected requests produce no transition notification.</summary>
    public Action<bool>? OpenChanged
    {
        get => _openChanged;
        set
        {
            ThrowIfDisposed();
            _openChanged = value;
        }
    }
    public string SelectedText => _selection?.Text ?? string.Empty;
    public ReadOnlySpan<UiSelectOption> Items => _selection?.Options ?? [];
    public UiBinding<string> Text => _text ?? throw new ObjectDisposedException(GetType().Name);
    public UiComboboxOptions Options
    {
        get => _options;
        set
        {
            ThrowIfDisposed();
            value.Validate();
            if (value == _options)
                return;
            ThrowIfBuilding();
            _options = value;
            RequestRebuild();
        }
    }
    public UiCombobox(string label, UiBinding<string> text, UiBinding<string?> selection, UiSelectOption[] items,
        UiComboboxOptions? options = null, UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : this(label, text, new UiOptionSelection(items, selection), options, identity, excludeSelected: false) { }
    public UiCombobox(string label, UiBinding<string> text, UiBinding<string[]> selection, UiSelectOption[] items,
        UiComboboxOptions? options = null, UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : this(label, text, new UiOptionSelection(items, selection), options, identity, excludeSelected: false) { }
    internal UiComboboxCompletion? Completion { get; set; }
    internal UiCombobox(string label, UiBinding<string> text, UiOptionSelection selection, UiComboboxOptions? options,
        UiWidgetIdentity identity = UiWidgetIdentity.Instance, bool excludeSelected = true) : base(identity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(text);
        _options = options ?? new();
        _options.Validate();
        Label = label;
        _text = text;
        _selection = selection;
        UiMenuContentOwnership.Update(this, selection.MenuItems, null, out _);
        _filtered = new(selection) { ExcludeSelected = excludeSelected };
    }
    protected override bool CanRetainMeasurement => TPresentation.CanRetainMeasurement;
    protected override UiVector2 MeasureContent(UiControlContext context)
        => context.LayoutConstraints.Constrain(TPresentation.Measure(context, _options.FieldOptions.WithInheritedDirection(context.RightToLeft)));
    protected override void RenderControl(UiImmediateContext ui)
    {
        _popup.Attach(ui);
        _selection!.Synchronize();
        var text = Text.Value ?? throw new InvalidOperationException("Combobox text cannot be null.");
        if (text.Length > _options.MaxLength || UiAccessibilityTree.ContainsControl(text, false))
            throw new InvalidOperationException("Combobox text exceeds its single-line input contract.");
        if (ui.RenderCombobox<TBehavior, TPresentation>(PrimaryInputId(Label), Label, ref text, _selection, _filtered!,
            _popup.Menu, _logical, _editor, _options, Open, Completion))
            Text.Value = text;
        if (_lastReportedOpen != IsOpen)
        {
            _lastReportedOpen = IsOpen;
            _openChanged?.Invoke(IsOpen);
        }
    }
    private protected override void ReleaseOwnedResources()
    {
        try
        {
            _editor.Dispose();
        }
        finally
        {
            _popup.Menu.OpenBinding = null;
            _popup.Dispose();
            _selection = null;
            _filtered = null;
            _text = null;
            _openChanged = null;
            base.ReleaseOwnedResources();
        }
    }
}

public class UiCombobox<TPresentation> : UiCombobox<UiDefaultMenuBehavior, TPresentation>
    where TPresentation : IUiComboboxPresentation
{
    public UiCombobox(string label, UiBinding<string> text, UiBinding<string?> selection, UiSelectOption[] items,
        UiComboboxOptions? options = null, UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : base(label, text, selection, items, options, identity) { }

    public UiCombobox(string label, UiBinding<string> text, UiBinding<string[]> selection, UiSelectOption[] items,
        UiComboboxOptions? options = null, UiWidgetIdentity identity = UiWidgetIdentity.Instance)
        : base(label, text, selection, items, options, identity) { }

    internal UiCombobox(string label, UiBinding<string> text, UiOptionSelection selection, UiComboboxOptions options,
        bool excludeSelected = true)
        : base(label, text, selection, options, excludeSelected: excludeSelected) { }
}
