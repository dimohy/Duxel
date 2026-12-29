using System.Reflection;

[assembly: AssemblyMetadata("Duxel.Dsl.WidgetSet.Widget", "Duxel.Core.Widget")]

namespace Duxel.Core;

/// <summary>Semantic text styles. Descriptions wrap in the space provided by their parent.</summary>
public enum UiTextRole { Body, Title, Subtitle, Description }

/// <summary>
/// Supplies the visual and interaction policy for the semantic controls in <see cref="Widget"/>.
/// Return a new, unowned renderer for each call. Bindings and actions belong to the caller.
/// Reuse a single set across light and dark palettes that share their control implementations.
/// </summary>
public interface IUiWidgetSet
{
    UiWidget Text(string text) => Text(() => text);
    UiWidget Text(string text, UiTextRole role) => Text(text);
    UiWidget Text(Func<string> text);
    UiWidget Button(string label, Action onClick, UiButtonRole role);
    UiWidget Checkbox(string label, UiBinding<bool> value);
    UiWidget Switch(string label, UiBinding<bool> value);
    UiWidget TextField(string label, UiBinding<string> value, int maxLength, float width);
    UiSliderControl Slider(string label, UiBinding<float> value, float minimum, float maximum, float? step, float width);
    UiWidget Select(string label, UiBinding<string?> selection, UiSelectOption[] items, float width);
    UiWidget RadioGroup(string label, UiBinding<string?> selection, UiRadioOption[] items, float width);
    UiWidget SegmentedControl(string label, UiBinding<string?> selection, UiSegmentOption[] items, float width);
    UiWidget ProgressBar(string label, Func<float> progress, float width);
}

/// <summary>
/// Theme-independent Duxel controls for C# and .duxel views. Install a widget design at the
/// app root or use a local <see cref="UiThemeProvider"/>. The app bootstrap discovers referenced designs at compile time.
/// </summary>
public static partial class Widget
{
    public static UiThemeProvider Theme(UiWidget child, UiCompiledDesign design, bool paintBackground = true)
    {
        var provider = new UiThemeProvider(child, paintBackground: paintBackground);
        provider.ApplyDesign(design);
        return provider;
    }

    public static UiWidget Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new ThemedControl(nameof(Text), set => set.Text(text));
    }

    public static UiWidget Text(string text, UiTextRole role)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        return role == UiTextRole.Body ? Text(text) : new ThemedControl(nameof(Text), set => set.Text(text, role));
    }

    public static UiWidget Text(Func<string> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new ThemedControl(nameof(Text), set => set.Text(text));
    }

    public static UiWidgetButton Button(string label, Action? onClick = null, UiButtonRole role = UiButtonRole.Normal)
    {
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        return new UiWidgetButton(label, onClick, role);
    }

    public static UiWidget Checkbox(string label, UiBinding<bool> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new ThemedControl(label, set => set.Checkbox(label, value));
    }

    public static UiWidget Switch(string label, UiBinding<bool> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new ThemedControl(label, set => set.Switch(label, value));
    }

    public static UiWidget TextField(string label, UiBinding<string> value, int maxLength = 1024, float width = 260)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLength);
        ValidateWidth(width);
        return new ThemedControl(label, set => set.TextField(label, value, maxLength, width));
    }

    public static UiWidgetSlider Slider(string label, UiBinding<float> value, float minimum = 0, float maximum = 100,
        float? step = null, float width = 260)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!float.IsFinite(minimum)) throw new ArgumentOutOfRangeException(nameof(minimum));
        if (!float.IsFinite(maximum - minimum) || maximum <= minimum) throw new ArgumentOutOfRangeException(nameof(maximum));
        if (step is { } increment && (!float.IsFinite(increment) || increment <= 0))
            throw new ArgumentOutOfRangeException(nameof(step));
        ValidateWidth(width);
        return new UiWidgetSlider(label, set => set.Slider(label, value, minimum, maximum, step, width));
    }

    public static UiWidget Select(string label, UiBinding<string?> selection, UiSelectOption[] items, float width = 260)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(items);
        ValidateWidth(width);
        var options = items.ToArray();
        return new ThemedControl(label, set => set.Select(label, selection, options, width));
    }

    /// <summary>One tab stop with arrow-key navigation. Each option must have a distinct value.</summary>
    public static UiWidget RadioGroup(string label, UiBinding<string?> selection, UiRadioOption[] items, float width = 260)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(items);
        ValidateWidth(width);
        var options = items.ToArray();
        return new ThemedControl(label, set => set.RadioGroup(label, selection, options, width));
    }

    public static UiWidget SegmentedControl(string label, UiBinding<string?> selection, UiSegmentOption[] items,
        float width = 320)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(items);
        ValidateWidth(width);
        var options = items.ToArray();
        return new ThemedControl(label, set => set.SegmentedControl(label, selection, options, width));
    }

    public static UiWidget ProgressBar(string label, Func<float> progress, float width = 260)
    {
        ArgumentNullException.ThrowIfNull(progress);
        ValidateWidth(width);
        return new ThemedControl(label, set => set.ProgressBar(label, progress, width));
    }

    private static void ValidateWidth(float width)
    {
        if (!float.IsFinite(width) || width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
    }

    private sealed class ThemedControl(string label, Func<IUiWidgetSet, UiWidget> create) : UiThemedWidget(label)
    {
        private protected override UiWidget CreateRenderer(IUiWidgetSet set) => create(set);
    }
}

