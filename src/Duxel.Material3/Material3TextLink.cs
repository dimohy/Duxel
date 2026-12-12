using Duxel.Core;

namespace Duxel.Material3;

/// <summary>A nonempty UTF-16 range with an exclusive end. OnClick handles a local action;
/// without a handler, Target must be an absolute HTTP, HTTPS or mailto URI.</summary>
[UiDslOptions]
public readonly record struct Material3TextLink(int Start, int End, string Target, Action? OnClick = null,
    UiTextDefaults Style = default)
{
    [UiDslOptions] public UiTextDefaults FocusedStyle { get; init; }
    [UiDslOptions] public UiTextDefaults HoveredStyle { get; init; }
    [UiDslOptions] public UiTextDefaults PressedStyle { get; init; }
}
