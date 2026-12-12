using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Overrides the colors and border of one chip state.</summary>
[UiDslOptions]
public sealed record Material3ChipStateColors(UiColor? Container = null, UiColor? Label = null,
    UiColor? LeadingIcon = null, UiColor? TrailingIcon = null, Material3SurfaceBorder? Border = null);

/// <summary>Colors for enabled and disabled chips, including selected variants.</summary>
[UiDslOptions]
public sealed record Material3ChipColors(Material3ChipStateColors? Unselected = null,
    Material3ChipStateColors? Selected = null, Material3ChipStateColors? Disabled = null,
    Material3ChipStateColors? DisabledSelected = null);

/// <summary>One chip outline, expressed with rounded or cut corners or a custom path.</summary>
[UiDslOptions]
public sealed record Material3ChipShape(float? Radius = null, Material3SurfaceCorners? Corners = null,
    Material3ButtonCornerKind Kind = Material3ButtonCornerKind.Rounded, Material3SurfacePolygon? Polygon = null);

/// <summary>Opt-in expressive outlines for resting, selected, and pressed states.</summary>
[UiDslOptions]
public sealed record Material3ChipShapes(Material3ChipShape? Rest = null, Material3ChipShape? Selected = null,
    Material3ChipShape? Pressed = null);

/// <summary>Appearance, decorative slots, and input options for a Material chip.</summary>
[UiDslOptions]
public sealed record Material3ChipOptions(bool Enabled = true, bool ReducedMotion = false)
{
    [UiDslOptions] public UiWidget? LabelContent { get; init; }
    [UiDslOptions] public UiWidget? LeadingIcon { get; init; }
    [UiDslOptions] public UiWidget? TrailingIcon { get; init; }
    [UiDslOptions] public UiWidget? Avatar { get; init; }
    /// <summary>Controls the visibility of the leading icon or avatar. Selectable chips animate changes.</summary>
    [UiDslOptions] public UiBinding<bool>? LeadingContentVisible { get; init; }
    /// <summary>Controls the visibility of the trailing icon. Selectable chips animate changes.</summary>
    [UiDslOptions] public UiBinding<bool>? TrailingIconVisible { get; init; }
    [UiDslOptions] public Material3ChipColors? Colors { get; init; }
    [UiDslOptions] public Material3SurfaceBorder? Border { get; init; }
    [UiDslOptions] public Material3ChipShape? Shape { get; init; }
    [UiDslOptions] public Material3ChipShapes? Shapes { get; init; }
    [UiDslOptions] public Material3ButtonElevation? Elevation { get; init; }
    [UiDslOptions] public float DraggedElevation { get; init; } = 8;
    [UiDslOptions] public UiEdgeInsets? ContentPadding { get; init; }
    [UiDslOptions] public float? LeadingSpacing { get; init; }
    [UiDslOptions] public float? TrailingSpacing { get; init; }
    [UiDslOptions] public bool ShowSelectionIcon { get; init; }
    [UiDslOptions] public UiInteractionSource? InteractionSource { get; init; }
}
