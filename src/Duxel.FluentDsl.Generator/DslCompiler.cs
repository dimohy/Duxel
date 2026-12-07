using System.Globalization;
using Microsoft.CodeAnalysis.CSharp;
using YamlDotNet.Core;

namespace Duxel.FluentDsl.Generator;

internal enum DslType { String, NullableString, Bool, Int, Float, Color, InteractionSource, ObjectReference }

internal sealed record DslScreen(string Name, Mark Location, string Expression,
    IReadOnlyList<DslState> States, IReadOnlyList<string> Actions);

internal sealed record DslState(string Name, DslType Type, string Initial, string? ReferenceType, bool Input)
{
    internal string PropertyType => ReferenceType ?? (Type == DslType.InteractionSource
        ? "global::Duxel.Core.UiInteractionSource"
        : $"global::Duxel.Core.UiState<{(Type == DslType.NullableString ? "string?" : Type.ToString().ToLowerInvariant())}>");
}

internal sealed class DslCompiler(DslWidgetSets widgetSets)
{
    private static readonly string[] Widgets =
        [
            "Dux.Column", "Dux.Row", "Dux.Padding", "Dux.Wrap", "Dux.UniformGrid", "Dux.SizedBox", "Dux.ScrollView", "Dux.Stack", "Dux.PageSwitch", "Dux.Animate",
            "Fluent.Text", "Fluent.Input", "Fluent.Textarea", "Fluent.Switch", "Fluent.Checkbox", "Fluent.Button",
            "Fluent.Slider", "Fluent.ProgressBar", "Fluent.Badge", "Fluent.Divider", "Fluent.Card"
        ];

    private readonly Dictionary<string, StateUse> _states = new(StringComparer.Ordinal);
    private readonly HashSet<string> _actions = new(StringComparer.Ordinal);
    private readonly HashSet<string> _imports = new(StringComparer.Ordinal);

    internal DslScreen Compile(DslMap document)
    {
        document.Allow("schema", "screen", "using", "state", "view");
        var schema = document.Required("schema").Scalar();
        if (!schema.Plain || schema.Text != "1")
            throw new DslError(schema.Start, "The supported schema version is 1.");
        var screen = document.Required("screen").Scalar();
        var name = Identifier(screen);
        if (document.Optional("using") is { } imports)
        {
            foreach (var node in imports.List().Items)
            {
                var group = node.Scalar();
                if (!widgetSets.HasGroup(group.Text))
                    throw new DslError(group.Start, $"Unknown widget group '{group.Text}'. Reference its widget package.");
                if (!_imports.Add(group.Text))
                    throw new DslError(group.Start, $"Duplicate widget group '{group.Text}'.");
            }
        }
        if (document.Optional("state") is { } declarations)
        {
            foreach (var entry in declarations.Map().Items.Values)
                DeclareState(entry);
        }

        var expression = CompileWidget(document.Required("view").Map());
        var states = new List<DslState>(_states.Count);
        foreach (var entry in _states.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            var (nameKey, use) = (entry.Key, entry.Value);
            if (!use.Introduced)
                throw new DslError(use.Location, $"Unknown state '{nameKey}'. Declare it in 'state' or introduce it with 'bind'.");
            if (nameKey == name + "State")
                throw new DslError(use.Location, $"State '{nameKey}' matches the name of its generated state type.");
            states.Add(new(nameKey, use.Type, use.Initial ?? DefaultValue(use.Type), use.ReferenceType, use.Input));
        }
        return new(name, screen.Start, expression, states, _actions.OrderBy(action => action, StringComparer.Ordinal).ToArray());
    }

