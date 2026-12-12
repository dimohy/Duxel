using Duxel.Core;

namespace Duxel.Material3;

/// <summary>The Material roles used by Duxel's Material 3 widgets.</summary>
[UiDslOptions]
public readonly record struct Material3ColorScheme(
    UiColor Primary, UiColor OnPrimary, UiColor PrimaryContainer, UiColor OnPrimaryContainer,
    UiColor Surface, UiColor OnSurface, UiColor SurfaceContainer, UiColor Outline)
{
    [UiDslOptions] public UiColor? SecondaryContainer { get; init; }
    [UiDslOptions] public UiColor? OnSecondaryContainer { get; init; }
    [UiDslOptions] public UiColor? SurfaceContainerLow { get; init; }
    [UiDslOptions] public UiColor? Background { get; init; }
    [UiDslOptions] public UiColor? Error { get; init; }
    [UiDslOptions] public UiColor? ErrorContainer { get; init; }
    [UiDslOptions] public UiColor? InverseOnSurface { get; init; }
    [UiDslOptions] public UiColor? InversePrimary { get; init; }
    [UiDslOptions] public UiColor? InverseSurface { get; init; }
    [UiDslOptions] public UiColor? OnBackground { get; init; }
    [UiDslOptions] public UiColor? OnError { get; init; }
    [UiDslOptions] public UiColor? OnErrorContainer { get; init; }
    [UiDslOptions] public UiColor? OnPrimaryFixed { get; init; }
    [UiDslOptions] public UiColor? OnPrimaryFixedVariant { get; init; }
    [UiDslOptions] public UiColor? OnSecondary { get; init; }
    [UiDslOptions] public UiColor? OnSecondaryFixed { get; init; }
    [UiDslOptions] public UiColor? OnSecondaryFixedVariant { get; init; }
    [UiDslOptions] public UiColor? OnSurfaceVariant { get; init; }
    [UiDslOptions] public UiColor? OnTertiary { get; init; }
    [UiDslOptions] public UiColor? OnTertiaryContainer { get; init; }
    [UiDslOptions] public UiColor? OnTertiaryFixed { get; init; }
    [UiDslOptions] public UiColor? OnTertiaryFixedVariant { get; init; }
    [UiDslOptions] public UiColor? OutlineVariant { get; init; }
    [UiDslOptions] public UiColor? PrimaryFixed { get; init; }
    [UiDslOptions] public UiColor? PrimaryFixedDim { get; init; }
    [UiDslOptions] public UiColor? Scrim { get; init; }
    [UiDslOptions] public UiColor? Secondary { get; init; }
    [UiDslOptions] public UiColor? SecondaryFixed { get; init; }
    [UiDslOptions] public UiColor? SecondaryFixedDim { get; init; }
    [UiDslOptions] public UiColor? SurfaceBright { get; init; }
    [UiDslOptions] public UiColor? SurfaceContainerHigh { get; init; }
    [UiDslOptions] public UiColor? SurfaceContainerHighest { get; init; }
    [UiDslOptions] public UiColor? SurfaceContainerLowest { get; init; }
    [UiDslOptions] public UiColor? SurfaceDim { get; init; }
    [UiDslOptions] public UiColor? SurfaceTint { get; init; }
    [UiDslOptions] public UiColor? SurfaceVariant { get; init; }
    [UiDslOptions] public UiColor? Tertiary { get; init; }
    [UiDslOptions] public UiColor? TertiaryContainer { get; init; }
    [UiDslOptions] public UiColor? TertiaryFixed { get; init; }
    [UiDslOptions] public UiColor? TertiaryFixedDim { get; init; }
}

