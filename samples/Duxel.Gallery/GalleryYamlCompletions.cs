using Duxel.Core;
using Duxel.Dsl.Generator;

namespace Duxel.Gallery;

internal static class GalleryYamlCompletions
{
    private static readonly DslWidgetSets Sets = new();
    private static readonly string[] Names = DslCompiler.Widgets.Keys.Concat(DslWidgetSets.AvailableNames)
        .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    private static readonly string[] Groups = Names.Select(Group).Distinct(StringComparer.Ordinal).ToArray();
    private static string Group(string name) => name[..name.IndexOf('.')];
    private static string Short(string name) => name[(name.IndexOf('.') + 1)..];

    internal static UiCodeCompletionList? Get(UiCodeCompletionRequest request, DslComponent? component = null)
    {
        var cursor = GalleryYamlCursor.Locate(request);
        if (cursor is null) return null;
        var options = new Candidates(cursor, component);
        var items = options.AtCursor()
            .Where(item => item.Label.StartsWith(cursor.Prefix, StringComparison.OrdinalIgnoreCase) &&
                (request.Explicit || !cursor.HasColon || item.Label != cursor.Prefix))
            .DistinctBy(item => item.Label, StringComparer.Ordinal)
            .OrderByDescending(item => item.Label.Equals(cursor.Prefix, StringComparison.OrdinalIgnoreCase))
            .ThenBy(item => Rank(item.Label)).ThenBy(item => item.Label, StringComparer.OrdinalIgnoreCase).ToArray();
        if (items.Length == 0) return null;
        if (cursor.Start > 0 && request.Text[cursor.Start - 1] == ':')
            for (var i = 0; i < items.Length; i++)
                items[i] = items[i] with { InsertText = " " + items[i].InsertText, CaretOffset = items[i].CaretOffset + 1 };
        return new(cursor.Start, cursor.Length, items);
    }

    // Expose the fields used in a first working example before optional presentation hooks.
    private static int Rank(string key) => key switch
    {
        "label" or "text" or "title" or "headline" or "child" or "children" => 0,
        "value" or "onClick" or "selected" or "content" or "style" => 1,
        "maximum" or "minimum" or "width" or "height" or "maxLength" or "options" => 2,
        _ => 3
    };

    private sealed class Candidates(GalleryYamlCursor cursor, DslComponent? component)
    {
        private readonly HashSet<string>? _imports = (cursor.Document.Optional("using") as DslList)?.Items
            .OfType<DslValue>().Select(n => n.Text).ToHashSet(StringComparer.Ordinal);

        private bool Present(string name) => cursor.Mapping is { } map && (map.Items.ContainsKey(name) || map.Items.ContainsKey("$" + name));