    private void DeclareState(DslEntry entry)
    {
        var name = Identifier(entry.Key);
        DslValue initial;
        DslType type;
        if (entry.Value is DslMap declaration)
        {
            declaration.Allow("type", "initial");
            var typeNode = declaration.Required("type").Scalar();
            if (widgetSets.ReferenceType(typeNode.Text) is { } reference)
            {
                if (declaration.Optional("initial") is { } unusedInitial)
                    throw new DslError(unusedInitial.Start, "A widget-set reference does not take an initial value.");
                var resource = UseState(entry.Key, DslType.ObjectReference, introduce: true, reference.Type);
                resource.Initial = "";
                resource.Input = reference.Input;
                return;
            }
            type = typeNode.Text switch
            {
                "string" => DslType.String,
                "string?" => DslType.NullableString,
                "bool" => DslType.Bool,
                "int" => DslType.Int,
                "float" => DslType.Float,
                "interactionSource" => DslType.InteractionSource,
                _ => throw new DslError(typeNode.Start, $"Unsupported state type '{typeNode.Text}'.")
            };
            if (type == DslType.InteractionSource)
            {
                if (declaration.Optional("initial") is { } unusedInitial)
                    throw new DslError(unusedInitial.Start, "An interaction source does not take an initial value.");
                UseState(entry.Key, type, introduce: true).Initial = "";
                return;
            }
            initial = declaration.Required("initial").Scalar();
        }
        else
        {
            initial = entry.Value.Scalar();
            type = initial.Plain && initial.Text is "true" or "false" ? DslType.Bool
                : initial.Plain && int.TryParse(initial.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)
                    ? DslType.Int : DslType.String;
        }
        var use = UseState(entry.Key, type, introduce : true);
        use.Initial = type switch
        {
            DslType.String => Literal(initial.Text),
            DslType.NullableString => initial is { Plain: true, Text: "null" } ? "null" : Literal(initial.Text),
            DslType.Bool when initial.Plain && initial.Text is "true" or "false" => initial.Text,
            DslType.Int when initial.Plain && int.TryParse(initial.Text, NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var value) => value.ToString(CultureInfo.InvariantCulture),
            DslType.Float => FloatLiteral(FiniteNumber(initial)),
            _ => throw new DslError(initial.Start, $"Initial value does not match the type of '{name}'.")
        };
    }

