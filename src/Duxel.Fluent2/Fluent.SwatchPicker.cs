namespace Duxel.Core;

public readonly record struct UiColorSwatch(string Key, string Label, UiColor Color, bool Enabled = true);
public enum UiSwatchSize { ExtraSmall, Small, Medium, Large }
public enum UiSwatchShape { Square, Rounded, Circular }

/// <summary>Columns is an upper bound. Zero uses as many columns as fit the available width.</summary>
public sealed record UiSwatchPickerOptions(int Columns = 0, UiSwatchSize Size = UiSwatchSize.Medium,
    UiSwatchShape Shape = UiSwatchShape.Square, bool Tight = false);

public static partial class Fluent
{
    public static UiFluentSwatchPicker SwatchPicker(string label, UiBinding<string?> selected,
        ReadOnlyMemory<UiColorSwatch> items, UiSwatchPickerOptions? options = null)
        => new(label, selected, items, options);
}

/// <summary>Single-choice palette. Arrow keys move focus, Space or Enter commits the swatch.</summary>
public sealed class UiFluentSwatchPicker : UiControlWidget
{
    private readonly UiRadioOption[] _items;
    private readonly UiColor[] _colors;
    private readonly UiRadioOptionLayout[] _layouts;
    private readonly UiRadioGroupInputState _input = new();
    private readonly float _side;
    private readonly float _pitch;
    private readonly int _columns;
    private readonly UiSwatchShape _shape;

    public string Label { get; }
    public UiBinding<string?> Value { get; }

    public UiFluentSwatchPicker(string label, UiBinding<string?> selected, ReadOnlyMemory<UiColorSwatch> items,
        UiSwatchPickerOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(selected);
        if (items.IsEmpty) throw new ArgumentException("A palette requires at least one swatch.", nameof(items));
        options ??= new();
        if (options.Columns < 0 || !Enum.IsDefined(options.Size) || !Enum.IsDefined(options.Shape))
            throw new ArgumentOutOfRangeException(nameof(options));
        Label = label;
        Value = selected;
        _shape = options.Shape;
        _columns = options.Columns == 0 ? items.Length : Math.Min(options.Columns, items.Length);
        _side = 20 + 4 * (int)options.Size;
        _pitch = _side + (options.Tight ? 4 : 8);
        _items = new UiRadioOption[items.Length];
        _colors = new UiColor[items.Length];
        _layouts = new UiRadioOptionLayout[items.Length];
        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < items.Length; i++)
        {
            var item = items.Span[i];
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Label);
            if (string.IsNullOrWhiteSpace(item.Key) || !keys.Add(item.Key))
                throw new ArgumentException("Swatch keys must be nonempty and unique.", nameof(items));
            _items[i] = new(item.Key, item.Label, item.Enabled);
            _colors[i] = item.Color;
        }
    }

    private int Columns(float width) => (int)Math.Clamp(MathF.Floor(width / _pitch), 1, _columns);

    protected override UiVector2 MeasureContent(UiControlContext context)
    {
        var columns = Columns(MathF.Min(context.AvailableWidth, context.LayoutConstraints.MaxWidth));
        return new(columns * _pitch, (1 + (_items.Length - 1) / columns) * _pitch);
    }

    protected override void RenderControl(UiImmediateContext ui)
    {
        var context = new UiControlContext(ui);
        var size = context.ConstrainToLayout(MeasureContent(context));
        var origin = ui.AllocateLayoutBox(size);
        if (size.X <= 0 || size.Y <= 0) return;
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        using var clip = context.Clip(bounds);
        var columns = Columns(size.X);
        var width = Math.Min(size.X, _pitch);
        for (var i = 0; i < _items.Length; i++)
        {
            var x = (i % columns) * width;
            if (context.RightToLeft) x = size.X - width - x;
            _layouts[i] = new(new(x, i / columns * _pitch, width, _pitch), default, default, default, _items[i].Label, null);
        }
        var id = PrimaryInputId(Label);
        var input = ui.ProcessRadioGroup(id, bounds, _items, _layouts, Value.Value, _input,
            UiButtonActivation.Release, context.RightToLeft, explicitKeyboardSelection: true, gridColumns: columns);
        input = ui.ApplyRadioAccessibility(id, Label, bounds, _items, _layouts, _input, input,
            selectionRequired: false, valueBinding: Value);
        if (!ui.IsPresentationPass) return;
        for (var i = 0; i < _items.Length; i++)
        {
            var cell = _layouts[i].Bounds;
            Paint(context, new(origin.X + cell.X + cell.Width / 2, origin.Y + cell.Y + _pitch / 2),
                i, input, _input.Value == _items[i].Value);
        }
    }

    private void Paint(UiControlContext context, UiVector2 center, int index, UiRadioGroupInteraction input, bool selected)
    {
        var enabled = context.IsEnabled && _items[index].Enabled;
        var focus = input.Control.FocusVisible && input.FocusedIndex == index;
        var hover = enabled && input.HoveredIndex == index;
        var forced = context.Theme.ForcedColors;
        var color = _colors[index];
        var edge = forced?.CanvasText ?? context.Theme.Text;
        var radius = _shape switch { UiSwatchShape.Circular => _side / 2, UiSwatchShape.Rounded => 4, _ => 0 };
        UiRect Box(float side) => new(center.X - side / 2, center.Y - side / 2, side, side);
        if (focus || selected || hover)
            context.Frame(Box(_side + 4), default, edge, radius == 0 ? 0 : radius + 2, focus || selected ? 2 : 1);
        var fill = enabled ? color : forced?.GrayText ?? new UiColor((color.Rgba & 0xffffff) | 0x52000000);
        context.Frame(Box(_side - (input.HeldIndex == index ? 4 : 0)), fill,
            forced?.CanvasText ?? new UiColor(0, 0, 0, 48), radius, 1);
        // Retain the actual palette in high contrast. A two-tone mark remains legible
        // on very light, transparent and very dark swatches without changing their hue.
        if (selected || !enabled)
        {
            var d = _side * .22f;
            var a = new UiVector2(center.X - d, center.Y + (selected ? 0 : d));
            var b = new UiVector2(center.X - d * .3f, center.Y + d * .65f);
            var c = new UiVector2(center.X + d, center.Y - d * .7f);
            void Stroke(UiColor ink, float thickness)
            {
                if (selected) { context.Line(a, b, ink, thickness); context.Line(b, c, ink, thickness); }
                else context.Line(a, c, ink, thickness);
            }
            Stroke(new(0, 0, 0, 200), 4);
            Stroke(new(255, 255, 255), 2);
        }
        if (focus) context.Frame(Box(_side - 4), default, new(255, 255, 255), Math.Max(0, radius - 2), 2);
    }
}
