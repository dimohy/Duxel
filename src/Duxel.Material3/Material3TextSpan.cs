using Duxel.Core;

namespace Duxel.Material3;

/// <summary>A literal span. Unspecified typography inherits the surrounding text style.</summary>
[UiDslOptions]
public readonly record struct Material3TextSpan(string Text, UiTextDefaults Style = default);