    private string CompileWidget(DslMap widget)
    {
        if (widget.Items.Count != 1)
            throw new DslError(widget.Start, "A widget must have exactly one widget name.");
        var entry = widget.Items.Values.Single();
        var name = ResolveWidget(entry.Key);
        if (widgetSets.HasWidget(name))
            return CompileExternalWidget(name, entry.Value.Map());
        var properties = name switch
        {
            "Dux.Column" or "Dux.Row" => ReadChildren(entry.Value, "spacing"),
            "Dux.Wrap" => ReadChildren(entry.Value, "spacing", "runSpacing"),
            "Dux.UniformGrid" => ReadChildren(entry.Value, "columns", "spacing", "rowHeight"),
            "Dux.Stack" => ReadChildren(entry.Value, "fit"),
            "Dux.PageSwitch" => ReadChildren(entry.Value, "selected"),
            "Dux.Animate" => ReadChild(entry.Value.Map(), "active", "from", "to", "durationMs", "easing", "curve", "clipToBounds"),
            "Dux.Padding" => ReadChild(entry.Value.Map(), "all"),
            "Dux.SizedBox" => ReadChild(entry.Value.Map(), "width", "height"),
            "Dux.ScrollView" => ReadChild(entry.Value.Map(), "axis", "width", "height", "allowMouseContentDrag", "reverseVertical"),
            "Fluent.Card" => ReadChild(entry.Value.Map(), "title"),
            _ => entry.Value.Map()
        };
        switch (name)
        {
            case "Dux.Column":
            case "Dux.Row":
                var spacing = Number(properties.Optional("spacing"), "0f");
                return Factory(name, $"new global::Duxel.Core.UiFlexOptions(Spacing : {spacing}), {Children(properties)}");
            case "Dux.Stack":
                var fit = properties.Optional("fit")?.Scalar();
                var fitName = fit?.Text ?? "Loose";
                if (fitName is not ("Loose" or "Expand" or "Passthrough"))
                    throw new DslError(fit!.Start, "'fit' must be Loose, Expand, or Passthrough.");
                return Factory(name, $"new global::Duxel.Core.UiStackOptions(Fit : global::Duxel.Core.UiStackFit.{fitName}), {Children(properties)}");
            case "Dux.PageSwitch":
                var selectedPage = Reference(properties.Required("selected"), DslType.Int);
                var pages = properties.Required("children").List();
                if (pages.Items.Count == 0)
                    throw new DslError(pages.Start, "PageSwitch requires at least one page.");
                var factories = pages.Items.Select(page => $"() => {CompileWidget(page.Map())}");
                return Factory(name, $"{selectedPage}, {string.Join(", ", factories)}");
            case "Dux.Padding":
                var padding = Number(properties.Required("all"), "0f");
                return Factory(name, $"{Child(properties)}, new global::Duxel.Core.UiEdgeInsets({padding})");
            case "Dux.Wrap":
                return Factory(name, $"new global::Duxel.Core.UiWrapOptions("
                    + $"{Number(properties.Optional("spacing"), "0f")}, {Number(properties.Optional("runSpacing"), "0f")}), {Children(properties)}");
            case "Dux.UniformGrid":
                var columns = PositiveInteger(properties.Required("columns"), "columns");
                var gap = Number(properties.Optional("spacing"), "0f");
                var height = Number(properties.Optional("rowHeight"), "null");
                return Factory(name, $"new global::Duxel.Core.UiUniformGridOptions({columns}, {gap}, {gap}, "
                    + $"MainAxisExtent : {height}), {Children(properties)}");
            case "Dux.SizedBox":
                return Factory(name, $"{Child(properties)}, {Number(properties.Optional("width"), "null")}, "
                    + Number(properties.Optional("height"), "null"));
            case "Dux.ScrollView":
                var axis = properties.Optional("axis")?.Scalar();
                if (axis is not null && axis.Text is not ("Vertical" or "Horizontal" or "Both"))
                    throw new DslError(axis.Start, "'axis' must be Vertical, Horizontal, or Both.");
                var scrollWidth = properties.Optional("width");
                var scrollHeight = properties.Optional("height");
                var mouseDrag = properties.Optional("allowMouseContentDrag")?.Scalar();
                if (mouseDrag is not null && mouseDrag is not { Plain: true, Text: "true" or "false" })
                    throw new DslError(mouseDrag.Start, "'allowMouseContentDrag' requires a bool literal.");
                var reverseVertical = properties.Optional("reverseVertical")?.Scalar();
                if (reverseVertical is not null && reverseVertical is not { Plain: true, Text: "true" or "false" })
                    throw new DslError(reverseVertical.Start, "'reverseVertical' requires a bool literal.");
                if (reverseVertical?.Text == "true" && axis?.Text == "Horizontal")
                    throw new DslError(reverseVertical.Start, "'reverseVertical' requires a vertical scroll axis.");
                var scrollChild = Child(properties);
                return axis is null && scrollWidth is null && scrollHeight is null && mouseDrag is null && reverseVertical is null ? Factory(name, scrollChild)
                    : Factory(name, $"{scrollChild}, new global::Duxel.Core.UiScrollOptions(global::Duxel.Core.UiScrollAxis.{axis?.Text ?? "Vertical"}, "
                        + $"{Number(scrollWidth, "null")}, {Number(scrollHeight, "null")})"
                        + (mouseDrag is null && reverseVertical is null ? ""
                            : $" {{ AllowMouseContentDrag = {mouseDrag?.Text ?? "false"}, ReverseVertical = {reverseVertical?.Text ?? "false"} }}"));
            case "Dux.Animate":
                return Animate(properties);
            case "Fluent.Text":
                properties.Allow("style", "text");
                var style = properties.Optional("style")?.Scalar();
                var styleName = style?.Text ?? "Body1";
                if (!widgetSets.Typography.Contains(styleName))
                    throw new DslError(style?.Start ?? entry.Key.Start, $"Unknown Fluent text style '{styleName}'.");
                return Factory(name, $"global::Duxel.Core.Text.{styleName}, {Text(properties.Required("text"))}");
            case "Fluent.Input":
                properties.Allow("label", "value", "maxLength", "width");
                return Factory(name, TextInput(properties));
            case "Fluent.Textarea":
                properties.Allow("label", "value", "maxLength", "width", "height");
                return Factory(name, $"{TextInput(properties)}, {Number(properties.Optional("height"), "0f")}");
            case "Fluent.Switch":
            case "Fluent.Checkbox":
                properties.Allow("label", "value");
                return Factory(name, $"{Label(properties)}, {Binding(properties, DslType.Bool)}");
            case "Fluent.Button":
                properties.Allow("label", "onClick");
                return Factory(name, $"{Label(properties)}, {Callback(properties.Required("onClick"))}");
            case "Fluent.Slider":
                properties.Allow("label", "value", "minimum", "maximum", "step");
                var minimum = FiniteNumber(properties.Required("minimum"));
                var maximumNode = properties.Required("maximum");
                var maximum = FiniteNumber(maximumNode);
                if (maximum <= minimum || float.IsInfinity(maximum - minimum))
                    throw new DslError(maximumNode.Start, "'maximum' must be greater than 'minimum' and the range must be finite.");
                return Factory(name, $"{Label(properties)}, {Binding(properties, DslType.Float)}, "
                    + $"{FloatLiteral(minimum)}, {FloatLiteral(maximum)}, {PositiveNumber(properties.Optional("step"), "null", "step")}");
            case "Fluent.ProgressBar":
                properties.Allow("value", "maximum", "height");
                var max = PositiveNumber(properties.Optional("maximum"), "100f", "maximum");
                var progress = properties.Required("value");
                var bar = Factory(name, progress is DslValue
                    ? $"{Number(progress, "0f")}, {max}"
                    : $"() => new global::Duxel.Core.UiProgressValue({ReadValue(progress, DslType.Float)}, {max})");
                // Getter-based bars need a tight height to measure without reading application state.
                var barHeight = PositiveNumber(properties.Optional("height"), "2f", "height");
                return Factory("Dux.SizedBox", $"{bar}, height : {barHeight}");
            case "Fluent.Badge":
                properties.Allow("text");
                return Factory(name, Text(properties.Required("text")));
            case "Fluent.Divider":
                properties.Allow("text");
                return Factory(name, properties.Optional("text") is { } caption ? Text(caption) : Literal(""));
            case "Fluent.Card":
                return Factory(name, $"{Literal(properties.Required("title").Scalar().Text)}, {Child(properties)}");
            default:
                throw new InvalidOperationException($"The widget '{name}' has no compiler rule.");
        }
    }

