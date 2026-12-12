namespace Duxel.Core;

/// <summary>Exposes an options type or an additional options property to YAML widget factories.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property, Inherited = false)]
public sealed class UiDslOptionsAttribute : Attribute;