        internal IEnumerable<UiCodeCompletion> AtCursor()
        {
            var path = cursor.Path;
            if (path is ["using", "-"])
                return Groups.Where(name => _imports?.Contains(name) != true).Select(name => new UiCodeCompletion(name, name, "using"));
            if (path.Length == 0 && cursor.IsKey)
            {
                var fields = cursor.Document.Items.ContainsKey("component")
                    ? new[] { "schema", "component", "using", "inputs", "state", "actions", "view" }
                    : ["schema", "screen", "using", "state", "view"];
                return fields.Where(name => !Present(name)).Select(key => Key(key, "Duxel YAML"));
            }
            if (!cursor.IsKey && path is ["state", _, "type"]) return StateTypes();
            if (path is not ["view", ..]) return [];
            var last = path[^1];
            if (last is "view" or "children" or "child" || path is [.., "children", "-"])
                return Widgets();

            var sequence = last == "-";
            var index = path.Length - 1;
            while (index > 0 && Resolve(path[index]) is null) index--;
            if (index == 0) return [];
            var widget = Resolve(path[index])!;
            var rest = path[(index + 1)..];
            if (component is not null && widget == component.Name)
            {
                var inputs = Parameters(widget, component.Inputs, rest, false);
                return rest.Length != 0 ? inputs : inputs.Concat(component.Actions
                    .Where(name => !Present(name)).Select(name => Key(name, component.Name)));
            }
            if (DslCompiler.Widgets.TryGetValue(widget, out var shape))
            {
                if (sequence && shape.Body == DslCompiler.Body.Children)
                {
                    var properties = shape.Keys.Where(name => !PreviouslySet(name, index)).Select(name => Key("$" + name, widget));
                    return properties.Concat(Widgets());
                }
                if (rest is ["options", ..] && widget == "Fluent.Text" && Sets.FluentTextOptions?.Options is { } options)
                    return Parameters(widget, options.Parameters, rest[1..], true);
                if (rest is ["from" or "to"] && widget == "Dux.Animate" && cursor.IsKey)
                    return new[] { "x", "y", "scale", "rotation", "opacity" }.Where(name => !Present(name)).Select(name => Key(name, widget));
                if (rest.Length != 0)
                {
                    var name = rest[^1] is "bind" or "read" or "ref" && rest.Length > 1 ? rest[^2] : last;
                    return Values(widget, name, BuiltInField(widget, name));
                }
                var keys = shape.Keys.AsEnumerable();
                if (shape.Body == DslCompiler.Body.Children) keys = keys.Append("children");
                if (shape.Body == DslCompiler.Body.Child) keys = keys.Append("child");
                var fields = keys.Where(name => !Present(name)).Select(name => Key(
                    cursor.Prefix.StartsWith('$') && shape.Keys.Contains(name) && shape.Body != DslCompiler.Body.Properties ? "$" + name : name,
                    PropertyType(widget, name), BuiltInField(widget, name)));
                return shape.Body == DslCompiler.Body.Child && !Present("child") ? fields.Concat(Widgets()) : fields;
            }
            var overloads = Sets.Factories(widget);
            if (rest.Length == 0 && cursor.Mapping is { } mapping)
            {
                var supplied = mapping.Items.Keys.Where(k => overloads.Any(f => f.Parameters.Any(p => p.Name == k))).ToArray();
                overloads = overloads.Where(f => supplied.All(k => f.Parameters.Any(p => p.Name == k))).ToArray();
            }
            return Parameters(widget, overloads.SelectMany(factory => factory.Parameters), rest, false);
        }

        private IEnumerable<UiCodeCompletion> Parameters(string widget, IEnumerable<DslParameter> parameters, string[] rest, bool nested)
        {
            string Name(DslParameter p) => nested ? p.OptionKey : p.Name;
            if (rest.Length == 0)
                return parameters.Where(p => !Present(Name(p))).Select(p => Key(Name(p), TypeName(p), p));
            var field = parameters.FirstOrDefault(p => Name(p) == rest[0]);
            if (field is null) return [];
            if (field.Kind is DslParameterKind.Child or DslParameterKind.Children) return Widgets();
            if (field.Options is { } options)
                return Parameters(widget, options.Parameters, rest[(rest is [_, "-", ..] ? 2 : 1)..], true);
            return Values(widget, rest[0], field);
        }

        private bool PreviouslySet(string name, int end)
        {
            DslNode? node = cursor.Document;
            for (var i = 0; i <= end; i++)
            {
                if (node is DslMap map) node = map.Optional(cursor.Path[i]);
                else return false;
            }
            return node is DslList list && list.Items.OfType<DslMap>().Any(item =>
                item.Optional("$" + name) is not null || item.Optional(name) is not null);
        }

        private static string PropertyType(string widget, string name) => name switch
        {
            "label" or "title" => "string",
            "text" => "string · read",
            _ when BuiltInField(widget, name) is { } field => TypeName(field),
            "maxLength" or "columns" or "flex" => "int",
            "width" or "height" or "maximum" or "minimum" or "step" or "all" or "rowHeight" or "spacing" or "runSpacing" => "float",
            "onClick" or "onValueChangeFinished" or "onTextLayout" => "Action",
            "child" => "UiWidget",
            "children" => "UiWidget[]",
            "preserveLineBreaks" or "reverseVertical" or "allowMouseContentDrag" or "stableScrollbarGutter" or "ownsWheelInput" or "clipToBounds" => "bool",
            _ => widget
        };

        private static DslParameter? BuiltInField(string widget, string name) => (widget, name) switch
        {
            ("Fluent.Text" or "Fluent.Badge" or "Fluent.Divider", "text") => new(name, false, DslParameterKind.Read, DslType.String, false),
            ("Fluent.Input" or "Fluent.Textarea", "value") => new(name, false, DslParameterKind.Binding, DslType.String, false),
            ("Fluent.Checkbox" or "Fluent.Switch", "value") => new(name, false, DslParameterKind.Binding, DslType.Bool, false),
            ("Fluent.Slider", "value") => new(name, false, DslParameterKind.Binding, DslType.Float, false),
            ("Fluent.Slider", "interactionSource") => new(name, true, DslParameterKind.Reference, DslType.InteractionSource, false),
            ("Fluent.ProgressBar", "value") => new(name, false, DslParameterKind.Read, DslType.Float, false),
            ("Dux.Animate", "active") => new(name, false, DslParameterKind.Reference, DslType.Bool, false),
            ("Dux.PageSwitch", "selected") => new(name, false, DslParameterKind.Reference, DslType.Int, false),
            _ => null
        };

