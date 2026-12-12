using Duxel.Core;

namespace Duxel.Material3;

/// <summary>Shared input and motion settings for Material selection controls.</summary>
[UiDslOptions]
public sealed record Material3SelectionInteraction(bool Enabled = true, bool ReadOnly = false, bool ReducedMotion = false,
    UiInteractionSource? Source = null);

/// <summary>Optional overrides for one checkbox state. Unspecified colors follow the palette.</summary>
[UiDslOptions]
public sealed record Material3CheckboxStateColors(UiColor? Fill = null, UiColor? Border = null, UiColor? Mark = null);

[UiDslOptions]
public sealed record Material3CheckboxColors(Material3CheckboxStateColors? Checked = null, Material3CheckboxStateColors? Unchecked = null,
    Material3CheckboxStateColors? DisabledChecked = null, Material3CheckboxStateColors? DisabledUnchecked = null,
    Material3CheckboxStateColors? DisabledMixed = null);

[UiDslOptions]
public sealed record Material3CheckboxOptions(Material3CheckboxColors? Colors = null,
    float MarkWidth = 2, float OutlineWidth = 2, bool ModernStyle = false, Material3SelectionInteraction? Interaction = null)
{
    [UiDslOptions] public Material3CheckboxStroke? MarkStroke { get; init; }
    [UiDslOptions] public Material3CheckboxStroke? OutlineStroke { get; init; }
}

public enum Material3StrokeCap { Butt, Round, Square }
public enum Material3StrokeJoin { Miter, Round, Bevel }

/// <summary>A checkbox stroke in DIPs. Dash intervals alternate painted lengths and gaps.</summary>
[UiDslOptions]
public sealed record Material3CheckboxStroke(float? Width = null, Material3StrokeCap Cap = Material3StrokeCap.Square,
    Material3StrokeJoin Join = Material3StrokeJoin.Miter, float MiterLimit = 4, float[]? Dashes = null, float DashOffset = 0)
{
    /// <summary>Applies each effect to the result of the preceding effect. Use this list or Dashes.</summary>
    [UiDslOptions] public Material3CheckboxPathEffect[]? PathEffects { get; init; }
}

/// <summary>Specify one of corner rounding, alternating dash intervals, or a repeated stamp.</summary>
[UiDslOptions]
public sealed record Material3CheckboxPathEffect(float? CornerRadius = null, float[]? Dashes = null, float DashOffset = 0,
    Material3CheckboxStamp? Stamp = null);

public enum Material3CheckboxStampStyle { Translate, Rotate, Morph }

/// <summary>Places a filled shape along the checkmark or outline. Dimensions and phase are in DIPs.</summary>
[UiDslOptions]
public sealed record Material3CheckboxStamp(Material3SurfacePolygon Shape, float Width, float Height, float Advance,
    float Phase = 0, Material3CheckboxStampStyle Style = Material3CheckboxStampStyle.Translate,
    float OriginX = .5f, float OriginY = .5f);

[UiDslOptions]
public sealed record Material3RadioButtonColors(UiColor? Selected = null, UiColor? Unselected = null,
    UiColor? DisabledSelected = null, UiColor? DisabledUnselected = null);

[UiDslOptions]
public sealed record Material3RadioButtonOptions(Material3RadioButtonColors? Colors = null, Material3SelectionInteraction? Interaction = null);

/// <summary>Optional overrides for one switch state. Unspecified colors follow the palette.</summary>
[UiDslOptions]
public sealed record Material3SwitchStateColors(UiColor? Track = null, UiColor? Outline = null, UiColor? Thumb = null, UiColor? Icon = null);

[UiDslOptions]
public sealed record Material3SwitchColors(Material3SwitchStateColors? On = null, Material3SwitchStateColors? Off = null,
    Material3SwitchStateColors? DisabledOn = null, Material3SwitchStateColors? DisabledOff = null);

[UiDslOptions]
public sealed record Material3SwitchOptions(Material3SwitchColors? Colors = null, Material3SelectionInteraction? Interaction = null)
{
    [UiDslOptions] public UiWidget? ThumbContent { get; init; }
}