public static partial class Material3Theme
{
    // Reference color roles from the AndroidX Material 3 1.5.0 light and dark tokens.
    public static Material3ColorScheme LightColors { get; } = new(
        Rgb(0x6750A4), Rgb(0xFFFFFF), Rgb(0xEADDFF), Rgb(0x21005D),
        Rgb(0xFEF7FF), Rgb(0x1D1B20), Rgb(0xF3EDF7), Rgb(0x79747E))
    {
        Background = Rgb(0xFEF7FF),
        Error = Rgb(0xB3261E),
        ErrorContainer = Rgb(0xF9DEDC),
        InverseOnSurface = Rgb(0xF5EFF7),
        InversePrimary = Rgb(0xD0BCFF),
        InverseSurface = Rgb(0x322F35),
        OnBackground = Rgb(0x1D1B20),
        OnError = Rgb(0xFFFFFF),
        OnErrorContainer = Rgb(0x410E0B),
        OnPrimaryFixed = Rgb(0x21005D),
        OnPrimaryFixedVariant = Rgb(0x4F378B),
        OnSecondary = Rgb(0xFFFFFF),
        OnSecondaryContainer = Rgb(0x1D192B),
        OnSecondaryFixed = Rgb(0x1D192B),
        OnSecondaryFixedVariant = Rgb(0x4A4458),
        OnSurfaceVariant = Rgb(0x49454F),
        OnTertiary = Rgb(0xFFFFFF),
        OnTertiaryContainer = Rgb(0x31111D),
        OnTertiaryFixed = Rgb(0x31111D),
        OnTertiaryFixedVariant = Rgb(0x633B48),
        OutlineVariant = Rgb(0xCAC4D0),
        PrimaryFixed = Rgb(0xEADDFF),
        PrimaryFixedDim = Rgb(0xD0BCFF),
        Scrim = Rgb(0x000000),
        Secondary = Rgb(0x625B71),
        SecondaryContainer = Rgb(0xE8DEF8),
        SecondaryFixed = Rgb(0xE8DEF8),
        SecondaryFixedDim = Rgb(0xCCC2DC),
        SurfaceBright = Rgb(0xFEF7FF),
        SurfaceContainerHigh = Rgb(0xECE6F0),
        SurfaceContainerHighest = Rgb(0xE6E0E9),
        SurfaceContainerLow = Rgb(0xF7F2FA),
        SurfaceContainerLowest = Rgb(0xFFFFFF),
        SurfaceDim = Rgb(0xDED8E1),
        SurfaceTint = Rgb(0x6750A4),
        SurfaceVariant = Rgb(0xE7E0EC),
        Tertiary = Rgb(0x7D5260),
        TertiaryContainer = Rgb(0xFFD8E4),
        TertiaryFixed = Rgb(0xFFD8E4),
        TertiaryFixedDim = Rgb(0xEFB8C8),
    };

    public static Material3ColorScheme DarkColors { get; } = new(
        Rgb(0xD0BCFF), Rgb(0x381E72), Rgb(0x4F378B), Rgb(0xEADDFF),
        Rgb(0x141218), Rgb(0xE6E0E9), Rgb(0x211F26), Rgb(0x938F99))
    {
        Background = Rgb(0x141218),
        Error = Rgb(0xF2B8B5),
        ErrorContainer = Rgb(0x8C1D18),
        InverseOnSurface = Rgb(0x322F35),
        InversePrimary = Rgb(0x6750A4),
        InverseSurface = Rgb(0xE6E0E9),
        OnBackground = Rgb(0xE6E0E9),
        OnError = Rgb(0x601410),
        OnErrorContainer = Rgb(0xF9DEDC),
        OnPrimaryFixed = Rgb(0x21005D),
        OnPrimaryFixedVariant = Rgb(0x4F378B),
        OnSecondary = Rgb(0x332D41),
        OnSecondaryContainer = Rgb(0xE8DEF8),
        OnSecondaryFixed = Rgb(0x1D192B),
        OnSecondaryFixedVariant = Rgb(0x4A4458),
        OnSurfaceVariant = Rgb(0xCAC4D0),
        OnTertiary = Rgb(0x492532),
        OnTertiaryContainer = Rgb(0xFFD8E4),
        OnTertiaryFixed = Rgb(0x31111D),
        OnTertiaryFixedVariant = Rgb(0x633B48),
        OutlineVariant = Rgb(0x49454F),
        PrimaryFixed = Rgb(0xEADDFF),
        PrimaryFixedDim = Rgb(0xD0BCFF),
        Scrim = Rgb(0x000000),
        Secondary = Rgb(0xCCC2DC),
        SecondaryContainer = Rgb(0x4A4458),
        SecondaryFixed = Rgb(0xE8DEF8),
        SecondaryFixedDim = Rgb(0xCCC2DC),
        SurfaceBright = Rgb(0x3B383E),
        SurfaceContainerHigh = Rgb(0x2B2930),
        SurfaceContainerHighest = Rgb(0x36343B),
        SurfaceContainerLow = Rgb(0x1D1B20),
        SurfaceContainerLowest = Rgb(0x0F0D13),
        SurfaceDim = Rgb(0x141218),
        SurfaceTint = Rgb(0xD0BCFF),
        SurfaceVariant = Rgb(0x49454F),
        Tertiary = Rgb(0xEFB8C8),
        TertiaryContainer = Rgb(0x633B48),
        TertiaryFixed = Rgb(0xFFD8E4),
        TertiaryFixedDim = Rgb(0xEFB8C8),
    };

}