// The control, its layout slot and bindings survive design changes. Keep just one
// renderer. Resolve during both passes because rendering can run without measurement.
public abstract class UiThemedWidget : UiControlWidget
{
    private const string Part = "\u001fpart";
    private IUiWidgetSet? _set;
    private UiWidget? _renderer;
    private string? _rendererName;

    // A transparent theme wrapper must not introduce a new clipping edge.
    // Keep the active control's focus, shadow and pressed-state allowance.
    internal override bool AllowsContentOverflow => _renderer?.AllowsContentOverflow == true;
    internal override bool AllowsVisualOverflow => base.AllowsVisualOverflow || _renderer?.AllowsVisualOverflow == true;

    private protected UiThemedWidget(string label) => ArgumentException.ThrowIfNullOrWhiteSpace(label);
    private protected abstract UiWidget CreateRenderer(IUiWidgetSet set);
    private protected UiWidget? CurrentRenderer => _renderer;

    // A label can change inside the active renderer's click handler. Retire
    // that renderer on the next pass, after its input processing is complete.
    private protected void InvalidateRenderer()
    {
        _set = null;
        RequestRebuild();
    }

    private UiWidget Resolve(IUiWidgetSet? set)
    {
        if (set is null)
            throw new InvalidOperationException("Select a widget design at the app root or with Widget.Theme before using a common control.");
        if (_renderer is not null && ReferenceEquals(_set, set))
        {
            _renderer.AccessibleName = AccessibleName ?? _rendererName;
            return _renderer;
        }
        var next = CreateRenderer(set) ?? throw new InvalidOperationException("The widget set returned a null renderer.");
        next.PrepareRendererIdentity(Part);
        _rendererName = next.AccessibleName;
        next.AccessibleName = AccessibleName ?? _rendererName;
        if (_renderer is { } previous)
        {
            _renderer = null;
            ReleaseOwnedChild(Part, previous);
        }
        OwnChild(Part, next);
        _set = set;
        return _renderer = next;
    }

    protected override UiVector2 MeasureContent(UiControlContext context)
    {
        var part = Resolve(context.Theme.WidgetSet);
        var box = context.HasBoxConstraints ? context.LayoutConstraints : UiBoxConstraints.Loose(context.AvailableSize);
        if (!context.MeasuresTextBaselines) return context.MeasureConstrained(part, box);
        var size = context.MeasureConstrained(part, box, out var baselines);
        context.SetMeasuredTextBaselines(baselines);
        return size;
    }

    protected override void RenderControl(UiImmediateContext ui) => Resolve(new UiControlContext(ui).Theme.WidgetSet).Render(ui);

    private protected override void ReleaseOwnedResources()
    {
        _renderer = null;
        _rendererName = null;
        _set = null;
    }
}

/// <summary>A common button whose caption and callback survive a change of design.</summary>
public sealed class UiWidgetButton : UiThemedWidget
{
    private readonly UiButtonRole _role;
    private string _label;

    internal UiWidgetButton(string label, Action? onClick, UiButtonRole role) : base(label)
    {
        _label = label;
        Activated = onClick;
        _role = role;
    }

    public string Label
    {
        get => _label;
        set
        {
            ThrowIfDisposed();
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            if (value == _label) return;
            _label = value;
            InvalidateRenderer();
        }
    }

    public Action? Activated { get; set; }

    private void Activate() => Activated?.Invoke();
    private protected override UiWidget CreateRenderer(IUiWidgetSet set) => set.Button(_label, Activate, _role);

    private protected override void ReleaseOwnedResources()
    {
        Activated = null;
        base.ReleaseOwnedResources();
    }
}

/// <summary>Input and tick mark settings shared by sliders across designs.</summary>
public sealed class UiWidgetSlider : UiThemedWidget
{
    private readonly Func<IUiWidgetSet, UiSliderControl> _create;
    private bool _showStepMarkers = true;
    private bool _coalescePointerMoves;

    internal UiWidgetSlider(string label, Func<IUiWidgetSet, UiSliderControl> create) : base(label) => _create = create;

    public bool IsPointerDragging => CurrentRenderer is UiSliderControl { IsPointerDragging: true };
    public bool ShowStepMarkers
    {
        get => _showStepMarkers;
        set => Update(ref _showStepMarkers, value);
    }

    public bool CoalescePointerMoves
    {
        get => _coalescePointerMoves;
        set => Update(ref _coalescePointerMoves, value);
    }

    private void Update(ref bool option, bool value)
    {
        ThrowIfDisposed();
        if (option == value) return;
        option = value;
        if (CurrentRenderer is UiSliderControl slider) Configure(slider);
    }

    private UiSliderControl Configure(UiSliderControl slider)
    {
        slider.Options = slider.Options with { ShowStepMarkers = ShowStepMarkers, CoalescePointerMoves = CoalescePointerMoves };
        return slider;
    }

    private protected override UiWidget CreateRenderer(IUiWidgetSet set) => Configure(_create(set));
}