        private static string TypeName(DslParameter field) => field.Kind switch
        {
            DslParameterKind.Read or DslParameterKind.Binding => $"{field.Kind} · {field.Type}",
            DslParameterKind.Literal => field.Type.ToString(),
            _ => field.Kind.ToString()
        };

        private static bool Available(string name) => Array.BinarySearch(Names, name, StringComparer.Ordinal) >= 0;

        private string? Resolve(string key)
        {
            if (key.Contains('.')) return Available(key) ? key : null;
            var matches = DslCompiler.ShortNameCandidates(key, _imports, key == component?.Name, Available);
            return matches.Length == 1 ? key == component?.Name ? key : matches[0] : null;
        }

        private IEnumerable<(string Name, string Label)> ScopedNames(string[] names, bool widgets)
        {
            bool qualified = cursor.Prefix.Contains('.') || _imports?.Count == 0;
            foreach (var group in names.GroupBy(Short, StringComparer.Ordinal))
            {
                var matches = qualified ? [] : DslCompiler.ShortNameCandidates(group.Key, _imports,
                    widgets && component?.Name == group.Key, widgets ? Available : key => Sets.ReferenceType(key) is not null);
                foreach (var name in group)
                {
                    bool match = matches.Contains(name, StringComparer.Ordinal);
                    if (!qualified && _imports is not null && !match) continue;
                    var label = match && matches.Length == 1 ? group.Key : name;
                    if (label.StartsWith(cursor.Prefix, StringComparison.OrdinalIgnoreCase)) yield return (name, label);
                }
            }
        }

        private IEnumerable<UiCodeCompletion> StateTypes()
        {
            foreach (var type in DslCompiler.StateTypes.Keys)
                yield return new(type, type.EndsWith('?') ? $"'{type}'" : type, "state");
            foreach (var (name, label) in ScopedNames(DslWidgetSets.ReferenceNames, widgets: false))
            {
                // References supplied by the app are unavailable in the playground.
                if (Sets.ReferenceType(name) is { Input: false } or { Type: GalleryYamlRuntime.ShaderBrushType })
                    yield return new(label, label, Group(name));
            }
        }

        private IEnumerable<UiCodeCompletion> Widgets()
        {
            foreach (var (name, label) in ScopedNames(Names, widgets: true))
            {
                var detail = Group(name);
                if (cursor.HasColon) yield return new(label, label, detail);
                else
                {
                    var body = Template(name);
                    var insert = label + ": " + body;
                    var offset = body == "{}" ? insert.Length - 1 : insert.Length;
                    yield return MappingEntry(label, insert, detail, offset);
                }
            }
            if (component is not null) yield return Key(component.Name, "component");
        }

        private string Template(string name)
        {
            var text = Resolve("Text") switch
            {
                "Widget.Text" when component?.Name != "Text" => "Text",
                "Material.Text" => "Material.Text",
                "Glass.Text" => "Glass.Text",
                "Fluent.Text" => "Fluent.Text",
                _ => "Widget.Text"
            };
            var child = "{ " + text + ": { text: \"Duxel\" } }";
            if (name is "Widget.Button" or "Fluent.Button" or "Material.Button")
                return "{ label: " + GallerySample.String(GalleryText.Get("Save")) + ", onClick: Save }";
            if (name == "Dux.MarkdownLabel") return "{ markdown: \"**Duxel**\" }";
            if (name is "Widget.Text" or "Fluent.Text" or "Material.Text" or "Fluent.Badge") return "{ text: \"Duxel\" }";
            if (name is "Dux.Column" or "Dux.Row" or "Dux.Wrap" or "Dux.Stack") return "[ " + child + " ]";
            if (name == "Dux.Padding") return "{ all: 12, child: " + child + " }";
            if (name == "Fluent.Card") return "{ title: \"Duxel\", child: " + child + " }";
            if (name is "Dux.SizedBox" or "Dux.ScrollView" or "Dux.Flexible" or "Dux.Expanded")
                return "{ child: " + child + " }";
            return "{}";
        }

