using System.Globalization;
using Duxel.Core;
using Duxel.Dsl.Generator;

namespace Duxel.Gallery;

internal sealed partial class GalleryYamlRuntime(GalleryYamlDocument document, Action<string> invoke)
{
    internal const string ShaderBrushType = "global::Duxel.Core.UiShaderBrush";
    private readonly Dictionary<string, object> _values = new(StringComparer.Ordinal);
    private readonly List<IDisposable> _resources = [];
    private readonly List<UiWidget> _building = [];
    private GalleryYamlDocument? _component;
    internal DslScreen Screen => document.Screen;

    internal UiWidget Build(GalleryYamlDocument? component, GalleryYamlRuntime? previous)
    {
        _component = component;
        Init(previous);
        return BuildRoot();
    }

    private UiWidget BuildRoot()
    {
        var root = Widget(document.Source.Required("view"));
        _building.Clear();
        return root;
    }

    private void Init(GalleryYamlRuntime? previous)
    {
        var declarations = document.Source.Optional("state")?.Map();
        foreach (var state in Screen.States)
        {
            if (_values.ContainsKey(state.Name)) continue;
            var node = declarations?.Optional(state.Name);
            var initial = (node is DslMap map ? map.Optional("initial") : node) as DslValue;
            var text = initial?.Text ?? "";
            if (previous is not null && previous.Screen.Name == Screen.Name && previous.Screen.States.Contains(state)
                && state.Type is not (DslType.InteractionSource or DslType.ObjectReference))
            {
                _values.Add(state.Name, previous._values[state.Name]);
                continue;
            }
            object value = state.Type switch
            {
                DslType.String => new UiState<string>(state.ComponentInput is null ? text : SampleInput(state.Name)),
                DslType.NullableString => new UiState<string?>(state.Initial == "null" ? null : text),
                DslType.Bool => new UiState<bool>(text == "true"),
                DslType.Int => new UiState<int>(initial is null ? 0 : Literal<int>(initial)),
                DslType.Float => new UiState<float>(initial is null ? 0 : Number(initial)),
                DslType.NullableFloat => new UiState<float?>(initial is null || state.Initial == "null" ? null : Number(initial)),
                DslType.Color => new UiState<UiColor>(initial is null ? default : Color(text)),
                DslType.InteractionSource => new UiInteractionSource(),
                DslType.ObjectReference when state.ReferenceType == ShaderBrushType =>
                    GalleryTextShaderPreview.CreateBrush(),
                DslType.ObjectReference => DslWidgetSets.CreateState(state.ReferenceType!)
                    ?? throw new DslError(node!.Start, GalleryText.Format("Provide {0} from the C# host.", state.Name)),
                _ => throw new DslError(document.Source.Start, $"Unknown state type {state.Type}.")
            };
            if (value is IDisposable resource) _resources.Add(resource);
            _values.Add(state.Name, value);
        }
    }

    private static string SampleInput(string name) => GalleryText.Get(name switch
    {
        "ConnectionsTitle" => "Connection cards",
        "QuickSettingsTitle" => "Quick settings",
        "WifiDescription" => "Wireless network access",
        "BluetoothDescription" => "Nearby devices and accessories",
        "VpnDescription" => "Private network access",
        _ => name
    });

    internal void Release()
    {
        foreach (var widget in _building) widget.Dispose();
        _building.Clear();
        foreach (var resource in _resources) resource.Dispose();
        _resources.Clear();
    }

    internal T Value<T>(string name) => ((UiState<T>)_values[name]).Value;

    internal UiWidget Widget(DslNode node)
    {
        var call = document.Compiler.CallFor(node.Map());
        try
        {
            var widget = call.Factory?.Create is { } create ? create(this, call.Properties)
                : call.Name.StartsWith("Components.", StringComparison.Ordinal) ? Component(call.Properties)
                : BuiltIn(call.Name, call.Properties);
            _building.Add(widget);
            return widget;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or OverflowException)
        {
            throw new DslError(node.Start, call.Name + " · " + error.Message);
        }
    }

    internal static float Number(DslNode node) => float.Parse(node.Scalar().Text, CultureInfo.InvariantCulture);

    internal static T Literal<T>(DslNode node)
    {
        var text = node.Scalar().Text;
        object value = typeof(T) == typeof(string) ? text
            : typeof(T) == typeof(bool) ? text == "true"
            : typeof(T) == typeof(int) ? int.Parse(text, CultureInfo.InvariantCulture)
            : typeof(T) == typeof(float) ? Number(node)
            : typeof(T) == typeof(double) ? double.Parse(text, CultureInfo.InvariantCulture)
            : typeof(T) == typeof(UiColor) ? Color(text)
            : throw new DslError(node.Start, $"Unsupported literal '{text}'.");
        return (T)value;
    }

    private static UiColor Color(string value)
    {
        var color = uint.Parse(value.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        if (value.Length == 7) color = (color << 8) | 255u;
        return new((byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8), (byte)color);
    }

    internal Action ActionFor(DslNode node) => () => invoke(node.Scalar().Text);
    internal UiBinding<T> Binding<T>(DslNode node)
    {
        var name = Name(node, "bind");
        var value = _values[name];
        if (value is UiBinding<T> input) return input;
        var binding = ((UiState<T>)value).Binding;
        if (binding is UiBinding<string> text && Screen.States.Any(s => s.Name == name && s.Type == DslType.String))
            return (UiBinding<T>)(object)text.Map<string?>(v => v, (_, v) => v ?? string.Empty);
        return binding;
    }
    internal T Reference<T>(DslNode node) => (T)_values[Name(node, "ref")];
    private static string Name(DslNode node, string key) => node.Map().Required(key).Scalar().Text;

    internal Func<T> Getter<T>(DslNode node)
    {
        if (node is DslValue)
        {
            var value = Literal<T>(node);
            return () => value;
        }
        var entry = _values[Name(node, "read")];
        if (entry is Func<T> input) return input;
        if (entry is UiBinding<T> binding) return () => binding.Value;
        var state = (UiState<T>)entry;
        return () => state.Value;
    }

    private UiWidget Component(DslMap properties)
    {
        if (_component is not { } component || component.Screen.Dependencies.Count != 0)
            throw new DslError(properties.Start, GalleryText.Get("A component cannot include itself."));
        var child = new GalleryYamlRuntime(component, name =>
            invoke(properties.Required(DslCompiler.ActionParameter(name)).Scalar().Text));
        foreach (var input in component.Screen.States.Where(s => s.ComponentInput is not null))
        {
            var node = properties.Required(input.Name);
            object Read<T>() => input.ComponentInput == DslParameterKind.Binding ? Binding<T>(node) : Getter<T>(node);
            child._values[input.Name] = input.Type switch
            {
                DslType.String => Read<string>(), DslType.NullableString => Read<string?>(),
                DslType.Bool => Read<bool>(), DslType.Int => Read<int>(), DslType.Float => Read<float>(),
                DslType.NullableFloat => Read<float?>(), DslType.Color => Read<UiColor>(),
                _ => throw new DslError(node.Start, input.Name)
            };
        }
        try
        {
            child.Init(null);
            var root = child.BuildRoot();
            _resources.AddRange(child._resources);
            return root;
        }
        catch (DslError)
        {
            child.Release();
            throw;
        }
    }
}