    private string Animate(DslMap properties)
    {
        var active = Reference(properties.Required("active"), DslType.Bool);
        var to = Pose(properties.Required("to").Map());
        var from = properties.Optional("from") is { } start ? Pose(start.Map()) : "null";
        var duration = Number(properties.Optional("durationMs"), "160f");
        var easing = properties.Optional("easing")?.Scalar();
        var curve = properties.Optional("curve");
        if (easing is not null && curve is not null)
            throw new DslError(curve.Start, "Choose either 'easing' or 'curve'.");
        if (easing is not null && !widgetSets.AnimationEasings.Contains(easing.Text, StringComparer.Ordinal))
            throw new DslError(easing.Start, $"'easing' must be one of {string.Join(", ", widgetSets.AnimationEasings)}.");
        var transition = $"new global::Duxel.Core.UiTransitionOptions({duration} / 1000d, global::Duxel.Core.UiAnimationEasing.{easing?.Text ?? "OutCubic"})";
        if (curve is not null)
        {
            var controls = curve.List();
            if (controls.Items.Count != 4)
                throw new DslError(curve.Start, "'curve' requires [x1, y1, x2, y2].");
            var samples = controls.Items.Select(item => FloatLiteral(UnitNumber(item, "Curve controls"))).ToArray();
            transition += $" {{ Curve = new global::Duxel.Core.UiCubicBezier({string.Join(", ", samples)}) }}";
        }
        var arguments = $"{Child(properties)}, {active}, {to}, {from}, {transition}";
        if (properties.Optional("clipToBounds") is { } clip)
        {
            var value = clip.Scalar();
            if (!value.Plain || value.Text is not ("true" or "false"))
                throw new DslError(value.Start, "'clipToBounds' must be true or false.");
            arguments += $", {value.Text}";
        }
        return Factory("Dux.Animate", arguments);
    }