        // The same key can be inserted inside an existing mapping or start a new
        // inline mapping immediately after a parent key such as "Button:".
        private UiCodeCompletion MappingEntry(string key, string insert, string detail, int offset) =>
            cursor.IsKey ? new(key, insert, detail, offset)
                : new(key, "{ " + insert + " }", detail, offset + 2);

        private UiCodeCompletion Key(string key, string detail, DslParameter? field = null)
        {
            if (cursor.HasColon) return new(key, key, detail);
            var name = key.TrimStart('$');
            var value = name switch
            {
                "schema" => "1", "screen" => "MyScreen", "using" => "[]",
                "children" => "[]", "child" or "options" or "state" => "{}",
                "spacing" or "runSpacing" or "all" => "12", "width" => "240", "height" => "80",
                "label" or "text" or "title" or "headline" or "supportingText" or "markdown" => "\"\"",
                "onClick" => "Save",
                _ => field?.Kind switch
                {
                    DslParameterKind.Binding => "{ bind:  }",
                    DslParameterKind.Reference => "{ ref:  }",
                    DslParameterKind.Child or DslParameterKind.Options => "{}",
                    DslParameterKind.Children or DslParameterKind.OptionsList => "[]",
                    DslParameterKind.Action => "Handle" + name.TrimStart('o', 'n'),
                    DslParameterKind.Literal when field.Type is DslType.String or DslType.NullableString => "\"\"",
                    _ => ""
                }
            };
            var insert = key + ": " + value;
            return MappingEntry(key, insert, detail, value switch
            {
                "\"\"" or "{}" or "[]" => insert.Length - 1, "{ bind:  }" or "{ ref:  }" => insert.Length - 2, _ => insert.Length
            });
        }

        private IEnumerable<UiCodeCompletion> States(DslParameter field)
        {
            foreach (var state in DslCompiler.DeclaredSymbols(cursor.Document, Sets, _imports))
            {
                if (field.Kind == DslParameterKind.Reference && (state.ComponentInput is not null ||
                    state.ReferenceType != field.CSharpType)) continue;
                if (field.Kind == DslParameterKind.Binding && state.ComponentInput == DslParameterKind.Read) continue;
                // The compiler accepts string state in a nullable string binding and maps null to "".
                if (state.Type != field.Type && !(field is { Kind: DslParameterKind.Binding, Type: DslType.NullableString }
                    && state.Type == DslType.String)) continue;
                var section = state.ComponentInput is null ? "state" : "inputs";
                yield return new(state.Name, state.Name, $"{section} · {state.Type}");
            }
        }

        private IEnumerable<UiCodeCompletion> Values(string widget, string name, DslParameter? field)
        {
            var reference = field?.Kind switch
            {
                DslParameterKind.Binding => "bind", DslParameterKind.Read => "read", DslParameterKind.Reference => "ref",
                _ => null
            };
            if (!cursor.IsKey && cursor.Path[^1] is "bind" or "read" or "ref")
            {
                if (cursor.Path[^1] == reference)
                    foreach (var state in States(field!)) yield return state;
                yield break;
            }
            if (cursor.IsKey)
            {
                if (reference is not null) yield return Key(reference, widget);
                yield break;
            }
            IEnumerable<string> choices = name switch
            {
                "style" when widget == "Fluent.Text" => Sets.Typography,
                "crossAxisAlignment" when widget == "Dux.Row" => ["Start", "Center", "End", "Stretch", "FirstBaseline", "LastBaseline"],
                "crossAxisAlignment" => ["Start", "Center", "End", "Stretch"],
                "axis" => Enum.GetNames<UiScrollAxis>(),
                "fit" => Enum.GetNames<UiStackFit>(),
                "easing" => Sets.AnimationEasings,
                "reverseVertical" or "allowMouseContentDrag" or "stableScrollbarGutter" or "ownsWheelInput" or "preserveLineBreaks" or "clipToBounds" => ["true", "false"],
                _ when field is { Kind: DslParameterKind.Enum } => field.EnumValues,
                _ when field?.Type == DslType.Bool => ["true", "false"],
                _ => []
            };
            foreach (var choice in choices) yield return new(choice, choice, name);
        }
    }
}
