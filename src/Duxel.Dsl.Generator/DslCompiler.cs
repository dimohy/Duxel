using System.Globalization;
using YamlDotNet.Core;

namespace Duxel.Dsl.Generator;

internal sealed record DslScreen(string Name, Mark Location, string Expression,
    IReadOnlyList<DslState> States, IReadOnlyList<string> Actions, bool IsComponent, IReadOnlyCollection<string> Dependencies);

internal sealed record DslState(string Name, DslType Type, string Initial, string? ReferenceType, bool Input,
    DslParameterKind? ComponentInput)
{
    internal string PropertyType => ComponentInput switch
    {
        DslParameterKind.Read => $"global::System.Func<{ScalarType}>",
        DslParameterKind.Binding => $"global::Duxel.Core.UiBinding<{ScalarType}>",
        _ => ReferenceType ?? (Type == DslType.InteractionSource
        ? "global::Duxel.Core.UiInteractionSource"
        : $"global::Duxel.Core.UiState<{ScalarType}>")
    };

    private string ScalarType => Type switch
    {
        DslType.NullableString => "string?",
        DslType.NullableFloat => "float?",
        DslType.Color => "global::Duxel.Core.UiColor",
        _ => Type.ToString().ToLowerInvariant()
    };
}

internal sealed partial class DslCompiler(DslWidgetSets widgetSets, IReadOnlyDictionary<string, DslComponent> components)
{
    // The live Gallery consumes the same resolved names, normalized layout and overload choice.
    // No preview dependency or callback is emitted in the source generator.
    partial void Resolved(DslMap widget, string name, DslMap properties, DslFactory? factory);

    private const string ComponentPrefix = "Components.";
    // The compiler and code completion use one set of accepted keys and layout shorthand rules.
    internal enum Body { Properties, Child, Children }
    internal sealed record WidgetShape(Body Body, string[] Keys);
    internal static readonly IReadOnlyDictionary<string, WidgetShape> Widgets =
        new Dictionary<string, WidgetShape>(StringComparer.Ordinal)
    {
        ["Dux.Column"] = new(Body.Children, ["spacing", "crossAxisAlignment"]),
        ["Dux.Row"] = new(Body.Children, ["spacing", "crossAxisAlignment"]),
        ["Dux.Wrap"] = new(Body.Children, ["spacing", "runSpacing"]),
        ["Dux.UniformGrid"] = new(Body.Children, ["columns", "spacing", "rowHeight"]),
        ["Dux.Stack"] = new(Body.Children, ["fit"]),
        ["Dux.PageSwitch"] = new(Body.Children, ["selected"]),
        ["Dux.Animate"] = new(Body.Child, ["active", "from", "to", "durationMs", "easing", "curve", "clipToBounds"]),
        ["Dux.Padding"] = new(Body.Child, ["all"]),
        ["Dux.SizedBox"] = new(Body.Child, ["width", "height"]),
        ["Dux.Expanded"] = new(Body.Child, ["flex"]),
        ["Dux.Flexible"] = new(Body.Child, ["flex"]),
        ["Dux.ScrollView"] = new(Body.Child, ["axis", "width", "height", "allowMouseContentDrag", "reverseVertical", "stableScrollbarGutter", "ownsWheelInput"]),
        ["Fluent.Card"] = new(Body.Child, ["title"]),
        ["Dux.FlexSpacer"] = new(Body.Properties, ["flex"]),
        ["Fluent.Text"] = new(Body.Properties, ["style", "text", "options"]),
        ["Fluent.Input"] = new(Body.Properties, ["label", "value", "maxLength", "width", "textLayoutState", "onTextLayout", "textGeometricTransform", "textMotion", "displayTransformation", "displayStyling", "displayParagraphStyling"]),
        ["Fluent.Textarea"] = new(Body.Properties, ["label", "value", "maxLength", "width", "height", "textLayoutState", "onTextLayout", "textGeometricTransform", "textMotion", "displayTransformation", "displayStyling", "displayParagraphStyling", "preserveLineBreaks"]),
        ["Fluent.Switch"] = new(Body.Properties, ["label", "value"]),
        ["Fluent.Checkbox"] = new(Body.Properties, ["label", "value"]),
        ["Fluent.Button"] = new(Body.Properties, ["label", "onClick"]),
        ["Fluent.Slider"] = new(Body.Properties, ["label", "value", "minimum", "maximum", "step", "onValueChangeFinished", "interactionSource"]),
        ["Fluent.ProgressBar"] = new(Body.Properties, ["value", "maximum", "height"]),
        ["Fluent.Badge"] = new(Body.Properties, ["text"]),
        ["Fluent.Divider"] = new(Body.Properties, ["text"]),
    };

