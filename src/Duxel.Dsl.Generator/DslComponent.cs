namespace Duxel.Dsl.Generator;

internal sealed record DslComponent(string Name, IReadOnlyList<DslParameter> Inputs, IReadOnlyList<string> Actions)
{
    internal static DslComponent Read(DslMap document)
    {
        var name = DslCompiler.Identifier(document.Required("component").Scalar());
        var inputs = new List<DslParameter>();
        foreach (var input in (document.Optional("inputs") is { } header
                     ? header.Map().Items.Values.OrderBy(entry => entry.Key.Text, StringComparer.Ordinal)
                     : Enumerable.Empty<DslEntry>()))
        {
            var inputName = DslCompiler.Identifier(input.Key);
            var type = input.Value;
            var kind = DslParameterKind.Read;
            if (input.Value is DslMap options)
            {
                options.Allow("type", "bind");
                type = options.Required("type");
                if (options.Optional("bind") is { } flag)
                {
                    if (flag is not DslValue { Plain: true, Text: "true" or "false" } toggle)
                        throw new DslError(flag.Start, "'bind' must be true or false.");
                    if (toggle.Text == "true")
                        kind = DslParameterKind.Binding;
                }
            }
            var scalar = type.Scalar();
            var declaredType = scalar.Text switch
            {
                "string" => DslType.String,
                "string?" => DslType.NullableString,
                "bool" => DslType.Bool,
                "int" => DslType.Int,
                "float" => DslType.Float,
                "float?" => DslType.NullableFloat,
                "color" => DslType.Color,
                _ => throw new DslError(scalar.Start, $"Unsupported component input type '{scalar.Text}'.")
            };
            inputs.Add(new(inputName, false, kind, declaredType,
                declaredType is DslType.NullableString or DslType.NullableFloat));
        }
        var actions = new HashSet<string>(StringComparer.Ordinal);
        if (document.Optional("actions") is { } declaration)
            foreach (var item in declaration.List().Items)
            {
                var action = DslCompiler.Identifier(item.Scalar());
                if (!actions.Add(action))
                    throw new DslError(item.Start, $"Duplicate component action '{action}'.");
            }
        foreach (var action in actions)
            if (inputs.Any(input => input.Name == DslCompiler.ActionParameter(action)))
                throw new DslError(document.Required("actions").Start, $"Input '{DslCompiler.ActionParameter(action)}' conflicts with a component action.");
        return new(name, inputs, actions.OrderBy(action => action, StringComparer.Ordinal).ToArray());
    }
}
