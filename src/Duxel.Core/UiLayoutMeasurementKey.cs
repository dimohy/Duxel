namespace Duxel.Core;

internal readonly record struct UiLayoutMeasurementKey(object Resources, object? ThemeLayout, UiControlTextLayoutKey Text,
    UiLayoutCultureKey Culture, UiDesignTokens Tokens, UiTypographyFonts? Fonts,
    float LineHeight, float BaseFontSize, bool DirectText, bool Fallback, bool RightToLeft, UiTextDefaults TextDefaults,
    bool ClipsDecorationOverflow, float? MinimumInteractiveLayoutSize, UiInputDevices InputDevices);

// Equal culture names may still have different user-defined numeric formats.
internal readonly record struct UiLayoutCultureKey(System.Globalization.CultureInfo Culture)
{
    public bool Equals(UiLayoutCultureKey other) => ReferenceEquals(Culture, other.Culture);
    public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Culture);
}

public readonly partial struct UiControlContext
{
    internal int LayoutFrame => _ui.GetFrameCount();
    internal UiLayoutMeasurementKey LayoutMeasurementKey => _ui.LayoutMeasurementKey;
    internal bool CanRetainLayoutMeasurement => _ui.CanRetainControlTextLayout;
}
public sealed partial class UiImmediateContext
{
    // This token identifies resource configuration without retaining the context, backend or atlas in a widget.
    private object _layoutMeasurementResources = new();
    // A paint-only foreground change must preserve the arrangement prepared for the child.
    internal UiLayoutMeasurementKey LayoutMeasurementKey => new(_layoutMeasurementResources, _theme.LayoutStyleKey, CurrentControlTextLayoutKey,
        new(System.Globalization.CultureInfo.CurrentCulture), _designTokens, _typographyFonts,
        _lineHeight, _directTextBaseFontSize, _directTextEnabled, _directTextFallbackEnabled, RightToLeft,
        TextDefaults with { Color = null },
        ClipsDecorationOverflow, MinimumInteractiveLayoutSize, InputDevices);
    private void InvalidateLayoutMeasurementResources() => _layoutMeasurementResources = new();
}