    private readonly Dictionary<string, StateUse> _states = new(StringComparer.Ordinal);
    private readonly HashSet<string> _actions = new(StringComparer.Ordinal);
    // Explicit imports and local components keep their existing priority. Common
    // layout and control names fill gaps. An empty list still requests a strict scope.
    private static readonly string[] DefaultGroups = ["Dux", "Widget"];
    private HashSet<string>? _imports;
    private readonly HashSet<string> _dependencies = new(StringComparer.Ordinal);
    private bool _isComponent;

    internal DslScreen Compile(DslMap document)
    {
        _isComponent = document.Optional("component") is not null;
        if (_isComponent)
            document.Allow("schema", "component", "using", "inputs", "state", "actions", "view");
        else
            document.Allow("schema", "screen", "using", "state", "view");
        var schema = document.Required("schema").Scalar();
        if (!schema.Plain || schema.Text != "1")
            throw new DslError(schema.Start, "The supported schema version is 1.");
        var screen = document.Required(_isComponent ? "component" : "screen").Scalar();
        var name = Identifier(screen);
        if (_isComponent)
        {
            var component = DslComponent.Read(document);
            foreach (var input in component.Inputs)
            {
                var key = document.Required("inputs").Map().Items[input.Name].Key;
                _states.Add(input.Name, new(input.Type, key.Start, null)
                {
                    Introduced = true,
                    Input = true,
                    ComponentInput = input.Kind
                });
            }
            _actions.UnionWith(component.Actions);
        }
        if (document.Optional("using") is { } imports)
        {
            _imports = new(StringComparer.Ordinal);
            foreach (var node in imports.List().Items)
            {
                var group = node.Scalar();
                if (!widgetSets.HasGroup(group.Text))
                    throw new DslError(group.Start, "Unknown widget group '{0}'. Reference its widget package.", group.Text);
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
                throw new DslError(use.Location, "Unknown state '{0}'. Declare it in 'state' or introduce it with 'bind'.", nameKey);
            if (nameKey == name + "State")
                throw new DslError(use.Location, $"State '{nameKey}' matches the name of its generated state type.");
            if (_isComponent && use.Input && use.ComponentInput is null)
                throw new DslError(use.Location, "Declare component inputs in 'inputs'.");
            states.Add(new(nameKey, use.Type, use.Initial ?? DefaultValue(use.Type), use.ReferenceType, use.Input, use.ComponentInput));
        }
        return new(name, screen.Start, expression, states,
            _actions.OrderBy(action => action, StringComparer.Ordinal).ToArray(), _isComponent, _dependencies);
    }

    internal static readonly IReadOnlyDictionary<string, DslType> StateTypes = new Dictionary<string, DslType>(StringComparer.Ordinal)
    {
        ["string"] = DslType.String,
        ["string?"] = DslType.NullableString,
        ["bool"] = DslType.Bool,
        ["int"] = DslType.Int,
        ["float"] = DslType.Float,
        ["float?"] = DslType.NullableFloat,
        ["color"] = DslType.Color,
        ["interactionSource"] = DslType.InteractionSource,
    };

    private (string Type, bool Input) ResolveStateType(DslValue node)
    {
        var name = node.Text;
        if (!name.Contains("."))
        {
            var matches = ShortNameCandidates(name, _imports, false, key => widgetSets.ReferenceType(key) is not null);
            if (matches.Length > 1)
                throw new DslError(node.Start, $"Ambiguous state type '{name}'. Use {string.Join(" or ", matches)}.");
            if (matches.Length == 1) name = matches[0];
        }
        return widgetSets.ReferenceType(name) ?? throw new DslError(node.Start, $"Unsupported state type '{node.Text}'.");
    }

    private void DeclareState(DslEntry entry)
    {
        var name = Identifier(entry.Key);
        if (_states.ContainsKey(name))
            throw new DslError(entry.Key.Start, $"State '{name}' is already declared as a component input.");
        DslValue initial;
        DslType type;
        if (entry.Value is DslMap declaration)
        {
            declaration.Allow("type", "initial");
            var typeNode = declaration.Required("type").Scalar();
            if (!StateTypes.TryGetValue(typeNode.Text, out type))
            {
                var reference = ResolveStateType(typeNode);
                if (declaration.Optional("initial") is { } unusedInitial)
                    throw new DslError(unusedInitial.Start, "A widget-set reference does not take an initial value.");
                var resource = UseState(entry.Key, DslType.ObjectReference, introduce: true, reference.Type);
                resource.Initial = "";
                resource.Input = reference.Input;
                return;
            }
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
            DslType.NullableFloat when initial is { Plain: true, Text: "null" } => "null",
            DslType.Float or DslType.NullableFloat => FloatLiteral(FiniteNumber(initial)),
            DslType.Color => ColorLiteral(initial),
            _ => throw new DslError(initial.Start, $"Initial value does not match the type of '{name}'.")
        };
    }

    private string CompileWidget(DslMap widget)
    {
        if (widget.Items.Count != 1)
            throw new DslError(widget.Start, "A widget must have exactly one widget name.");
        var entry = widget.Items.Values.Single();
        var name = ResolveWidget(entry.Key);
        if (name.StartsWith(ComponentPrefix, StringComparison.Ordinal) &&
            components.TryGetValue(name.Substring(ComponentPrefix.Length), out var component))
        {
            Resolved(widget, name, entry.Value.Map(), null);
            return CompileComponent(component, entry.Value.Map());
        }
        if (widgetSets.HasWidget(name))
            return CompileExternalWidget(widget, name, entry.Value.Map());
        var shape = Widgets[name];
        var properties = shape.Body switch
        {
            Body.Children => ReadChildren(entry.Value, shape.Keys),
            Body.Child => ReadChild(entry.Value.Map(), shape.Keys),
            _ => entry.Value.Map()
        };
        if (shape.Body == Body.Properties)
            properties.Allow(shape.Keys);
        Resolved(widget, name, properties, null);
        switch (name)
        {
            case "Dux.Column":
            case "Dux.Row":
                var spacing = Number(properties.Optional("spacing"), "0f");
                var crossAlignment = properties.Optional("crossAxisAlignment")?.Scalar();
                var crossAlignmentName = crossAlignment?.Text ?? "Start";
                var textBaseline = crossAlignmentName is "FirstBaseline" or "LastBaseline";
                if (crossAlignmentName is not ("Start" or "Center" or "End" or "Stretch") && !textBaseline)
                    throw new DslError(crossAlignment!.Start, "Invalid 'crossAxisAlignment' value.");
                if (textBaseline && name != "Dux.Row")
                    throw new DslError(crossAlignment!.Start, "Baseline alignment requires a Row.");
                return Factory(name, $"new global::Duxel.Core.UiFlexOptions(Spacing : {spacing}, CrossAxisAlignment : "
                    + $"global::Duxel.Core.UiCrossAxisAlignment.{crossAlignmentName}), {Children(properties)}");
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
            case "Dux.Expanded":
            case "Dux.Flexible":
                var flex = properties.Optional("flex") is { } weight ? PositiveInteger(weight, "flex") : "1";
                return Factory(name, $"{Child(properties)}, {flex}");
            case "Dux.FlexSpacer":
                return Factory(name, properties.Optional("flex") is { } spacerWeight ? PositiveInteger(spacerWeight, "flex") : "1");
            case "Dux.ScrollView":
                var axis = properties.Optional("axis")?.Scalar();
                if (axis is not null && axis.Text is not ("Vertical" or "Horizontal" or "Both"))
                    throw new DslError(axis.Start, "'axis' must be Vertical, Horizontal, or Both.");
                var scrollWidth = properties.Optional("width");
                var scrollHeight = properties.Optional("height");
                DslValue? ScrollFlag(string key)
                {
                    var flag = properties.Optional(key)?.Scalar();
                    if (flag is not null && flag is not { Plain: true, Text: "true" or "false" })
                        throw new DslError(flag.Start, "'{0}' requires a bool literal.", key);
                    return flag;
                }
                var mouseDrag = ScrollFlag("allowMouseContentDrag");
                var reverseVertical = ScrollFlag("reverseVertical");
                var stableGutter = ScrollFlag("stableScrollbarGutter");
                var ownsWheel = ScrollFlag("ownsWheelInput");
                if (reverseVertical?.Text == "true" && axis?.Text == "Horizontal")
                    throw new DslError(reverseVertical.Start, "'reverseVertical' requires a vertical scroll axis.");
                var scrollChild = Child(properties);
                var flags = new List<string>(4);
                if (mouseDrag is not null) flags.Add($"AllowMouseContentDrag = {mouseDrag.Text}");
                if (reverseVertical is not null) flags.Add($"ReverseVertical = {reverseVertical.Text}");
                if (stableGutter is not null) flags.Add($"StableScrollbarGutter = {stableGutter.Text}");
                if (ownsWheel is not null) flags.Add($"OwnsWheelInput = {ownsWheel.Text}");
                return axis is null && scrollWidth is null && scrollHeight is null && flags.Count == 0 ? Factory(name, scrollChild)
                    : Factory(name, $"{scrollChild}, new global::Duxel.Core.UiScrollOptions(global::Duxel.Core.UiScrollAxis.{axis?.Text ?? "Vertical"}, "
                        + $"{Number(scrollWidth, "null")}, {Number(scrollHeight, "null")})"
                        + (flags.Count == 0 ? "" : " { " + string.Join(", ", flags) + " }"));
            case "Dux.Animate":
                return Animate(properties);
            case "Fluent.Text":
                var style = properties.Optional("style")?.Scalar();
                var styleName = style?.Text ?? "Body1";
                if (!widgetSets.Typography.Contains(styleName))
                    throw new DslError(style?.Start ?? entry.Key.Start, "Unknown Fluent text style '{0}'.", styleName);
                var fluentText = $"global::Duxel.Core.Text.{styleName}, {Text(properties.Required("text"))}";
                if (properties.Optional("options") is { } typography)
                    fluentText += ", " + OptionsArgument(widgetSets.FluentTextOptions ??
                        throw new DslError(typography.Start, "The referenced Fluent 2 version does not support text options."), typography);
                return Factory(name, fluentText);
            case "Fluent.Input":
                return Factory(name, TextInput(properties) + TextLayoutOptions(properties));
            case "Fluent.Textarea":
                return Factory(name, $"{TextInput(properties)}, {Number(properties.Optional("height"), "0f")}" +
                    TextLayoutOptions(properties, properties.Optional("preserveLineBreaks")));
            case "Fluent.Switch":
            case "Fluent.Checkbox":
                return Factory(name, $"{Label(properties)}, {Binding(properties, DslType.Bool)}");
            case "Fluent.Button":
                return Factory(name, $"{Label(properties)}, {Callback(properties.Required("onClick"))}");
            case "Fluent.Slider":
                var minimum = FiniteNumber(properties.Required("minimum"));
                var maximumNode = properties.Required("maximum");
                var maximum = FiniteNumber(maximumNode);
                if (maximum <= minimum || float.IsInfinity(maximum - minimum))
                    throw new DslError(maximumNode.Start, "'maximum' must be greater than 'minimum' and the range must be finite.");
                var sliderArguments = $"{Label(properties)}, {Binding(properties, DslType.Float)}, "
                    + $"{FloatLiteral(minimum)}, {FloatLiteral(maximum)}, {PositiveNumber(properties.Optional("step"), "null", "step")}";
                if (properties.Optional("interactionSource") is { } sliderSource)
                    sliderArguments = $"{Reference(sliderSource, DslType.InteractionSource)}, {sliderArguments}";
                if (properties.Optional("onValueChangeFinished") is { } onFinished)
                    sliderArguments += $", identity: default, onValueChangeFinished: {Callback(onFinished)}";
                return Factory(name, sliderArguments);
            case "Fluent.ProgressBar":
                var max = PositiveNumber(properties.Optional("maximum"), "100f", "maximum");
                var progress = properties.Required("value");
                var bar = Factory(name, progress is DslValue
                    ? $"{Number(progress, "0f")}, {max}"
                    : $"() => new global::Duxel.Core.UiProgressValue({ReadValue(progress, DslType.Float)}, {max})");
                // Getter-based bars need a tight height to measure without reading application state.
                var barHeight = PositiveNumber(properties.Optional("height"), "2f", "height");
                return Factory("Dux.SizedBox", $"{bar}, height : {barHeight}");
            case "Fluent.Badge":
                return Factory(name, Text(properties.Required("text")));
            case "Fluent.Divider":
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

    private string CompileExternalWidget(DslMap widget, string name, DslMap properties)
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
        var selected = candidates[0].Factory;
        if (candidates.Length > 1 && candidates[0].Score == candidates[1].Score)
        {
            var tied = candidates.TakeWhile(candidate => candidate.Score == candidates[0].Score)
                .Select(candidate => candidate.Factory).ToArray();
            selected = ResolveOptionalFloatOverloads(tied, properties)
                ?? throw new DslError(properties.Start, $"Properties are ambiguous for '{name}'.");
        }
        Resolved(widget, name, properties, selected);
        return Construct(selected, properties);
    }

    private static DslFactory? ResolveOptionalFloatOverloads(DslFactory[] candidates, DslMap properties)
    {
        var first = candidates[0];
        DslFactory? best = null;
        var bestScore = int.MinValue;
        foreach (var candidate in candidates)
        {
            if (candidate.Target != first.Target || candidate.Parameters.Count != first.Parameters.Count)
                return null;
            var score = 0;
            for (var i = 0; i < first.Parameters.Count; i++)
            {
                var reference = first.Parameters[i];
                var parameter = candidate.Parameters[i];
                if (parameter.Name != reference.Name || parameter.Kind != reference.Kind ||
                    parameter.Type != reference.Type || parameter.CSharpType != reference.CSharpType ||
                    parameter.Options?.Target != reference.Options?.Target)
                    return null;
                if (parameter is { Kind: DslParameterKind.Literal, Type: DslType.Float } &&
                    properties.Optional(parameter.Name) is DslValue value)
                {
                    var isNull = value is { Plain: true, Text: "null" };
                    if (parameter.Nullable == isNull)
                        score++;
                }
                else if (parameter.Nullable != reference.Nullable || parameter.Optional != reference.Optional)
                    return null;
            }
            if (score > bestScore)
            {
                best = candidate;
                bestScore = score;
            }
            else if (score == bestScore)
                best = null;
        }
        return best;
    }

    private string Construct(DslFactory factory, DslMap properties)
    {
        var arguments = factory.Parameters.Where(parameter => properties.Optional(parameter.Name) is not null)
            .Select(parameter => $"@{parameter.Name}: {ExternalArgument(parameter, properties.Required(parameter.Name))}");
        return $"{factory.Target}({string.Join(", ", arguments)})";
    }

    private string CompileComponent(DslComponent component, DslMap properties)
    {
        var actions = component.Actions.Select(ActionParameter).ToArray();
        properties.Allow(component.Inputs.Select(input => input.Name).Concat(actions).ToArray());
        var arguments = component.Inputs.Select(input => ExternalArgument(input, properties.Required(input.Name)))
            .Concat(actions.Select(action => Callback(properties.Required(action))));
        _dependencies.Add(component.Name);
        return $"global::Duxel.Generated.Views.{component.Name}View.CreateWidget({string.Join(", ", arguments)})";
    }

    private static bool AcceptsParameterShape(DslParameter parameter, DslNode value)
        => parameter.Kind switch
        {
            DslParameterKind.Children or DslParameterKind.OptionsList or DslParameterKind.FloatList => value is DslList ||
                parameter.Nullable && value is DslValue { Plain: true, Text: "null" },
            DslParameterKind.TextList => value is DslList,
            DslParameterKind.Child => value is DslMap || parameter.Nullable && value is DslValue { Plain: true, Text: "null" },
            DslParameterKind.Binding => value is DslMap binding && binding.Optional("bind") is not null,
            DslParameterKind.Reference => value is DslMap reference && reference.Optional("ref") is not null ||
                parameter.Nullable && value is DslValue { Plain: true, Text: "null" },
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
            DslParameterKind.FloatList => parameter.Nullable && node is DslValue { Plain: true, Text: "null" }
                ? "null" : $"new float[] {{ {string.Join(", ", node.List().Items.Select(item => FloatLiteral(FiniteNumber(item))))} }}",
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
            DslType.String or DslType.NullableString => Literal(scalar.Text),
            DslType.Float or DslType.NullableFloat => FloatLiteral(FiniteNumber(node)),
            DslType.Double => DoubleLiteral(scalar),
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
        if (_isComponent && !_actions.Contains(action))
            throw new DslError(node.Start, $"Component action '{action}' must be declared in 'actions'.");
        _actions.Add(action);
        return $"() => {ActionParameter(action)}(state)";
    }

    private static DslMap ReadChild(DslMap body, params string[] options)
    {
        body = NormalizeLayoutProperties(body, options);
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
            var map = NormalizeLayoutProperties(body.Map(), options);
            map.Allow(options.Concat(new[] { "children" }).ToArray());
            return map;
        }

        var properties = new Dictionary<string, DslEntry>(StringComparer.Ordinal);
        List<DslNode>? children = null;
        for (var index = 0; index < list.Items.Count; index++)
        {
            var item = list.Items[index];
            if (item is DslMap map && (map.Items.Keys.Any(IsMarkedLayoutProperty) ||
                index == 0 && map.Items.Keys.Any(options.Contains)))
            {
                children ??= list.Items.Take(index).ToList();
                var normalized = NormalizeLayoutProperties(map, options);
                normalized.Allow(options);
                foreach (var property in normalized.Items.Values)
                    AddLayoutProperty(properties, property);
            }
            else
                children?.Add(item);
        }

        properties.Add("children", new(new("children", true, list.Start),
            children is null ? list : new DslList(children, list.Start)));
        return new(properties, list.Start);
    }

    private static bool IsMarkedLayoutProperty(string name) => name.StartsWith("$", StringComparison.Ordinal);

    private static DslMap NormalizeLayoutProperties(DslMap body, string[] options)
    {
        if (!body.Items.Keys.Any(IsMarkedLayoutProperty))
            return body;

        var properties = new Dictionary<string, DslEntry>(StringComparer.Ordinal);
        foreach (var entry in body.Items.Values)
        {
            var property = entry;
            if (IsMarkedLayoutProperty(entry.Key.Text))
            {
                var name = entry.Key.Text.Substring(1);
                if (!options.Contains(name))
                    throw new DslError(entry.Key.Start, "Unknown layout property '{0}'.", entry.Key.Text);
                property = entry with { Key = entry.Key with { Text = name } };
            }
            AddLayoutProperty(properties, property);
        }
        return new(properties, body.Start);
    }

    private static void AddLayoutProperty(Dictionary<string, DslEntry> properties, DslEntry property)
    {
        var key = property.Key;
        if (properties.ContainsKey(key.Text))
            throw new DslError(key.Start, "Duplicate layout property '{0}'.", key.Text);
        properties.Add(key.Text, property);
    }

    // Used by the compiler, live preview and YAML completions. Preserve all
    // explicit matches so a conflict requires qualification instead of import order.
    internal static string[] ShortNameCandidates(string key, HashSet<string>? imports, bool component, Func<string, bool> available)
    {
        IEnumerable<string> Find(IEnumerable<string> groups) =>
            groups.Select(group => group + "." + key).Where(available);

        IEnumerable<string> names = imports is null ? [] : Find(imports);
        if (component)
            names = names.Append(ComponentPrefix + key).Distinct(StringComparer.Ordinal);
        var matches = names.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        if (matches.Length > 0 || imports?.Count == 0)
            return matches;
        return Find(DefaultGroups).ToArray();
    }

    private string ResolveWidget(DslValue node)
    {
        bool IsAvailable(string name) => widgetSets.HasWidget(name) || Widgets.ContainsKey(name)
            && widgetSets.HasGroup(name.Substring(0, name.IndexOf('.')));

        if (node.Text.Contains("."))
        {
            if (IsAvailable(node.Text) || node.Text.StartsWith(ComponentPrefix, StringComparison.Ordinal) &&
                components.ContainsKey(node.Text.Substring(ComponentPrefix.Length)))
                return node.Text;
            throw new DslError(node.Start, "Unknown widget '{0}'.", node.Text);
        }

        var matches = ShortNameCandidates(node.Text, _imports, components.ContainsKey(node.Text), IsAvailable);
        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new DslError(node.Start, "Unknown widget '{0}'. Add its group to 'using' or use a qualified widget name.", node.Text),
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
        var use = UseState(reference, type, introduce: false);
        return use.ComponentInput == DslParameterKind.Read ? $"state.{reference.Text}()" : $"state.{reference.Text}.Value";
    }

    private string Binding(DslMap properties, DslType type)
        => Binding(properties.Required("value"), type);

    private string Reference(DslNode node, DslType type, string? referenceType = null)
    {
        var mapping = node.Map();
        mapping.Allow("ref");
        var reference = mapping.Required("ref").Scalar();
        var use = UseState(reference, type, introduce: false, referenceType);
        if (use.ComponentInput is not null)
            throw new DslError(reference.Start, $"Component input '{reference.Text}' does not support 'ref'.");
        return $"state.{reference.Text}";
    }

    private string Binding(DslNode node, DslType type)
    {
        var mapping = node.Map();
        mapping.Allow("bind");
        var reference = mapping.Required("bind").Scalar();
        var name = Identifier(reference);
        if (_states.TryGetValue(name, out var input) && input.ComponentInput == DslParameterKind.Read)
            throw new DslError(reference.Start, $"Component input '{name}' is read-only. Declare it with 'bind: true' to bind it.");
        if (type == DslType.NullableString && _states.TryGetValue(name, out var existing) && existing.Type == DslType.String)
        {
            existing.Introduced = true;
            var source = existing.ComponentInput == DslParameterKind.Binding ? $"state.{name}" : $"state.{name}.Binding";
            return $"{source}.Map<string?>(static value => value, static (_, value) => value ?? string.Empty)";
        }
        var use = UseState(reference, type, introduce: true);
        return use.ComponentInput == DslParameterKind.Binding ? $"state.{name}" : $"state.{name}.Binding";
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

    private string TextLayoutOptions(DslMap properties, DslNode? preserveLineBreaks = null)
    {
        var state = properties.Optional("textLayoutState");
        var callback = properties.Optional("onTextLayout");
        var transform = properties.Optional("textGeometricTransform");
        var motion = properties.Optional("textMotion");
        var display = properties.Optional("displayTransformation");
        var styling = properties.Optional("displayStyling");
        var paragraph = properties.Optional("displayParagraphStyling");
        if (state is null && callback is null && transform is null && motion is null && display is null && styling is null &&
            paragraph is null && preserveLineBreaks is null)
            return string.Empty;
        var settings = new List<string>(4);
        if (state is not null)
            settings.Add("TextLayoutState = " + Reference(state, DslType.ObjectReference, "global::Duxel.Core.UiTextInputLayoutState"));
        if (callback is not null)
            settings.Add("OnTextLayout = " + Callback(callback));
        if (display is not null)
            settings.Add("DisplayTransformation = " + Reference(display, DslType.ObjectReference, "global::Duxel.Core.UiTextDisplayTransformation"));
        if (styling is not null)
            settings.Add("DisplayStyling = " + Reference(styling, DslType.ObjectReference, "global::Duxel.Core.UiTextDisplayStyling"));
        if (paragraph is not null)
            settings.Add("DisplayParagraphStyling = " + Reference(paragraph, DslType.ObjectReference, "global::Duxel.Core.UiTextDisplayParagraphStyling"));
        if (preserveLineBreaks is not null)
        {
            var option = widgetSets.FluentTextareaLineBreaks ??
                throw new DslError(preserveLineBreaks.Start, "The referenced Fluent 2 version does not support preserving multiline line breaks.");
            settings.Add("PreserveLineBreaks = " + ExternalArgument(option, preserveLineBreaks));
        }
        if (transform is not null)
        {
            var option = widgetSets.FluentTextOptions?.Options?.Parameters.FirstOrDefault(
                item => item.Name == "TextGeometricTransform")
                ?? throw new DslError(transform.Start, "The referenced Fluent 2 version does not support text geometric transforms.");
            settings.Add("TextGeometricTransform = " + OptionsArgument(option, transform));
        }
        if (motion is not null)
        {
            var option = widgetSets.FluentTextOptions?.Options?.Parameters.FirstOrDefault(item => item.Name == "TextMotion")
                ?? throw new DslError(motion.Start, "The referenced Fluent 2 version does not support text motion.");
            settings.Add("TextMotion = " + ExternalArgument(option, motion));
        }
        return $", options: new() {{ {string.Join(", ", settings)} }}";
    }

    private static string Factory(string name, string arguments) => $"global::Duxel.Core.{name}({arguments})";
    internal static string ActionParameter(string name) => "on" + name;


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

    private static string DoubleLiteral(DslValue scalar)
    {
        if (!scalar.Plain || !double.TryParse(scalar.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || double.IsNaN(value) || double.IsInfinity(value))
            throw new DslError(scalar.Start, "Expected a finite number.");
        return value.ToString("R", CultureInfo.InvariantCulture) + "d";
    }

    private static string DefaultValue(DslType type) => type switch
    {
        DslType.String => "\"\"",
        DslType.NullableString or DslType.NullableFloat => "null",
        DslType.Color => "default",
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
        internal DslParameterKind? ComponentInput { get; init; }
        internal string? Initial { get; set; }
    }
}