    private static string Pose(DslMap pose)
    {
        pose.Allow("x", "y", "scale", "rotation", "opacity");
        var x = Coordinate("x");
        var y = Coordinate("y");
        var scale = PositiveNumber(pose.Optional("scale"), "1f", "scale");
        var rotation = Coordinate("rotation");
        var opacity = pose.Optional("opacity") is { } alpha ? FloatLiteral(UnitNumber(alpha, "'opacity'")) : "1f";
        return $"new global::Duxel.Core.UiWidgetPose({x}, {y}, {scale}, {rotation}, {opacity})";

        string Coordinate(string name) => pose.Optional(name) is { } value ? FloatLiteral(FiniteNumber(value)) : "0f";
    }

    private static float UnitNumber(DslNode node, string label)
    {
        var value = FiniteNumber(node);
        if (value is < 0 or > 1)
            throw new DslError(node.Start, $"{label} must be in [0, 1].");
        return value;
    }

    private string CompileExternalWidget(string name, DslMap properties)
    {
        var overloads = widgetSets.Factories(name);
        properties.Allow(overloads.SelectMany(factory => factory.Parameters).Select(parameter => parameter.Name)
            .Distinct(StringComparer.Ordinal).ToArray());
        var candidates = overloads.Where(factory => properties.Items.Keys.All(key => factory.Parameters.Any(p => p.Name == key))
            && factory.Parameters.All(parameter => properties.Optional(parameter.Name) is { } value
                ? AcceptsParameterShape(parameter, value)
                : parameter.Optional))
            .Select(factory => (Factory: factory, Score: factory.Parameters.Count(parameter =>
                parameter.Kind == DslParameterKind.Read && properties.Optional(parameter.Name) is DslValue)))
            .OrderBy(candidate => candidate.Score).ToArray();
        if (candidates.Length == 0)
            throw new DslError(properties.Start, $"Properties do not match any supported signature of '{name}'.");
        if (candidates.Length > 1 && candidates[0].Score == candidates[1].Score)
            throw new DslError(properties.Start, $"Properties are ambiguous for '{name}'.");

        var selected = candidates[0].Factory;
        return Construct(selected, properties);
    }

    private string Construct(DslFactory factory, DslMap properties)
    {
        var arguments = factory.Parameters.Where(parameter => properties.Optional(parameter.Name) is not null)
            .Select(parameter => $"@{parameter.Name}: {ExternalArgument(parameter, properties.Required(parameter.Name))}");
        return $"{factory.Target}({string.Join(", ", arguments)})";
    }

    private static bool AcceptsParameterShape(DslParameter parameter, DslNode value)
        => parameter.Kind switch
        {
            DslParameterKind.Children or DslParameterKind.OptionsList => value is DslList ||
                parameter.Nullable && value is DslValue { Plain: true, Text: "null" },
            DslParameterKind.TextList => value is DslList,
            DslParameterKind.Child => value is DslMap || parameter.Nullable && value is DslValue { Plain: true, Text: "null" },
            DslParameterKind.Binding => value is DslMap,
            DslParameterKind.Reference => value is DslMap || parameter.Nullable && value is DslValue { Plain: true, Text: "null" },
            DslParameterKind.Options => value is DslMap || parameter.Nullable && value is DslValue { Plain: true, Text: "null" },
            DslParameterKind.Read => value is DslValue or DslMap,
            _ => value is DslValue,
        };

