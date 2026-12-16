namespace Duxel.Core;

/// <summary>Exposes an options type or an additional options property to YAML widget factories.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property, Inherited = false)]
public sealed class UiDslOptionsAttribute : Attribute;

/// <summary>Keep an optional C# parameter at its declared default in YAML.
/// Required parameters cannot be omitted. Unknown YAML keys are still errors.</summary>
[AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
public sealed class UiDslIgnoreAttribute : Attribute;