    private string ExternalArgument(DslParameter parameter, DslNode node)
        => parameter.Kind switch
        {
            DslParameterKind.Child => parameter.Nullable && node is DslValue { Plain: true, Text: "null" }
                ? "null" : CompileWidget(node.Map()),
            DslParameterKind.Children => parameter.Nullable && node is DslValue { Plain: true, Text: "null" } ? "null"
                : $"new global::Duxel.Core.UiWidget[] {{ {string.Join(", ",
                node.List().Items.Select(item => CompileWidget(item.Map())))} }}",
            DslParameterKind.TextList => $"new string[] {{ {string.Join(", ", node.List().Items.Select(item => Literal(item.Scalar().Text)))} }}",
            DslParameterKind.Enum => EnumArgument(parameter, node.Scalar()),
            DslParameterKind.Options => OptionsArgument(parameter, node),
            DslParameterKind.OptionsList => OptionsListArgument(parameter, node),
            DslParameterKind.Action => parameter.Nullable && node is DslValue { Plain: true, Text: "null" } ? "null" : Callback(node),
            DslParameterKind.Binding => Binding(node, parameter.Type),
            DslParameterKind.Reference => parameter.Nullable && node is DslValue { Plain: true, Text: "null" }
                ? "null" : Reference(node, parameter.Type, parameter.CSharpType),
            DslParameterKind.Read => "() => " + (node is DslValue
                ? ScalarArgument(parameter, node) : ReadValue(node, parameter.Type)),
            _ => ScalarArgument(parameter, node),
        };

    private string OptionsArgument(DslParameter parameter, DslNode node)
    {
        if (parameter.Nullable && node is DslValue { Plain: true, Text: "null" })
            return "null";

        var mapping = node.Map();
        var factory = parameter.Options!;
        mapping.Allow(factory.Parameters.Select(field => field.OptionKey).ToArray());
        var arguments = new List<string>();
        var properties = new List<string>();
        foreach (var field in factory.Parameters)
        {
            if (mapping.Optional(field.OptionKey) is not { } value)
            {
                if (!field.Optional)
                    mapping.Required(field.OptionKey);
                continue;
            }
            if (!AcceptsParameterShape(field, value))
                throw new DslError(value.Start, $"Invalid value for '{field.OptionKey}'.");
            var expression = ExternalArgument(field, value);
            if (field.IsInitializer)
                properties.Add($"@{field.Name} = {expression}");
            else
                arguments.Add($"@{field.Name}: {expression}");
        }
        var constructor = $"{factory.Target}({string.Join(", ", arguments)})";
        return properties.Count == 0 ? constructor : $"{constructor} {{ {string.Join(", ", properties)} }}";
    }

    private string OptionsListArgument(DslParameter parameter, DslNode node)
    {
        if (parameter.Nullable && node is DslValue { Plain: true, Text: "null" })
            return "null";
        var element = parameter with { Nullable = false };
        var values = node.List().Items.Select(item => OptionsArgument(element, item));
        return $"new {parameter.CSharpType}[] {{ {string.Join(", ", values)} }}";
    }

    private static string EnumArgument(DslParameter parameter, DslValue value)
    {
        if (parameter.Nullable && value is { Plain: true, Text: "null" })
            return "null";
        if (!parameter.EnumValues.Contains(value.Text, StringComparer.Ordinal))
            throw new DslError(value.Start, $"'{parameter.Name}' must be one of {string.Join(", ", parameter.EnumValues)}.");
        return $"{parameter.CSharpType}.@{value.Text}";
    }

    private static string ScalarArgument(DslParameter parameter, DslNode node)
    {
        var scalar = node.Scalar();
        if (parameter.Nullable && scalar is { Plain: true, Text: "null" })
            return "null";
        return parameter.Type switch
        {
            DslType.String => Literal(scalar.Text),
            DslType.Float => FloatLiteral(FiniteNumber(node)),
            DslType.Color => ColorLiteral(scalar),
            DslType.Bool when scalar.Plain && scalar.Text is "true" or "false" => scalar.Text,
            DslType.Int when scalar.Plain && int.TryParse(scalar.Text, NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var number) => number.ToString(CultureInfo.InvariantCulture),
            _ => throw new DslError(scalar.Start, $"'{parameter.Name}' requires a {parameter.Type} literal."),
        };
    }

    private static string ColorLiteral(DslValue scalar)
    {
        var text = scalar.Text;
        if (text.Length is not (7 or 9) || text[0] != '#' ||
            !uint.TryParse(text.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
            throw new DslError(scalar.Start, "A color requires a quoted '#RRGGBB' or '#RRGGBBAA' literal.");
        if (text.Length == 7)
            value = (value << 8) | 255;
        return FormattableString.Invariant($"new global::Duxel.Core.UiColor({(byte)(value >> 24)}, {(byte)(value >> 16)}, {(byte)(value >> 8)}, {(byte)value})");
    }

    private string Callback(DslNode node)
    {
        var action = Identifier(node.Scalar());
        _actions.Add(action);
        return $"() => {ActionParameter(action)}(state)";
    }

    private static DslMap ReadChild(DslMap body, params string[] options)
    {
        if (body.Optional("child") is not null)
        {
            body.Allow(options.Concat(new[] { "child" }).ToArray());
            return body;
        }

        var properties = new Dictionary<string, DslEntry>(StringComparer.Ordinal);
        DslEntry? child = null;
        foreach (var entry in body.Items.Values)
        {
            if (options.Contains(entry.Key.Text))
                properties.Add(entry.Key.Text, entry);
            else if (child is null)
                child = entry;
            else
                throw new DslError(entry.Key.Start, "Expected one child widget. Use a layout such as Column to hold multiple widgets.");
        }

        if (child is not null)
        {
            var widget = new DslMap(new Dictionary<string, DslEntry>(StringComparer.Ordinal)
            {
                [child.Key.Text] = child
            }, child.Key.Start);
            properties.Add("child", new(new("child", true, child.Key.Start), widget));
        }
        return new(properties, body.Start);
    }

    private static DslMap ReadChildren(DslNode body, params string[] options)
    {
        if (body is not DslList list)
        {
            var map = body.Map();
            map.Allow(options.Concat(new[] { "children" }).ToArray());
            return map;
        }

        var properties = new Dictionary<string, DslEntry>(StringComparer.Ordinal);
        var children = list;
        if (list.Items.FirstOrDefault() is DslMap first && first.Items.Keys.Any(options.Contains))
        {
            first.Allow(options);
            foreach (var property in first.Items)
                properties.Add(property.Key, property.Value);
            children = new(list.Items.Skip(1).ToArray(), list.Start);
        }

        properties.Add("children", new(new("children", true, list.Start), children));
        return new(properties, list.Start);
    }

    private string ResolveWidget(DslValue node)
    {
        bool IsAvailable(string name) => widgetSets.HasWidget(name) || Widgets.Contains(name)
            && widgetSets.HasGroup(name.Substring(0, name.IndexOf('.')));

        if (node.Text.Contains("."))
        {
            if (IsAvailable(node.Text))
                return node.Text;
            throw new DslError(node.Start, $"Unknown widget '{node.Text}'.");
        }

        var matches = _imports.Select(group => $"{group}.{node.Text}").Where(IsAvailable)
            .OrderBy(candidate => candidate, StringComparer.Ordinal).ToArray();
        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new DslError(node.Start, $"Unknown widget '{node.Text}'. Add its group to 'using' or use a qualified widget name."),
            _ => throw new DslError(node.Start, $"Ambiguous widget '{node.Text}'. Use {string.Join(" or ", matches)}.")
        };
    }

    private string Text(DslNode node)
    {
        if (node is DslValue literal)
            return Literal(literal.Text);
        return $"() => {ReadValue(node, DslType.String)}";
    }

    private string ReadValue(DslNode node, DslType type)
    {
        var map = node.Map();
        map.Allow("read");
        var reference = map.Required("read").Scalar();
        UseState(reference, type, introduce : false);
        return $"state.{reference.Text}.Value";
    }

    private string Binding(DslMap properties, DslType type)
        => Binding(properties.Required("value"), type);

    private string Reference(DslNode node, DslType type, string? referenceType = null)
    {
        var mapping = node.Map();
        mapping.Allow("ref");
        var reference = mapping.Required("ref").Scalar();
        UseState(reference, type, introduce: false, referenceType);
        return $"state.{reference.Text}";
    }

    private string Binding(DslNode node, DslType type)
    {
        var mapping = node.Map();
        mapping.Allow("bind");
        var reference = mapping.Required("bind").Scalar();
        var name = Identifier(reference);
        if (type == DslType.NullableString && _states.TryGetValue(name, out var existing) && existing.Type == DslType.String)
        {
            existing.Introduced = true;
            return $"state.{name}.Binding.Map<string?>(static value => value, static (_, value) => value ?? string.Empty)";
        }
        UseState(reference, type, introduce : true);
        return $"state.{name}.Binding";
    }

    private StateUse UseState(DslValue source, DslType type, bool introduce, string? referenceType = null)
    {
        var name = Identifier(source);
        if (!_states.TryGetValue(name, out var use))
        {
            use = new(type, source.Start, referenceType);
            _states.Add(name, use);
        }
        else if (use.Type != type || use.ReferenceType != referenceType)
        {
            throw new DslError(source.Start, $"State '{name}' is used as {referenceType ?? type.ToString()}, but line {use.Location.Line} "
                + $"column {use.Location.Column} requires {use.ReferenceType ?? use.Type.ToString()}.");
        }
        use.Introduced |= introduce;
        return use;
    }

    private static string Label(DslMap properties) => Literal(properties.Required("label").Scalar().Text);
    private string Child(DslMap properties) => CompileWidget(properties.Required("child").Map());
    private string Children(DslMap properties)
    {
        var children = properties.Required("children").List().Items.Select(child => CompileWidget(child.Map()));
        return $"new global::Duxel.Core.UiWidget[] {{ {string.Join(", ", children)} }}";
    }

    private string TextInput(DslMap properties)
    {
        var length = properties.Optional("maxLength");
        var limit = length is null ? "4096" : PositiveInteger(length, "maxLength");
        return $"{Label(properties)}, {Binding(properties, DslType.String)}, {limit}, {Number(properties.Optional("width"), "0f")}";
    }

    private static string Factory(string name, string arguments) => $"global::Duxel.Core.{name}({arguments})";
    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, quote : true);
    internal static string ActionParameter(string name) => "on" + name;

    private static string Identifier(DslValue value)
    {
        if (!SyntaxFacts.IsValidIdentifier(value.Text) || SyntaxFacts.GetKeywordKind(value.Text) != SyntaxKind.None
            || value.Text.StartsWith("@", StringComparison.Ordinal))
            throw new DslError(value.Start, $"'{value.Text}' is not a usable C# identifier.");
        return value.Text;
    }

    private static string Number(DslNode? node, string fallback)
    {
        if (node is null)
            return fallback;
        var value = FiniteNumber(node);
        if (value < 0)
            throw new DslError(node.Start, "Expected a non-negative finite number.");
        return FloatLiteral(value);
    }

    private static string PositiveNumber(DslNode? node, string fallback, string property)
    {
        if (node is null)
            return fallback;
        var value = FiniteNumber(node);
        if (value <= 0)
            throw new DslError(node.Start, $"'{property}' must be a positive number.");
        return FloatLiteral(value);
    }

    private static string PositiveInteger(DslNode node, string property)
    {
        var scalar = node.Scalar();
        if (!scalar.Plain || !int.TryParse(scalar.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value < 1)
            throw new DslError(scalar.Start, $"'{property}' must be a positive integer.");
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static float FiniteNumber(DslNode node)
    {
        var scalar = node.Scalar();
        if (!scalar.Plain || !float.TryParse(scalar.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || float.IsNaN(value) || float.IsInfinity(value))
            throw new DslError(scalar.Start, "Expected a finite number.");
        return value;
    }

    private static string FloatLiteral(float value) => value.ToString("R", CultureInfo.InvariantCulture) + "f";

    private static string DefaultValue(DslType type) => type switch
    {
        DslType.String => "\"\"",
        DslType.NullableString => "null",
        DslType.Bool => "false",
        DslType.Int => "0",
        DslType.Float => "0f",
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private sealed class StateUse(DslType type, Mark location, string? referenceType)
    {
        internal DslType Type { get; } = type;
        internal string? ReferenceType { get; } = referenceType;
        internal Mark Location { get; } = location;
        internal bool Introduced { get; set; }
        internal bool Input { get; set; }
        internal string? Initial { get; set; }
    }
}
